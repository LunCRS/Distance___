using UnityEngine;
using DistanceMusic;
using DistanceNorth;
using System.Linq;
using Random=UnityEngine.Random;
namespace DistanceWalk {
    public sealed partial class WalkRoom {
        // Independent of other listeners, rendering, Unity's PRNG, and the saved diary.
        System.Random wordsRandom=new System.Random(System.Guid.NewGuid().GetHashCode());
        readonly int[] choices={-1,-1,-1};
        const int SpokenStart=0;
        bool Reserved(int line){
            if(diary.waiting?.line==line)return true;
            foreach(var lamp in diary.people)if(lamp.line==line)return true;
            return false;
        }
        void ResetDraws(){
            wordsRandom=new System.Random(System.Guid.NewGuid().GetHashCode());
            pile.Clear();
            for(int i=0;i<3;i++)choices[i]=trio[i]=-1;
        }
        void NextSet(){
            // Partial Fisher-Yates. Each eligible phrase can occupy any slot.
            var available=new int[book.lines.Length-SpokenStart];
            int count=0;
            for(int line=SpokenStart;line<book.lines.Length;line++)
                if(!Reserved(line)&&System.Array.IndexOf(choices,line)<0)available[count++]=line;
            for(int i=0;i<choices.Length;i++){
                int k=wordsRandom.Next(count);
                choices[i]=available[k];available[k]=available[--count];
            }
        }
        // A separate draw pile never disturbs the opening trio or a pending visitor.
        readonly System.Collections.Generic.List<int> pile=new System.Collections.Generic.List<int>();
        readonly int[] trio={-1,-1,-1};
        void DrawThree(){
            ClearSample();selected=-1;entered=t;
            draft=prior.Copy();
            pile.RemoveAll(i=>i==prior.line||Reserved(i));
            if(pile.Count<3){
                pile.Clear();
                for(int i=SpokenStart;i<book.lines.Length;i++){
                    if(i==prior.line||System.Array.IndexOf(trio,i)>=0||Reserved(i))continue;
                    pile.Add(i);
                }
            }
            for(int i=0;i<3;i++){
                int j=wordsRandom.Next(pile.Count);
                trio[i]=pile[j];pile.RemoveAt(j);
            }
        }
        // Eight depth bands show the entire horizon. Pack text only: selection uses true bearings.
        readonly float[] bearings=new float[Cities.Length],meters=new float[Cities.Length];
        readonly bool[] has=new bool[Cities.Length];
        readonly Vector2[] labels=new Vector2[Cities.Length];
        int[] horizon;
        int homeKey=-1,pinned=-1,castingCity=-1;
        float pinHeading;
        double homeLat,homeLon;
        bool homeGPS;
        void RefreshBearings(){
            if(homeKey==diary.origin&&homeGPS==RealPosition&&homeLat==phone.Latitude&&homeLon==phone.Longitude)return;
            homeKey=diary.origin;homeLat=phone.Latitude;homeLon=phone.Longitude;homeGPS=RealPosition;
            for(int i=0;i<Cities.Length;i++){
                var a=PathOf(new Lamp{place=Cities[i].Id});
                bearings[i]=(float)a.Bearing;meters[i]=(float)a.Meters;has[i]=a.Directional;
            }
            horizon=Enumerable.Range(0,Cities.Length).Where(i=>has[i]).OrderByDescending(i=>meters[i]).ToArray();
        }
        int PointedCity(){
            RefreshBearings();
            if(pinned>=0&&has[pinned]&&Mathf.Abs(Mathf.DeltaAngle(pinHeading,yaw))<10)return pinned;
            pinned=-1;
            float best=14;int mid=-1;
            foreach(int i in horizon){
                float d=Mathf.Abs(Mathf.DeltaAngle(yaw,bearings[i]));
                if(d<best){best=d;mid=i;}
            }
            return mid;
        }
        float BearingX(int i){
            float d=Mathf.DeltaAngle(yaw,bearings[i]);
            return 195+Mathf.Sign(d)*170*Mathf.Abs(d)/(50+Mathf.Abs(d))*1.27f;
        }
        float WidthOf(int i)=>Mathf.Max(48,Cities[i].Name.Length*14+12);
        readonly int[] band=new int[5];
        readonly float[] xs=new float[5],pad=new float[5];
        void LayoutCities(){
            RefreshBearings();
            for(int start=0;start<horizon.Length;start+=5){
                int count=Mathf.Min(5,horizon.Length-start);
                for(int j=0;j<count;j++){
                    int i=horizon[start+j],k=j;
                    while(k>0&&BearingX(band[k-1])>BearingX(i)){band[k]=band[k-1];k--;}
                    band[k]=i;
                }
                // Fit the closest non-overlapping set of label centres in angular order.
                float total=0;
                for(int j=0;j<count;j++){
                    float w=WidthOf(band[j]);
                    pad[j]=total+w*.5f;total+=w;
                    xs[j]=BearingX(band[j])-pad[j];
                }
                for(int j=0;j<count;j++){
                    float best=0;
                    for(int a=0;a<=j;a++){
                        float low=float.MaxValue,sum=0;
                        for(int b=a;b<count;b++){
                            sum+=xs[b];if(b>=j)low=Mathf.Min(low,sum/(b-a+1));
                        }
                        best=Mathf.Max(best,low);
                    }
                    labels[band[j]]=new Vector2(pad[j]+Mathf.Clamp(best,10,380-total),height*(.218f+.041f*(start/5)));
                }
            }
        }
        int CityAt(Vector2 pos){
            LayoutCities();
            foreach(int i in horizon){
                var d=labels[i]-pos;
                if(Mathf.Abs(d.x)<WidthOf(i)*.5f&&Mathf.Abs(d.y)<height*.0205f)return i;
            }
            return -1;
        }
        void CityField(){
            LayoutCities();
            int mid=throwing||sliding?castingCity:PointedCity();
            float rail=height*.552f;
            for(int i=0;i<120;i++){
                float x=Mathf.DeltaAngle(yaw,3*i)*3.25f;
                if(Mathf.Abs(x)>185)continue;
                float h=i%15==0?9:i%5==0?5:2;
                Fill(195+x,rail,1,h,Ink(0xdce9ec,.32f*(1-Mathf.Pow(x/186,4))));
            }
            Fill(194.5f,rail-6,1,18,Ink(0xd8efff,.82f));
            foreach(int i in horizon){
                var pos=labels[i];bool on=i==mid;
                float near=Mathf.InverseLerp(.218f,.505f,pos.y/height);
                float fade=Mathf.InverseLerp(125,0,Mathf.Abs(Mathf.DeltaAngle(yaw,bearings[i])));
                float w=WidthOf(i);
                if(on){
                    Glow(pos.x,pos.y,78,.17f);
                    Fill(pos.x-w*.5f,pos.y-13,w,26,Ink(0xc9e6ff,.12f),13);
                }
                Word(Cities[i].Name,pos.x-w*.5f,pos.y-13,w,26,on?15:12+near*2,
                    on?white:Ink(0xd4dce1,.57f+.13f*near+.21f*fade),1,true);
            }
            if(mid>=0){
                float dx=Mathf.DeltaAngle(yaw,bearings[mid])*3.25f;
                if(Mathf.Abs(dx)<185)Fill(193+dx,rail-3,4,4,white,2);
                Label(Cities[mid].Name,height*.583f,24,Ink(0xe5edf3,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.9f,cast))),true);
                if(!throwing&&!sliding)Label(Mathf.Max(1,Mathf.RoundToInt(meters[mid]/1000))+" 公里   ·   向上推",height*.583f+38,13,ash);
            }else{
                Label("转向一座城，或轻触城名",height*.61f,15,ash,true);
            }
        }
        const int Capacity=5;
        const float ListenTime=1.25f;
        class Visitor{
            public Lamp lamp;
            public GameObject root;
            public AudioSource voice,music;
            public AudioLowPassFilter shade;
            public JourneyVoice city;
            public float depth,bearing,age,next,delta,gaze,fade,reveal;
            public bool found;
        }
        Visitor guest,guestFront;
        bool? lastKind;
        int lastCity=-1,lastLine=-1;
        public int Visitors=>guest==null?0:1;
        bool recalled;
        bool CanVisit=>page==Page.Far&&!diary.quiet&&!stopped&&!spread&&solo==null&&diary.people.Count<Capacity;
        Lamp trace,traceOwner;
        float traceStart=-100,traceDuration;
        bool shortTrace;

        void ShowTrace(Lamp l,AudioClip clip,bool tail=false,Lamp owner=null){
            traceOwner=owner??l;
            trace=l;traceStart=t;shortTrace=tail;traceDuration=clip.length;
        }
        void DrawTrace(Lamp l,float start,float length,bool tail=false){
            if(l==null||l.line<0||t-start>length+2.6f||Event.current.type!=EventType.Repaint)return;
            var r=book.ForVoice(l);
            int cursor=0;
            string str=r.w.Replace("|","");
            int first=tail?r.w.IndexOf('|'):0;
            float depth=page!=Page.Far?0:guestFront!=null?guestFront.depth:
                focus==null?0:DepthOf(focus.s.path.Meters)*(1-focus.near);
            float space=Mathf.Min(23,330f/(str.Length-first));
            float elapsed=t-start;
            float settle=Mathf.SmoothStep(0,1,(elapsed-length+.08f)/.54f);
            float leave=Mathf.SmoothStep(0,1,(elapsed-length-1.22f)/1.08f);
            if(leave>=1)return;
            Color ink=Color.Lerp(page==Page.Far?Accent:localTint,Color.white,.86f);
            for(int j=first;j<str.Length;j++){
                float at=Whisper.Advance(r,book.actors[l.actor],book.moods[r.m],j,tail,ref cursor,out _)/(float)Whisper.Rate;
                float age=elapsed-at;
                if(age<0)continue;
                float entering=1-Mathf.SmoothStep(0,1,age/.34f);
                float emphasis=1-.46f*Mathf.SmoothStep(0,1,(age-.19f)/.8f)*(1-settle);
                float a=Mathf.Clamp01(age*7)*(1-leave)*emphasis;
                float blur=(.44f+.56f*depth)*(entering+leave);
                float x=195+space*(j-first-(str.Length-first-1)*.5f)*(1-.08f*blur);
                float y=height*.283f-7*blur;
                float size=22-2*blur;
                string ch=str[j].ToString();
                if(blur>.04f){
                    for(int k=0;k<4;k++){
                        float b=k*Mathf.PI*.5f;
                        Word(ch,x-18+Mathf.Cos(b)*blur*2,y+Mathf.Sin(b)*blur*2,36,39,size,Alpha(ink,a*.19f*blur),1,overrideFont:voiceFont);
                    }
                }
                Word(ch,x-18,y,36,39,size,Alpha(ink,a*(1-.74f*blur)),1,overrideFont:voiceFont);
            }
        }
        void Depart(){
            var v=guest;if(v==null)return;
            if(trace==v.lamp)trace=null;
            guestFront=guest=null;
            if(v.city!=null){
                v.city.music.running=false;Destroy(v.root,.09f);
            }else{
                v.voice.Stop();v.music.Stop();
                Destroy(v.voice.clip);Destroy(v.music.clip);Destroy(v.root);
            }
        }
        void Dismiss(){
            Depart();diary.waiting=null;Save();
        }
        void QuietGuests(){
            trace=null;Depart();
        }
        void Arrive(bool cityOnly){
            if(guest!=null||!CanVisit)return;
            Lamp l=diary.waiting;
            bool existing=l!=null&&JourneyCities.Find(l.place)>=0&&l.actor>=0&&l.actor<8&&
                (l.cityOnly?l.line<0:l.line>=SpokenStart&&l.line<book.lines.Length);
            if(existing)cityOnly=l.cityOnly;
            else l=new Lamp{cityOnly=cityOnly};
            if(!existing&&!cityOnly){
                l.line=Random.Range(SpokenStart,book.lines.Length);
                while(l.line==lastLine||diary.people.Any(p=>!p.cityOnly&&p.line==l.line))
                    l.line=l.line+1<book.lines.Length?l.line+1:SpokenStart;
                l.actor=book.Theme(l).actor;
            }
            float best=float.NegativeInfinity,bearing=yaw;
            if(existing){
                var route=PathOf(l);
                bearing=route.Directional?(float)route.Bearing:l.bearing;
            }
            else{
                for(int i=0;i<Cities.Length;i++){
                    int id=Cities[i].Id;
                    if(cityOnly&&(lastCity==id||diary.people.Any(a=>!a.byHand&&a.place==id)))continue;
                    var p=PathOf(new Lamp{place=id});
                    if(!p.Directional)continue;
                    float b=(float)p.Bearing,nearest=180;
                    foreach(var a in lights)if(a.s.path.Directional)
                        nearest=Mathf.Min(nearest,Mathf.Abs(Mathf.DeltaAngle(a.s.bearing,b)));
                    float weight=Random.value*35+Mathf.Min(nearest,38)-Mathf.Abs(Mathf.Abs(Mathf.DeltaAngle(yaw,b))-48)*.35f;
                    if(nearest<18)weight-=90;
                    if(weight>best){l.place=id;bearing=b;best=weight;}
                }
                if(float.IsNegativeInfinity(best))return;
                l.bearing=bearing;diary.waiting=l;Save();
            }
            // A visitor can coincide with a saved lamp after changing origin or editing a place.
            float anchor=bearing;
            for(int k=1;k<=10&&lights.Any(a=>a.s.path.Directional&&Mathf.Abs(Mathf.DeltaAngle(a.s.bearing,bearing))<6);k++)
                bearing=Mathf.Repeat(anchor+((k%2==1?1:-1)*((k+1)/2)*13),360);
            lastKind=cityOnly;
            var go=new GameObject(cityOnly?"Passing city":"Passing voice");
            go.transform.SetParent(transform,false);
            go.transform.position=ears.transform.position+Quaternion.Euler(0,bearing,0)*Vector3.forward*5;
            guest=new Visitor{root=go,lamp=l,bearing=bearing,depth=DepthOf(PathOf(l).Meters),next=2.8f};
            if(cityOnly){
                lastCity=l.place;
                var output=go.AddComponent<JourneyVoice>();output.Init(clock);
                var score=book.Compose(library,l);
                output.music=new Performance(bank,score,rate,-1,score.song.index){
                    space=new SpatialMix(rate),volume=0,running=true};
                guest.city=output;output.EnsureClock();
                return;
            }
            lastLine=l.line;
            AudioSource Make(GameObject obj,AudioClip clip){
                var audio=obj.AddComponent<AudioSource>();audio.clip=clip;audio.playOnAwake=false;
                audio.dopplerLevel=0;audio.minDistance=6;audio.volume=0;audio.spatialBlend=1;audio.spatialize=true;
                var spatial=obj.AddComponent<SteamAudio.SteamAudioSource>();
                spatial.distanceAttenuation=false;spatial.airAbsorption=false;
                spatial.interpolation=SteamAudio.HRTFInterpolation.Bilinear;
                return audio;
            }
            guest.voice=Make(go,Whisper.Spoken(book,l));
            var echo=new GameObject("Passing notes");echo.transform.SetParent(go.transform,false);
            guest.music=Make(echo,Whisper.Glimpse(bank,book.Compose(library,l)));
            guest.shade=go.AddComponent<AudioLowPassFilter>();
        }
        void Visit(float dt){
            if(!CanVisit){if(guest!=null)Depart();return;}
            if(guest==null){
                Arrive(lastKind.HasValue?!lastKind.Value:Random.value<.5f);
            }
            var v=guest;if(v==null)return;
            v.age+=dt;v.delta=Mathf.DeltaAngle(yaw,v.bearing);
            float d=Mathf.Abs(v.delta);
            bool facing=d<=10&&(!Sensors||!phone.Recovering)&&hold==null;
            foreach(var l in lights)if(l.s.path.Directional&&Mathf.Abs(Mathf.DeltaAngle(yaw,l.s.bearing))<=d)facing=false;
            guestFront=facing?v:null;
            if(facing){
                v.gaze+=dt;
            }else{
                if(trace==v.lamp)trace=null;
                v.gaze=0;v.found=false;
            }
            v.fade=Mathf.Clamp01(v.age*.6f);
            float clarity=Mathf.SmoothStep(0,1,Mathf.InverseLerp(70,7,d));
            bool justFound=!v.found&&v.gaze>=ListenTime;
            if(justFound){v.found=true;trace=null;}
            v.reveal=Mathf.MoveTowards(v.reveal,v.found?1:0,dt*(v.found?2.5f:3.2f));
            bool talking=lights.Any(a=>a.talk.isPlaying);
            if(!facing&&focus!=null&&focus.gaze>=ListenTime)v.fade*=.13f;
            if(v.city!=null){
                var p=v.city.music;p.Prepare();
                p.space.Aim(v.delta,350000,true,.62f+.38f*clarity,-1);
                p.volume=v.fade*(talking?.19f:1)*Mathf.Lerp(.48f,.88f,clarity);
                p.style=v.found?1:d>55?2:0;
                return;
            }
            float gain=v.fade*Mathf.Lerp(.11f,.73f,clarity);
            v.voice.volume=gain*(talking?.19f:1);
            v.shade.cutoffFrequency=1650+7200*clarity;v.music.volume=.32f*gain;
            if(justFound)v.next=0;
            if(!talking&&v.age>=v.next&&!v.voice.isPlaying){
                v.voice.Play();v.music.Stop();v.music.PlayDelayed(.48f);
                v.next=v.age+Random.Range(14f,23f);
                if(v.found)ShowTrace(v.lamp,v.voice.clip);
            }else if(v.found&&v.voice.isPlaying&&trace!=v.lamp){
                ShowTrace(v.lamp,v.voice.clip);traceStart-=v.voice.time;
                v.next=v.age+v.voice.clip.length-v.voice.time+1.25f;
            }
        }
        bool CanKeep=>guestFront!=null&&guestFront.found&&guestFront.reveal>=.8f&&CanVisit;
        public void Keep(){
            if(!CanKeep)return;
            draft=guestFront.lamp.Copy();editing=-1;input="";
            if(draft.cityOnly){draft.fromCity=true;Commit();return;}
            // The passing direction is only a cue. The listener chooses the home.
            draft.byHand=true;draft.bearing=Mathf.Repeat(yaw,360);draft.place=1791247;
            recalled=true;selected=-1;
            offset=(System.Array.IndexOf(order,draft.actor)+7)%8;
            Go(Page.Listen);Pick(1);
        }
        void OtherLights(){
            var v=guest;if(v==null||v.reveal<=0)return;
            bool city=v.lamp.cityOnly;
            float x=Across(v.delta),y=water+Mathf.Lerp(49,-36,v.depth);
            float a=v.fade*Mathf.SmoothStep(0,1,v.reveal);
            Source(new Vector2(x,y),v.depth,a,v.reveal);
            if(city)Label(v.lamp.Label,height*.208f,19,Ink(0xdce9ec,a),true);
            if(!CanKeep)return;
            if(!city)Label("有没有让你想起谁？",height*.355f,16,white,true);
            if(Button(city?"留下这座城":"想起了一个人",112,height-175,166,true)){Keep();return;}
            if(!city&&Button("再听一遍",14,height-175,94,false,46,13)){
                v.voice.Stop();v.music.Stop();v.next=0;
            }
            if(Button("让它走",284,height-175,92,false,46,13))Dismiss();
        }
    }
}
