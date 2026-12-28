using DistanceMusic;
using UnityEngine;
namespace DistanceWalk {
    public sealed partial class WalkRoom {
        static readonly float[] hours={0,4,6,8,12,15,17,19,21,24};
        static readonly int[] hues={0x788eff,0x927ee8,0xfa8393,0x81d0ff,0x61cdef,0x78aafa,0xffcb65,0xff7262,0x739fff,0x788eff};

        // Mean solar time is continuous in longitude, including across civil time zones.
        public static float SolarHour(double utcHours,double longitude)=>
            Mathf.Repeat((float)(utcHours+longitude/15.0),24);
        static Color SolarTint(double utc,double lon){
            float h=SolarHour(utc,lon);
            int i=1;
            while(i<hours.Length-1&&h>hours[i])i++;
            return Color.Lerp(Ink(hues[i-1]),Ink(hues[i]),
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(hours[i-1],hours[i],h)));
        }

        Color localTint=Ink(0x78acff),awayTint=Ink(0x78acff);
        Lamp destination;
        float wash;
        Color Accent=>Color.Lerp(localTint,awayTint,Mathf.SmoothStep(0,1,wash*4));
        static Color Alpha(Color c,float a){c.a=a;return c;}
        void UpdateTint(float dt){
            double utc=System.DateTime.UtcNow.TimeOfDay.TotalHours;
            double lon=RealPosition?phone.Longitude:Cities[JourneyCities.Find(diary.origin)].Lon;
            localTint=SolarTint(utc,lon);
            Lamp aimed=null;
            if(page==Page.Far&&CanHear&&(!Sensors||!phone.Recovering)){
                if(guestFront!=null){if(guestFront.found)aimed=guestFront.lamp;}
                else if(Precise(focus)&&focus.gaze>=ListenTime)aimed=focus.lamp;
            }
            if(aimed!=null&&(aimed.byHand||aimed.unplaced))aimed=null;
            // Keep the old hue while its front retreats. A new city starts at the centre.
            if(destination!=aimed){
                wash=Mathf.MoveTowards(wash,0,dt/(aimed==null?1.15f:.42f));
                if(wash>0)return;
                destination=aimed;
            }
            if(destination==null){awayTint=localTint;return;}
            var remote=FindPeer(destination.linkId);
            awayTint=SolarTint(utc,HasArea(remote)?Center(remote.gx,remote.gy).Lon:Cities[JourneyCities.Find(destination.place)].Lon);
            wash=Mathf.MoveTowards(wash,1,dt/2.65f);
        }

        void Source(Vector2 p,float depth,float alpha,float gather){
            if(Event.current.type!=EventType.Repaint||alpha<=0)return;
            float radius=Mathf.Lerp(7.5f,3.8f,depth)*(1+.055f*Mathf.Sin(t*.72f));
            var tint=page==Page.Far?Accent:localTint;
            float q=Mathf.SmoothStep(0,1,gather);
            float strength=alpha*(.5f+.5f*q);
            Glow(p.x,p.y,14*radius,.27f*strength);
            Glow(p.x+radius*.42f*Mathf.Sin(t),p.y,5*radius,.56f*strength);
            Glow(p.x,p.y,1.9f*radius,.91f*strength);
            GUI.DrawTexture(Box(p.x-5*radius,p.y-radius*.47f,10*radius,.94f*radius),halo,
                ScaleMode.StretchToFill,true,0,Alpha(tint,.52f*strength),0,0);
            var core=Color.Lerp(tint,Color.white,.85f);
            for(int j=0;j<68;j++){
                float b=j*2.399963f+t*(.07f+.025f*(j%5));
                float a=Mathf.Repeat(j*.618034f,1);
                float r=radius*(.21f+3.4f*a*a)+(1-q)*(6+57*a);
                float size=(1.68f-.87f*a);
                Fill(p.x+Mathf.Cos(b)*r-size*.5f,p.y+Mathf.Sin(b)*r*.85f-size*.5f,size,size,
                    Alpha(core,alpha*(.88f-.46f*a)),size*.5f);
            }
            float inner=radius*.38f;
            Fill(p.x-inner,p.y-inner,2*inner,2*inner,Alpha(core,strength),inner);
        }
    }
}
