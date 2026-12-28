using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DistanceMusic
{
    [Serializable] public class Song {
        public string who,title,line,story;
        public int id,index,voice,back,action,air,style,seq,mode,root,bpm,feel,touch,group;
        public bool Person => id<0;
    }
    [Serializable] public class ClipRange { public int offset,count; }
    [Serializable] public class Voice { public string name; public int octave; }
    [Serializable] public class Scale { public string name; public int[] steps; }
    [Serializable] public class Change { public string name,major,minor,open; }
    [Serializable] public class Strike { public int at,voice,lift; public float gain,length; }
    [Serializable] public class Feeling { public string name; public int major,minor,wet; public double tempo; public Strike[] pulses; }
    [Serializable] public class Library {
        public int rate,first,stride,span;
        public Song[] songs,letters;
        public ClipRange[] samples;
        public Voice[] voices;
        public Scale[] modes;
        public Change[] chords;
        public Feeling[] feelings;
        public string[] actions,airs;
        public Song Find(int id)=>Array.Find(id<0?letters:songs,s=>s.id==id);
        public static Library Read(TextAsset source)=>JsonUtility.FromJson<Library>(source.text);
    }

    // Same unsigned LCG, decisions and scale degrees as suite.score.js.
    public struct Dice {
        uint state;
        public Dice(int seed){state=unchecked((uint)seed);}
        public double Next(){state=unchecked(state*1664525u+1013904223u);return state/4294967296.0;}
        public T Pick<T>(IList<T> list)=>list[(int)(Next()*list.Count)];
    }
    public sealed class Score {
        public readonly Library db;
        public readonly Song song,reply;
        public readonly int feeling,bpm;
        public readonly int[][] harmony=new int[4][];
        public readonly string[] symbols=new string[4];
        static readonly string[] names={"C","C#","D","Eb","E","F","F#","G","Ab","A","Bb","B"};
        public string Key=>names[song.root%12]+" "+db.modes[song.mode].name;
        readonly int[] soft;
        readonly string structural;
        static readonly int[][] rhythms={
            new[]{0,3,6,8,12},new[]{0,2,5,8,10,13},new[]{1,4,6,9,12},new[]{0,3,4,7,10,12},
            new[]{0,4,7,8,11,13},new[]{0,2,4,6,9,10,12},new[]{2,4,5,8,11,12},new[]{0,3,5,6,8,10,13}};
        public int Midi(int d)=>d==0?0:song.root+db.modes[song.mode].steps[(d-1)%7]+12*((d-1)/7);
        public static bool Rub(int a,int b){int gap=Math.Abs(a-b)%12;return gap==1||gap==11;}
        string Roots(int seq){
            var c=db.chords[seq];
            var s=(song.mode==1?c.minor:c.major).ToCharArray();
            for(int j=0;j<4;j++){int d=s[j]-48;if(Midi(d+4)-Midi(d)!=7)s[j]='1';}
            return new string(s);
        }
        public Score(Library lib,Song s,int feel=-1,Song answer=null){
            reply=answer;
            db=lib;song=s;feeling=feel<0?s.feel:feel;
            var f=feeling<0?null:db.feelings[feeling];
            bpm=(int)Math.Floor(song.bpm*(f?.tempo??1)+.5);
            soft=song.mode==1?new[]{1,3,4,5,7,8}:new[]{1,2,3,5,6,8};
            structural=Roots(s.seq);
            int seq=f==null?s.seq:s.mode==1?f.minor:f.major;
            string roots=Roots(seq);
            for(int i=0;i<4;i++){
                int d=roots[i]-48,b=Midi(d)-12,third=Midi(d+2)-Midi(d);
                while(b>53)b-=12;
                while(b<42)b+=12;
                bool open=db.chords[seq].open.Contains((i+1).ToString());
                harmony[i]=open?new[]{b,b+7,b+12}:b<48?new[]{b,b+7,b+12+third}:new[]{b,b+third,b+7};
                symbols[i]=names[b%12]+(open?"5":third==3?"m":"");
            }
        }
        int Neighbor(int d,ref Dice r){
            var choices=soft.Where(n=>n!=d&&Math.Abs(n-d)<=2&&!Rub(Midi(d),Midi(n))).ToArray();
            return choices.Length==0?d:r.Pick(choices);
        }
        public string Line(int round,double? variation=null){
            string motif=song.line;
            int[] on=Enumerable.Range(0,16).Where(i=>motif[i]!='0').ToArray();
            int last=on[on.Length-1],seed=song.Person?1889+song.index*1231:2047+song.index*733;
            double amount=variation??(song.Person?.46:.5);
            string Reprise(int pass){
                var r=new Dice(unchecked(97217*(song.index+1)+round*702869+pass*37129));
                var a=motif.ToCharArray();var used=new bool[16];
                int budget=pass==1?(r.Next()<amount*1.14?1:0):(r.Next()<amount*1.82?1:0)+(r.Next()<amount*.52?1:0);
                for(int n=0;n<budget;n++){
                    var edits=new List<(int at,int degree)>();
                    for(int j=Math.Max(8,on[Math.Min(2,on.Length-1)]+1);j<15;j++){
                        if(used[j]||j==last)continue;
                        int d=a[j]-48;
                        if(d>0){
                            edits.Add((j,Neighbor(d,ref r)));
                            if(on.Length>=6&&n==0)edits.Add((j,0));
                        }else if(a[j-1]=='0'||a[j+1]=='0'){
                            for(int k=j+1;k<16&&d==0;k++)d=a[k]-48;
                            for(int k=j-1;k>=0&&d==0;k--)d=a[k]-48;
                            edits.Add((j,Neighbor(d,ref r)));
                        }
                    }
                    if(edits.Count==0)break;
                    var e=r.Pick(edits);a[e.at]=(char)(48+e.degree);used[e.at]=true;
                }
                return new string(a);
            }
            var rng=new Dice(unchecked(seed+round*381721));
            int start=(int)(new Dice(seed*31).Next()*8);
            var times=new List<int>(rhythms[(start+round*3)%8]);
            if(on.Length<=4&&times.Count>5)times.RemoveAt(2);
            var free="0000000000000000".ToCharArray();
            var palette=on.Select(i=>motif[i]-48).ToArray();
            int prev=motif[last]-48;
            for(int j=0;j<times.Count;j++){
                int t=times[j],d=structural[t<8?2:3]-48;
                var h=new[]{d,(d+1)%7+1,(d+3)%7+1};
                bool Good(int v)=>v!=prev&&Math.Abs(Midi(v)-Midi(prev))<=7&&!Rub(Midi(v),Midi(prev));
                var pool=j==times.Count-1?new[]{palette[0],5,1,8,3}:j==0||t==8?h:palette.Concat(soft).Concat(h).ToArray();
                var close=pool.Where(Good).ToArray();
                prev=rng.Pick(close.Length==0?soft.Where(Good).ToArray():close);
                free[t]=(char)(48+prev);
            }
            if(new string(free)==motif)free[times[0]]=free[times[0]]=='3'?'5':'3';
            // A short reply borrows the person's opening scale degrees, in
            // the city's key and pulse. Leave the last eight steps to improvise.
            if(reply!=null)reply.line.CopyTo(0,free,0,8);
            return motif+Reprise(1)+Reprise(2)+new string(free);
        }
    }
}
