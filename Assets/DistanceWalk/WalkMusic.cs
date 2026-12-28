using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DistanceMusic;
using DistanceNorth;

namespace DistanceWalk {
    [Serializable] public class Reading {
        public string group,w,d,story,raw;
        public string[] py;
        public int m,actor;
        public int[] stress,also;
        public Syllable[] syllables;
    }
    [Serializable] public class Syllable { public float amp,seconds; }
    [Serializable] public class Timbre { public string label; public float f0,tract,air,rough,pace,bright; }
    [Serializable] public class Mood { public string label,chords; public int root,mode,bpm,voice; public float span,tilt,pause; }
    [Serializable] public class ScriptBook {
        public Reading[] lines; public Timbre[] actors; public Mood[] moods;
        static readonly int[] seed={6,1,32,16,0,25,39,56};
        public Reading Theme(Lamp lamp)=>lines[lamp.line<0?seed[lamp.actor]:lamp.line];
        public static readonly int[] Keys={0,3,5,10,1,5,0,3};
        public Score Compose(Library db,Lamp lamp){
            if(lamp.cityOnly)return new Score(db,db.Find(lamp.place));
            var r=Theme(lamp);var m=moods[r.m];var city=db.Find(lamp.place);
            var tune=new Song{id=-1,who=lamp.name,index=lamp.actor*71+lamp.line+1,
                line=r.d,mode=m.mode,bpm=m.bpm,root=m.root,seq=r.m,style=3,
                voice=Keys[lamp.actor],back=city.voice,feel=-1};
            return new Score(db,tune);
        }
        public string Text(Lamp p)=>p.line<0?"":string.IsNullOrEmpty(p.words)?(Theme(p).raw??Theme(p).w.Replace("|","，")):p.words;
        public Reading ForVoice(Lamp p){
            var basis=Theme(p);
            if(string.IsNullOrEmpty(p.words))return basis;
            string clean=new string(p.words.Where(char.IsLetterOrDigit).ToArray());
            int cut=Math.Max(1,Math.Min(clean.Length-1,p.words.TakeWhile(char.IsLetterOrDigit).Count()));
            if(cut>=clean.Length-1)cut=clean.Length/2;
            var sounds=new string[clean.Length];var timing=new Syllable[clean.Length];
            for(int i=0;i<clean.Length;i++){
                foreach(var r in lines){
                    int at=r.w.Replace("|","").IndexOf(clean[i]);
                    if(at>=0){sounds[i]=r.py[at];break;}
                }
                if(sounds[i]==null)sounds[i]=new[]{"ma1","li2","wu3","na4","rou2","yi1"}[clean[i]%6];
                bool emph=i==cut-1||i==clean.Length-1;
                timing[i]=new Syllable{amp=emph?1.14f:.8f,seconds=emph?.27f:.155f};
            }
            return new Reading{w=clean.Insert(cut,"|"),py=sounds,m=basis.m,syllables=timing,stress=new[]{cut-1,clean.Length-1}};
        }

        // The music and voice share two accents, never a forced note per syllable.
        public Round Write(Score score,Lamp lamp,int hz,int pass){
            if(lamp.cityOnly)return new Round(score,pass,hz,-1,score.song.index);
            var text=ForVoice(lamp);var mood=moods[text.m];
            var city=score.db.Find(lamp.place);var db=score.db;
            double tick=30.0/score.bpm;
            var list=new List<Hit>(112);
            double apart=mood.pause;
            for(int j=text.stress[0];j<text.stress[1];j++)apart+=text.syllables[j].seconds*.94/actors[lamp.actor].pace;
            void Note(double when,int deg,int id,double gain,double span,int bus){
                int pitch=score.Midi(deg);
                if(bus==1)pitch-=12;
                int n=Math.Max(0,Math.Min(db.span-1,(int)Math.Round((pitch-db.first)/(double)db.stride)));
                var level=(float)gain;
                list.Add(new Hit{frame=(int)(when*tick*hz),duration=(int)(span*tick*hz),
                    rate=(float)(Math.Pow(2,(pitch-db.first-n*db.stride)/12.0)*db.rate/hz),sample=id*db.span+n,layer=bus,
                    soft=level,warm=level*(bus==1?1.25f:1.04f),broken=level*(bus==1?.11f:.7f)});
            }
            var original=new Round(score,pass,hz,-1,city.index);
            foreach(var ev in original.hits)if(!lamp.byHand&&ev.layer>=2){
                var air=ev;air.soft*=.4f;air.warm*=.4f;air.broken*=.34f;list.Add(air);
            }
            string motif=score.song.line;
            var sheet=original.line.ToCharArray();
            for(int i=0;i<8;i++)sheet[48+i]=motif[i];
            for(int i=0;i<sheet.Length;i++){
                if(sheet[i]=='4')sheet[i]='3';
                if(sheet[i]=='7')sheet[i]='6';
            }
            for(int r=0;r<4;r++){
                int a=16*r,bass=mood.chords[r]-48,idx=0;
                if(bass==4&&sheet[a]=='3')bass=6;
                // Root, open fifth, then a quiet third or suspended second. Keep high notes out of the bass.
                Note(a,bass,15,.13,7,1);Note(a+.16,bass+4,1,.13,5,1);
                int third=bass==5?bass+1:bass+2;
                Note(a+3.18,third,5,.115,4,1);
                Note(a+8,bass,1,.14,5,1);Note(a+8.14,bass+4,0,.095,3,1);
                if(r==2){
                    Note(a+5.1,bass+7,5,.085,3,1);
                    Note(a+10.25,third,5,.09,3,1);
                    Note(a+12.15,bass+4,5,.075,3,1);
                }
                for(int i=0;i<16;i++){
                    int deg=sheet[a+i]-48;
                    if(deg==0){
                        if(!lamp.byHand&&r==1&&i>=4&&city.line[i]!='0'&&sheet[a+i-1]=='0'&&i<15&&sheet[a+i+1]=='0')
                            Note(a+i+.08,bass+4,5,.068,1.7,1);
                        continue;
                    }
                    double at=a+i+(idx==1?Math.Clamp((apart/tick-i)*.22,-.32,.32):idx==2?(mood.pause-.18)*1.25:0);
                    int gap=1;while(i+gap<16&&sheet[a+i+gap]=='0')gap++;
                    double len=Math.Min(4.5,gap+.48);
                    Note(at,deg,score.song.voice,(idx==0?.6:.49)*(r==1?.79:1),len,0);
                    if(r==1||r==2&&idx<3)Note(at+.07,deg,lamp.byHand?0:city.voice,r==1?.105:.068,len+.32,0);
                    if(r==3&&idx>=2&&gap>=3)Note(at+1.5,deg>=8?6:deg>=6?5:deg==5?3:Math.Max(1,deg-1),0,.095,1.5,0);
                    idx++;
                }
            }
            list.Sort((a,b)=>a.frame.CompareTo(b.frame));
            return new Round(pass,new string(sheet),list.ToArray());
        }
    }
    [Serializable] public sealed class Lamp {
        public int actor,place,line=-1;
        public string name="",words="",linkId="";
        public bool hidden,byHand,cityOnly,fromCity,unplaced;
        public bool HasMemory=>line>=0||!string.IsNullOrWhiteSpace(name);
        public void SetCityMusic(bool only){
            // Keep the memory on this lamp even while the city plays on its own.
            if(!fromCity)return;
            cityOnly=only||!HasMemory;
        }
        public float bearing;
        public Lamp Copy()=>(Lamp)MemberwiseClone();
        public string Label=>cityOnly?JourneyCities.All[JourneyCities.Find(place)].Name:
            string.IsNullOrWhiteSpace(name)?"那个人":name;
    }
}
