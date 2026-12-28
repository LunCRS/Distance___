using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.IO;
using System.Globalization;
using System.Text;
using SteamSource = SteamAudio.SteamAudioSource;

namespace DistanceNorth
{
    public sealed partial class NorthListening : MonoBehaviour
    {
        [Header("D1–4, B1–4, A1–4")]
        public AudioClip[] samples = new AudioClip[12];
        public AudioListener ears;
        [Header("Embedded Chinese UI font")]
        public Font uiFont;
        [Range(0,4)] public float distanceStep = 2;
        [Range(-180,180)] public float manualYaw = -40;
        [Range(0,60)] public float smoothingMs = 8;
        [Range(.005f,.1f)] public float soundTime = .025f;
        [Range(0,1)] public float master = .68f;
        public bool binaural = true, focus = true, reverse;
        public int[] choice = {0,0,0};
        public float[] levels = {.47f,.85f,.29f};
        public bool[] enabledLayers = {true,true,true};

        readonly AudioSource[] voices = new AudioSource[3];
        readonly AudioLowPassFilter[] filters = new AudioLowPassFilter[3];
        readonly SteamSource[] spatial = new SteamSource[3];
        readonly PhoneNorth phone = new PhoneNorth();
        readonly string[] layerNames = {"方位 D", "主体 B", "空气 A"};
        readonly string[] names = {"轻瓷","竹节","露滴","拂绸","毡琴","玻璃","空木","哼鸣","潮汐","树叶","光晕","细雨"};
        bool playing, hardware, blind, paused, oldHrtf;
        float heading, relative, meters, nextLog;
        string lastLog = "";
        int block, buffers;
        GUIStyle label, small, button, active, title, thumb;
        Texture2D panel, selected, pressed;
        Vector2 scroll;
        readonly StringBuilder trace = new StringBuilder();
        public float Heading => heading;
        public float Relative => relative;
        public bool Hardware => hardware;
        public bool Playing => playing;

        void OnValidate()
        {
            Array.Resize(ref choice,3);
            Array.Resize(ref levels,3);
            Array.Resize(ref enabledLayers,3);
            for(int i=0;i<3;i++) {
                choice[i]=Mathf.Clamp(choice[i],0,3);
                levels[i]=Mathf.Clamp01(levels[i]);
            }
        }

        void Start()
        {
            if(ears==null || samples==null || samples.Length!=12 || Array.Exists(samples,x=>x==null) ||
                recordings==null || recordings.Length!=5 || Array.Exists(recordings,x=>x==null)) {
                Debug.LogError("North Listening requires a listener, 12 clips in D / B / A order and 5 city recordings.",this);
                enabled=false;
                return;
            }
            Application.targetFrameRate = 60;
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation = ScreenOrientation.Portrait;
#endif
            AudioSettings.GetDSPBufferSize(out block, out buffers);
            for (int i=0;i<3;i++) {
                var go = new GameObject("North " + layerNames[i]);
                go.transform.SetParent(transform,false);
                go.transform.position = ears.transform.position + Vector3.forward*5f;
                CreateVoice(go,i,voices,filters,spatial);
            }
            LoadCities();
            SetSpatial();
            BeginLog();
            ApplyMix(true);
        }

        void CreateVoice(GameObject go,int i,AudioSource[] voices, AudioLowPassFilter[] filters, SteamSource[] spatial)
        {
                var a = voices[i] = go.AddComponent<AudioSource>();
                a.playOnAwake=false;
                a.clip=samples[i*4+choice[i]];
                a.volume=0;
                a.loop=true;
                a.minDistance=6f;
                a.maxDistance=20f;
                a.rolloffMode=AudioRolloffMode.Custom;
                a.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Constant(0,1,1));
                a.dopplerLevel=0;
                a.spread=0;
                a.reverbZoneMix=0;
                a.spatializePostEffects=true;
                a.spatialize=true;
                filters[i]=go.AddComponent<AudioLowPassFilter>();
                filters[i].lowpassResonanceQ=1;
                spatial[i]=go.AddComponent<SteamSource>();
                spatial[i].distanceAttenuation=false;
                spatial[i].interpolation=SteamAudio.HRTFInterpolation.Bilinear;
                spatial[i].airAbsorption=false;
        }

        void SetSpatial()
        {
            CitySpatial();
            oldHrtf=binaural;
            for(int i=0;i<3;i++) {
                spatial[i].directBinaural=binaural;
                voices[i].spatialBlend=binaural?1:0;
                voices[i].panStereo=0;
                voices[i].spatialize=binaural;
            }
        }

        public void TogglePlayback()
        {
            if(cityMode && !playing && targets.Count==0){Go(Page.Targets);return;}
            playing=!playing;
            double start=AudioSettings.dspTime+.1;
            if(cityMode) {
                foreach(var channel in pool)if(channel.index>=0) {
                    if(playing)StartGroup(channel,start);
                    else foreach(var a in channel.sound)a.Stop();
                }
            } else for(int i=0;i<3;i++){
                if(playing){voices[i].volume=0;voices[i].PlayScheduled(start);}
                else voices[i].Stop();
            }
            Screen.sleepTimeout=playing?SleepTimeout.NeverSleep:SleepTimeout.SystemSetting;
        }

        void SetHardware(bool value)
        {
            hardware=value;
            if(value) phone.Start(); else phone.Stop();
            BeginLog();
        }
        void OnApplicationPause(bool value)
        {
            paused=value;
            phone.PauseLocation(value);
            if(value){FlushCities();phone.Stop();SaveLog();}
            else if(hardware)phone.Start();
        }
        void OnDestroy(){
            FlushCities();
            if(panel)Destroy(panel);
            if(selected)Destroy(selected);
            if(pressed)Destroy(pressed);
            phone.Dispose();
            Screen.sleepTimeout=SleepTimeout.SystemSetting;
        }
        void Update()
        {
            if(paused)return;
            if(prefsDirty && Time.unscaledTime>=saveAfter)FlushCities();
            if(gpsOrigin){
                phone.PollPosition();
                if(resolved!=phone.HasPosition)ResolvePaths();
            }
            var keyboard=Keyboard.current;
            if(!hardware && keyboard!=null) {
                int dir=(keyboard.rightArrowKey.isPressed?1:0)-(keyboard.leftArrowKey.isPressed?1:0);
                if (dir!=0) manualYaw=Mathf.DeltaAngle(0,manualYaw+dir*90*Time.unscaledDeltaTime);
            }
            if(hardware)phone.Poll(smoothingMs);
            var touch = Touchscreen.current;
            if(touch!=null && touch.primaryTouch.press.isPressed) {
                var delta=touch.primaryTouch.delta.ReadValue();
                if(Mathf.Abs(delta.y)>Mathf.Abs(delta.x)*2)
                    scroll.y += delta.y / Mathf.Max(.5f,Screen.safeArea.width/600f);
            }
            if(oldHrtf!=binaural)SetSpatial();
            ApplyMix(false);
            if(!cityMode && playing && Time.unscaledTime>=nextLog && trace.Length<1024*1024) {
                nextLog=Time.unscaledTime+.05f;
                trace.AppendLine(FormattableString.Invariant(
                    $"{Time.unscaledTime:F3},{AudioSettings.dspTime:F4},{Mode},{heading:F2},{relative:F2},{meters:F0},{phone.Age:F1},{phone.Error:F1},{phone.Declination:F2},{!hardware||phone.Valid},{phone.Recovering},{binaural},{focus},{reverse},{block},{buffers},{AudioSettings.outputSampleRate}"));
            }
        }
        string Mode => !hardware?"SIM":phone.TrueNorth?"TRUE":"MAG";
        void BeginLog() {
            trace.Clear();
            trace.AppendLine("time_s,dsp_s,mode,yaw,relative,meters,sensor_age_ms,error_deg,declination,valid,recovering,hrtf,focus,reverse,block,buffers,sample_rate");
        }
        void SaveLog(){
            if(trace.Length<170)return;
            try {
                lastLog="north-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".csv";
                string path=Path.Combine(Application.persistentDataPath,lastLog);
                File.WriteAllText(path,trace.ToString());
                Debug.Log("Distance log "+path);
            }catch(Exception e){lastLog="保存失败";Debug.LogWarning(e.Message);}
        }

        void ApplyMix(bool instant)
        {
            heading=NorthModel.Heading(hardware?phone.Yaw:manualYaw,0,hardware && reverse);
            relative=NorthModel.Relative(heading);
            meters=NorthModel.Distance(distanceStep);
            ears.transform.rotation=Quaternion.Euler(0,heading,0);
            float t=instant?1:1-Mathf.Exp(-Time.unscaledDeltaTime/Mathf.Max(.005f,soundTime));
            if(cityMode){CityMix(t);return;}
            for(int i=0;i<3;i++) {
                var a=voices[i];
                var clip=samples[4*i+choice[i]];
                var mix=NorthModel.Evaluate(relative,meters,focus,i);
                bool audible=playing && enabledLayers[i] && (!hardware || phone.Valid);
                MixVoice(a,filters[i],clip,audible?levels[i]*master*.46f*mix.Linear:0,mix.cutoff,t);
            }
        }
        void MixVoice(AudioSource a,AudioLowPassFilter filter,AudioClip clip,float target,float cutoff,float t){
                if(a.clip!=clip)target=0;
                a.volume=Mathf.Lerp(a.volume,target,t);
                if(a.clip!=clip && a.volume<.0005f) {
                    int pos=a.timeSamples;
                    a.Stop();
                    a.clip=clip;
                    if(playing) { a.timeSamples=pos%clip.samples; a.Play(); }
                }
                filter.cutoffFrequency=Mathf.Lerp(filter.cutoffFrequency,cutoff,t);
        }

        static Texture2D Solid(Color color) {
            var tex=new Texture2D(1,1,TextureFormat.RGBA32,false);
            tex.hideFlags=HideFlags.HideAndDontSave;
            tex.SetPixel(0,0,color);
            tex.Apply(false,true);
            return tex;
        }

        GUIStyle ButtonStyle(Texture2D background, Color ink) {
            var style=new GUIStyle {
                font=uiFont,fontSize=22,fixedHeight=57,alignment=TextAnchor.MiddleCenter,
                stretchWidth=true,margin=new RectOffset(4,4,4,4),padding=new RectOffset(5,5,0,0)
            };
            foreach(var state in new[]{style.normal,style.hover,style.focused,style.active}) {
                state.background=background;
                state.textColor=ink;
            }
            style.active.background=pressed;
            style.active.textColor=Color.white;
            return style;
        }

        void Styles(){
            if(label!=null)return;
            // Reference the actual font asset. A device font family name can resolve to an
            // empty font on Android, even when the OS can display Chinese elsewhere.
            panel=Solid(new Color(.15f,.25f,.28f));
            selected=Solid(new Color(.59f,.90f,.78f));
            pressed=Solid(new Color(.23f,.38f,.42f));
            label=new GUIStyle{font=uiFont,fontSize=23,alignment=TextAnchor.MiddleLeft,wordWrap=true,
                padding=new RectOffset(6,4,1,1),stretchWidth=true};
            label.normal.textColor=Color.white;
            title=new GUIStyle(label){fontSize=28};
            small=new GUIStyle(label){fontSize=19};
            small.normal.textColor=new Color(.80f,.89f,.92f);
            button=ButtonStyle(panel,Color.white);
            active=ButtonStyle(selected,new Color(.04f,.17f,.16f));
            thumb=new GUIStyle{fixedWidth=23,fixedHeight=26};
            thumb.normal.background=thumb.hover.background=thumb.active.background=selected;
        }
        float Slider(float value,float low,float high){
            var box=GUILayoutUtility.GetRect(50,40,GUILayout.ExpandWidth(true));
            box.xMin+=6;
            box.xMax-=6;
            box.y+=7;
            box.height=26;
            var rail=new Rect(box.x,box.center.y-3,box.width,6);
            GUI.DrawTexture(rail,pressed);
            rail.width=11.5f+(box.width-23f)*Mathf.InverseLerp(low,high,value);
            GUI.DrawTexture(rail,selected);
            return GUI.HorizontalSlider(box,value,low,high,GUIStyle.none,thumb);
        }
        bool Btn(string txt,bool on=false) => GUILayout.Button(txt,on?active:button);
        void Row()=>GUILayout.BeginHorizontal();
        void End()=>GUILayout.EndHorizontal();
        void Line(string text)=>GUILayout.Label(text,small);
        void OnGUI()
        {
            if(voices[0]==null)return;
            Styles();
            Rect safe=Screen.safeArea;
            if(safe.width<1 || safe.height<1) return;
            float scale=Mathf.Min(safe.width/600f,Mathf.Max(1,safe.height/1090f));
            float height=safe.height/scale;
            float left=safe.xMin+(safe.width-600*scale)/2;
            var oldMatrix=GUI.matrix;
            var oldColor=GUI.color;
            var oldContent=GUI.contentColor;
            var oldBackground=GUI.backgroundColor;
            GUI.color=GUI.contentColor=GUI.backgroundColor=Color.white;
            GUI.matrix=Matrix4x4.TRS(new Vector3(left,Screen.height-safe.yMax,0),Quaternion.identity,new Vector3(scale,scale,1));
            GUILayout.BeginArea(new Rect(12,8,576,height-16));
            GUILayout.Label(cityMode?"DISTANCE    /    城市聆听      0.2.0":"DISTANCE    /    北向聆听      0.2.0",title);
            Row();
            if(Btn(playing?"停止":"开始试听",playing))TogglePlayback();
            if(Btn(cityMode?"北向实验":"城市聆听"))SetCityMode(!cityMode);
            if(cityMode){
                if(soloCity>=0){
                    if(Btn("恢复合听",true))soloCity=-1;
                }else if(Btn(blind?"显示方向":"隐藏方向",blind))blind=!blind;
                End();
                scroll=GUILayout.BeginScrollView(scroll);
                CityPanel();
            }else {
            if(Btn(blind?"显示方向":"隐藏方向",blind))blind=!blind;
            if(Btn("保存记录"))SaveLog();
            End();
            scroll=GUILayout.BeginScrollView(scroll);
            Row();
            if(Btn("手动模拟",!hardware) && hardware)SetHardware(false);
            if(Btn("手机跟随",hardware) && !hardware)SetHardware(true);
            End();
            if(hardware) {
                Row();
                if(Btn("校正真北"))phone.RequestFix();
                if(Btn(reverse?"充电口朝前":"上沿朝前"))reverse=!reverse;
                End();
                Line((phone.TrueNorth?"真北 · ":"磁北 · ")+phone.Status);
                Line(phone.Fix);
                Line($"样本 {phone.Age:F0} ms   估计误差 "+(phone.Error<0?"未知":$"{phone.Error:F1}°"));
                if(!blind){
                    Line($"姿态平滑 {smoothingMs:0} ms");
                    smoothingMs=Slider(smoothingMs,0,60);
                }
            } else if(!blind){
                Row();
                if(Btn("西"))manualYaw=-90;
                if(Btn("北"))manualYaw=0;
                if(Btn("东"))manualYaw=90;
                if(Btn("南"))manualYaw=180;
                End();
                manualYaw=Slider(manualYaw,-180,180);
            }
            if(!blind){
                string side=Mathf.Abs(relative)<.5f?"正前":Mathf.Abs(relative)>179.5f?"正后":relative>0?"右":"左";
                GUILayout.Label($"航向 {heading:000.0}°       声源  {side} {Mathf.Abs(relative):0.0}°",label);
                var mix=NorthModel.Evaluate(relative,meters,focus);
                Line($"主体 {mix.db:0.0} dB   ·   低通 {mix.cutoff:0} Hz   ·   固定北向");
            }
            Row();
            if(Btn(binaural?"双耳定位 开":"双耳定位 关",binaural))binaural=!binaural;
            if(Btn(focus?"方向聚焦 开":"方向聚焦 关",focus))focus=!focus;
            End();
            GUILayout.Label("模拟距离     "+(meters<1000?$"{meters:F0} m":$"{meters/1000:F1} km"),label);
            distanceStep=Slider(distanceStep,0,4);
            for(int i=0;i<3;i++){
                Row();
                if(Btn(layerNames[i]+(enabledLayers[i]?" 开":" 关"),enabledLayers[i]))enabledLayers[i]=!enabledLayers[i];
                if(Btn($"{choice[i]+1}  {names[i*4+choice[i]]}  / 换音色"))choice[i]=(choice[i]+1)%4;
                if(Btn("独听"))for(int j=0;j<3;j++)enabledLayers[j]=i==j;
                End();
                Row();
                GUILayout.Label($"{levels[i]:P0}",small,GUILayout.Width(76));
                levels[i]=Slider(levels[i],0,1);
                End();
            }
            Row();
            if(Btn("三层全开")) for(int i=0;i<3;i++)enabledLayers[i]=true;
            if(Btn("主体标准测试")){ enabledLayers[0]=enabledLayers[2]=false; enabledLayers[1]=true; choice[1]=0; levels[1]=.85f; }
            End();
            Line($"总音量 {master:P0}   ·   佩戴耳机，手机与头一起转动");
            master=Slider(master,0,1);
            string plugin=AudioSettings.GetSpatializerPluginName();
            if(string.IsNullOrEmpty(plugin))plugin="未加载空间音频插件";
            float direct=0;
            bool read=binaural && playing && voices[1].GetSpatializerFloat(27,out direct);
            Line($"{plugin}  ·  HRTF "+(binaural?(read?$"{direct:0}":"待回读"):"关闭"));
            Line($"{AudioSettings.outputSampleRate} Hz    DSP {block} × {buffers}    "+lastLog);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.matrix=oldMatrix;
            GUI.color=oldColor;
            GUI.contentColor=oldContent;
            GUI.backgroundColor=oldBackground;
        }
    }
}
