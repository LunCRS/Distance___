using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using DistanceMusic;
using DistanceNorth;
using Station=DistanceMusic.JourneyRoom.Station;

namespace DistanceWalk {
    public sealed partial class WalkRoom : RoomCanvas {
        public AudioListener ears;
        public TextAsset voices;
        
        public enum Page { Listen,Name,Place,Here,Cast,Far,Notes,Under,Story,Forget,Restart,Connections,SharedCity,Pair,Peers,Spaces,Settings }
        [Serializable] public class Diary {
            public int origin=1796236;
            public ShareMode shareMode;
            public int fixedCity;
            public List<Contact> contacts=new List<Contact>();
            public bool gps,manual,learned,quiet;
            public int spaceMask,spaceLock,spaceLast;
            public bool driftSpaces;
            public Lamp waiting;
            public List<Lamp> people=new List<Lamp>();
        }
        public const string Storage="Distance.Walk.5";
        public Page page {get;private set;}
        public Diary diary=new Diary();
        public Lamp draft;
        public int editing=-1,selected=-1;
        public ScriptBook book;
        public class Light {
            public Lamp lamp,original;
            public Station s;
            public AudioSource talk;
            public AudioLowPassFilter low;
            public AudioClip phrase,tail,extra;
            public int previous=-1,answers;
            public float reveal,gaze,last=-120,near,returnAt=-1;
            public bool spoke;
            public Hearing hearing;
        }
        public readonly List<Light> lights=new List<Light>();
        readonly List<Ensemble> choirs=new List<Ensemble>();
        static City[] Cities=>JourneyCities.All;
        readonly PhoneNorth phone=new PhoneNorth();
        Library library;
        Bank bank;
        AudioClip clock;
        AudioSource sample,notes;
        AudioLowPassFilter sampleFilter;
        Light focus,hold,solo;
        bool stopped,asleep,spread,locating,active=true;
        public float yaw,cast,entered;
        float wanted,initTime,choiceTime;
        int offset,sub,rate;
        Page hereBack;
        GeoPath aim;
        string input="";
        TouchScreenKeyboard keyboard;
        static readonly int[] order={0,3,1,5,6,2,4,7};
        public bool Sensors=>!assist&&!diary.manual&&phone.Valid;
        bool RealPosition=>diary.gps&&phone.HasPosition;
        bool InRoom=>page==Page.Far||page==Page.Notes||page==Page.Under||page==Page.Settings||page==Page.Spaces;
        bool CanHear=>!stopped&&!asleep;
        float Age=>Time.unscaledTime-entered;
        public bool testing;
        public Font voiceFont;
        void Awake(){
            Application.targetFrameRate=60;
            if(!voiceFont)voiceFont=body;
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation=ScreenOrientation.Portrait;
#endif
#if UNITY_STANDALONE_WIN
            testing=Array.IndexOf(Environment.GetCommandLineArgs(),"-walkCapture")>=0;
            if(!Application.isEditor)Screen.SetResolution(440,Math.Min(880,Screen.currentResolution.height-88),false);
#endif
            hasSession=!testing&&WalkSession.Exists; library=Library.Read(repertoire);
            bank=new Bank(library,pcm.bytes);book=JsonUtility.FromJson<ScriptBook>(voices.text);
            rate=AudioSettings.outputSampleRate;clock=AudioClip.Create("Breath",rate,1,rate,false);
            notes=gameObject.AddComponent<AudioSource>();notes.playOnAwake=false;
            sample=gameObject.AddComponent<AudioSource>();sample.playOnAwake=false;sample.spatialBlend=0;
            sampleFilter=gameObject.AddComponent<AudioLowPassFilter>();sampleFilter.cutoffFrequency=18000;
            if(!testing&&PlayerPrefs.HasKey(Storage)){
                try{diary=JsonUtility.FromJson<Diary>(PlayerPrefs.GetString(Storage))??new Diary();}
                catch(ArgumentException){diary=new Diary();}
            }
            diary.contacts??=new List<Contact>();
            diary.people??=new List<Lamp>();
            diary.people.RemoveAll(x=>x==null||x.actor<0||x.actor>=8||x.line< -1||x.line>=book.lines.Length||JourneyCities.Find(x.place)<0);
            if(JourneyCities.Find(diary.origin)<0)diary.origin=1796236;
            if(diary.gps){phone.Locate(false);locating=true;}
            BeginSpaces();
            if(diary.people.Count==0)New();
            else{BuildLights();Go(lights.Count>0?Page.Far:Page.Notes);if(lights.Count>0)yaw=wanted=lights[0].s.bearing-36;}
            AudioSettings.OnAudioConfigurationChanged+=Device;
            BeginPeerSync();
        }
        void Save(){
            if(testing)return;
            PlayerPrefs.SetString(Storage,JsonUtility.ToJson(diary));PlayerPrefs.Save();
        }
        void Device(bool changed){
            if(!active)return;
            if(rate!=AudioSettings.outputSampleRate){rate=AudioSettings.outputSampleRate;BuildLights();}
            foreach(var v in lights)v.s.output.EnsureClock();
        }
        void OnApplicationPause(bool pause){
            asleep=pause;phone.PauseLocation(pause);
            if(pause){LeaveMutual();ExpireAreas(true);wasPaused=true;syncEpoch++;CancelTouch();phone.Stop();sample.Stop();notes.Stop();QuietGuests();Silence();Save();}
            else{Follow();if(wasPaused){wasPaused=false;if(!phone.Locating&&diary.gps)phone.Locate(false);BeginPeerSync();}if(page==Page.Cast)Sample(false,true);foreach(var l in lights)l.s.output.EnsureClock();}
        }
        void OnApplicationFocus(bool value){hasFocus=value;if(!value){CancelTouch();LeaveMutual();}else nextSync=0;}
        void Follow(){
            if(assist||diary.manual||page!=Page.Far&&page!=Page.Cast)phone.Stop();
            else{phone.Start();initTime=Time.unscaledTime;}
        }
        void OnDestroy(){
            active=false;AudioSettings.OnAudioConfigurationChanged-=Device;
            Release();phone.Dispose();ClearSample();if(clock)Destroy(clock);if(halo)Destroy(halo);if(depthMaterial)Destroy(depthMaterial);ReleaseSpace();
            Screen.sleepTimeout=SleepTimeout.SystemSetting;
        }
        void Silence(){
            foreach(var v in lights){v.s.Music.running=false;v.talk.Stop();v.returnAt=-1;}
            foreach(var g in choirs)g.running=false;
        }
        public void RestartWalk(){
            if(page!=Page.Restart)return;
            syncEpoch++;phone.CancelLocation();locating=stopped=false;
            QuietGuests();Release();ClearSample();
            diary=new Diary();
            if(!testing){PlayerPrefs.DeleteKey(Storage);PlayerPrefs.Save();}
            homeKey=pinned=castingCity=-1;offset=0;ResetDraws();BeginSpaces();
            prior=null;input="";
            yaw=wanted=releasedYaw=0;lastKind=null;lastCity=lastLine=-1;
            New();
        }
        void Release(){
            LeaveMutual();
            Silence();
            foreach(var l in lights){
                l.s.output.Link(null,0);Destroy(l.s.output.gameObject,.09f);
                if(l.phrase)Destroy(l.phrase);if(l.tail)Destroy(l.tail);if(l.extra)Destroy(l.extra);
            }
            lights.Clear();choirs.Clear();focus=solo=hold=null;spread=false;
        }
        GeoPath PathOf(Lamp lamp){
            if(lamp.unplaced)return default;
            if(lamp.byHand)return GeoPath.ByBearing(lamp.bearing,350000);
            var origin=Cities[JourneyCities.Find(diary.origin)];var dest=Cities[JourneyCities.Find(lamp.place)];
            return RealPosition?GeoPath.From(phone.Latitude,phone.Longitude,dest,phone.Accuracy):GeoPath.From(origin.Lat,origin.Lon,dest);
        }
        void BuildLights(bool syncing=false){
            var listeningSolo=syncing?solo?.original:null;
            QuietGuests();
            // Reuse independent tracks when only a peer changed city.
            var reuse=new List<Light>();
            if(syncing){
                foreach(var light in lights){
                    var next=ListeningLamp(light.original);
                    if(light.s.group==null&&EqualRoute(light,next,ListeningRoute(next))&&diary.people.Contains(light.original)&&!light.original.hidden)
                        reuse.Add(light);
                }
                foreach(var l in reuse)lights.Remove(l);
            }
            Release();
            foreach(var original in diary.people.Where(x=>!x.hidden).Take(5)){
                var preserved=reuse.Find(v=>v.original==original);
                if(preserved!=null){lights.Add(preserved);continue;}
                var lamp=ListeningLamp(original);
                var place=library.Find(lamp.place);
                var score=book.Compose(library,lamp);
                var obj=new GameObject("Distant light");obj.transform.SetParent(transform,false);
                var output=obj.AddComponent<JourneyVoice>();output.Init(clock);
                var listening=ListeningRoute(lamp);
                var s=new Station{local=place,city=Cities[JourneyCities.Find(lamp.place)],path=listening.path,output=output,
                    part=new JourneyRoom.Part{voice=score.song.voice}};
                int hz=rate;
                output.music=new Performance(bank,score,hz,-1,place.index,arrange:r=>book.Write(score,lamp,hz,r)){space=new SpatialMix(hz)};
                output.Spatial(s.path.Directional);output.EnsureClock();
                var word=new GameObject("Breath");word.transform.SetParent(obj.transform,false);
                var voice=word.AddComponent<AudioSource>();voice.playOnAwake=false;voice.dopplerLevel=0;voice.minDistance=6;
                voice.spatialize=s.path.Directional;voice.spatialBlend=s.path.Directional?1:0;
                if(s.path.Directional){
                    var spatial=word.AddComponent<SteamAudio.SteamAudioSource>();spatial.distanceAttenuation=false;spatial.airAbsorption=false;
                    spatial.interpolation=SteamAudio.HRTFInterpolation.Bilinear;
                }
                var light=new Light{lamp=lamp,original=original,s=s,hearing=listening.hearing,talk=voice,low=word.AddComponent<AudioLowPassFilter>()};
                if(!lamp.cityOnly&&lamp.line>=0){light.phrase=Whisper.Spoken(book,lamp);light.tail=Whisper.Spoken(book,lamp,true);}
                lights.Add(light);
            }
            var valid=lights.Select(l=>l.s).Where(s=>s.path.Directional).ToArray();
            var wide=SoundBearings.Spread(valid.Select(s=>(float)s.path.Bearing).ToArray());
            for(int i=0;i<valid.Length;i++)valid[i].open=wide[i];
            foreach(var s in valid){
                if(s.group!=null)continue;
                var row=new List<Station>{s};
                for(int j=0;j<row.Count;j++)foreach(var x in valid)
                    if(!row.Contains(x)&&Mathf.Abs(Mathf.DeltaAngle((float)x.path.Bearing,(float)row[j].path.Bearing))<=SoundBearings.Join)row.Add(x);
                if(row.Count<2)continue;
                row=row.OrderBy(x=>x.Song.Person?0:1).ToList();
                var g=new Ensemble(bank,row.ToArray(),rate,0,0);choirs.Add(g);
                for(int i=0;i<row.Count;i++){var x=row[i];x.seat=i;x.group=g;x.output.Link(g,i);}
            }
            if(listeningSolo!=null)solo=lights.Find(l=>l.original==listeningSolo);
            Arrange();
        }
        void Arrange(){
            foreach(var l in lights){
                var s=l.s;s.bearing=spread?s.open:(float)s.path.Bearing;
                // 把声源放在半径 5 的圆上，只用方位决定它在圆上的位置。
                // 城市之间的真实距离交给混音处理，避免把上千公里直接当作场景单位。
                s.output.transform.position=ears.transform.position+Quaternion.Euler(0,s.bearing,0)*Vector3.forward*5;
            }
            foreach(var l in lights){
                var s=l.s;s.near=360;
                foreach(var a in lights){
                    if(a==l||!a.s.path.Directional||!spread&&s.group!=null&&a.s.group==s.group)continue;
                    s.near=Mathf.Min(s.near,Mathf.Abs(Mathf.DeltaAngle(s.bearing,a.s.bearing)));
                }
            }
        }
        void ClearSample(){
            if(!sample)return;notes.Stop();if(notes.clip)Destroy(notes.clip);notes.clip=null;sample.Stop();sample.panStereo=0;if(sample.clip)Destroy(sample.clip);sample.clip=null;
        }
        void Sample(bool speak=false,bool loop=false){
            ClearSample();sampleFilter.cutoffFrequency=18000;sample.volume=.72f;
            sample.loop=loop;
            sample.clip=speak?Whisper.Spoken(book,draft):Whisper.Glimpse(bank,book.Compose(library,draft));sample.Play();
            if(speak){notes.clip=Whisper.Glimpse(bank,book.Compose(library,draft));notes.volume=.32f;notes.PlayDelayed(.48f);choiceTime=t;}
        }
        public void Go(Page p){
            if(p==Page.Far||p==Page.Connections||p==Page.Pair)nextSync=0;
            CancelTouch();ClearSample();sub=0;GUIFocusReset=true;
            if(keyboard!=null){keyboard.active=false;keyboard=null;}
            ChangeSpacePage(page,p);
            destination=null;wash=0;depthReady=false;ClearGuide();assist=false;page=p;entered=Time.unscaledTime;
            if(p!=Page.Far){
                LeaveMutual();QuietGuests();
                foreach(var l in lights)l.gaze=l.reveal=0;
            }
            if(p==Page.Cast){
                pinned=castingCity=-1;aim=PathOf(draft);cast=0;
                wanted=yaw=draft.byHand?draft.bearing:(float)aim.Bearing-42;
                Sample(false,true);
            }
            Follow();
            if(!InRoom)Silence();
            if(p!=Page.Far)foreach(var v in lights){v.talk.Stop();v.returnAt=-1;v.gaze=0;}
            Screen.sleepTimeout=(p==Page.Far||p==Page.Cast)&&!stopped?SleepTimeout.NeverSleep:SleepTimeout.SystemSetting;
        }
        public void New(){
            if(diary.people.Count>=Capacity)return;
            recalled=false;editing=-1;draft=new Lamp{place=1791247,byHand=true,bearing=Mathf.Repeat(yaw,360)};offset=(diary.people.Count*3)%8;selected=-1;NextSet();Go(Page.Listen);
        }
        public void Pick(int index){
            if(page==Page.Story){
                selected=index;
                draft=prior.Copy();
                ReadLine(trio[index]);
                notes.panStereo=sample.panStereo=(index-1)*.45f;
                return;
            }
            selected=index;draft.actor=order[(offset+index)%8];if(editing<0&&!recalled){draft.line=choices[index];draft.actor=book.Theme(draft).actor;}
            Sample(draft.line>=0);notes.panStereo=sample.panStereo=(index-1)*.45f;
        }
        public void Place(int index){
            draft.byHand=false;draft.place=Cities[index].Id;Go(Page.Cast);
        }
        public void Commit(){
            if(editing<0&&diary.people.Count>=Capacity)return;
            if(recalled||draft.cityOnly)diary.waiting=null;
            if(draft.byHand)draft.bearing=releasedYaw;
            recalled=false;
            if(editing<0)diary.people.Add(draft.Copy());else diary.people[editing]=draft.Copy();
            Save();BuildLights();stopped=false;if(!Sensors)wanted=yaw=(float)PathOf(draft).Bearing;Go(draft.hidden?Page.Notes:Page.Far);
        }
        Page editBack;
        public void Edit(int index){
            recalled=false;editBack=page;
            editing=index;draft=diary.people[index].Copy();
            // City lamps saved before 0.8.1 have no origin marker.
            if(draft.cityOnly)draft.fromCity=true;
            Go(Page.Under);
        }
        void Update(){
            if(asleep)return;
            float dt=Mathf.Min(.08f,Time.unscaledDeltaTime);
            PollPeers();
            if(diary.gps||locating||locatingForShare){
                bool old=RealPosition;phone.PollPosition();
                if(phone.HasPosition&&locating){diary.gps=true;locating=false;Save();}
                if(!phone.Locating&&!phone.HasPosition&&phone.PositionState<0)locating=false;
                if(old!=RealPosition){BuildLights();if(page==Page.Cast)aim=PathOf(draft);}
            }
            if(keyboard!=null){
                if(page==Page.Pair)pairInput=keyboard.text;else if(page==Page.Peers)aliasInput=keyboard.text;else input=keyboard.text;
                if(keyboard.status!=TouchScreenKeyboard.Status.Visible)keyboard=null;
            }
            var k=Keyboard.current;
            if(k!=null&&k.escapeKey.wasPressedThisFrame){Back();return;}
            if(!diary.manual)phone.Poll(22);
            if(Sensors)wanted=yaw=phone.Yaw;
            else{
                if(k!=null)wanted+=dt*80*((k.rightArrowKey.isPressed?1:0)-(k.leftArrowKey.isPressed?1:0));
                yaw=Mathf.LerpAngle(yaw,wanted,1-Mathf.Exp(-dt*22));
            }
            // 转手机时只转听者。若声源也跟着转，两者的夹角不变，转身后声音就还在正前方。
            ears.transform.rotation=Quaternion.Euler(0,yaw,0);
            TouchUpdate();
            if((page==Page.Story||page==Page.Listen&&editing<0)&&selected<0&&Age>1.3f&&!pressing)Pick(1);
            if(page==Page.Cast){
                float side=delta*Mathf.Deg2Rad;
                sample.panStereo=Mathf.Sin(side)*.8f;
                sample.volume=.8f*Mathf.Lerp(1,0,cast*cast)*Mathf.Lerp(1,.57f,Mathf.Abs(delta)/180);
                sampleFilter.cutoffFrequency=Mathf.Lerp(15500,1650,Mathf.Max(cast,Mathf.Abs(delta)/210));
            }
            CheckAreas();Visit(dt);Mix(dt);UpdateMutual(dt);UpdateDepth(dt);UpdateSpace(dt);UpdateTint(dt);
        }
        // A related utterance borrows the lamp's voice, never its own song.
        void SpeakAgain(Light v){
            var line=book.Theme(v.lamp);
            if(line.also==null||line.also.Length==0||!string.IsNullOrEmpty(v.lamp.words)){
                v.talk.clip=v.tail;ShowTrace(v.lamp,v.tail,true);v.returnAt=-1;
            }else{
                if(v.extra)Destroy(v.extra);
                var other=v.lamp.Copy();
                int k=UnityEngine.Random.Range(0,line.also.Length);
                if(line.also[k]==v.previous)k=(k+1)%line.also.Length;
                other.line=v.previous=line.also[k];
                v.extra=Whisper.Spoken(book,other);
                v.talk.clip=v.extra;ShowTrace(other,v.extra,false,v.lamp);
                v.returnAt=++v.answers<2?t+UnityEngine.Random.Range(23f,34f):-1;
            }
            v.talk.Play();
        }
        void Mix(float dt){
            float best=999;Light nearest=null;
            bool joined=!spread&&solo==null;
            foreach(var v in lights){
                var s=v.s;s.angle=s.path.Directional?NorthModel.Relative(yaw,s.bearing):0;
                if(solo!=null&&solo!=v||joined&&s.group!=null&&s.group.Leader!=s)continue;
                float off=Mathf.Abs(s.angle)-(v==focus?SoundBearings.Margin(s.near):0);
                if(!s.path.Directional&&solo!=v)continue;
                if(hold==v&&v.near>.1f)off=-10;
                if(off<best){nearest=v;best=off;}
            }
            focus=nearest;
            bool play=InRoom&&CanHear;
            float budget=(guestFront!=null?.35f:.79f)/Mathf.Sqrt(1+.25f*Math.Max(0,lights.Count-1));
            foreach(var v in lights){
                var s=v.s;var p=s.Music;bool member=joined&&s.group!=null;
                bool main=v==focus;
                bool wide=v.hearing==Hearing.Wide;
                bool around=!s.path.Directional;
                float aperture=wide?26:SoundBearings.Aperture(s.near);
                bool close=guestFront==null&&main&&page==Page.Far&&play&&
                    (around?solo==v:Mathf.Abs(s.angle)<=aperture&&(!Sensors||!phone.Recovering));
                // 计时要求连续对准。扫过光点时保留声音方向，停稳后才逐步显示名字，
                // 再等到 1.8 秒才触发话语，避免转身途中几句话同时响起。
                v.gaze=close?Mathf.Min(1.85f,v.gaze+dt):0;
                bool held=hold==v&&page==Page.Far&&play;
                v.reveal=Mathf.MoveTowards(v.reveal,held||(!around||solo==v&&MutualAllowed(v))&&v.gaze>=ListenTime?1:0,dt*(close?2.5f:3.2f));
                if(!main||Mathf.Abs(s.angle)>29)v.spoke=false;
                if(v.phrase&&close&&!v.spoke&&v.gaze>=1.8f&&Time.unscaledTime-v.last>19){
                    v.talk.clip=v.phrase;v.talk.Play();ShowTrace(v.lamp,v.phrase);v.last=Time.unscaledTime;v.spoke=true;
                    v.answers=0;
                    v.returnAt=v.last+UnityEngine.Random.Range(13f,19f);
                }
                if(!close&&v.returnAt>0)v.returnAt=-1;
                if(v.returnAt>0&&t>v.returnAt&&!v.talk.isPlaying)SpeakAgain(v);
                if(!play&&v.talk.isPlaying)v.talk.Stop();
                if(hold!=v)v.near=Mathf.MoveTowards(v.near,0,dt*.87f);
                float meters=Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(10,(float)s.path.Meters)),Mathf.Log(10),v.near));
                float audibleAngle=s.angle*(wide?.44f:1f);
                var mix=NorthModel.Evaluate(audibleAngle,meters,s.path.Directional);
                v.low.cutoffFrequency=mix.cutoff;v.talk.volume=Mathf.MoveTowards(v.talk.volume,main&&play?.9f*mix.Linear:0,dt*6);
                float emphasis=main||member&&focus?.s.group==s.group?1:around?.42f:.11f;
                s.presence=Mathf.MoveTowards(s.presence,emphasis,dt*2.8f);
                p.Prepare();p.running=play;p.style=v.gaze>=1.8f?1:Mathf.Abs(s.angle)>55?2:0;
                float volume=budget*(page==Page.Far?1:.23f)*(v.talk.isPlaying?.46f:1);
                if(v.lamp.unplaced&&solo!=v)volume=0;
                if(!main&&!member&&focus!=null&&focus.gaze>ListenTime)volume*=.22f;
                p.volume=!member&&(solo==null||solo==v)?volume:0;
                p.space.Aim(audibleAngle,meters,s.path.Directional,s.presence,-1,aperture);
                if(s.group!=null){
                    var part=s.group.tracks[s.seat];part.Prepare();part.style=p.style;
                    part.volume=member?volume:0;part.space.Aim(audibleAngle,meters,true,s.presence,-1,aperture);
                    if(v.lamp.byHand)part.space.bands[2].target=part.space.bands[3].target=0;
                    else if(!v.lamp.cityOnly){part.space.bands[2].target*=.4f;part.space.bands[3].target*=.4f;}
                }
            }
            foreach(var g in choirs)g.running=play;
        }
    }
}
