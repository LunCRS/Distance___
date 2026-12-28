using System;
using UnityEngine;

namespace DistanceMusic
{
    public sealed partial class JourneyRoom {
        public enum Page { Home,Places,Start,Compass,Letters,Sound,People,Together }
        Page page;
        Station edit;
        int leaf;
        bool reply;
        string notice="";
        readonly string[] winds={"北","东","南","西"};
        public void Show(Page next,Station s=null){
            if(Expanded){GUIUtility.hotControl=0;Expand(false);}
            if(s!=null)edit=s;
            page=next;notice="";leaf=0;
            if(next==Page.People){
                reply=edit.part.reply;
                if(edit.part.letter<0)leaf=Catalog.Find(edit.part.letter).index/8;
            }
        }
        void Back(){
            if(page==Page.People)Show(Page.Sound);
            else if(page==Page.Start)Show(Page.Compass);
            else if(page==Page.Sound||page==Page.Places)Show(Page.Letters);
            else Show(Page.Home);
        }
        string From=>gps?(ready?"本机位置":"等待定位"):Cities[origin].Name;
        string Direction(Station s){
            if(!Ready)return "尚未就绪";
            if(!s.path.Directional)return "误差内 · 居中";
            float n=Mathf.Abs(s.angle);
            return n<.5f?"正前方":n>179.5f?"正后方":(s.angle>0?"右 ":"左 ")+n.ToString("0.0")+"°";
        }
        string Range(Station s)=>!ready?"等待定位":s.path.Meters<1000?s.path.Meters.ToString("0")+" 米":(s.path.Meters/1000).ToString("N0")+" 公里";
        string Status=>!ready?phone.PositionMessage:hardware&&!phone.Valid?phone.Status:!Playing?"戴上耳机，让手机和头一起转动":
            hardware?(phone.TrueNorth?"真北":"磁北")+"  ·  "+phone.Status:"左右滑动刻度，寻找声音";
        void OnGUI(){
            if(Catalog==null||Screen.safeArea.height<1||Screen.safeArea.width<1)return;
            BeginPage();
            switch(page){
                case Page.Home:Home();break;
                case Page.Together:Together();break;
                case Page.Letters:Letters();break;
                case Page.Start:case Page.Places:Picker();break;
                case Page.Compass:Compass();break;
                case Page.Sound:Sound();break;
                case Page.People:People();break;
            }
        }
        void Header(string name){
            Word(name,22,16,258,50,26,paper,0,true);
            if(Chip("返回",299,22,68,40))Back();
        }
        void Hero(float h){
            for(int i=0;i<3;i++){
                float a=i==0?1:i==1?tint:blue;
                if(a>0)GUI.DrawTexture(Box(0,0,390,h),evenings[i],ScaleMode.StretchToFill,true,0,new Color(1,1,1,a),0,0);
            }
            Word("D I S T A N C E",23,13,145,39,13,paper);
            if(Chip("合奏",162,13,63,39,Active!=null&&!blind))Show(Page.Together);
            if(Chip("定位",232,13,62,39))Show(Page.Compass);
            if(Chip("城市  "+stations.Count,301,13,68,39))Show(Page.Places);
            Fan(h-56);
            var s=Front;
            float top=64+(h-345)*.25f;
            bool hide=blind&&Solo==null;
            var song=s?.Song;
            string label=s==null?"从 "+From+" 出发":hide?"正在盲听":From+"   /   "+s.city.Name+"     ·     "+Range(s);
            Word(label,24,top,342,25,14,gold);
            Word(s==null?"远方还很安静":hide?"循声而去":song.title,22,top+25,344,51,33,paper,0,true);
            string words=s==null?"选一座城，听听那里的声音。":hide?"转过身，听一听。":Caption(song.story);
            Word(words,24,top+76,242,58,14,Ink(0x0d1728,.78f),0,true);
            Word(words,24,top+75,242,58,14,paper,0,true);
            if(s!=null&&!hide){
                var guest=s.Music.score.reply;
                string who=song.Person?"写给"+song.who:guest==null?"":guest.who+"的回应";
                Word(who,215,top+29,150,44,14,paper,2,true);
            }
        }
        void Home(){
            float art=Mathf.Min(454,height-356);
            Hero(art);
            var s=Front;
            if(s==null){
                if(Chip("选择远方的城市",72,art+76,246,50,true))Show(Page.Places);
                return;
            }
            float gap=(height-art-356)/4;
            float y=art+gap*.55f;
            bool show=!blind||Solo!=null;
            Word(Expanded?"虚拟方位":hardware?"手机跟随":"手动模拟",23,y,108,29,14,dim);
            Word(blind?"盲听中":Ready?heading.ToString("000.0")+"°":"等待中",125,y,140,29,16,paper,1);
            Word(blind?"":Direction(s),249,y,117,29,14,gold,2);
            if(Hit(15,y-5,105,38)&&!Expanded)Follow(!hardware);
            Ruler(y+35);
            y+=102+gap;
            var p=s.Music;
            Word(show?(Active!=null?"主奏":Solo==null?"合听":"独听")+"   /   "+s.city.Name:"合听",23,y,162,30,14,paper);
            string state=s.part.take>=0?"固定":s.gaze>=1.8f?"凝视":s.gaze>0?"停留":"随朝向";
            Word(blind?"听一听":state+"   ·   "+takes[p.style],189,y,177,30,14,gold,2);
            Fill(23,y+36,344,2,faint,1);
            if(!blind&&s.part.take<0)Fill(23,y+36,344*s.gaze/1.8f,2,gold,1);
            if(show&&Active!=null)GroupBars(Active,y+43);
            else if(show)Bars(s,y+43);
            else Word("方向与乐谱已隐藏",23,y+45,344,52,14,dim,1);
            float cy=y+158+gap;
            if(Chip(blind?"显示方向":"盲听",25,cy-21,95,42,blind))blind=!blind;
            if(Chip("来信与调音",263,cy-21,104,42))Show(Page.Letters);
            Fill(158,cy-37,74,74,Ink(0xffd69f,.09f),37);
            Fill(163,cy-32,64,64,gold,32);
            if(Playing){Fill(187,cy-10,5,20,night,1.5f);Fill(198,cy-10,5,20,night,1.5f);}
            else for(int i=0;i<21;i++)Fill(189+i,cy-12+i*.55f,1.7f,24-i*1.1f,night,.6f);
            if(Hit(157,cy-38,76,76))Play(!Playing);
            Word(!Ready?Status:Expanded?(Mathf.Abs(s.angle)<=10?"松手独听 "+s.city.Name:"对准光点后松手，回到真实方向"):Active!=null&&!blind?textures[Texture]+"   ·   "+Active.book.bpm+" BPM   ·   "+Active.members.Length+" 城合奏":blind?"方向已隐藏，点左侧按钮退出":Status,12,cy+42+gap*.4f,366,33,13,Ready?dim:gold,1);
        }
        void Ruler(float y){
            if(!blind){
                for(int i=0;i<72;i++){
                    float x=195+Mathf.DeltaAngle(heading,i*5)*.95f;
                    float h=i%9==0?17:i%3==0?11:6;
                    Fill(x,y+20-h,1.3f,h,i%9==0?paper:Ink(0xa8c2d8,.5f));
                    if(i%18==0)Word(winds[i/18],x-14,y+24,28,22,12,dim,1);
                }
                foreach(var s in stations){
                    if(!Ready||!s.path.Directional||Solo!=null&&Solo!=s)continue;
                    float x=195+s.angle*.95f;
                    Fill(x-8,y-8,16,16,picked,8);
                    Fill(x-3.5f,y-3.5f,7,7,s==Front?gold:dim,3.5f);
                }
                Fill(194,y+5,2,22,gold,1);
            }else{
                for(int j=0;j<35;j++)Fill(25+j*10,y+18,2,2,dim,1);
            }
            if(hardware)return;
            var e=Event.current;
            int id=GUIUtility.GetControlID(1593,FocusType.Passive);
            if(e.type==EventType.MouseDown&&Box(12,y-6,366,61).Contains(e.mousePosition)){GUIUtility.hotControl=id;e.Use();}
            if(GUIUtility.hotControl!=id)return;
            if(e.type==EventType.MouseDrag){Simulate(manual-e.delta.x/scale/.95f);e.Use();}
            if(e.type==EventType.MouseUp){GUIUtility.hotControl=0;e.Use();}
        }
        void Bars(Station s,float y){
            var p=s.Music;int step=p.step;string line=p.current.line;
            for(int m=0;m<4;m++){
                float x=23+88*m;
                bool on=step/16==m;
                for(int j=0;j<16;j++){
                    int d=line[m*16+j]-48;
                    float size=d>0?5+d*2.4f:2;
                    Fill(x+j*4.9f,y+39-size,2.95f,size,!on?Ink(0x687d8f):d==0?Ink(0x9d8e82):step%16>=j?gold:paper,1.3f);
                }
                Word(m==3&&p.score.reply!=null?"回应":sections[m],x,y+42,70,23,12,on?gold:dim);
                if(Hit(x-3,y+2,86,63)){Arrange(s,m);Play(true);}
            }
        }
        void Letters(){
            Header("远方的来信");
            if(Chip("选择城市   "+stations.Count+" / 5",23,85,181,43,true))Show(Page.Places);
            if(Chip("起点 · "+From,211,85,156,43))Show(Page.Compass);
            float dy=Mathf.Min(126,(height-205)/5);
            for(int i=0;i<stations.Count;i++){
                var s=stations[i];float y=145+dy*i;
                bool on=Solo==s;
                if(on||Front==s&&!blind)Fill(16,y,358,dy-4,on?picked:faint,13);
                else Fill(24,y+dy-3,342,1,faint);
                Word(s.city.Name,26,y+5,101,33,19,paper,0,true);
                Word(s.Song.title+(s.Song.Person?"  ·  "+s.Song.who:s.part.reply?"  ·  "+s.Music.score.reply.who+"回应":""),125,y+5,236,33,14,gold,2);
                Word(blind?"方向已隐藏":Range(s)+"   "+Direction(s),26,y+38,182,42,13,dim);
                if(Chip(on?"合听":"独听",213,y+40,61,40,on))Isolate(on?null:s);
                if(Chip("调音",281,y+40,80,40))Show(Page.Sound,s);
                if(!hardware&&!blind&&ready&&s.path.Directional&&Hit(22,y+2,182,78)){
                    Simulate((float)s.path.Bearing);Isolate(s);Show(Page.Home);
                }
            }
            if(stations.Count==0)Word("还没有选择城市。",24,178,330,43,16,dim);
            else if(stations.Count<5&&!hardware&&!blind&&ready)
                Word("点城市名，模拟转向并独听。",25,153+dy*stations.Count,342,32,13,dim);
            if(Chip("回到聆听",23,height-57,344,42))Show(Page.Home);
        }
        void Picker(){
            bool start=page==Page.Start;
            Header(start?"选择模拟起点":"选择城市");
            Word(start?"选一座城市作为你所在的位置":notice!=""?notice:"已选 "+stations.Count+" / 5    ·    再点一次取消",23,76,344,33,14,gold);
            float dy=Math.Min(59,(height-202)/((Cities.Length+3)/4));
            for(int i=0;i<Cities.Length;i++){
                bool on=start?!gps&&origin==i:Find(i)!=null;
                if(Chip(Cities[i].Name,22+88*(i%4),122+dy*(i/4),82,dy-6,on)){
                    if(start){Origin(i);Show(Page.Compass);return;}
                    Toggle(i);
                }
            }
            if(Chip(start?"确认起点":"完成选择",23,height-65,344,45,true))Show(start?Page.Compass:Page.Letters);
        }
        void Compass(){
            Header("从哪里听");
            float y=79;
            Word("起点    /    "+From,23,y,344,28,15,gold);
            if(Chip(phone.Locating?"定位中…":gps?"重新定位":"本机定位",23,y+38,168,43,gps))Locate();
            if(Chip("模拟起点",199,y+38,168,43,!gps))Show(Page.Start);
            Word(gps?phone.PositionMessage:"仅在前台定位，真实坐标不保存。",23,y+86,344,38,13,dim);
            y+=138;
            Word("朝向    /    "+(blind?"盲听中":heading.ToString("000.0")+"°"),23,y,344,30,15,gold);
            if(Chip("手动模拟",23,y+39,168,42,!hardware))Follow(false);
            if(Chip("手机跟随",199,y+39,168,42,hardware))Follow(true);
            y+=95;
            if(hardware){
                if(Chip("校正真北",23,y,168,40))phone.RequestFix();
                if(Chip(reverse?"充电口朝前":"上沿朝前",199,y,168,40,reverse)){reverse=!reverse;Remember();}
                Word((phone.TrueNorth?"真北":"磁北")+"   ·   "+phone.Status,23,y+43,344,30,13,paper);
                Word(phone.Fix,23,y+74,344,30,13,dim);
                Word("平滑  "+smoothing+" ms",23,y+107,154,36,13,gold);
                for(int i=0;i<3;i++){
                    int v=i==0?0:i==1?22:50;
                    if(Chip(v.ToString(),163+70*i,y+106,64,37,smoothing==v))smoothing=v;
                }
            }else{
                for(int i=0;i<4;i++)if(Chip(winds[i],23+88*i,y,80,42))Simulate(i*90);
                Word("在主页左右滑动刻度，模拟转身。",23,y+46,344,33,14,paper);
                Word("切换到手机跟随后，请水平握持，手机上沿指向正前方。",23,y+80,344,55,13,dim);
            }
            y+=161;
            if(Chip("双耳定位   "+(binaural?"开":"关"),23,y,168,42,binaural))Binaural(!binaural);
            if(Chip("方向聚焦   "+(focus?"开":"关"),199,y,168,42,focus)){focus=!focus;Choose();}
            Volume(y+59);
            Word("城市坐标来自 GeoNames  ·  只在本机计算",23,y+105,344,36,12,dim);
            if(Chip("回到聆听",23,height-58,344,42,true))Show(Page.Home);
        }
        void Volume(float y){
            Word("总音量    "+Mathf.RoundToInt(volume*100)+"%",23,y,150,39,14,gold);
            if(Chip("减小",187,y,86,40)){volume=Mathf.Max(0,volume-.08f);Remember();}
            if(Chip("增大",281,y,86,40)){volume=Mathf.Min(1,volume+.08f);Remember();}
        }
        void Sound(){
            var s=edit;var a=s.part;var p=s.Music;
            Header(s.city.Name+"的声音");
            float extra=(height-703)/6;
            float y=76;
            string title=a.reply?p.score.reply.who+"回应  ·  "+p.score.reply.title:(s.Song.Person?"写给"+s.Song.who:"城市原曲")+"  ·  "+s.Song.title;
            if(Chip(title,23,y,230,42,true))Show(Page.People);
            if(Chip("换来信",261,y,106,42))Show(Page.People);
            y+=58+extra;
            Word("心情    /    "+p.score.Key+"   ·   "+p.score.bpm+" BPM",23,y,242,25,13,gold);
            if(Chip("恢复原配",274,y-5,93,33)){a.voice=a.feel=a.take=s.bus=-1;Arrange(s);}
            for(int i=0;i<6;i++){
                bool on=p.score.feeling==i;
                if(Chip(Catalog.feelings[i].name,22+i*58,y+34,54,37,on)){
                    a.feel=on?-1:i;s.bus=-1;Arrange(s);
                }
            }
            y+=86+extra;
            for(int i=-1;i<3;i++)
                if(Chip(i<0?"随朝向":takes[i],23+(i+1)*88,y,80,39,a.take==i)){a.take=i;Remember();}
            y+=50+extra;
            Word("主奏    /    "+Catalog.actions[s.local.action]+"  ·  "+Catalog.airs[s.local.air],23,y,344,32,13,gold);
            for(int i=0;i<Catalog.voices.Length;i++){
                float x=22+i%4*88,top=y+36+(i/4)*40;
                bool on=(a.voice<0?s.Song.voice:a.voice)==i;
                Fill(x,top,82,36,on?picked:faint,9);
                Word(Catalog.voices[i].name,x,top,82,36,12,on?gold:paper,1);
                if(Hit(x,top,82,36)){a.voice=i;if(s.bus>0)s.bus=0;Arrange(s);}
            }
            y+=244+extra;
            for(int i=-1;i<4;i++)if(Chip(buses[i+1],23+(i+1)*70,y,64,39,s.bus==i)){
                s.bus=i;
                if(i==1&&!s.Song.Person&&s.Song.style==1&&s.Music.score.feeling<0){a.feel=0;Arrange(s);}
                if(i>=0)Isolate(s);
                Play(true);
            }
            Volume(y+51+extra);
            y=height-65;
            if(Chip(Solo==s?"恢复合听":"独听此城",23,y,117,44,Solo==s))Isolate(Solo==s?null:s);
            if(Chip(Playing?"暂停":"播放",147,y,84,44))Play(!Playing);
            if(Chip("回到聆听",238,y,129,44,true))Show(Page.Home);
        }
        void People(){
            Header("写给谁");
            if(Chip("城市原曲    /    "+edit.local.title,23,75,344,40,edit.part.letter==0)){
                Dedicate(edit,0);Show(Page.Sound);return;
            }
            if(Chip("人物主奏",23,124,168,40,!reply))reply=false;
            if(Chip("第四遍回应",199,124,168,40,reply))reply=true;
            Word(reply?"前三遍听城市，第四遍由人物起句，城市即兴收尾。":"用人物的旋律，配上这座城的伴奏与环境声。",23,168,344,36,13,dim);
            float dy=Mathf.Min(79,(height-278)/8);
            for(int i=0;i<8;i++){
                var a=Catalog.letters[leaf*8+i];float y=202+i*dy;
                bool on=a.id==edit.part.letter&&edit.part.reply==reply;
                if(on)Fill(17,y,356,dy-3,picked,12);
                else Fill(24,y+dy-2,342,1,faint);
                Word(a.who,26,y,103,dy,14,on?gold:dim);
                Word(a.title,128,y,168,dy,18,paper,0,true);
                Word(Catalog.feelings[a.feel].name,291,y,71,dy,13,gold,2);
                if(Hit(19,y,350,dy-2)){Dedicate(edit,a.id,reply);Show(Page.Sound);return;}
            }
            if(Chip("上一页",23,height-62,100,43))leaf=(leaf+2)%3;
            Word((leaf+1)+"   /   3",125,height-62,140,43,14,dim,1);
            if(Chip("下一页",267,height-62,100,43))leaf=(leaf+1)%3;
        }
    }
}
