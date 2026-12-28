using System;
using System.Linq;
using UnityEngine;
using DistanceMusic;
using DistanceNorth;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        Texture2D halo;
        GUIStyle field;
        static readonly Color white=Ink(0xe5edf3),ash=Ink(0xc3cfda),fog=Ink(0xabbccc),rule=Ink(0xffffff,.13f);
        static readonly string[] names={"妈妈","爸爸","外婆","爷爷","朋友","你"};
        float t=>Time.unscaledTime;
        void Glow(float x,float y,float size,float a){
            if(Event.current.type!=EventType.Repaint)return;
            if(!halo){
                const int d=128;
                halo=new Texture2D(d,d,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[d*d];
                for(int i=0;i<pixels.Length;i++){
                    float r=Vector2.Distance(new Vector2(i%d,i/d),new Vector2(63.5f,63.5f))/64;
                    pixels[i]=new Color32(255,255,255,(byte)(255*Mathf.Pow(Mathf.Max(0,1-r),3)));
                }
                halo.SetPixels32(pixels);halo.Apply(false,true);
            }
            GUI.DrawTexture(Box(x-size,y-size,size*2,size*2),halo,ScaleMode.StretchToFill,true,0,Alpha(page==Page.Far?Accent:localTint,a),0,0);
        }
        void Label(string s,float y,float size=14,Color? c=null,bool title=false,float h=40){
            Word(s,17,y,356,h,size,c??ash,1,title);
        }
        bool InputPressed(float x,float y,float w,float h){
            var ptr=UnityEngine.InputSystem.Pointer.current;
            if(ptr==null||!ptr.press.isPressed)return false;
            var p=ptr.position.ReadValue();return Box(x,y,w,h).Contains(new Vector2(p.x,Screen.height-p.y));
        }
        bool Button(string s,float x,float y,float w,bool active=false,float h=46,int size=14){
            bool down=Event.current.type==EventType.Repaint&&InputPressed(x,y,w,h);
            Fill(x+2,y+2,w-4,h-4,Ink(active?0x8bc4ff:0xb5cae8,down?.32f:active?.20f:.082f),Mathf.Min(15,h/2));
            Word(s,x,y,w,h,size,active?white:ash,1);
            return Hit(x,y,w,h);
        }
        bool Main(string s,float y=-1){
            if(y<0)y=height-98;
            Fill(96,y,198,49,Ink(0xb9dbff,InputPressed(96,y,198,49)?.98f:.87f),24);
            Word(s,96,y,198,49,16,Ink(0x0a1729),1,true);
            return Hit(96,y-4,198,57);
        }
        void Header(string s,bool back=true){
            Label(s,22,15,ash,true);
            if(!back)return;
            Line(39,34,-8,8,1.35f,ash);Line(31,42,8,8,1.35f,ash);
            if(Hit(8,13,63,58))Back();
        }
        string CityName(int id)=>Cities[JourneyCities.Find(id)].Name;
        string HereName=>RealPosition?"当前位置":CityName(diary.origin);
        void OnGUI(){
            BeginPage();
            if(Event.current.type==EventType.Repaint){
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Ink(page==Page.Far?0x030406:0x060709),0,0);
                DrawDepth();
            }
            if(GUIFocusReset){GUI.FocusControl(null);GUIFocusReset=false;}
            switch(page){
                case Page.Listen:case Page.Story:ListenView();break;
                case Page.Name:Typing();break;
                case Page.Place:case Page.Here:Places();break;
                case Page.Cast:CastView();break;
                case Page.Far:FarView();break;
                case Page.Notes:NotesView();break;
                case Page.Spaces:SpacesView();break;
                case Page.Settings:SettingsView();break;
                case Page.SharedCity:Places();break;
                case Page.Peers:PeersView();break;
                case Page.Pair:PairView();break;
                case Page.Connections:ConnectionsView();break;
                case Page.Under:UnderView();break;
                case Page.Restart:
                    Header("手记");
                    Label("重新开始吗",height*.29f,23,white,true);
                    Label("清除本机手记与设置，保留连接身份",height*.29f+54,14);
                    Label("清除后无法恢复",height*.29f+87,13,fog);
                    if(Button("清除并重新开始",95,height-176,200,true,49)){RestartWalk();return;}
                    if(Button("取消",120,height-103,150))Back();
                    break;
                case Page.Forget:
                    Header("灯下");Label("让这盏灯熄灭吗",height*.29f,23,white,true);
                    Label(draft.cityOnly?"这座城也会从手记中消失":"称呼和留下的话也会一起消失",height*.29f+51,13);
                    if(Main("熄灭",height-169)){
                        diary.people.RemoveAt(editing);Save();BuildLights();
                        if(diary.people.Count==0)New();else Go(Page.Notes);
                    }
                    if(Button("留下",120,height-102,150))Back();
                    break;
            }
        }
        void ListenView(){
            bool story=page==Page.Story;
            Header(story?"留一句话":recalled?"谁的声音":"远方",editing>=0||diary.people.Count>0);
            if(story&&prior.line>=0&&Button("不留这句",291,17,90,false,48,13)){ClearLine();return;}
            if(!story&&editing<0&&diary.people.Count==0&&Button("邀请或加入",268,19,112,false,45,13)){Go(Page.Connections);return;}
            bool chosen=selected>=0;
            if(!chosen)Label(story?"轻触一盏，听一听":"戴上耳机",height*.25f,16,ash,true);
            if(chosen&&sample.clip&&draft.line>=0)DrawTrace(draft,choiceTime,sample.clip.length);
            if(chosen&&(editing<0||story))Label(story&&!string.IsNullOrWhiteSpace(prior.name)?"像是这个人会说的话吗？":"有没有让你想起谁？",height*.405f,18,white,true);
            if(story&&chosen)Label(prior.Label,height*.18f,15,fog,true);
            else if(recalled&&chosen)Label(book.actors[draft.actor].label,height*.18f,15,fog,true);
            else if(editing>=0&&chosen)Label(book.actors[draft.actor].label,height*.18f,15,fog,true);
            for(int i=0;i<3;i++){
                var p=Spot(i);bool on=i==selected;
                Source(p,on?.12f:.56f,on||!chosen?1:.52f,on?Mathf.Clamp01((t-choiceTime)/.7f):.84f);
            }
            if(story){
                if(chosen&&Main("留下这句",height-153)){NextSound();return;}
                if(Button("换一组",105,height-83,180))DrawThree();
                return;
            }
            if(chosen&&Main(recalled?"是这个声音":editing<0?"想起了一个人":"换成这一盏",height-153))NextSound();
            if(Button(recalled?"换一组声音":"换一组",105,height-83,180)){
                ClearSample();if(!recalled&&editing<0)NextSet();entered=t;offset=(offset+3)%8;selected=-1;
                if(recalled)Pick(1);
            }
        }
        void CastView(){
            if(!throwing)Header("远方");
            if(!throwing&&!sliding){
                Label(Sensors?"转动手机，或轻触城名":"左右滑动，或轻触城名",height*.111f,16,white,true);
                if(Button("从"+HereName+"出发   ·   更改",77,height-77,236)){OpenHere();return;}
            }
            if(Event.current.type==EventType.Repaint)CityField();
            float y=Mathf.Lerp(palm,water,cast);
            if(!throwing)for(int i=1;i<5;i++)Glow(195,Mathf.Lerp(y,height*.697f,i/5f),3,.33f+.18f*Mathf.Sin(t*4-i));
            Source(new Vector2(195,y),cast,1-.42f*cast,1-.28f*cast);
        }
        void FarView(){
            bool multi=lights.Count>1;
            Label("远方",22,15,ash,true);
            Fill(319,21,43,43,Ink(0xb7d2ff,.105f),22);
            if(stopped){
                Line(336,34,12,8,1.7f,white);Line(336,50,12,-8,1.7f,white);Line(336,34,0,16,1.7f,white);
            }else{Fill(335,35,2,15,ash);Fill(343,35,2,15,ash);}
            if(Hit(310,12,65,60)){
                stopped=!stopped;
                Screen.sleepTimeout=stopped?SleepTimeout.SystemSetting:SleepTimeout.NeverSleep;
            }
            if(solo!=null){
                if(Button("合听",8,18,74))solo=null;
            }else if(multi&&lights.Any(l=>l.s.path.Directional&&Mathf.Abs(Mathf.DeltaAngle(l.s.open,(float)l.s.path.Bearing))>.05f)){
                if(Button(spread?"合拢":"分开",8,18,74))ToggleSpread();
            }
            foreach(var l in lights){
                if(stopped||l.reveal<=0||solo!=null&&solo!=l)continue;
                var p=Point(l);bool front=l==focus;
                float strength=l.s.path.Directional?Mathf.Clamp01(1-Mathf.Abs(l.s.angle)/85f):1;
                float a=front?.53f+.47f*strength:.34f+.35f*strength;
                a*=Mathf.SmoothStep(0,1,l.reveal);
                if(l==sharedLight)Glow(p.x,p.y,66+11*Mathf.Sin(t*2.7f)+50*echoLight,a*(.18f*duetLevel+.63f*echoLight));
                if(l.hearing==Hearing.Wide)Glow(p.x,p.y,98,a*.47f);
                else Source(p,DepthOf(l.s.path.Meters)*(1-l.near),a,l.reveal);
            }
            float top=height*.208f;
            if(stopped)Label("静一会儿",top,21,ash,true);
            else if(solo!=null&&!solo.s.path.Directional){
                Label(solo.lamp.Label,top,19,white);
                Label(Responding(solo)?"轻触回应":"无需转向",height-153,13,ash);
            }else if(focus==null&&guestFront==null&&lights.Count>0&&lights.All(l=>!l.s.path.Directional)){
                Label("从手记选择一盏声音",height-153,13,ash);
            }
            else if(focus!=null&&guestFront==null){
                float f=Mathf.SmoothStep(0,1,focus.reveal);
                if(f>0){
                    Label(focus.lamp.Label,top,19,Alpha(Color.Lerp(Accent,Color.white,.78f),f));
                    
                }
                string tip=Responding(focus)?"轻触回应":spread&&f>.7f?"轻触一盏，单独听":hold!=null&&hold.near>.1f?"松手，让它回去":
                    !diary.learned&&f>.7f&&Age<13?"把光拉近，或轻触它":
                    f<.1f&&Age<5?(Sensors?"慢慢转动，听一听":"左右滑动，听一听"):"";
                if(!diary.manual&&phone.Available&&!Sensors&&t-initTime>2.8f&&Age<12)tip="放平手机，或左右滑动";
                Label(tip,height-153,13,ash);
            }
            if(!stopped){
                if(guestFront!=null?guestFront.found&&trace==guestFront.lamp:focus!=null&&focus.gaze>=ListenTime&&traceOwner==focus.lamp)
                    DrawTrace(trace,traceStart,traceDuration,shortTrace);
                OtherLights();
            }
            if(diary.gps&&!RealPosition&&lights.Any(l=>!l.lamp.byHand))Label(locating?"正在定位":"暂以"+HereName+"为起点",75,12,fog);
            if(!stopped&&!wasFacing&&(lights.Any(l=>Precise(l)&&(solo==null||solo==l))||guest!=null)&&Button("提示",13,height-82,72,false,51,13))AskDirection();
            if(Button("手记",128,height-82,134,false,51,15))Go(Page.Notes);

        }
    }
}
