using UnityEngine;
using System;
using UnityEngine.InputSystem;

namespace DistanceMusic
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ListeningRoom : RoomCanvas {
        Library db;
        Bank bank;
        AudioSource output;
        volatile Performance live;
        Performance previous;
        float[] tailBuffer;
        int transition;
        const int BufferLimit=16384;
        public Performance Live=>live;
        public Library Catalog=>db;
        int city,voice=-1,movement,focus=-1,view,page,category;
        float volume=.58f;
        Song selected;
        bool resume;
        int hz;
        float tint,blue;
        readonly string[] tabs={"人物","城市"};
        void Awake(){
            Application.targetFrameRate=60;
            tailBuffer=new float[BufferLimit];
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation=ScreenOrientation.Portrait;
#endif
            db=Library.Read(repertoire);
            bank=new Bank(db,pcm.bytes);
            output=GetComponent<AudioSource>();output.playOnAwake=false;output.spatialBlend=0;
            hz=AudioSettings.outputSampleRate;
            Open(db.letters[0],false);
            output.clip=AudioClip.Create("Music clock",hz,1,hz,false);
            output.loop=true;output.Play();
            AudioSettings.OnAudioConfigurationChanged+=Device;
        }
        void Device(bool changed){
            if(live==null)return;
            hz=AudioSettings.outputSampleRate;
            ResetScore(live.score.feeling,live.running,live.step/16);
            if(!output.isPlaying)output.Play();
        }
        void OnDestroy(){AudioSettings.OnAudioConfigurationChanged-=Device;if(output!=null&&output.clip!=null)Destroy(output.clip);}
        void OnApplicationPause(bool paused){
            var p=live;if(p==null)return;
            if(paused){resume=p.running;p.running=false;}
            else if(resume){p.running=true;resume=false;if(!output.isPlaying)output.Play();}
        }
        void OnAudioFilterRead(float[] data,int channels){
            var p=live;
            if(p==null){Array.Clear(data,0,data.Length);return;}
            if(previous!=p){
                if(previous!=null&&previous.running&&data.Length<=BufferLimit){
                    previous.running=false;previous.Render(tailBuffer,channels);
                    transition=Math.Min(data.Length,BufferLimit);
                }else transition=0;
                previous=p;
            }
            p.Render(data,channels);
            for(int i=0;i<transition;i++)data[i]+=tailBuffer[i]*(1f-i/(float)transition);
            transition=0;
        }
        public void Open(Song song,bool play=true){
            selected=song;voice=-1;focus=-1;
            if(!song.Person)city=song.index;
            ResetScore(song.feel,play);view=0;
        }
        public void ResetScore(int feel,bool play,int pass=0){
            live=new Performance(bank,new Score(db,selected,feel),hz,voice,city,pass,movement){volume=volume,solo=focus,running=play};
        }
        public void Movement(int m){movement=m;live.style=m;}
        public void Sheet(int v){view=v;page=0;category=selected.Person?0:1;}
        void Update(){
            live.Prepare();
            tint=Mathf.MoveTowards(tint,movement==1?1:0,Time.unscaledDeltaTime*1.6f);
            blue=Mathf.MoveTowards(blue,movement==2?1:0,Time.unscaledDeltaTime*1.6f);
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)Sheet(0);
        }

        void OnGUI(){
            if(live==null)return;
            BeginPage();
            if(view==0)Home();else if(view==1)Shelf();else Settings();
        }
        void Home(){
            var p=live;var q=p.score;
            float artHeight=Math.Min(451,height-329),artTop=artHeight-417;
            for(int i=0;i<3;i++){
                float a=i==0?1:i==1?tint:blue;
                if(a>0)GUI.DrawTexture(Box(0,Math.Min(artTop,0),390,Math.Max(417,artHeight)),evenings[i],ScaleMode.StretchToFill,true,0,new Color(1,1,1,a),0,0);
            }
            float top=Math.Max(0,artTop)*.44f;
            Word("D I S T A N C E",23,top+9,150,39,13,paper);
            if(Chip("曲库",247,top+9,56,37))Sheet(1);
            if(Chip("调音",311,top+9,56,37))Sheet(2);
            float ty=Math.Max(top+52,artTop+61);
            var who=selected.Person?"写给"+selected.who+"    /    "+db.songs[city].who:selected.who+"    /    城市来信";
            Word(who,24,ty,340,26,14,gold);
            Word(selected.title,22,ty+28,344,52,34,paper,0,true);
            string caption=Caption(selected.story);
            Word(caption,25,ty+82,236,58,14,Ink(0x0b1626,.68f),0,true);
            Word(caption,25,ty+81,236,58,14,paper,0,true);
            float h=height-artHeight;
            float track=artHeight+(h-329)*.2f;
            int pass=p.step/16;
            Word(q.Key+"    /    "+q.bpm+" BPM",23,track-8,195,26,12,dim);
            Word(p.solo>=0?"单听 · "+buses[p.solo+1]:q.symbols[p.step/8%4]+"   ·   "+(p.cycle+1).ToString("00")+" 轮",210,track-8,156,26,13,gold,2);
            var part=p.current;
            for(int m=0;m<4;m++){
                float left=22+88*m;
                bool on=pass==m;
                for(int j=0;j<16;j++){
                    int d=part.line[m*16+j]-48;
                    float size=d>0?5+d*2.35f:2;
                    Fill(left+j*4.9f,track+47-size,2.95f,size,
                        !on?Ink(0x788897):d==0?Ink(0x9d8e82):p.step%16>=j?gold:paper,1.3f);
                }
                Word(sections[m],left,track+52,72,22,13,on?gold:dim);
                if(Hit(left-3,track+17,86,60))ResetScore(q.feeling,true,m);
            }
            float feelY=track+88+(h-329)*.17f;
            for(int i=0;i<6;i++){
                bool on=q.feeling==i;
                if(on)Fill(22+i*58,feelY,55,38,picked,16);
                Word(db.feelings[i].name,22+i*58,feelY,55,38,14,on?gold:dim,1);
                if(Hit(22+i*58,feelY-2,56,42)){focus=-1;ResetScore(on&&!selected.Person?-1:i,true);}
            }
            float takeY=feelY+52+(h-329)*.14f;
            Fill(23,takeY,344,45,faint,12);
            for(int m=0;m<3;m++){
                if(movement==m)Fill(26+113*m,takeY+3,112,39,Ink(0x395064),10);
                Word(takes[m],26+113*m,takeY,112,45,15,m==movement?paper:dim,1);
                if(Hit(26+113*m,takeY,112,45))Movement(m);
            }
            float cy=height-78-(h-329)*.24f;
            for(int i=-1;i<=1;i+=2){
                float x=195+i*96;
                Line(x+6*i,cy,-12*i,-9,2,paper);Line(x+6*i,cy,-12*i,9,2,paper);
                Line(x+9*i,cy-10,0,20,2,paper);
                if(Hit(x-31,cy-29,62,58)){
                    var list=selected.Person?db.letters:db.songs;
                    Open(list[(selected.index+i+list.Length)%list.Length]);
                }
            }
            Fill(158,cy-37,74,74,Ink(0xffd69f,.08f),37);
            Fill(163,cy-32,64,64,gold,32);
            if(p.running){Fill(187,cy-10,5,20,night,1.5f);Fill(198,cy-10,5,20,night,1.5f);}
            else for(int i=0;i<21;i++)Fill(189+i,cy-12+i*.55f,1.7f,24-i*1.1f,night,.6f);
            if(Hit(157,cy-38,76,76))p.running=!p.running;
            Word(db.voices[voice<0?selected.voice:voice].name+"    ·    "+db.airs[db.songs[city].air].Split(' ')[0]+"    ·    "+(q.feeling<0?"城市原调":db.feelings[q.feeling].name),
                14,cy+43,362,26,13,dim,1);
        }
        void Header(string title){
            Word(title,22,17,257,50,27,paper,0,true);
            if(Chip("返回",302,24,65,38))Sheet(0);
        }
        void Shelf(){
            Header("远方的来信");
            for(int i=0;i<2;i++)if(Chip(tabs[i]+"   "+(i==0?db.letters.Length:db.songs.Length),22+177*i,87,169,43,category==i)){category=i;page=0;}
            var list=category==0?db.letters:db.songs;
            int rows=8,pages=(list.Length+rows-1)/rows;
            float dy=(height-225)/rows;
            for(int j=0;j<rows&&page*rows+j<list.Length;j++){
                var a=list[page*rows+j];float y=145+j*dy;
                bool on=a.id==selected.id;
                if(on)Fill(17,y,356,dy-3,picked,12);
                else Fill(24,y+dy-2,342,1,faint);
                Word((a.index+1).ToString("00"),28,y,32,dy,13,on?gold:dim);
                Word(a.title,67,y,180,dy,18,on?gold:paper,0,true);
                Word(a.who+"  /  "+db.modes[a.mode].name,222,y,138,dy,12,dim,2);
                if(Hit(19,y,350,dy-2))Open(a);
            }
            if(Chip("上一页",23,height-62,100,43))page=(page+pages-1)%pages;
            Word((page+1)+"   /   "+pages,125,height-62,140,43,14,dim,1);
            if(Chip("下一页",267,height-62,100,43))page=(page+1)%pages;
        }
        void Settings(){
            Header("听见细节");
            float y=81;
            var p=live;var q=p.score;
            Word("主奏乐器",23,y,160,29,14,gold);
            if(Chip("恢复原配",270,y-3,96,34)){voice=-1;focus=-1;ResetScore(selected.feel,true);}
            for(int i=0;i<20;i++){
                bool on=i==(voice<0?selected.voice:voice);
                float left=22+i%4*88,top=y+43+(i/4)*44;
                Fill(left,top,82,39,on?picked:faint,9);
                Word(db.voices[i].name,left,top,82,39,12,on?gold:paper,1);
                if(Hit(left,top,82,39)){voice=i;if(focus>0)focus=0;ResetScore(q.feeling,true);}
            }
            y+=276;
            Word("分层试听",23,y,300,30,14,gold);
            for(int i=0;i<5;i++)if(Chip(buses[i],22+i*70,y+35,65,40,focus==i-1)){
                focus=i-1;
                if(focus==1&&!selected.Person&&selected.style==1&&live.score.feeling<0)ResetScore(0,true);
                live.solo=focus;live.running=true;
            }
            var place=db.songs[city];
            y+=89;
            Word(place.who+"    /    "+db.actions[place.action]+"    /    "+db.airs[place.air],23,y,344,36,13,dim);
            if(selected.Person){
                if(Chip("上一座",23,y+42,86,38))ChangeCity(-1);
                Word("人物所在城市",112,y+42,166,38,13,paper,1);
                if(Chip("下一座",281,y+42,86,38))ChangeCity(1);
            }else Word("在主页再次点选当前心情，可恢复城市原编曲。",23,y+42,344,40,13,dim);
            y+=99;
            Word("音量    "+Mathf.RoundToInt(volume*100)+"%",23,y,140,38,14,gold);
            if(Chip("减小",191,y,85,40))live.volume=volume=Mathf.Max(0,volume-.08f);
            if(Chip("增大",282,y,85,40))live.volume=volume=Mathf.Min(1,volume+.08f);
            Word("点谱面跳到任意一遍，切换奏法时保持当前拍点。",23,y+43,344,45,13,dim);
            if(Chip(p.running?"暂停":"播放",23,height-59,344,43))live.running=!live.running;
        }
        void ChangeCity(int by){
            city=(city+by+db.songs.Length)%db.songs.Length;ResetScore(live.score.feeling,true);
        }
    }
}
