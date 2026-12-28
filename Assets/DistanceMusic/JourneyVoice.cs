using System;
using UnityEngine;
using DistanceNorth;

namespace DistanceMusic
{
    // Each city has one mono stream. Filter each bus before the common room and HRTF.
    public sealed class SpatialMix {
        public sealed class Band {
            public float input,low,filtered,gain,alpha;
            public volatile float target,coefficient;
        }
        public readonly Band[] bands={new Band(),new Band(),new Band(),new Band()};
        readonly float rate,slew;
        public SpatialMix(int hz){rate=hz;slew=1/(hz*.046f);}
        public void Aim(float delta,float meters,bool focus,float foreground,int solo,float aperture=10,float accompaniment=1){
            for(int i=0;i<4;i++){
                float angle=Mathf.Abs(delta);
                if(i<2&&angle<40&&aperture<10)
                    angle=angle<=aperture?angle*10/aperture:10+(angle-aperture)*30/(40-aperture);
                var m=NorthModel.Evaluate(angle,meters,focus,i<2?1:i==2?0:2);
                float floor=i==0?.23f:i==1?.045f:i==2?.88f:.53f;
                bands[i].target=m.Linear*(i==1?accompaniment:1)*(solo==i?1:Mathf.Lerp(floor,1,foreground));
                // Two identical one-poles. Compensate cutoff so their combined knee is near -3 dB.
                float s=Mathf.Sin(Mathf.PI*Mathf.Min(.47f,m.cutoff/rate));
                float k=2.41421356f*s*s;
                bands[i].coefficient=2*(Mathf.Sqrt(k*k+k)-k);
            }
        }
        public void BeginFrame(){
            for(int i=0;i<4;i++)bands[i].input=0;
        }
        public float Process(){
            float mix=0;
            for(int i=0;i<4;i++){
                var b=bands[i];
                b.gain+=(b.target-b.gain)*slew;
                b.alpha+=(b.coefficient-b.alpha)*slew;
                b.low+=(b.input-b.low)*b.alpha;
                b.filtered+=(b.low-b.filtered)*b.alpha;
                mix+=b.filtered*b.gain;
            }
            return mix;
        }
    }

    [RequireComponent(typeof(AudioSource))]
    public sealed class JourneyVoice : MonoBehaviour {
        public volatile Performance music;
        Performance last;
        sealed class Route {
            public Ensemble group;
            public int seat;
        }
        volatile Route route;
        public void Link(Ensemble ensemble,int slot){
            route=ensemble==null?null:new Route{group=ensemble,seat=slot};
        }
        readonly float[] tail=new float[16384];
        AudioSource source;
        SteamAudio.SteamAudioSource steam;
        public void Init(AudioClip clock){
            source=GetComponent<AudioSource>();
            source.clip=clock;source.playOnAwake=false;source.loop=true;source.dopplerLevel=0;
            source.minDistance=6;source.maxDistance=20;source.reverbZoneMix=0;
            source.rolloffMode=AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Constant(0,1,1));
            source.spatializePostEffects=true;
            source.spatialize=true;source.spatialBlend=1;
            steam=gameObject.AddComponent<SteamAudio.SteamAudioSource>();
            steam.distanceAttenuation=false;steam.airAbsorption=false;
            steam.interpolation=SteamAudio.HRTFInterpolation.Bilinear;
        }
        public void EnsureClock(){if(!source.isPlaying)source.Play();}
        public void Spatial(bool enabled3D){
            steam.directBinaural=enabled3D;
            source.spatialize=enabled3D;source.spatialBlend=enabled3D?1:0;
        }
        void OnAudioFilterRead(float[] data,int channels){
            var p=music;
            if(p==null){Array.Clear(data,0,data.Length);return;}
            if(last!=p&&last!=null&&last.running&&data.Length<=tail.Length){
                last.running=false;
                last.Render(tail,channels,data.Length);
                p.Render(data,channels);
                for(int i=0;i<data.Length;i++)data[i]+=tail[i]*(1-i/(float)data.Length);
            }else p.Render(data,channels);
            last=p;
            var r=route;
            if(r!=null)r.group.Add(AudioSettings.dspTime,r.seat,data,channels);
        }
    }
}
