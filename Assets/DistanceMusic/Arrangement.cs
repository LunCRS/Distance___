using System;
using System.Collections.Generic;

namespace DistanceMusic
{
    // All times are output frames relative to the beginning of a 64-step loop.
    public struct Hit {
        public int frame,duration,sample,layer;
        public float rate,soft,warm,broken;
    }
    public sealed class Round {
        public readonly int number;
        public readonly string line;
        public readonly Hit[] hits;
        internal Round(int cycle,string sheet,Hit[] events){number=cycle;line=sheet;hits=events;}
        internal static bool Tuned(int air)=>air==0||air==4||air==6||air==10||air==12||air==13||air==16||air==17;
        public Round(Score score,int cycle,int hz,int instrument,int city){
            var s=score.song;var db=score.db;
            var place=s.Person?db.songs[city]:s;
            int voice=instrument<0?s.voice:instrument;
            number=cycle;line=score.Line(cycle);
            string notes=line;
            double tick=30.0/score.bpm;
            var list=new List<Hit>(170);
            var dice=new Dice(unchecked(s.id*779+cycle*821));
            void Put(double step,int layer,int sample,double ratio,double length,double level,double soft,double warm,double part){
                list.Add(new Hit{frame=(int)Math.Round(step*tick*hz),layer=layer,sample=sample,
                    duration=(int)Math.Round(length*tick*hz),rate=(float)(ratio*db.rate/hz),
                    soft=(float)(level*soft),warm=(float)(level*warm),broken=(float)(level*part)});
            }
            void Note(double step,int layer,int key,int id,double len,double gain,double calm,double full,double bits){
                int n=Math.Max(0,Math.Min(db.span-1,(int)Math.Round((key-db.first)/(double)db.stride)));
                double rate=Math.Pow(2,(key-db.first-n*db.stride)/12.0);
                Put(step,layer,id*db.span+n,rate,len,gain*(.966+dice.Next()*.068),calm,full,bits);
            }
            bool Clear(int i,int note){
                for(int k=Math.Max(0,i-1);k<Math.Min(64,i+3);k++)
                    if(notes[k]!='0'&&Score.Rub(note,score.Midi(notes[k]-48)))return false;
                return true;
            }
            int fx=db.span*db.voices.Length;
            for(int i=0;i<64;i++){
                int pass=i/16,j=i%8,d=notes[i]-48;
                var h=score.harmony[(i/8)%4];
                if(d!=0){
                    int pitch=score.Midi(d),shift=db.voices[voice].octave*12;
                    double loud=(j==0?1.06:j%2==1?.84:.99)*new[]{1,.94,1.03,.96}[pass];
                    double len=(j%2==1?3.3:4.7)*(score.feeling==3?.6:score.feeling==1?1.14:1);
                    if(voice==13||voice==14||voice==17)len=Math.Max(len,2.1/tick);
                    for(int k=1;k<len&&i+k<64;k++)
                        if(notes[i+k]!='0'&&Score.Rub(pitch,score.Midi(notes[i+k]-48))){len=k-.08;break;}
                    bool accent=i%16<8&&pass!=3||j%4==0;
                    Note(i,0,pitch+shift,voice,len,.54*loud,1,1,accent?.78:.16);
                    if(shift<0||voice==6||voice==7)
                        Note(i+.018,0,pitch,s.id>0&&s.who=="太原"?2:0,Math.Min(len,2.9),.20*loud,1,1,.25);
                    if(j%4==0||pass==2&&j%2==0)
                        Note(i+.03,0,pitch+(shift<0?0:12),3,1.9,.13*loud,0,1,0);
                    if(j<7&&notes[i+1]=='0'&&(accent||pass==3))
                        Note(i+.78,0,pitch,0,1.65,.18*loud,0,0,1);
                }
                int back=place.back;
                if(score.feeling>=0){
                    foreach(var a in db.feelings[score.feeling].pulses){
                        if(a.at!=j||score.feeling==2&&j==4&&i/8%2==1||score.feeling==5&&j==6&&i/8%2==0)continue;
                        int key=h[a.voice]+12*a.lift;
                        if(!Clear(i,key))continue;
                        Note(i+.04+a.voice*.035,1,key,a.voice==0?10:a.lift>0?0:back,a.length,.176*a.gain,1,1.22,a.voice==0?.64:.1);
                        if(a.voice==0&&score.feeling!=3)Note(i+.07,1,key+12,0,2.7,.075*a.gain,1,1,.27);
                    }
                }else if(place.style!=1){
                    if(j==0||j==4&&pass!=1){
                        int k=j==0?0:2;
                        if(Clear(i,h[k]))Note(i,1,h[k],back,4.7,.22,1,.93,j==0?.75:.2);
                        if(j==0&&place.style!=0&&Clear(i,h[1]))Note(i+.1,1,h[1],back,4.3,.12,1,1.22,0);
                    }
                    int style=place.style;
                    if(style==2&&j%4==0){
                        foreach(int v in h)if(Clear(i,v))Note(i+.15,1,v,back,3.8,.117,0,1,0);
                    }else if(style==5&&j%2==0){
                        for(int k=0;k<3;k++){
                            int v=h[(k+j/2)%3];if(Clear(i,v))Note(i+k*2.0/3,1,v,back,2.2,.133,pass==2?.4:0,1,0);
                        }
                    }else if(style==6||style==7){
                        int prev=style==6?i-8:i-4;
                        if(prev>=0&&(style!=6||i%16>=8)&&notes[prev]!='0'){
                            int v=score.Midi(notes[prev]-48)-12;
                            if(Clear(i,v))Note(i,1,v,back,2.6,.15,.65,1,0);
                        }
                    }else if(style==8?dice.Next()<.29:style!=0&&j%2==0){
                        int v=h[style==4?new[]{0,2,1,2}[j/2]:style==8?(int)(dice.Next()*3):j/2%3];
                        if(Clear(i,v))Note(i+.07,1,v,back,2.4,.136,style==8?.55:pass==2?.37:0,1,.14);
                    }
                }
                if(score.feeling>=0&&j%2==0&&j!=0&&Clear(i,h[j/2%3]))
                    Note(i+.04,1,h[j/2%3],back,2.2,.118,0,1,0);
            }
            // Three variants per recorded event, with independent spacing and gentle pitch variation.
            for(int i=0;i<2;i++){
                int id=i==0?place.action:db.actions.Length+place.air;
                double ratio=i==1&&Tuned(place.air)?Math.Pow(2,(s.root-60)/12.0):1;
                for(double t=i==0?.7:0;t<63;t+=(i==0?4.7:5.8)*(1+dice.Next()*.47)/tick){
                    Put(t,2+i,fx+id*3+(int)(dice.Next()*3),ratio*(.987+dice.Next()*.026),8/tick,
                        i==0?.115:.23,1,.92,1.2);
                }
            }
            list.Sort((a,b)=>a.frame.CompareTo(b.frame));hits=list.ToArray();
        }
    }
}
