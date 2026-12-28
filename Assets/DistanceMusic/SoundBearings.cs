using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DistanceNorth;

namespace DistanceMusic {
    public static class SoundBearings {
        public const float Join=8,Separation=26;
        public static float Aperture(float nearest)=>Mathf.Clamp(nearest*.38f,2.5f,10);
        public static float Margin(float nearest)=>Mathf.Min(3,nearest*.16f);
        // Unwrap at the largest empty arc; isotonic regression then restores a
        // minimum spacing without moving unrelated directions on either side.
        public static float[] Spread(float[] raw){
            if(raw.Length<2)return (float[])raw.Clone();
            var order=Enumerable.Range(0,raw.Length).OrderBy(i=>raw[i]).ToArray();
            int n=order.Length,first=0;
            float max=-1;
            for(int i=0;i<n;i++){
                float gap=raw[order[(i+1)%n]]-raw[order[i]]+(i==n-1?360:0);
                if(gap>max){max=gap;first=(i+1)%n;}
            }
            int[] sizes=new int[n];float[] means=new float[n],result=new float[n];
            int k=0;
            for(int i=0;i<n;i++){
                means[k]=raw[order[(i+first)%n]]+(i+first>=n?360:0)-i*Separation;
                sizes[k++]=1;
                while(k>1&&means[k-2]>means[k-1]){
                    k--;
                    int a=sizes[k-1],b=sizes[k];
                    means[k-1]=(means[k-1]*a+means[k]*b)/(a+b);sizes[k-1]=a+b;
                }
            }
            int pos=0;
            for(int j=0;j<k;j++)for(int i=0;i<sizes[j];i++,pos++)
                result[order[(pos+first)%n]]=Mathf.Repeat(means[j]+pos*Separation,360);
            return result;
        }
    }

    // One immutable set of players per group. Unity processes mono sources in
    // DSP blocks. The first member renders all stems for that same block.
    public sealed class Ensemble {
        public readonly JourneyRoom.Station[] members;
        public readonly Performance[] tracks;
        readonly float[][] buffers;
        public readonly EnsembleBook book;
        public volatile bool running;
        double stamp=double.NegativeInfinity;
        float fade;
        public int Step=>tracks[0].step;
        public int Seat=>(Step/16)%members.Length;
        public JourneyRoom.Station Leader=>members[Seat];
        public JourneyRoom.Station Answer=>members[(Seat+1)%members.Length];
        public Ensemble(Bank bank,JourneyRoom.Station[] group,int hz,int texture,int start){
            members=group;
            book=new EnsembleBook(group.Select(s=>s.Music.score).ToArray(),texture);
            tracks=new Performance[group.Length];buffers=new float[group.Length][];
            for(int i=0;i<group.Length;i++){
                var s=group[i];
                tracks[i]=new Performance(bank,s.Music.score,hz,s.part.voice,s.local.index,start,0,book,i){
                    space=new SpatialMix(hz),running=true,volume=0};
                buffers[i]=new float[16384];
            }
        }
        public void Add(double dsp,int seat,float[] dst,int channels){
            if(dst.Length>buffers[0].Length)return;
            if(stamp!=dsp){
                stamp=dsp;
                bool play=running;
                float begin=fade;
                fade=Mathf.Clamp01(begin+(play?1:-1)*dst.Length/(channels*tracks[0].rate*.012f));
                for(int i=0;i<tracks.Length;i++){
                    if(!play&&begin==0){Array.Clear(buffers[i],0,dst.Length);continue;}
                    tracks[i].Render(buffers[i],channels,dst.Length);
                    if(begin<1||fade<1)for(int j=0;j<dst.Length;j++)
                        buffers[i][j]*=begin+(fade-begin)*j/dst.Length;
                }
            }
            var b=buffers[seat];
            for(int j=0;j<dst.Length;j++)dst[j]+=b[j];
        }
    }

    public sealed partial class JourneyRoom {
        public bool Expanded {get;private set;}
        public int Texture {get;private set;}
        public float Backing {get;private set;}=46;
        public bool Joined=>!Expanded&&Solo==null&&focus;
        public Ensemble Active=>Joined?Front?.group:null;
        public bool CanExpand {get;private set;}
        readonly List<Ensemble> choirs=new List<Ensemble>();
        float dragHeading;
        void Regroup(){
            var valid=stations.Where(s=>s.path.Directional).ToArray();
            var spread=SoundBearings.Spread(valid.Select(s=>(float)s.path.Bearing).ToArray());
            CanExpand=false;
            for(int i=0;i<valid.Length;i++){
                valid[i].open=spread[i];
                if(Mathf.Abs(Mathf.DeltaAngle(spread[i],(float)valid[i].path.Bearing))>.01f)CanExpand=true;
            }
            if(!CanExpand)Expanded=false;
            var old=choirs.ToArray();choirs.Clear();
            foreach(var s in stations){s.group=null;s.seat=0;}
            // Connected components on a circle handle wrap and exact ties.
            foreach(var s in valid){
                if(s.group!=null)continue;
                var group=new List<Station>{s};
                for(int j=0;j<group.Count;j++)foreach(var other in valid){
                    if(group.Contains(other)||other.group!=null)continue;
                    if(Gap(group[j],other)<=SoundBearings.Join)group.Add(other);
                }
                if(group.Count<2)continue;
                var ordered=stations.Where(group.Contains).ToArray();
                var same=old.FirstOrDefault(g=>g.members.SequenceEqual(ordered)&&g.tracks[0].rate==hz&&g.book.style==Texture
                    &&g.tracks.All(t=>t.score==ordered[t.seat].Music.score));
                Attach(same??new Ensemble(bank,ordered,hz,Texture,0));
            }
            foreach(var s in stations)if(s.group==null)s.output.Link(null,0);
            PlaceSources();
        }
        void Attach(Ensemble g){
            choirs.Add(g);
            for(int j=0;j<g.members.Length;j++){
                var v=g.members[j];v.group=g;v.seat=j;v.output.Link(g,j);
            }
        }
        public void Jump(Ensemble g,int phrase){
            if(g==null||!choirs.Remove(g))return;
            Attach(new Ensemble(bank,g.members,hz,Texture,phrase%(4*g.members.Length)));
            Choose();
        }
        public void TextureMode(int value){
            Texture=Mathf.Clamp(value,0,2);
            foreach(var g in choirs.ToArray())Jump(g,g.Step/16);
            Remember();
        }
        public void Balance(float value){Backing=Mathf.Clamp(value,0,85);Remember();}
        static float Gap(Station a,Station b)=>Mathf.Abs(Mathf.DeltaAngle((float)a.path.Bearing,(float)b.path.Bearing));
        void PlaceSources(){
            foreach(var s in stations){
                float v=(float)s.path.Bearing;
                s.bearing=Expanded?s.open:v;
                s.angle=s.path.Directional?NorthModel.Relative(heading,s.bearing):0;
                s.output.transform.position=ears.transform.position+Quaternion.Euler(0,s.bearing,0)*Vector3.forward*5;
            }
            foreach(var s in stations){
                s.near=360;
                foreach(var t in stations){
                    if(t==s||!t.path.Directional||!Expanded&&s.group!=null&&s.group==t.group)continue;
                    s.near=Mathf.Min(s.near,Mathf.Abs(Mathf.DeltaAngle(s.bearing,t.bearing)));
                }
            }
        }
        public void Expand(bool value,bool keep=false){
            if(value==Expanded||value&&(!CanExpand||!Ready))return;
            var chosen=Front;
            if(value){Solo=null;dragHeading=manual;}
            Expanded=value;
            if(!value){
                if(!hardware){manual=dragHeading;heading=manual;}
                if(keep&&chosen!=null&&chosen.path.Directional&&Ready&&Mathf.Abs(chosen.angle)<=10)Solo=chosen;
            }
            foreach(var s in stations)s.gaze=0;
            PlaceSources();Choose();
        }
        void OnApplicationFocus(bool hasFocus){if(!hasFocus&&Expanded)Expand(false);}
        void Choose(){
            if(Solo!=null){Front=Solo;return;}
            Station best=null;
            float d=361;
            foreach(var s in stations){
                if(!s.path.Directional)continue;
                float a=Mathf.Abs(s.angle);
                if(a<d){best=s;d=a;}
            }
            if(best==null){Front=stations.Count==0?null:stations[0];return;}
            if(Front!=null&&Front.path.Directional){
                float previous=Mathf.Abs(Front.angle);
                if(Joined&&Front.group!=null)foreach(var v in Front.group.members)previous=Mathf.Min(previous,Mathf.Abs(v.angle));
                if(previous<=d+SoundBearings.Margin(Mathf.Min(best.near,Front.near)))best=Front;
            }
            Front=Joined&&best.group!=null?best.group.Leader:best;
        }
        public void ShanghaiDemo(){
            Expand(false);blind=false;Isolate(null);Origin(8);Simulate(266.2f);focus=true;
            foreach(var s in stations.ToArray())Toggle(JourneyCities.Find(s.city.Id));
            Toggle(16);Toggle(21);Show(Page.Home);Play(true);
        }
    }
}
