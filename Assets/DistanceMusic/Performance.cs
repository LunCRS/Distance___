using System;
using System.Threading;

namespace DistanceMusic
{
    // One immutable bank, shared by every performance. 16-bit mono at 24 kHz.
    public sealed class Bank {
        readonly byte[] pcm;
        public readonly Library db;
        public Bank(Library source,byte[] buffer){
            pcm=buffer;db=source;
            var end=db.samples[db.samples.Length-1];
            if(pcm.Length!=2*(end.offset+end.count))throw new ArgumentException("Bank size");
        }
        public float At(int p){
            int i=p*2;
            return unchecked((short)(pcm[i]|pcm[i+1]<<8))*(1f/32768);
        }
    }

    // Only the main thread builds rounds. The audio thread owns the cursor, tails
    // and delay lines. A long UI stall repeats a ready round instead of going silent.
    public sealed class Performance {
        struct Tail { public Hit hit; public int begin,end,age,limit; public bool answer; public double cursor; }
        readonly Tail[] tails=new Tail[64];
        readonly Round[] ahead=new Round[4];
        readonly Bank bank;
        readonly float[] roomA,roomB;
        readonly float wet,slew,fade;
        int tapA,tapB,count,prepared,position,index;
        float warmth,fragments,level;
        readonly float[] layer={1,1,1,1};
        // Null in the original, unfiltered listening room.
        public SpatialMix space;
        public readonly Score score;
        public readonly EnsembleBook book;
        public readonly int seat,steps;
        public readonly int rate,voice,place,frames;
        public volatile int style,solo=-1;
        public volatile float volume=.55f;
        public volatile bool running;
        public volatile int cycle,step,peakVoices,misses;
        public volatile Round current;
        public long rendered;
        readonly Func<int,Round> arrange;
        public Performance(Bank data,Score music,int hz,int instrument,int city,int start=0,int movement=0,EnsembleBook group=null,int member=0,Func<int,Round> arrange=null){
            this.arrange=arrange;
            book=group;seat=member;steps=book?.steps??64;
            bank=data;score=music;rate=hz;voice=instrument;place=city;
            style=movement;warmth=style==1?1:0;fragments=style==2?1:0;
            roomA=new float[(int)(hz*.083)];roomB=new float[(int)(hz*.113)];
            wet=music.feeling<0?.155f:data.db.feelings[music.feeling].wet*.007f;
            slew=1f/(.20f*hz);fade=1f/(.012f*hz);
            frames=(int)Math.Round(steps*30.0*hz/(book?.bpm??music.bpm));
            Prepare();current=ahead[0];
            step=start*16;position=(int)Math.Round(step*(double)frames/steps);
            while(index<current.hits.Length&&current.hits[index].frame<position-1)index++;
        }
        public void Prepare(){
            while(prepared<cycle+3){
                var r=arrange!=null?arrange(prepared):book!=null?book.Write(seat,prepared,rate,voice,place):new Round(score,prepared,rate,voice,place);
                Volatile.Write(ref ahead[prepared%ahead.Length],r);prepared++;
            }
        }
        // The extra instrument follows this exact performance clock. The network
        // supplies a gain target and a tap, never samples or a remote playhead.
        public volatile float together;
        public volatile int pulse,answerVoice;
        int seenPulse,nextAnswer;
        float sharedGain;
        Hit remembered;
        void Reply(Hit note,int wait,float level){
            int span=bank.db.span;
            int id=answerVoice;
            if(id==note.sample/span)id=id==0?1:0;
            note.sample=id*span+note.sample%span;
            note.soft=note.warm=note.broken=level;
            note.duration=(int)(rate*.96);
            note.layer=0;
            Fire(note,wait,true);
        }
        void Fire(Hit h,int wait=0,bool answer=false){
            if(count==tails.Length){misses++;return;}
            var c=bank.db.samples[h.sample];
            tails[count++]=new Tail{hit=h,answer=answer,age=-wait,begin=c.offset,end=c.offset+c.count-1,cursor=c.offset,
                limit=Math.Min(h.duration,(int)((c.count-1)/h.rate))};
            if(count>peakVoices)peakVoices=count;
        }
        public void Render(float[] dst,int channels,int length=-1){
            if(length<0)length=dst.Length;
            int mode=style,only=solo;
            float w=mode==1?1:0,b=mode==2?1:0,target=running?volume:0;
            if(target==0&&level<.00005f&&(!running||space==null)){Array.Clear(dst,0,length);return;}
            if(target==0&&level<.00005f)level=0;
            var filters=space;
            var part=current;
            float shared=together;
            int tap=pulse;
            if(tap!=seenPulse){
                seenPulse=tap;
                if(shared>.01f&&remembered.rate>0)Reply(remembered,rate/12,.51f);
            }
            for(int outPos=0;outPos<length;outPos+=channels){
                sharedGain+=(shared-sharedGain)*fade;
                while(index<part.hits.Length&&part.hits[index].frame<=position){
                    var h=part.hits[index++];
                    Fire(h);
                    if(h.layer!=0)continue;
                    remembered=h;
                    // Answer in the breath after a lead attack. Keep the existing
                    // pitch, key, spatial filter and reverb of this lamp.
                    if(shared>.001f&&nextAnswer<=0){
                        int tick=frames/steps, gap=frames-position;
                        for(int j=index;j<part.hits.Length;j++){
                            var other=part.hits[j];
                            if(other.layer==0&&other.frame>position+tick/3){gap=other.frame-position;break;}
                        }
                        if(gap>tick*1.35){
                            Reply(h,Math.Min(gap-tick/2,tick*3/2),.265f);
                            nextAnswer=tick*3;
                        }
                    }
                }
                if(nextAnswer>0)nextAnswer--;
                warmth+=(w-warmth)*slew;fragments+=(b-fragments)*slew;
                level+=(target-level)*fade;
                for(int l=0;l<4;l++)layer[l]+=((only<0||only==l?1:0)-layer[l])*fade;
                float mix=0;
                if(filters!=null)filters.BeginFrame();
                for(int i=count-1;i>=0;i--){
                    ref var v=ref tails[i];
                    if(v.age<0){v.age++;continue;}
                    int p=(int)v.cursor;
                    if(v.age>=v.limit||p>=v.end){tails[i]=tails[--count];continue;}
                    float now=bank.At(p);
                    float value=now+(bank.At(p+1)-now)*(float)(v.cursor-p);
                    var h=v.hit;
                    float weight=h.soft+(h.warm-h.soft)*warmth+(h.broken-h.soft)*fragments;
                    float env=Math.Min(1f,Math.Min(v.age*380f/rate,(v.limit-v.age)/(float)v.limit*3.5f));
                    float sample=value*weight*env*layer[h.layer]*(v.answer?sharedGain:1);
                    if(filters==null)mix+=sample;
                    else filters.bands[h.layer].input+=sample;
                    v.cursor+=h.rate;v.age++;
                }
                if(filters!=null)mix=filters.Process();
                float a=roomA[tapA],c=roomB[tapB];
                roomA[tapA]=mix+.38f*c;roomB[tapB]=mix+.31f*a;
                if(++tapA==roomA.Length)tapA=0;
                if(++tapB==roomB.Length)tapB=0;
                mix=(mix+(a+c)*wet)*level;
                float y=mix/(1f+.38f*Math.Abs(mix));
                y=Math.Max(-.985f,Math.Min(.985f,y));
                for(int ch=0;ch<channels;ch++)dst[outPos+ch]=y;
                if(++position==frames){
                    int next=cycle+1;var r=Volatile.Read(ref ahead[next%ahead.Length]);
                    if(r!=null&&r.number==next){part=r;current=r;cycle=next;}else misses++;
                    index=0;position=0;
                }
            }
            step=(int)((long)position*steps/frames);
            Interlocked.Add(ref rendered,length/channels);
        }
    }
}
