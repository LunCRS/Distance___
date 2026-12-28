using System;
using System.Linq;
using UnityEngine;
using DistanceMusic;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        void Typing(){
            int max=8;
            Header("灯下");
            float y=height*.20f;
            Label("你怎么称呼这个人",y-34,22,white,true);
            float fy=y+81;
            if(TouchScreenKeyboard.isSupported){
                if(Hit(33,fy-4,324,66)&&keyboard==null)
                    keyboard=TouchScreenKeyboard.Open(input,TouchScreenKeyboardType.Default,false,false,false,false,"",max);
                Label(input,fy,19,white,false,56);
            }else{
                field??=new GUIStyle{font=body,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip};
                field.fontSize=Mathf.RoundToInt(19*scale);field.normal.textColor=field.focused.textColor=white;
                GUI.SetNextControlName("writing");
                input=GUI.TextField(Box(31,fy,328,56),input,max,field);
            }
            if(input.Length==0&&GUI.GetNameOfFocusedControl()!="writing")Label("轻触写下称呼",fy,15,fog,false,56);
            Fill(48,fy+57,294,1,rule);
            for(int i=0;i<6;i++){
                if(Button(names[i],50+i%3*100,fy+88+i/3*56,90,input==names[i])){
                    input=names[i];if(keyboard!=null)keyboard.text=input;
                }
            }
            if(Main(input.Trim().Length==0?"先不写":editing<0?"继续":"好"))NextName();
        }
        public void SelectPlace(int j){
            if(editing<0){Place(j);return;}
            draft.byHand=false;draft.unplaced=false;draft.place=Cities[j].Id;Go(Page.Under);
        }
        void Places(){
            bool here=page==Page.Here,shared=page==Page.SharedCity;
            Header(shared?"固定城市":here?"起点":"灯下");
            if(page!=Page.SharedCity&&page!=Page.Here&&page!=Page.Place)return;
            float y=height*.177f;
            Label(shared?"选择一座分享的城市":here?"你在哪里":"那个人在哪里",y-35,23,white,true);
            Label(here?phone.PositionState<0?phone.PositionMessage:locating?"正在定位，请稍候":RealPosition?"已使用当前位置":"手选一座城，或使用定位":
                "选一个相近的地方就好",y+12,13);
            float step=(height-y-268)/5;
            for(int i=0;i<20;i++){
                int j=i+sub*20;var city=Cities[j];
                bool on=shared?city.Id==FindPeer(targetLink)?.mine:here?city.Id==diary.origin&&!RealPosition:editing>=0&&!draft.byHand&&city.Id==draft.place;
                if(Button(city.Name,19+i%4*89,y+76+i/4*step,85,on,Mathf.Min(54,step-2),14)){
                    if(shared){ChooseCity(city.Id,false);}
                    else if(here)Origin(j);else SelectPlace(j);
                    return;
                }
            }
            if(shared){
                if(Button(sub==0?"下一页":"上一页",107,height-177,163))sub=1-sub;
                return;
            }
            if(!here&&editing>=0&&!draft.hidden&&Button("沿用当前方向",16,height-177,158)){
                draft.byHand=true;draft.unplaced=false;draft.bearing=Mathf.Repeat(yaw,360);Go(Page.Under);return;
            }
            if(Button(sub==0?"下一页":"上一页",!here&&editing>=0?205:107,height-177,163))sub=1-sub;
            if(here){
                if(Main(RealPosition?(phone.PositionAge>120?"刷新当前位置":"就在这里"):locating?"正在定位":"使用当前位置")){
                    if(RealPosition&&phone.PositionAge<=120)Go(hereBack);else if(!locating){phone.Locate();locating=true;}
                }
            }else if(Button("我在"+HereName+"   ·   更改",58,height-97,274,true,48))OpenHere();
        }
        bool Row(string label,string value,float y){
            if(InputPressed(25,y,340,56))Fill(25,y,340,56,Ink(0x9abff9,.1f),12);
            Fill(28,y+55,334,1,rule);
            Word(label,31,y,139,56,15,white);
            Word(value,158,y,175,56,13,ash,2);
            Line(348,y+24,4,4,1,fog);Line(348,y+32,4,-4,1,fog);
            return Hit(25,y,340,56);
        }
        void Heading(string title,string subtitle){
            Word(title,28,85,337,47,26,white,0,true);
            Word(subtitle,29,133,335,33,13,fog);
        }
        void SmallSound(float x,float y,bool muted){
            var c=muted?fog:Ink(0xccdfff);
            Fill(x-10,y-3,4,6,c,1);
            Line(x-6,y-3,6,-5,1.3f,c);Line(x,y-8,0,16,1.3f,c);Line(x,y+8,-6,-5,1.3f,c);
            if(muted){Line(x+4,y-3,7,6,1.35f,c);Line(x+4,y+3,7,-6,1.35f,c);}
            else for(int i=1;i<=2;i++){
                Line(x+3*i,y-3*i,i*1.6f,3*i,1.25f,c);Line(x+3*i,y+3*i,i*1.6f,-3*i,1.25f,c);
            }
        }
        void NotesView(){
            Header("",lights.Count>0||diary.people.Count==0);
            if(page!=Page.Notes)return;
            Fill(318,21,44,44,Ink(0xa6c9ff,.135f),22);
            Line(331,43,18,0,1.7f,white);Line(340,34,0,18,1.7f,white);
            if(Hit(305,11,72,64)){Go(Page.Connections);return;}
            var extras=diary.contacts.Where(c=>!diary.people.Exists(l=>l.linkId==c.id)).ToArray();
            Heading("手记",syncError?"连接未更新，区域方向已暂停":"留在这里的人与声音");
            float step=Mathf.Min(73,(height-353)/5);
            for(int i=0;i<diary.people.Count;i++){
                var l=diary.people[i];float y=180+step*i;
                var c=diary.contacts.Find(x=>x.id==l.linkId);
                var peer=FindPeer(l.linkId);
                string from=c!=null?FromPeer(peer)+"  ·  已连接":
                    (l.unplaced?"未设地方":l.byHand?"记住的方向":CityName(l.place))+"  ·  自己留下";
                if(c!=null&&c.withdraw)from="撤回待确认 · 联网后重试";
                if(!l.hidden)Glow(42,y+step/2,17,.75f);
                Fill(39,y+step/2-3,6,6,l.hidden?fog:white,3);
                Word(c==null?l.Label:ContactName(c),66,y+step/2-24,212,27,17,l.hidden?fog:white);
                Word(from,66,y+step/2+3,221,22,12,fog);
                Line(285,y+step/2-5,5,5,1,ash);Line(285,y+step/2+5,5,-5,1,ash);
                Fill(30,y+step-1,330,1,rule);
                if(Hit(22,y,278,step)){
                    if(c==null)Edit(i);else OpenPerson(l.linkId);return;
                }
                if(InputPressed(307,y,60,step))Fill(312,y+step/2-21,42,42,rule,21);
                SmallSound(333,y+step/2,l.hidden);
                if(Hit(307,y,60,step)){l.hidden=!l.hidden;Save();BuildLights();return;}
            }
            if(diary.people.Count==0)Label("轻触右上角加号，留一盏声音",height*.39f,16,ash);
            if(extras.Length>0&&Row("其他联系人",extras.Length+" 人",height-173)){Go(Page.Connections);return;}
            if(extras.Length==0&&lights.Count==0&&diary.people.Count>0)Label("轻触右侧扬声器，重新点亮",height-169,13,fog);
            if(Row("我的位置与设置",HereName,height-105))Go(Page.Settings);
        }
        void SettingsView(){
            Header("设置");if(page!=Page.Settings)return;
            Heading("从这里听","聆听起点和分享给朋友的位置分别设置");
            if(Row("我的位置",HereName,185)){OpenHere();return;}
            if(Application.platform==RuntimePlatform.Android){
                if(Row("转向方式",diary.manual?"手指滑动":"跟随手机",242)){
                    diary.manual=!diary.manual;wanted=yaw;Follow();Save();
                }
            }else{Word("转向方式",31,242,135,56,15,white);Word("左右拖动或方向键",150,242,193,56,13,ash,2);Fill(28,297,334,1,rule);}
            if(Row("聆听空间",SpaceNames[currentSpace],299)){Go(Page.Spaces);return;}
            if(Row("偶遇远声",diary.quiet?"已关闭":"已开启",356)){diary.quiet=!diary.quiet;Save();}
            Label("开启后，未满五盏时会偶尔听到远方的声音",424,12,fog);
            if(Button("重新开始",118,height-112,154,false,47,14))Go(Page.Restart);
        }
        void UnderView(){
            Header("灯下");if(page!=Page.Under)return;
            float y=height*.185f;
            Source(new Vector2(195,y),.4f,1,1);
            float top=y+61;
            if(draft.cityOnly){
                Label(draft.Label,top,24,white,true);
                Label(library.Find(draft.place).title,top+42,15,fog);
                if(draft.HasMemory){
                    if(Row("重新听见",string.IsNullOrWhiteSpace(draft.name)?"那句话":draft.name,top+108)){
                        draft.SetCityMusic(false);return;
                    }
                }else{
                    if(Row("添一个人","写下称呼",top+94)){StartEdit(Page.Name);return;}
                    if(Row("留一句话","听三句话",top+151)){StartEdit(Page.Story);return;}
                }
            }else{
                if(Row("称呼",draft.Label,top)){StartEdit(Page.Name);return;}
                if(Row("声音",book.actors[draft.actor].label,top+57)){StartEdit(Page.Listen);return;}
                if(Row(string.IsNullOrEmpty(draft.linkId)?"地方":"原始地方",draft.unplaced?"未设地方":draft.byHand?"只记方向":CityName(draft.place),top+114)){StartEdit(Page.Place);return;}
                string w=book.Text(draft);
                if(Row("一句话",draft.line<0?"留一句话":w.Length>12?w.Substring(0,11)+"…":w,top+171)){
                    StartEdit(Page.Story);return;
                }
                if(draft.fromCity&&!draft.byHand&&Button("只听城市原曲",115,top+235,160,false,42,13)){
                    draft.SetCityMusic(true);return;
                }
            }
            if(!draft.hidden&&lights.Count>1&&draft.place==diary.people[editing].place&&draft.byHand==diary.people[editing].byHand&&Button("只听这一盏",23,height-179,158)){
                diary.people[editing]=draft.Copy();Save();BuildLights();
                solo=lights.Find(l=>l.original==diary.people[editing]);
                if(solo!=null&&(diary.manual||Application.platform!=RuntimePlatform.Android))wanted=solo.s.bearing;
                stopped=false;Go(Page.Far);return;
            }
            if(Button("熄灭这盏灯",!draft.hidden&&lights.Count>1?202:110,height-180,170))Go(Page.Forget);
            bool sameCity=draft.cityOnly&&diary.people[editing].cityOnly&&
                draft.place==diary.people[editing].place&&draft.name==diary.people[editing].name&&
                draft.line==diary.people[editing].line&&draft.words==diary.people[editing].words&&
                draft.actor==diary.people[editing].actor;
            if(Main(sameCity?"返回":"记下")){
                if(sameCity)Back();
                else SaveEdit();
            }
        }
        public void SaveEdit(){
                diary.people[editing]=draft.Copy();BuildLights();Save();Go(draft.hidden?Page.Notes:Page.Far);
        }
    }
}
