using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.Collections.Generic;
using DistanceNorth;

namespace DistanceMusic
{
    public sealed partial class JourneyRoom : RoomCanvas {
        public AudioListener ears;
        const string Key="Distance.Journey.v1";
        const int Limit=5;
        static City[] Cities=>JourneyCities.All;
        [Serializable] public class Part {
            public bool reply;
            public int id,letter,voice=-1,feel=-1,take=-1;
        }
        [Serializable] class Memory {
            public int origin,texture,backingPlusOne;
            public int[] selected;
            public Part[] parts;
            public bool gps,reverse;
            public float volume=.72f;
        }
        public sealed class Station {
            public Part part;
            public City city;
            public Song local;
            public JourneyVoice output;
            public Performance Music=>output.music;
            public Song Song=>Music.score.song;
            public GeoPath path;
            public float angle,gaze,presence,bearing,open,near=360;
            public Ensemble group;
            public int seat;
            public int bus=-1;
        }
        readonly List<Station> stations=new List<Station>(Limit);
        readonly Dictionary<int,Part> settings=new Dictionary<int,Part>();
        readonly PhoneNorth phone=new PhoneNorth();
        public Library Catalog { get; private set; }
        Bank bank;
        AudioClip clock;
        int hz,origin;
        bool gps,hardware,reverse,paused,ready,blind,dirty,binaural=true,focus=true;
        float manual=266.2f,heading,smoothing=22,volume=.72f,tint,blue,saveAfter;
        public bool Playing { get; private set; }
        public Station Front { get; private set; }
        public Station Solo { get; private set; }
        public IReadOnlyList<Station> Stations=>stations;
        public bool Ready=>ready&&(!hardware||phone.Valid)&&!paused;
        void Awake(){
            Application.targetFrameRate=60;
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation=ScreenOrientation.Portrait;
#endif
            Catalog=Library.Read(repertoire);
            bank=new Bank(Catalog,pcm.bytes);
            hz=AudioSettings.outputSampleRate;
            clock=AudioClip.Create("City clock",hz,1,hz,false);
            Memory saved=null;
            if(PlayerPrefs.HasKey(Key)){
                try{saved=JsonUtility.FromJson<Memory>(PlayerPrefs.GetString(Key));}
                catch(ArgumentException){Debug.LogWarning("Invalid journey preferences");}
            }
            origin=JourneyCities.Find(saved?.origin??0);
            if(origin<0)origin=JourneyCities.Find(1796236);
            if(saved!=null){
                Texture=Mathf.Clamp(saved.texture,0,2);
                if(saved.backingPlusOne>0)Backing=Mathf.Clamp(saved.backingPlusOne-1,0,85);
                reverse=saved.reverse;volume=Mathf.Clamp01(saved.volume);
                foreach(var p in saved.parts??Array.Empty<Part>()){
                    if(p==null||JourneyCities.Find(p.id)<0||p.letter>0||p.letter<0&&Catalog.Find(p.letter)==null)continue;
                    if(p.feel< -1||p.feel>=6||p.voice< -1||p.voice>=20||p.take< -1||p.take>=3)continue;
                    settings[p.id]=p;
                }
            }
            foreach(int id in saved?.selected??new[]{1791247,1814906}){
                int index=JourneyCities.Find(id);
                if(index>=0&&Find(index)==null&&stations.Count<Limit)Toggle(index);
            }
            if(saved?.gps==true){gps=true;phone.Locate(false);}
            Resolve();
            if(!gps&&saved!=null&&stations.Count>0&&stations[0].path.Directional)
                manual=(float)stations[0].path.Bearing;
            dirty=false;
            AudioSettings.OnAudioConfigurationChanged+=Device;
        }
        void Remember(){dirty=true;saveAfter=Time.unscaledTime+.5f;}
        void Save(){
            if(!dirty)return;
            var data=new Memory{origin=Cities[origin].Id,selected=stations.ConvertAll(s=>s.city.Id).ToArray(),
                parts=new List<Part>(settings.Values).ToArray(),gps=gps,reverse=reverse,volume=volume,texture=Texture,backingPlusOne=(int)Backing+1};
            PlayerPrefs.SetString(Key,JsonUtility.ToJson(data));PlayerPrefs.Save();dirty=false;
        }
        void OnApplicationPause(bool value){
            paused=value;phone.PauseLocation(value);
            if(value){Expand(false);foreach(var g in choirs)g.running=false;Save();phone.Stop();foreach(var s in stations){s.Music.running=false;s.gaze=0;}}
            else{
                if(hardware)phone.Start();
                foreach(var s in stations)s.output.EnsureClock();
            }
        }
        void OnDestroy(){
            AudioSettings.OnAudioConfigurationChanged-=Device;
            Save();phone.Dispose();if(clock)Destroy(clock);
            Screen.sleepTimeout=SleepTimeout.SystemSetting;
        }
        void Device(bool changed){
            hz=AudioSettings.outputSampleRate;
            foreach(var s in stations){
                if(s.Music.rate!=hz)Arrange(s,s.Music.step/16);
                s.output.EnsureClock();
            }
        }
        public Station Find(int index){
            int id=Cities[index].Id;
            foreach(var s in stations)if(s.city.Id==id)return s;
            return null;
        }
        public bool Toggle(int index){
            var s=Find(index);notice="";
            if(s!=null){
                if(Solo==s)Solo=null;
                if(Front==s)Front=null;
                if(edit==s)edit=null;
                s.output.Link(null,0);stations.Remove(s);s.Music.running=false;
                Destroy(s.output.gameObject,.14f);
                if(stations.Count==0)Play(false);
            }else{
                if(stations.Count==Limit){notice="已选满五座城，请先取消一座";return false;}
                var c=Cities[index];
                if(!settings.TryGetValue(c.Id,out var part))settings[c.Id]=part=new Part{id=c.Id};
                var obj=new GameObject("Distance / "+c.Name);
                obj.transform.SetParent(transform,false);
                s=new Station{city=c,local=Catalog.Find(c.Id),part=part,output=obj.AddComponent<JourneyVoice>()};
                s.output.Init(clock);stations.Add(s);Arrange(s);s.output.EnsureClock();
            }
            Resolve();Remember();return true;
        }
        public void Arrange(Station s,int pass=0){
            Song person=s.part.letter<0?Catalog.Find(s.part.letter):null;
            var score=new Score(Catalog,s.part.reply?s.local:person??s.local,s.part.feel,s.part.reply?person:null);
            var p=new Performance(bank,score,hz,s.part.voice,s.local.index,pass,s.part.take<0?0:s.part.take);
            p.space=new SpatialMix(hz);p.solo=s.bus;
            s.output.music=p;if(s.group!=null)Regroup();Remember();
        }
        public void Dedicate(Station s,int letter,bool reply=false){
            s.part.reply=reply&&letter<0;
            s.part.letter=letter;s.part.feel=s.part.voice=s.bus=-1;Arrange(s);
        }
        public void Play(bool value){
            Playing=value&&stations.Count>0;
            Screen.sleepTimeout=Playing?SleepTimeout.NeverSleep:SleepTimeout.SystemSetting;
        }
        public void Isolate(Station s){Solo=s;Front=s;Choose();}
        public void Simulate(float yaw){
            if(hardware)Follow(false);
            manual=Mathf.Repeat(yaw,360);
        }
        public void Follow(bool enable){
            if(hardware==enable)return;
            foreach(var s in stations)s.gaze=0;
            hardware=enable;
            if(enable)phone.Start();
            else{manual=heading;phone.Stop();}
        }
        public void Origin(int index){
            phone.CancelLocation();gps=false;origin=index;Resolve();Remember();
        }
        public void Locate(){
            if(phone.Locating)return;
            gps=true;phone.Locate();Resolve();Remember();
        }
        public void Binaural(bool value){binaural=value;Resolve();}
        void Resolve(){
            ready=!gps||phone.HasPosition;
            foreach(var s in stations){
                s.gaze=0;
                s.path=!ready?default:gps?GeoPath.From(phone.Latitude,phone.Longitude,s.city,phone.Accuracy):
                    GeoPath.From(Cities[origin].Lat,Cities[origin].Lon,s.city);
                s.output.Spatial(binaural&&s.path.Directional);
            }
            Regroup();Choose();
        }
        void Update(){
            if(paused)return;
            if(dirty&&Time.unscaledTime>=saveAfter)Save();
            if(gps){phone.PollPosition();if(ready!=phone.HasPosition)Resolve();}
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            var keys=Keyboard.current;
            if(keys!=null){
                if(keys.escapeKey.wasPressedThisFrame)Back();
                if(!hardware)manual=Mathf.Repeat(manual+((keys.rightArrowKey.isPressed?1:0)-(keys.leftArrowKey.isPressed?1:0))*dt*90,360);
            }
            if(hardware){
                phone.Poll(smoothing);
                if(phone.Valid)heading=NorthModel.Heading(phone.Yaw,0,reverse);
            }else heading=manual;
            ears.transform.rotation=Quaternion.Euler(0,heading,0);
            foreach(var s in stations)s.angle=s.path.Directional?NorthModel.Relative(heading,s.bearing):0;
            Choose();
            float budget=volume*(Solo!=null?1:1/Mathf.Sqrt(1+.22f*Mathf.Max(0,stations.Count-1)));
            foreach(var s in stations){
                var p=s.Music;p.Prepare();
                bool hear=Solo==null||Solo==s;
                float off=Mathf.Abs(s.angle);
                bool ensemble=Joined&&s.group!=null;
                bool visible=Front==s||ensemble&&Active==s.group;
                float aperture=Solo!=null||!focus?10:SoundBearings.Aperture(s.near);
                s.gaze=Playing&&Ready&&hear&&Front==s&&s.path.Directional&&off<=aperture&&(!hardware||!phone.Recovering)?
                    Mathf.Min(1.8f,s.gaze+dt):0;
                p.style=s.part.take>=0?s.part.take:off>54?2:s.gaze>=1.8f?1:0;
                float lead=visible||!focus?1:0;
                s.presence=Mathf.MoveTowards(s.presence,lead,dt*2.5f);
                p.space.Aim(s.angle,(float)s.path.Meters,focus&&s.path.Directional,s.presence,s.bus,aperture);
                p.solo=s.bus;p.volume=hear&&!ensemble?budget:0;
                p.running=Playing&&Ready;
                if(s.group!=null){
                    var track=s.group.tracks[s.seat];track.Prepare();track.style=p.style;
                    track.space.Aim(s.angle,(float)s.path.Meters,true,s.presence,-1,aperture,Backing/46f);
                    track.volume=ensemble?budget:0;
                }
            }
            foreach(var g in choirs)g.running=Playing&&Ready;
            int style=blind?0:Front?.Music.style??0;
            tint=Mathf.MoveTowards(tint,style==1?1:0,dt*1.25f);
            blue=Mathf.MoveTowards(blue,style==2?1:0,dt*1.25f);
        }
    }
}
