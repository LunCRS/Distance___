using System;
using UnityEngine;

namespace DistanceMusic
{
    public abstract class RoomCanvas : MonoBehaviour {
        public TextAsset repertoire,pcm;
        public Texture2D[] evenings;
        public Font body,serif;
        protected readonly string[] takes={"轻柔","热烈","碎片"};
        protected readonly string[] sections={"原句","再听","回响","即兴"};
        protected readonly string[] buses={"合听","旋律","和声","方位","环境"};
        protected static Color Ink(int rgb,float alpha=1)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,alpha);
        protected static readonly Color paper=Ink(0xfff3e0),dim=Ink(0xcbd8e1),gold=Ink(0xf4cb99),night=Ink(0x0d1926),
            faint=Ink(0xe0edff,.085f),picked=Ink(0xf5c990,.17f);
        protected GUIStyle type;
        protected float scale,ox,oy,height;
        protected Rect Box(float x,float y,float w,float h)=>new Rect(ox+x*scale,oy+y*scale,w*scale,h*scale);
        protected void Fill(float x,float y,float w,float h,Color c,float radius=0){
            if(Event.current.type==EventType.Repaint)
                GUI.DrawTexture(Box(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius*scale);
        }
        protected void Word(string str,float x,float y,float w,float h,float size,Color c,int align=0,bool title=false,Font overrideFont=null){
            if(Event.current.type!=EventType.Repaint)return;
            type.font=overrideFont ? overrideFont : (title ? serif : body);type.fontSize=Mathf.RoundToInt(size*scale);
            type.normal.textColor=c;
            type.alignment=align==1?TextAnchor.MiddleCenter:align==2?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            GUI.Label(Box(x,y,w,h),str,type);
        }
        protected bool Hit(float x,float y,float w,float h)=>GUI.Button(Box(x,y,w,h),GUIContent.none,GUIStyle.none);
        protected bool Chip(string label,float x,float y,float w,float h,bool on=false){
            Fill(x,y,w,h,on?picked:faint,11);
            Word(label,x,y,w,h,14,on?gold:paper,1);
            return Hit(x,y,w,h);
        }
        protected void Line(float x,float y,float dx,float dy,float thick,Color c){
            if(Event.current.type!=EventType.Repaint)return;
            var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dy,dx)*Mathf.Rad2Deg,Box(x,y,0,0).position);
            Fill(x,y-thick*.5f,Mathf.Sqrt(dx*dx+dy*dy),thick,c,thick*.5f);
            GUI.matrix=old;
        }
        protected static string Caption(string text){
            int cut=-1,mid=text.Length/2;
            for(int i=1;i<text.Length-1;i++)
                if("。，？！".IndexOf(text[i])>=0&&Math.Abs(i+1-mid)<Math.Abs(cut-mid))cut=i+1;
            return cut>0&&cut<=16&&text.Length-cut<=16?text.Insert(cut,"\n"):text;
        }
        protected void BeginPage(){
            type??=new GUIStyle{wordWrap=true,clipping=TextClipping.Clip};
            var safe=Screen.safeArea;
            scale=Mathf.Min(safe.width/390f,safe.height/703f);
            height=Mathf.Min(925,safe.height/scale);
            ox=safe.center.x-195*scale;oy=Screen.height-safe.center.y-height*scale/2;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,night,0,0);
        }
    }
}
