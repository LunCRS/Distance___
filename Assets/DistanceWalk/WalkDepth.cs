using UnityEngine;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        Material depthMaterial;
        bool depthReady,depthLoaded,wasFacing;
        float lastViewYaw,sideStep,closeLayer,farLayer,breathTime,searchTime,guideTime,guideSide,guideFocus;
        Lamp guideTarget;

        // A log scale keeps regional distances legible beside intercontinental ones.
        static float DepthOf(double meters) =>
            Mathf.Clamp01(Mathf.Log10(Mathf.Max(1f,(float)meters/40000f))/2.6f);

        void ClearGuide(){
            guideTarget=null;searchTime=guideFocus=guideTime=0;
        }
        void AskDirection(){
            if(stopped||page!=Page.Far)return;
            float best=181,angle=0;
            Lamp next=null;
            foreach(var l in lights){
                if(!Precise(l)||solo!=null&&solo!=l||
                    !spread&&solo==null&&l.s.group!=null&&l.s.group.Leader!=l.s)continue;
                if(Mathf.Abs(l.s.angle)>=best)continue;
                angle=l.s.angle;best=Mathf.Abs(angle);next=l.lamp;
            }
            if(guest!=null&&Mathf.Abs(guest.delta)<best){angle=guest.delta;next=guest.lamp;}
            if(next==null)return;
            guideTarget=next;guideSide=Mathf.Sign(angle);guideTime=angle==0?0:1.55f;
        }
        void UpdateDepth(float dt){
            if(page!=Page.Far||!CanHear||Sensors&&phone.Recovering){
                depthReady=wasFacing=false;ClearGuide();return;
            }
            if(!depthReady){
                lastViewYaw=yaw;sideStep=0;closeLayer=.45f;farLayer=.75f;depthReady=true;
            }
            float velocity=Mathf.DeltaAngle(lastViewYaw,yaw)/Mathf.Max(.001f,dt);
            lastViewYaw=yaw;
            float moving=Mathf.InverseLerp(Sensors?4:1,38,Mathf.Abs(velocity));
            // Maximum displacement at the front plane is about 5 design pixels.
            float target=.020f*Mathf.Clamp(velocity/44,-1,1)*moving;
            sideStep=Mathf.Lerp(sideStep,target,1-Mathf.Exp(-6*dt));
            closeLayer=Mathf.Lerp(closeLayer,moving,1-Mathf.Exp(-7*dt));
            farLayer=Mathf.Lerp(farLayer,moving,1-Mathf.Exp(-(moving>farLayer?5:1.45f)*dt));
            breathTime=Mathf.Repeat(breathTime+dt,11);
            bool arrived=Precise(focus)&&focus.gaze>=ListenTime||guestFront!=null&&guestFront.found;
            if(arrived&&!wasFacing)TouchArrival();
            wasFacing=arrived;
            if(arrived||hold!=null){ClearGuide();return;}
            searchTime+=dt;
            if(guideTarget==null&&searchTime>8&&guestFront==null&&(focus==null||focus.gaze<=0))AskDirection();
            if(guideTarget==null)return;
            float delta=999;
            if(guest!=null&&guideTarget==guest.lamp)delta=guest.delta;
            foreach(var l in lights)if(l.lamp==guideTarget)delta=l.s.angle;
            if(delta==999){ClearGuide();return;}
            guideTime=delta*guideSide<=0?0:Mathf.Max(0,guideTime-dt);
            guideFocus=Mathf.Lerp(guideFocus,Mathf.InverseLerp(37,10,Mathf.Abs(delta)),1-Mathf.Exp(-6*dt));
        }
        void DrawDepth(){
            if(Event.current.type!=EventType.Repaint)return;
            if(!depthLoaded){
                var shader=Resources.Load<Shader>("ListeningDepth");
                if(shader&&shader.isSupported)depthMaterial=new Material(shader);
                depthLoaded=true;
            }
            bool listening=page==Page.Far&&depthReady&&!stopped;
            float pulse=listening?Mathf.Sin(Mathf.PI*guideTime/1.55f):0;
            if(depthMaterial){
                float w=Screen.width/scale,h=Screen.height/scale;
                float ambient=page==Page.Listen||page==Page.Story?.32f:page==Page.Cast?.18f:.055f;
                depthMaterial.SetFloat("_AmbientOnly",listening&&EnsureSpace()?1:0);
                depthMaterial.SetVector("_Local",localTint);
                depthMaterial.SetVector("_Away",awayTint);
                depthMaterial.SetVector("_Wash",new Vector4(listening?wash:0,h,(oy+water*scale)/scale,w));
                depthMaterial.SetVector("_Field",new Vector4(Mathf.Repeat(yaw,360)/360,listening?sideStep:0,listening?closeLayer:ambient,listening?.09f+farLayer*.91f:ambient));
                depthMaterial.SetVector("_Scene",new Vector4(Mathf.Sin(breathTime*2*Mathf.PI/11),w,guideSide,pulse));
                depthMaterial.SetFloat("_Focus",listening?guideFocus:0);
                Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,depthMaterial);
            }else Glow(195,water,175,guideFocus*.24f);
            if(listening)RenderSpace();
            if(pulse>.001f){
                float x=195+guideSide*169;
                var ink=Alpha(Color.Lerp(localTint,Color.white,.6f),pulse*.93f);
                Line(x,water,-guideSide*8,-8,1.65f,ink);
                Line(x,water,-guideSide*8,8,1.65f,ink);
            }
        }
        void TouchArrival(){
#if UNITY_ANDROID && !UNITY_EDITOR
            // Use the system view feedback so the device's haptic preference applies.
            try{
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    activity.Call("runOnUiThread",new AndroidJavaRunnable(()=>{
                        try{
                            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                            using(var current=player.GetStatic<AndroidJavaObject>("currentActivity"))
                            using(var window=current.Call<AndroidJavaObject>("getWindow"))
                            using(var view=window.Call<AndroidJavaObject>("getDecorView"))
                                view.Call<bool>("performHapticFeedback",4);
                        }catch(AndroidJavaException){ }
                    }));
            }catch(AndroidJavaException){ }
#endif
        }
    }
}
