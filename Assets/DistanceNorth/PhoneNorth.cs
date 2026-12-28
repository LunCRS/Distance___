using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace DistanceNorth
{
    // state = magnetic yaw, sensor state, estimated error, accuracy class,
    // sample age ms, declination, location state, horizontal accuracy m.
    public sealed class PhoneNorth : IDisposable
    {
        float[] sample = new float[8];
        float lastReliableTime, previous, filtered;
        bool locked, recovering, permissionDenied;
        public float Yaw => filtered;
        public bool TrueNorth => Available && sample[6] == 2 && !permissionDenied;
        public bool Valid => locked && sample[1] == 1 && sample[4] >= 0 && sample[4] < 300;
        public float Age => sample[4];
        public float Error => sample[2];
        public float Declination => TrueNorth ? sample[5] : 0;
        public bool Recovering => recovering;
        public bool Available { get; private set; }
        public int PositionState { get; private set; }
        public double Latitude { get; private set; }
        public double Longitude { get; private set; }
        public double Accuracy { get; private set; }
        public int PositionAge { get; private set; }
        public bool Satellite { get; private set; }
        public bool Locating => PositionState==1;
        public bool HasPosition => PositionState==2;
        public string PositionMessage {
            get {
                switch(PositionState) {
                    case 1: return "定位中，请在开阔处等待，最长 25 秒";
                    case 2: return (Satellite?"GPS":"系统定位")+$"  ±{Accuracy:0} 米   {PositionAge} 秒前";
                    case -1: return "定位已关闭或无服务，可手选起点";
                    case -2: return "定位超时，请重试或手选起点";
                    case -3: return "定位不可用，请手选起点";
                    case -4: return "位置已过期，请重新定位或手选起点";
                    case -5: return "未授权位置，请在系统中授权或手选起点";
                    case -6: return "请在安卓手机上定位，这里可手选起点";
                    default: return "";
                }
            }
        }
        public string Status {
            get {
                if (!Available) return "无安卓传感器，请用模拟模式";
                if (sample[1] == -1) return "没有旋转传感器，请用模拟模式";
                if (sample[1] == -2) return "请将手机放平，暂停跟随";
                if (sample[1] == -3) return "方向不可靠，请远离磁铁或金属";
                if (!Valid) return "等待有效航向，当前暂停跟随";
                if (recovering) return "正在重新对齐";
                return sample[3] == 1 || Error > 10 ? "方向精度偏低" : "跟随中";
            }
        }
        public string Fix {
            get {
                if (permissionDenied) return "未授权，仅磁北";
                switch ((int)sample[6]) {
                    case 1: return "获取粗略位置中…";
                    case 2: return $"磁偏角 {Declination:+0.0;-0.0;0}° · 位置精度约 {sample[7]:0} m";
                    case -1: return "无可用粗略定位，请检查系统定位";
                    case -2: return "定位超时，仅磁北，可重试";
                    case -3: return "定位不可用，仅磁北";
                    case -4: return "位置已过期，请刷新";
                    default: return "使用粗略位置修正磁北，不保存坐标";
                }
            }
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject bridge;
        PermissionCallbacks callbacks;
        PermissionCallbacks locationCallbacks;
        bool pending, asking, locatingOnResume;
        float pollAfter;
        void EnsureBridge() {
            if (bridge!=null)return;
            using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge=new AndroidJavaObject("com.distance.listening.NorthSensor",activity);
        }
        void ResolvePermission(string unused) {
            if(!asking)return;
            asking=false;
            // Android may report the fine-permission denial before the coarse grant.
            // Recheck both on the following foreground frame.
            retryAfterPrompt=true;
        }
        bool retryAfterPrompt;
#endif
        public void Locate(bool prompt=true) {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(asking)return;
            if(pending){PositionState=-5;return;}
            try {
                EnsureBridge();
                if(Permission.HasUserAuthorizedPermission(Permission.CoarseLocation)) {
                    permissionDenied=false;
                    PositionState=1;
                    bridge.Call("locate",Permission.HasUserAuthorizedPermission(Permission.FineLocation));
                    pollAfter=Time.unscaledTime+.35f;
                } else if(prompt) {
                    PositionState=1;
                    asking=true;
                    locationCallbacks=new PermissionCallbacks();
                    locationCallbacks.PermissionGranted+=ResolvePermission;
                    locationCallbacks.PermissionDenied+=ResolvePermission;
                    Permission.RequestUserPermissions(new[]{Permission.FineLocation,Permission.CoarseLocation},locationCallbacks);
                } else PositionState=-5;
            } catch(Exception e) { asking=false;PositionState=-3; Debug.LogWarning(e.Message); }
#else
            PositionState=-6;
#endif
        }
        public void CancelLocation() {
#if UNITY_ANDROID && !UNITY_EDITOR
            retryAfterPrompt=asking=locatingOnResume=false;
            bridge?.Call("cancelPosition");
#endif
            PositionState=0;
            Latitude=Longitude=Accuracy=0;
        }
        public void PauseLocation(bool pause) {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(pause){
                locatingOnResume=Locating && !asking;
                if(locatingOnResume)bridge?.Call("cancelPosition");
            } else if(locatingOnResume) {
                locatingOnResume=false;
                Locate(false);
            } else if(!pause)pollAfter=0;
#endif
        }
        public void PollPosition(){
#if UNITY_ANDROID && !UNITY_EDITOR
            if(retryAfterPrompt){ retryAfterPrompt=false; Locate(false); return; }
            if(bridge==null || asking || PositionState<=0 || Time.unscaledTime<pollAfter)return;
            pollAfter=Time.unscaledTime+.3f;
            try{
                if(!Permission.HasUserAuthorizedPermission(Permission.CoarseLocation)){
                    CancelLocation(); PositionState=-5; permissionDenied=true; return;
                }
                var data=bridge.Call<double[]>("readPosition");
                if(data[0]==0)return;
                PositionState=(int)data[0];
                if(!HasPosition)return;
                Latitude=data[1]; Longitude=data[2]; Accuracy=data[3]; PositionAge=(int)data[4];
                Satellite=data[5]>0;
            }catch(Exception e){PositionState=-3;Debug.LogWarning(e.Message);}
#endif
        }
        public void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try {
                EnsureBridge();
                bridge.Call("start");
                Available = true;
                if (Permission.HasUserAuthorizedPermission(Permission.CoarseLocation)) {
                    if(!HasPosition && !Locating && !retryAfterPrompt) RequestFix();
                }
                else if (sample[6] == 2) permissionDenied = true;
            }
            catch (Exception e) { Available = false; Debug.LogWarning(e.Message); }
#endif
        }
        public void RequestFix()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (bridge == null || pending || asking) return;
            if (Permission.HasUserAuthorizedPermission(Permission.CoarseLocation)) {
                permissionDenied = false;
                bridge.Call("requestNorth");
                return;
            }
            pending = true;
            callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => { pending = false; RequestFix(); };
            callbacks.PermissionDenied += _ => { pending = false; permissionDenied = true; };
            Permission.RequestUserPermission(Permission.CoarseLocation, callbacks);
#endif
        }
        public void Poll(float smoothingMs)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Available) return;
            try { sample = bridge.Call<float[]>("read"); }
            catch (Exception e) { Available = false; Debug.LogWarning(e.Message); return; }
            if (sample[1] != 1 || sample[4] < 0 || sample[4] >= 300) {
                if (locked) recovering = true;
                return;
            }
            // 手机给出磁北方向，地理方位以真北为准。先用磁偏角把两者放到同一套坐标中。
            float target = NorthModel.Heading(sample[0], Declination, false);
            float now = Time.unscaledTime;
            if (!locked) { filtered = target; locked = true; }
            else if (now-lastReliableTime > .3f || Mathf.Abs(Mathf.DeltaAngle(previous,target)) > 45f)
                recovering = true;
            previous = target;
            lastReliableTime = now;
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
            if (recovering) {
                filtered = Mathf.MoveTowardsAngle(filtered,target,120f*dt);
                recovering = Mathf.Abs(Mathf.DeltaAngle(filtered,target)) > 1;
            } else {
                float blend = smoothingMs <= 0 ? 1 : 1 - Mathf.Exp(-1000f*dt/smoothingMs);
                filtered = Mathf.LerpAngle(filtered, target, blend);
            }
            filtered = Mathf.Repeat(filtered,360f);
#endif
        }
        public void Stop() {
#if UNITY_ANDROID && !UNITY_EDITOR
            bridge?.Call("stop");
            sample[1] = 0;
            if (locked) recovering = true;
#endif
        }
        public void Dispose() {
            CancelLocation();
            Stop();
#if UNITY_ANDROID && !UNITY_EDITOR
            bridge?.Dispose();
            bridge = null;
#endif
        }
    }
}
