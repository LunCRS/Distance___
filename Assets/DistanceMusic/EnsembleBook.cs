using System;
using System.Collections.Generic;
using System.Linq;

namespace DistanceMusic {
    // A chart is compiled on the main thread. All members use the same integer
    // frame count, tempo, phrase order and harmony. Only the next player answers.
    public sealed class EnsembleBook {
        public readonly Score[] players;
        public readonly int bpm,steps,style;
        readonly int[] roots;
        readonly int major;
        static readonly int[] offsets={0,-3,2,5,7,-3};
        static readonly int[] keys={0,2,4,5,7,9,11};
        static readonly int[][] slots={
            new[]{0,5,9,12,14,15},new[]{0,2,5,7,8,10,12,14},new[]{1,7,9,14}};
        static readonly int[][] degrees={
            new[]{0,1,0,2,2,3},new[]{0,1,3,2,0,1,3,2},new[]{0,1,0,2}};
        public EnsembleBook(Score[] parts,int texture){
            players=parts;style=texture;steps=64*players.Length;
            bpm=(int)Math.Floor(parts.Average(p=>p.bpm)+.5);
            major=parts[0].song.root-offsets[parts[0].song.mode];
            roots=new int[parts.Length];
            for(int i=0;i<parts.Length;i++){
                var song=parts[i].song;
                int k=major+offsets[song.mode];
                roots[i]=k+12*(int)Math.Floor((song.root-k)/12.0+.5);
            }
        }
        public int Pitch(int seat,int d)=>d==0?0:players[seat].Midi(d)+roots[seat]-players[seat].song.root;
        int Major(int n)=>major+keys[n%7]+12*(n/7);
        int[] Chord(int[] tune,int bar,int prefer,int previous,out int chosen){
            chosen=0;double best=double.PositiveInfinity;
            for(int d=0;d<6;d++){
                int a=Major(d),b=Major(d+2),c=Major(d+4);
                double cost=(d+1==prefer?-2.25:0)+(previous==d?1.7:0);
                for(int j=0;j<8;j++){
                    int m=tune[bar*8+j];if(m==0)continue;
                    double w=j%4==0?1.6:1;
                    if((m-a)%12==0||(m-b)%12==0||(m-c)%12==0)cost-=w*1.6;
                    if(Score.Rub(m,a)||Score.Rub(m,b)||Score.Rub(m,c))cost+=w*1.15;
                }
                if(cost<best){best=cost;chosen=d;}
            }
            int bass=Major(chosen),third=Major(chosen+2)-bass;
            while(bass>53)bass-=12;
            return new[]{bass,bass+7,bass+12,bass+12+third,bass+19};
        }
        static int Compatible(int wish,int[] chord,int[] tune,int i){
            bool Fits(int v){
                for(int k=Math.Max(0,i-2);k<=Math.Min(15,i+2);k++)
                    if(tune[k]!=0&&Score.Rub(tune[k],v))return false;
                return true;
            }
            if(Fits(wish))return wish;
            int pick=-1;
            foreach(int v in chord)if(Fits(v)&&(pick<0||Math.Abs(v-wish)<Math.Abs(pick-wish)))pick=v;
            if(pick>=0)return pick;
            foreach(int v in chord)if(tune[i]==0||!Score.Rub(tune[i],v))return v;
            return chord[0];
        }
        public Round Write(int seat,int cycle,int hz,int instrument,int city){
            var part=players[seat];var db=part.db;var place=db.songs[city];
            int voice=instrument<0?part.song.voice:instrument;
            double tick=30.0/bpm;
            var list=new List<Hit>(132);
            var dice=new Dice(unchecked(place.id*779+cycle*821));
            void Put(double step,int layer,int sample,double rate,double seconds,double gain,double warm,double broken){
                list.Add(new Hit{frame=(int)Math.Round(step*tick*hz),layer=layer,sample=sample,
                    duration=(int)Math.Round(seconds*hz),rate=(float)(rate*db.rate/hz),
                    soft=(float)gain,warm=(float)(gain*warm),broken=(float)(gain*broken)});
            }
            void Note(double step,int layer,int key,int id,double seconds,double gain,double warm,double broken){
                key=Math.Max(32,Math.Min(93,key));
                int n=Math.Max(0,Math.Min(db.span-1,(int)Math.Round((key-db.first)/(double)db.stride)));
                double rate=Math.Pow(2,(key-db.first-n*db.stride)/12.0);
                Put(step,layer,id*db.span+n,rate,seconds,gain*(.966+dice.Next()*.068),warm,broken);
            }
            int count=players.Length;
            var lines=players.Select(p=>p.Line(cycle,.65)).ToArray();
            var sheet=new char[steps];
            int[] opening=part.song.line.Where(c=>c!='0').Take(3).Select(c=>Pitch(seat,c-48)).ToArray();
            for(int n=0;n<count*4;n++){
                int lead=n%count,pass=n/count,start=n*16;
                lines[lead].CopyTo(pass*16,sheet,start,16);
                bool main=seat==lead;
                if(!main&&seat!=(lead+1)%count)continue;
                int[] tune=new int[16];
                for(int i=0;i<16;i++)tune[i]=Pitch(lead,sheet[start+i]-48);
                if(main){
                    int shift=db.voices[voice].octave*12;
                    for(int i=0;i<16;i++){
                        int m=tune[i];if(m==0)continue;
                        double len=Math.Min((16.95-i)*tick,voice==13||voice==14||voice==16||voice==17?2.45:(i%2==0?4.7:3.5)*tick);
                        for(int k=1;k*tick<len&&i+k<16;k++)
                            if(tune[i+k]!=0&&Score.Rub(m,tune[i+k])){len=(k-.08)*tick;break;}
                        double gain=.54*(i%8==0?1:i%2==0?.92:.78);
                        Note(start+i,0,m+shift,voice,len,gain,1.04,i<8||i%4==0?.78:.16);
                        if(shift<0||voice==6||voice==7)
                            Note(start+i+.008/tick,0,m,place.who=="太原"?2:0,Math.Min(len,1.28),gain*.4,1,.25);
                        if(i%4==0){
                            Note(start+i+.03,0,m+(shift<0?0:12),3,1.9*tick,.095,1,0);
                            var glint=list[list.Count-1];glint.soft=0;list[list.Count-1]=glint;
                        }
                    }
                    continue;
                }
                int last=-1,prev=-1;
                int[] chord=null;
                var rhythm=slots[style];
                for(int j=0;j<rhythm.Length;j++){
                    int at=rhythm[j],idx=degrees[style][j],i=at;
                    int next=j+1<rhythm.Length?rhythm[j+1]:16;
                    if(tune[i]!=0){
                        if(at+1<next&&at%8!=7&&tune[at+1]==0)i++;
                        else if(at-1>prev&&at%8!=0&&tune[at-1]==0)i--;
                    }
                    if(prev/8!=i/8||prev<0)chord=Chord(tune,i/8,lead%2==0?(i<8?1:5):(i<8?6:4),last,out last);
                    prev=i;
                    int pickup=j-rhythm.Length+(style==0?3:1);
                    bool reply=pickup>=0;
                    int wish=reply?opening[pickup%opening.Length]:chord[idx];
                    if(reply){while(wish>75)wish-=12;while(wish<54)wish+=12;}
                    int pitch=Compatible(wish,chord,tune,i);
                    int id=!reply&&(voice==11||voice==15||voice==18)?place.back:voice;
                    if((id==4||id==8||id==16)&&pitch<55)pitch+=12;
                    double duration=Math.Min(16.7-i,reply?2.75:style==1?3.4:5)*tick;
                    double gain=.264*(reply?.92:idx==0?.85:.70)*(tune[i]!=0?.73:1);
                    Note(start+i+(tune[i]==0?.014:.045)/tick,1,pitch,id,duration,gain,1.13,reply?.64:.24);
                    if(reply&&(id==11||id==15||id==18))
                        Note(start+i+.021/tick,1,pitch,0,duration,gain*.37,1,.28);
                }
            }
            for(int i=0;i<2;i++){
                int id=i==0?place.action:db.actions.Length+place.air;
                double ratio=i==1&&Round.Tuned(place.air)?Math.Pow(2,(roots[seat]-60)/12.0):1;
                for(double t=.45+seat*1.1+i*1.6;t<steps-1;t+=(i==0?4.7:5.8)*(1+dice.Next()*.47)/tick){
                    Put(t,2+i,db.voices.Length*db.span+id*3+(int)(dice.Next()*3),ratio*(.987+dice.Next()*.026),
                        8,(i==0?.09:.18)*Math.Sqrt(2.0/count),.92,1.2);
                }
            }
            list.Sort((a,b)=>a.frame.CompareTo(b.frame));
            return new Round(cycle,new string(sheet),list.ToArray());
        }
    }
}
