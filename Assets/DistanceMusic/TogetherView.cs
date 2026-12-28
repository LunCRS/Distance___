using UnityEngine;
namespace DistanceMusic {
    public sealed partial class JourneyRoom {
        readonly string[] textures={"接句","分解和弦","留白"};
        readonly string[] help={
            "下一座城轻轻接住句尾，提前唱出自己的开头。",
            "把和弦一颗一颗拨开，填在主旋律的间隙里。",
            "每句只应和四次，让余音多停留一会儿。"
        };
        void Together(){
            Header("隔江相和");
            Word("同向合奏   /   "+(focus?"自动":"已关闭方向聚焦"),24,82,342,35,16,gold);
            Word("相邻不超过 8° 的城市共用节拍。每唱完一句，回应的那座城就接过主奏。",24,120,342,60,14,paper);
            for(int i=0;i<3;i++)if(Chip(textures[i],23+i*117,190,110,43,Texture==i)&&Texture!=i)TextureMode(i);
            Word(help[Texture],24,238,344,56,14,dim);
            Word("伴奏分量    "+Backing+"%",24,302,167,43,15,gold);
            if(Chip("减小",193,302,83,43))Balance(Backing<=6?0:Backing-5);
            if(Chip("增大",283,302,83,43))Balance(Backing+5);
            var group=Active;
            string now=blind?"正在盲听":Solo!=null?"独听中 · "+Solo.city.Name:group!=null?
                group.Leader.city.Name+" 主奏   /   "+group.Answer.city.Name+" 回应   ·   "+group.book.bpm+" BPM":
                choirs.Count>0?"转向相近的城市，听它们应和":"当前没有同向的城市";
            Word(now,24,357,342,49,14,paper);
            if(Chip(!focus?"打开方向聚焦":Solo!=null?"恢复合听":"回到聆听",23,417,344,44,true)){
                focus=true;Isolate(null);Show(Page.Home);
            }
            Word("主页按住「展开」，转动手机或左右拖动。松手时对准一座城可独听，声源随即回到真实方位。",24,469,342,65,13,dim);
            Fill(23,height-160,344,1,faint);
            Word("试一试   ·   从上海听武汉与重庆",24,height-149,342,32,15,gold);
            Word("切换模拟起点和已选城市，保留各城的调音设置。",24,height-115,344,44,13,dim);
            if(Chip("切换到上海试听",23,height-63,344,43))ShanghaiDemo();
        }
        void Fan(float y){
            if(blind)return;
            if(Solo!=null){
                if(Chip("恢复合听",134,y,122,41,true))Isolate(null);
                return;
            }
            if(!CanExpand||!Ready)return;
            var e=Event.current;
            int id=GUIUtility.GetControlID(4271,FocusType.Passive);
            Fill(134,y,122,41,Expanded?gold:Ink(0x0c1926,.76f),18);
            Word(Expanded?"松手选定":"按住展开",134,y,122,41,14,Expanded?night:gold,1);
            if(e.type==EventType.MouseDown&&Box(129,y-3,132,47).Contains(e.mousePosition)){
                GUIUtility.hotControl=id;Expand(true);e.Use();
            }
            if(GUIUtility.hotControl!=id)return;
            if(e.type==EventType.MouseDrag){
                if(!hardware)Simulate(manual+e.delta.x/scale*.48f);
                e.Use();
            }
            if(e.rawType==EventType.MouseUp||e.type==EventType.Ignore){
                GUIUtility.hotControl=0;Expand(false,e.rawType==EventType.MouseUp);
                if(e.type!=EventType.Ignore)e.Use();
            }
        }
        void GroupBars(Ensemble g,float y){
            int step=g.Step,m=step/16,count=g.members.Length;
            string line=g.tracks[0].current.line;
            var next=g.Answer;
            for(int i=0;i<16;i++){
                int d=line[m*16+i]-48;
                float x=23+i*13.2f,h=d>0?4+d*2.7f:2;
                if(i==step%16)Fill(x-2,y+1,11,37,picked,4);
                Fill(x,y+34-h,7,h,i<=step%16?gold:paper,2);
            }
            Word("接下去   "+next.city.Name,231,y,134,35,13,Ink(0xa9e2da),2);
            if(Hit(229,y,143,39)) {Jump(g,m+1);Play(true);return;}
            for(int i=0;i<4;i++){
                float x=23+i*87;
                bool on=i==m/count;
                Word(i==3&&g.Leader.Music.score.reply!=null?"回应":sections[i],x,y+40,77,25,12,on?gold:dim,1);
                Fill(x+4,y+65,69,1.4f,on?gold:faint);
                if(Hit(x,y+37,85,33)){Jump(g,i*count+m%count);Play(true);return;}
            }
        }
    }
}
