using System;
using UnityEngine;
using DistanceMusic;

namespace DistanceWalk {
    // A continuous pulse, three changing resonances and an unvoiced attack.
    // Compute once on the main thread, never allocate in the audio callback.
    public static class Whisper {
        public const int Rate=24000;
        const double Tau=Math.PI*2;
        static readonly double[,] curve={{.4,-.8,-1.7},{2.5,2.1,1.7},{-1.8,-1,3},{.2,-3.6,-1.6},{3.6,1,-4.7}};
        static readonly double[,] vowels={{773,1230,2580},{480,870,2480},{535,1670,2450},{305,2250,2940},{340,780,2240},{312,1750,2250},{282,1010,2160},{462,1360,1720}};
        // The text and the voice use the same sample clock, including the breath.
        public static int Advance(Reading r,Timbre a,Mood m,int i,bool tail,ref int cursor,out int n){
            if(!tail&&i==r.w.IndexOf('|'))cursor+=(int)(m.pause*Rate);
            n=(int)(Rate*r.syllables[i].seconds*.94/a.pace*(tail?1.08:1));
            int start=cursor;cursor+=n+300;
            return start;
        }
        const int Decay=5040;
        // A soft low-pass, a DC blocker and three quiet, diffuse reflections.
        static void Veil(float[] signal,Timbre a,bool tail){
            double alpha=1-Math.Exp(-Tau*(1480+560*a.bright)*(tail?.78:1)/Rate);
            double low=0,soft=0,dc=0;
            for(int j=0;j<signal.Length;j++){
                low+=(signal[j]-low)*alpha;soft+=(low-soft)*alpha;
                dc+=(soft-dc)*.011;
                signal[j]=(float)(soft-dc);
            }
            // Traverse backwards so the early taps cannot feed back.
            for(int j=signal.Length-1;j>=0;j--){
                double v=signal[j];
                if(j>=1069)v+=.133*signal[j-1069];
                if(j>=2017)v+=.087*signal[j-2017];
                if(j>=3533)v+=.052*signal[j-3533];
                signal[j]=(float)(v*(tail?.72:.97)*Math.Min(1,(signal.Length-1-j)/1200.0));
            }
        }
        public static AudioClip Spoken(ScriptBook book,Lamp lamp,bool tail=false){
            var r=book.ForVoice(lamp);var m=book.moods[r.m];var a=book.actors[lamp.actor];
            int split=r.w.IndexOf('|'),start=tail?split:0;
            int total=0,cursor=0;
            for(int i=start;i<r.py.Length;i++)Advance(r,a,m,i,tail,ref total,out _);
            var result=new float[total+Decay];double phase=0,hiss=0,noise=0;
            var dice=new Dice(7777+lamp.actor*47);
            var b=new double[3];var c=new double[3];var coeff=new double[3];
            double[] rad={.979,.972,.965};
            for(int i=start;i<r.py.Length;i++){
                var s=r.syllables[i];var py=r.py[i];int tone=py[py.Length-1]-48;
                int pos=Advance(r,a,m,i,tail,ref cursor,out int n);
                int first=-1,main=-1,last=2;
                foreach(char ch in py){
                    int v="aoeiuvnr".IndexOf(ch);if(v<0||first<0&&v>=6)continue;
                    if(first<0)first=v;if(v<3)main=v;last=v;
                }
                if(first<0)first=2;if(main<0)main=first;
                bool edge=i==split-1||i==r.py.Length-1;
                bool airy="scxzqhfj".IndexOf(py[0])>=0;
                double pre=airy?.18:.065,delta=dice.Next()-.5+(i==0||i==split?.9:0)+(s.amp-.8)*2-(i>=split?.55:0);
                Array.Clear(b,0,3);Array.Clear(c,0,3);
                double power=0;
                for(int j=0;j<n;j++){
                    double u=(double)j/n,v=Math.Clamp((u-pre)/(1-pre),0,1);
                    double random=dice.Next()*2-1;hiss=.56*hiss+.44*random;
                    double pitch=v<.5?curve[tone,0]+(curve[tone,1]-curve[tone,0])*v*2:curve[tone,1]+(curve[tone,2]-curve[tone,1])*(2*v-1);
                    double tilt=edge?(i<split?.85:m.tilt):-.75;
                    double hz=a.f0*Math.Pow(2,((pitch+tilt*v*v+delta)*m.span-(tail?1:0))/12);
                    phase+=hz/Rate*(1+a.rough*2.7*hiss+.012*Math.Sin(35.0*(j+pos)/Rate));phase-=Math.Floor(phase);
                    double pulse=phase<.44?Math.Sin(phase*Math.PI/.44):-.17*Math.Sin((phase-.44)*Math.PI/.56);
                    double source=(pulse+.26*Math.Sin(Tau*phase*2)+.17*Math.Sin(Tau*phase*3))*(1+a.rough*2*Math.Sin(Tau*32*j/Rate))+a.air*(1.1+v)*hiss;
                    if(lamp.actor==7)source=.57*Math.Tanh(source*4)+.36*Math.Sin(phase*Tau*(1.98+.26*Math.Sin(3.2*v)));
                    source*=Math.Min(1,u/(pre+.018));
                    double val=0;
                    for(int k=0;k<3;k++){
                        if(j%12==0){
                            double f=v<.35?vowels[first,k]+(vowels[main,k]-vowels[first,k])*v/.35:
                                vowels[main,k]+(vowels[last,k]-vowels[main,k])*Math.Clamp((v-.52)/.48,0,1);
                            coeff[k]=2*rad[k]*Math.Cos(Tau*f*a.tract/Rate);
                        }
                        double y=(1-rad[k])*source+coeff[k]*b[k]-rad[k]*rad[k]*c[k];
                        c[k]=b[k];b[k]=y;
                        val+=y*(k==0?.37:k==1?.83*a.bright:.5*a.bright);
                    }
                    val+=source*.079+(random-noise)*(airy?.058:.006)*Math.Max(0,1-u/(pre+.04));noise=random;
                    if(lamp.actor==7)val=val*.31+Math.Sin(phase*Tau+.55*Math.Sin(phase*Tau*3))*.41;
                    double env=Math.Max(0,Math.Min(1,Math.Min(j/438.0,((lamp.actor==7?.69:1)-u)*3.35)));
                    env=env*env*(3-2*env);
                    result[pos+j]=(float)(val*env);power+=val*val*env*env;
                }
                double norm=.13*(.44+.51*s.amp)/Math.Max(.009,Math.Sqrt(power/n));
                for(int j=0;j<n;j++)result[pos+j]=(float)(.56*Math.Tanh(result[pos+j]*norm/.56));
            }
            Veil(result,a,tail);
            var clip=AudioClip.Create("Voice",result.Length,1,Rate,false);clip.SetData(result,0);return clip;
        }
        public static AudioClip Glimpse(Bank bank,Score score){
            var db=bank.db;var result=new float[Rate*4];
            int count=0;
            for(int i=0;i<16&&count<3;i++){
                int d=score.song.line[i]-48;if(d==0)continue;
                int key=score.Midi(d),slot=Mathf.Clamp(Mathf.RoundToInt((key-db.first)/(float)db.stride),0,db.span-1);
                var range=db.samples[score.song.voice*db.span+slot];
                double step=Math.Pow(2,(key-db.first-slot*db.stride)/12.0)*db.rate/Rate;
                int begin=Math.Min((int)(Rate*i*30f/score.bpm),(int)(Rate*count*.81f));
                for(int j=0;j<Rate*1.8&&j+begin<result.Length&&j*step<range.count-1;j++)
                    result[j+begin]+=.6f*bank.At(range.offset+(int)(j*step))*Mathf.Clamp01((1.8f-j/(float)Rate)*2);
                count++;
            }
            var clip=AudioClip.Create("Light",result.Length,1,Rate,false);clip.SetData(result,0);return clip;
        }
    }
}
