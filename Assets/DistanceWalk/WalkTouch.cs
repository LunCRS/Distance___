using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using DistanceNorth;
using DistanceMusic;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        bool GUIFocusReset,pressing,throwing,sliding,assist;
        float throwTime,launch,grabYaw,releasedYaw;
        Vector2 down;
        Lamp prior;
        float water=>height*.57f;
        float palm=>height*.796f;
        float delta=>draft.byHand||!aim.Directional?0:NorthModel.Relative(yaw,(float)aim.Bearing);
        static float Across(float deg)=>195+Mathf.Clamp(deg*2.7f,-170,170);
        Vector2 Spot(int n)=>new Vector2(77+118*n,water+(n==0?26:n==1?-7:48));
        Vector2 Point(Light l){
            float y=water+Mathf.Lerp(49,-36,DepthOf(l.s.path.Meters));
            return new Vector2(Across(l.s.angle),Mathf.Lerp(y,palm,l.near));
        }
        void CancelTouch(){
            pressing=sliding=throwing=false;hold=null;cast=0;
        }
        void TouchUpdate(){
            if(throwing){
                float v=Mathf.Clamp01((Time.unscaledTime-throwTime)/.62f);
                cast=Mathf.Lerp(launch,1,1-(1-v)*(1-v));
                if(v>=1)Commit();return;
            }
            if(!pressing)cast=Mathf.MoveTowards(cast,0,Time.unscaledDeltaTime*2.3f);
            if(scale<=0||page!=Page.Far&&page!=Page.Cast&&page!=Page.Listen&&page!=Page.Story)return;
            Pointer ptr=Touchscreen.current!=null&&(Touchscreen.current.primaryTouch.press.isPressed||
                Touchscreen.current.primaryTouch.press.wasReleasedThisFrame)?Touchscreen.current:(Pointer)Mouse.current;
            if(ptr==null)return;
            var v2=ptr.position.ReadValue();
            var p=new Vector2((v2.x-ox)/scale,(Screen.height-v2.y-oy)/scale);
            if(ptr.press.wasPressedThisFrame)Down(p);
            if(pressing&&ptr.press.isPressed)Move(p);
            if(pressing&&ptr.press.wasReleasedThisFrame)Up(p);
        }
        public void Down(Vector2 p){
            if(throwing||p.y<86||p.y>height-83||p.x<0||p.x>390)return;
            pressing=true;sliding=false;down=p;grabYaw=wanted;hold=null;
            if(page==Page.Cast&&Vector2.Distance(p,new Vector2(195,palm))<=54){sliding=true;castingCity=PointedCity();}
            if(page!=Page.Far)return;
            float best=43;
            foreach(var l in lights){
                if(stopped||l.reveal<.8f||l.gaze<ListenTime||solo!=null&&solo!=l)continue;
                float d=Vector2.Distance(p,Point(l));
                if(d>=best)continue;
                best=d;hold=l;
            }
        }
        public void Move(Vector2 p){
            if(!pressing||throwing)return;
            var diff=p-down;
            if(sliding){
                cast=Mathf.Clamp01(-diff.y/(palm-water));return;
            }
            if(hold!=null&&diff.y>6&&diff.y>Mathf.Abs(diff.x)){
                hold.near=Mathf.Clamp01(diff.y/135);
                if(!diary.learned&&hold.near>.45f){diary.learned=true;Save();}
                return;
            }
            if(page!=Page.Listen&&page!=Page.Story&&!Sensors&&Mathf.Abs(diff.x)>9&&Mathf.Abs(diff.x)>Mathf.Abs(diff.y)){
                hold=null;wanted=grabYaw-diff.x*.64f;
            }
        }
        public void Up(Vector2 p){
            if(!pressing)return;
            Move(p);pressing=false;
            bool tap=Vector2.Distance(down,p)<14;
            if((page==Page.Listen||page==Page.Story)&&tap){
                for(int n=0;n<3;n++)if(Vector2.Distance(p,Spot(n))<52){Pick(n);break;}
            }else if(sliding){
                sliding=false;
                if(cast>.53f){
                    RefreshBearings();
                    if(castingCity<0||!has[castingCity])return;
                    draft.place=Cities[castingCity].Id;draft.byHand=false;
                    releasedYaw=Mathf.Repeat(yaw,360);launch=cast;throwTime=Time.unscaledTime;throwing=true;}
            }else if(page==Page.Cast&&tap){
                int i=CityAt(p);
                if(i>=0){pinned=i;pinHeading=yaw;}
            }else if(page==Page.Far){
                if(tap&&hold!=null){
                    if(spread){solo=hold;spread=false;Arrange();}
                    else if(!TryReply(hold))Edit(diary.people.IndexOf(hold.original));
                }else if(hold==null&&down.y-p.y>85&&Mathf.Abs(down.x-p.x)<50)Go(Page.Notes);
            }
            hold=null;
        }
        void OpenHere(){
            hereBack=page;Go(Page.Here);sub=JourneyCities.Find(diary.origin)/20;
        }
        public void Origin(int index){
            pinned=-1;diary.origin=Cities[index].Id;phone.CancelLocation();diary.gps=locating=false;
            Save();BuildLights();Go(hereBack);
        }
        void StartEdit(Page p){
            prior=draft.Copy();Go(p);
            if(p==Page.Name)input=draft.name??"";
            if(p==Page.Listen){selected=-1;offset=Array.IndexOf(order,draft.actor);}
            if(p==Page.Place)sub=draft.byHand?0:JourneyCities.Find(draft.place)/20;
            if(p==Page.Story)DrawThree();
        }
        void NextSound(){
            if(editing>=0){Go(Page.Under);return;}
            input=draft.name??"";Go(Page.Name);
        }
        void NextName(){
            draft.name=input.Trim();
            draft.SetCityMusic(false);
            pinned=-1;
            if(editing<0)draft.byHand=true;
            Go(editing<0?Page.Cast:Page.Under);
        }
        void ReadLine(int index){
            bool first=draft.fromCity&&draft.line<0;
            draft.words="";draft.line=index;
            if(first&&string.IsNullOrWhiteSpace(draft.name))draft.actor=book.Theme(draft).actor;
            draft.SetCityMusic(false);Sample(true);
        }
        void ClearLine(){
            draft=prior.Copy();draft.line=-1;draft.words="";
            draft.SetCityMusic(false);Go(Page.Under);
        }
        void ToggleSpread(){
            solo=null;spread=!spread;Arrange();
        }
        void Back(){
            if(throwing)return;
            if(keyboard!=null){keyboard.active=false;keyboard=null;return;}
            switch(page){
                case Page.Here:Go(hereBack);break;
                case Page.Cast:
                    if(editing>=0){Go(Page.Under);break;}
                    if(draft.byHand){input=draft.name;Go(Page.Name);}
                    else{Go(Page.Place);sub=JourneyCities.Find(draft.place)/20;}
                    break;
                case Page.Pair:pairInput="";Go(Page.Connections);break;
                case Page.Peers:
                    if(pending!=""){pending=pending=="locate"||pending=="region"||pending=="confirm"?"choose":"";pairNote="";return;}
                    Go(personBack);break;
                case Page.SharedCity:Go(Page.Peers);pending="choose";break;
                case Page.Connections:if(diary.people.Count==0)New();else Go(Page.Notes);break;
                case Page.Spaces:Go(Page.Settings);break;
                case Page.Settings:case Page.Restart:Go(Page.Notes);break;
                case Page.Forget:Go(Page.Under);break;
                case Page.Under:Go(editBack);break;
                case Page.Notes:if(lights.Count>0)Go(Page.Far);else if(diary.people.Count==0)New();break;
                case Page.Far:if(spread)ToggleSpread();else if(solo!=null)solo=null;else Go(Page.Notes);break;
                default:
                    if(editing>=0){draft=prior.Copy();Go(Page.Under);}
                    else if(page==Page.Place){draft.byHand=true;Go(Page.Cast);}
                    else if(page==Page.Listen&&recalled){recalled=false;Go(Page.Far);}
                    else if(page==Page.Name&&recalled){Go(Page.Listen);Pick(selected);}
                    else if(page==Page.Name)Go(Page.Listen);
                    else if(diary.people.Count>0)Go(Page.Notes);
                    break;
            }
        }
    }
}
