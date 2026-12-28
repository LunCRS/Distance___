using UnityEngine;
using System;
using System.Collections.Generic;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        // IDs are persisted as 1..8. Zero means no preference on an older diary.
        static readonly string[] SpaceNames={"微尘","绢流","折光","光晕","薄纱","双层","光环","浅滩"};
        const int AllSpaces=255;
        const float FocusDelay=.45f,FocusIn=3.2f,FocusOut=1.1f,BlendDuration=6f;
        readonly System.Random scenery=new System.Random(Guid.NewGuid().GetHashCode());
        int currentSpace,outgoing=-1,remaining;
        float spaceAge,blend,spaceTime,resonance,sourceAngle,sourceY;
        bool leftListening;
        Lamp resonanceSource;
        Mesh points,facets,threads,veil;
        Material spaceMaterial;
        bool spaceLoaded;
        bool EnabledSpace(int n)=>n>=0&&n<SpaceNames.Length&&(diary.spaceMask&(1<<n))!=0;

        void BeginSpaces(){
            diary.spaceMask&=AllSpaces;
            if(diary.spaceMask==0)diary.spaceMask=AllSpaces;
            if(!EnabledSpace(diary.spaceLock-1))diary.spaceLock=0;
            int last=diary.spaceLast-1;
            currentSpace=EnabledSpace(last)?last:0;
            remaining=0;leftListening=false;
            int first=diary.spaceLock>0?diary.spaceLock-1:(last<0&&EnabledSpace(0)?0:NextSpace());
            SelectSpace(first,false);
            spaceTime=(float)scenery.NextDouble()*60;
        }
        int NextSpace(){
            int choices=diary.spaceMask&~(1<<currentSpace);
            if(choices==0)return currentSpace;
            remaining&=choices;
            if(remaining==0)remaining=choices;
            int count=0,next=currentSpace;
            for(int i=0;i<SpaceNames.Length;i++)
                if((remaining&(1<<i))!=0&&scenery.Next(++count)==0)next=i;
            remaining&=~(1<<next);
            return next;
        }
        void SelectSpace(int next,bool fade){
            outgoing=fade&&next!=currentSpace?currentSpace:-1;
            blend=outgoing<0?1:0;spaceAge=0;
            currentSpace=next;
        }
        void ChangeSpacePage(Page from,Page to){
            if(from==Page.Far&&to!=Page.Far){
                leftListening=true;resonance=0;resonanceSource=null;
                outgoing=-1;blend=1;
            }
            if(to!=Page.Far||from==Page.Far)return;
            if(diary.spaceLock!=0)SelectSpace(diary.spaceLock-1,false);
            else if(leftListening&&spaceAge>=60)SelectSpace(NextSpace(),false);
            leftListening=false;
            RememberSpace();
        }
        void RememberSpace(){
            if(diary.spaceLast==currentSpace+1)return;
            diary.spaceLast=currentSpace+1;Save();
        }
        void UpdateSpace(float dt){
            if(page!=Page.Far||!CanHear||!depthReady){
                resonance=0;resonanceSource=null;return;
            }
            spaceTime+=dt;spaceAge+=dt;
            Lamp source=null;
            float angle=0,level=0;
            if(guestFront!=null){
                if(guestFront.gaze>=FocusDelay){
                    source=guestFront.lamp;angle=guestFront.delta;
                    level=Mathf.Lerp(49,-36,guestFront.depth);
                }
            }else if(Precise(focus)){
                bool keep=resonanceSource==focus.lamp&&Mathf.Abs(focus.s.angle)<=DistanceMusic.SoundBearings.Aperture(focus.s.near)+2;
                if(focus.gaze>=FocusDelay||keep){
                    source=focus.lamp;angle=focus.s.angle;
                    level=Point(focus).y-water;
                }
            }
            if(source!=null&&(resonanceSource==null||resonanceSource==source)){
                resonanceSource=source;sourceAngle=angle;sourceY=level;
                resonance=Mathf.MoveTowards(resonance,1,dt/FocusIn);
            }else{
                resonance=Mathf.MoveTowards(resonance,0,dt/(source==null?FocusOut:.55f));
                if(resonance==0)resonanceSource=null;
            }
            if(outgoing>=0){
                blend=Mathf.MoveTowards(blend,1,dt/BlendDuration);
                if(blend>=1)outgoing=-1;
            }else if(diary.driftSpaces&&diary.spaceLock==0&&spaceAge>=240&&resonance<=0&&
                     guestFront==null&&hold==null&&!pressing&&guideTime<=0&&(focus==null||focus.gaze<=0)){
                SelectSpace(NextSpace(),true);RememberSpace();
            }
        }
        void ToggleSpace(int n){
            if(EnabledSpace(n)&&diary.spaceMask==(1<<n))return;
            diary.spaceMask^=1<<n;
            remaining=0;
            if(!EnabledSpace(diary.spaceLock-1))diary.spaceLock=0;
            if(!EnabledSpace(currentSpace))SelectSpace(NextSpace(),false);
            Save();
        }
        void LockSpace(int n){
            diary.spaceMask|=1<<n;
            diary.spaceLock=diary.spaceLock==n+1?0:n+1;
            SelectSpace(n,false);Save();
        }
        void SpacesView(){
            Header("空间设置");
            bool pin=diary.spaceLock>0;
            float y=height*.135f;
            Label(pin?"已锁定 · "+SpaceNames[currentSpace]:"当前 · "+SpaceNames[currentSpace],y,19,white,true);
            Label("点名称锁定或取消，右侧开关决定是否参与轮换",y+37,13,fog);
            float step=Mathf.Min(59,(height-y-285)/8);
            for(int i=0;i<SpaceNames.Length;i++){
                float top=y+84+i*step;
                bool on=EnabledSpace(i),locked=diary.spaceLock==i+1;
                if(locked||InputPressed(28,top,234,step))Fill(28,top,232,step-1,Ink(0xa6c9ff,.09f),11);
                Fill(39,top+step/2-3,6,6,on?white:rule,3);
                Word(SpaceNames[i],60,top,108,step,16,on?white:fog);
                Word(locked?"已锁定":i==currentSpace?"当前":"",160,top,87,step,13,ash,2);
                if(Hit(28,top,232,step)){LockSpace(i);return;}
                bool last=on&&diary.spaceMask==(1<<i);
                Fill(304,top+step/2-11,42,22,last?rule:on?Ink(0xa9d0ff):Ink(0x374151),11);
                Fill(on?326:308,top+step/2-8,16,16,on&&!last?Ink(0x182535):white,8);
                if(Hit(272,top,95,step)){ToggleSpace(i);return;}
            }
            if(pin)Label("取消锁定后可选择轮换方式",height-179,14,ash);
            else if(Row("轮换",diary.driftSpaces?"聆听中也渐变":"离开后悄悄换",height-185)){
                diary.driftSpaces=!diary.driftSpaces;Save();
            }
            Label(pin?"锁定时只显示这一种空间":diary.driftSpaces?"约四分钟后等待空闲，再用六秒渐变":"重新打开时，或听满一分钟再从手记返回时换景",height-125,12,fog);
            if(Button("完成",126,height-75,138,false,46,14))Go(Page.Settings);
        }

        // Stable world-space seeds. The vertex shader projects the same particles
        // in either state. No mesh updates, per-particle game objects or readbacks.
        Mesh MakeField(int count,int steps){
            var v=new List<Vector3>();var uv=new List<Vector2>();var rnd=new List<Vector3>();var indices=new List<int>();
            float R()=>(float)scenery.NextDouble();
            for(int i=0;i<count;i++){
                Vector3 seed=steps==1?new Vector3(R(),R(),(R()+R()+R()-1.5f)):new Vector3(i%48/47f,i/48,R());
                var extra=new Vector3(R(),R(),R());
                for(int j=0;j<=steps;j++){
                    int k=v.Count;
                    for(int e=-1;e<=1;e+=2){
                        v.Add(seed);rnd.Add(extra);uv.Add(new Vector2(2f*j/steps-1,e));
                    }
                    if(j==0)continue;
                    indices.Add(k-2);indices.Add(k);indices.Add(k+1);
                    indices.Add(k-2);indices.Add(k+1);indices.Add(k-1);
                }
            }
            var mesh=new Mesh{name="Listening field"};
            mesh.SetVertices(v);mesh.SetNormals(rnd);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);return mesh;
        }
        bool EnsureSpace(){
            if(!spaceLoaded){
                var shader=Resources.Load<Shader>("WalkSpace");
                if(shader&&shader.isSupported){
                    spaceMaterial=new Material(shader);
                    points=MakeField(7400,1);facets=MakeField(630,1);threads=MakeField(144,72);veil=MakeField(640,26);
                }
                spaceLoaded=true;
            }
            return spaceMaterial!=null;
        }
        void RenderSpace(){
            if(!EnsureSpace())return;
            float width=Screen.width/scale,h=Screen.height/scale;
            spaceMaterial.SetVector("_View",new Vector4(width,h,ox/scale+195,oy/scale+water));
            spaceMaterial.SetVector("_Motion",new Vector4(Mathf.Repeat(yaw,360)*Mathf.Deg2Rad,sideStep,spaceTime,Mathf.SmoothStep(0,1,resonance)));
            spaceMaterial.SetVector("_Source",new Vector4(Across(sourceAngle)-195,sourceY,sourceAngle*Mathf.Deg2Rad,wash));
            spaceMaterial.SetVector("_Local",localTint);spaceMaterial.SetVector("_Away",awayTint);
            float k=Mathf.SmoothStep(0,1,blend);
            if(outgoing>=0)DrawSpace(outgoing,1-k);
            DrawSpace(currentSpace,k);
        }
        void DrawSpace(int n,float weight){
            if(weight<.001f)return;
            Mesh mesh=n==4?veil:n==1||n==5?threads:n==2||n==3?facets:points;
            spaceMaterial.SetVector("_Style",new Vector4(n,weight,0,0));
            if(spaceMaterial.SetPass(0))Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
        }
        void ReleaseSpace(){
            if(points)Destroy(points);if(facets)Destroy(facets);if(threads)Destroy(threads);if(veil)Destroy(veil);
            if(spaceMaterial)Destroy(spaceMaterial);
        }
    }
}
