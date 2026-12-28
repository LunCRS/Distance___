using System;
using System.Collections.Generic;
using UnityEngine;

namespace DistanceNorth
{
    public sealed partial class NorthListening
    {
        const int Capacity=5;
        [Header("City recordings: 4 chimes, 1 sea")]
        public AudioClip[] recordings=new AudioClip[5];
        static readonly string[] recordingNames={"风铃 1","风铃 2","风铃 3","风铃 4","海浪"};
        static int Variants(int layer)=>layer==1?8:layer==2?5:4;
        static int RecordingIndex(int layer,int variant)=>layer==1?variant-4:4;
        AudioClip CityClip(int layer,int variant)=>variant<4?samples[layer*4+variant]:recordings[RecordingIndex(layer,variant)];
        string CityNameForSound(int layer,int variant)=>variant<4?names[layer*4+variant]:recordingNames[RecordingIndex(layer,variant)];
        const string PrefKey="Distance.Cities.v1";
        static City[] Cities => CityCatalog.All;
        public bool cityMode=true;
        public int CityCount => targets.Count;
        int origin, editing=-1, soloCity=-1;
        bool gpsOrigin, prefsDirty, resolved;
        float saveAfter;
        string notice="";
        enum Page { Listen, Targets, Origin, Mix }
        Page page;
        readonly List<int> targets=new List<int>(Capacity);
        readonly Dictionary<int,Palette> palettes=new Dictionary<int,Palette>();

        [Serializable]
        public class Palette {
            public int id;
            public int[] sound;
            public float[] gain;
            public bool[] enabled;
            public bool Valid => sound?.Length==3 && gain?.Length==3 && enabled?.Length==3 &&
                sound[0]>=0 && sound[0]<Variants(0) && sound[1]>=0 && sound[1]<Variants(1) &&
                sound[2]>=0 && sound[2]<Variants(2) && Array.TrueForAll(gain,x=>x>=0 && x<=1);
        }
        [Serializable]
        class Saved {
            public int originId;
            public int[] ids;
            public Palette[] mixes;
            public bool useLocation;
        }
        class Channel {
            public int index=-1;
            public GeoPath path;
            public readonly AudioSource[] sound=new AudioSource[3];
            public readonly AudioLowPassFilter[] filter=new AudioLowPassFilter[3];
            public readonly SteamAudio.SteamAudioSource[] steam=new SteamAudio.SteamAudioSource[3];
        }
        readonly List<Channel> pool=new List<Channel>(Capacity);

        public Palette PaletteFor(int index) {
            if(palettes.TryGetValue(index,out var mix))return mix;
            int seed=0;
            for(;seed<4;seed++){
                int candidate=seed;
                if(!targets.Exists(n=>palettes.TryGetValue(n,out var p) && p.sound[1]==candidate))break;
            }
            mix=new Palette{id=Cities[index].Id,sound=new[]{seed%4,seed%4,seed%4},
                gain=new[]{.47f,.85f,.29f},enabled=new[]{true,true,true}};
            if(seed==4)mix.sound=new[]{2,0,3};
            palettes.Add(index,mix);
            return mix;
        }

        void LoadCities() {
            Saved saved=null;
            if(PlayerPrefs.HasKey(PrefKey)){
                try{saved=JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(PrefKey));}
                catch(ArgumentException){Debug.LogWarning("Invalid city settings");}
            }
            origin=CityCatalog.Find(saved?.originId??1791247);
            if(origin<0)origin=CityCatalog.Find(1791247);
            if(saved?.mixes!=null)foreach(var p in saved.mixes){
                if(p==null || !p.Valid)continue;
                int n=CityCatalog.Find(p.id);
                if(n>=0)palettes[n]=p;
            }
            foreach(int id in saved?.ids??new[]{1816670,1809858,1815286}){
                int n=CityCatalog.Find(id);
                if(n<0 || targets.Contains(n) || targets.Count==Capacity)continue;
                PaletteFor(n);
                targets.Add(n);
            }
            if(cityMode && saved!=null && saved.useLocation) {
                gpsOrigin=true;
                phone.Locate(false);
            }
            if(cityMode)Reconcile();
        }
        void Remember() {prefsDirty=true;saveAfter=Time.unscaledTime+.6f;}
        void FlushCities(){
            if(!prefsDirty)return;
            var saved=new Saved{originId=Cities[origin].Id,useLocation=gpsOrigin,
                ids=targets.ConvertAll(i=>Cities[i].Id).ToArray(),mixes=new List<Palette>(palettes.Values).ToArray()};
            PlayerPrefs.SetString(PrefKey,JsonUtility.ToJson(saved));
            PlayerPrefs.Save();prefsDirty=false;
        }

        public void SelectOrigin(int n){
            if(n<0 || n>=Cities.Length)return;
            phone.CancelLocation();gpsOrigin=false;origin=n;
            ResolvePaths();Remember();Go(Page.Listen);
        }
        void LocateOrigin(){
            if(phone.Locating)return;
            gpsOrigin=true;
            phone.Locate();
            ResolvePaths(); Remember(); Go(Page.Listen);
        }
        void PositionReady(double lat,double lon,double accuracy){
            resolved=true;
            foreach(var c in pool){
                if(c.index<0)continue;
                c.path=GeoPath.From(lat,lon,Cities[c.index],accuracy);
                Vector3 position=ears.transform.position+Quaternion.Euler(0,(float)c.path.Bearing,0)*Vector3.forward*5;
                for(int i=0;i<3;i++)c.sound[i].transform.position=position;
            }
            CitySpatial();
        }
        public bool ToggleCity(int n) {
            if(n<0 || n>=Cities.Length)return false;
            notice="";
            if(targets.Remove(n)){
                if(soloCity==n)soloCity=-1;
            }else{
                if(targets.Count>=Capacity){notice="最多同时听 5 座，请先取消一座";return false;}
                PaletteFor(n);targets.Add(n);
            }
            if(targets.Count==0 && playing && cityMode)TogglePlayback();
            Reconcile();Remember();
            return true;
        }
        public void SetCityMode(bool value) {
            if(value==cityMode)return;
            if(playing)TogglePlayback();
            cityMode=value;blind=false;soloCity=-1;
            Go(Page.Listen);
            if(value)Reconcile();
            BeginLog();
        }
        void Go(Page next){page=next;scroll=Vector2.zero;notice="";}
        void Solo(int n){soloCity=soloCity==n?-1:n;}
        public GeoPath PathFor(int n) => pool.Find(c=>c.index==n).path;

        Channel CreateChannel(){
            var c=new Channel();
            for(int i=0;i<3;i++){
                var go=new GameObject("City "+pool.Count+" / "+layerNames[i]);
                go.transform.SetParent(transform,false);
                CreateVoice(go,i,c.sound,c.filter,c.steam);
            }
            pool.Add(c);
            return c;
        }
        void Reconcile(){
            foreach(Channel c in pool){
                if(c.index<0 || targets.Contains(c.index))continue;
                foreach(var a in c.sound)a.Stop();
                c.index=-1;
            }
            foreach(int n in targets){
                if(pool.Exists(c=>c.index==n))continue;
                Channel c=pool.Find(v=>v.index<0)??CreateChannel();
                c.index=n;
                for(int i=0;i<3;i++){
                    c.sound[i].volume=0;
                    c.sound[i].clip=CityClip(i,PaletteFor(n).sound[i]);
                }
                if(playing && cityMode)StartGroup(c,AudioSettings.dspTime+.08);
            }
            ResolvePaths();
        }
        void StartGroup(Channel c,double start) {
            foreach(var a in c.sound) {
                a.volume=0;
                // Stagger repeated timbres, keeping the three layers of one city together.
                a.timeSamples=(pool.IndexOf(c)*76271)%a.clip.samples;
                a.PlayScheduled(start);
            }
        }
        void ResolvePaths() {
            if(gpsOrigin && !phone.HasPosition) {
                resolved=false;
                return;
            }
            if(gpsOrigin)PositionReady(phone.Latitude,phone.Longitude,phone.Accuracy);
            else PositionReady(Cities[origin].Lat,Cities[origin].Lon,0);
        }
        void CitySpatial(){
            foreach(var c in pool){
                if(c.index<0)continue;
                bool use=binaural && c.path.Directional;
                for(int i=0;i<3;i++){
                    c.steam[i].directBinaural=use;
                    c.sound[i].spatialize=use;
                    c.sound[i].spatialBlend=use?1:0;
                }
            }
        }
        void CityMix(float t) {
            int count=soloCity<0?Math.Max(1,targets.Count):1;
            float budget=.46f/Mathf.Sqrt(count);
            bool valid=resolved && (!hardware||phone.Valid);
            foreach(var c in pool) {
                if(c.index<0)continue;
                var p=palettes[c.index];
                float delta=c.path.Directional?NorthModel.Relative(heading,(float)c.path.Bearing):0;
                bool audible=valid && playing && (soloCity<0 || c.index==soloCity);
                for(int i=0;i<3;i++){
                    var m=NorthModel.Evaluate(delta,(float)c.path.Meters,focus && c.path.Directional,i);
                    float vol=audible && p.enabled[i]?budget*master*p.gain[i]*m.Linear:0;
                    MixVoice(c.sound[i],c.filter[i],CityClip(i,p.sound[i]),vol,m.cutoff,t);
                }
            }
        }
        public void ApplyRecipeToOpenCity(){
            if(!cityMode || page!=Page.Mix || editing<0)return;
            var p=PaletteFor(editing);
            p.sound=(int[])choice.Clone();p.gain=(float[])levels.Clone();
            p.enabled=(bool[])enabledLayers.Clone();
            Remember();
        }

        string OriginText => gpsOrigin?(phone.HasPosition?"本机位置":"本机位置未就绪"):"模拟起点  "+Cities[origin].Name;
        string Describe(int n) {
            if(!resolved)return "等待定位";
            var path=PathFor(n);
            if(!path.Directional)return "同点或定位误差内 · 居中";
            string dist=path.Meters<1000?$"{path.Meters:F0} 米":$"{path.Meters/1000:F1} 公里";
            float diff=NorthModel.Relative(heading,(float)path.Bearing);
            string side=Mathf.Abs(diff)<.5f?"正前":Mathf.Abs(diff)>179.5f?"正后":diff>0?"右":"左";
            return $"{dist}   方位 {path.Bearing:0.0}°   {side} {Mathf.Abs(diff):0.0}°";
        }
        void Picker(){
            bool start=page==Page.Origin;
            Row();
            if(Btn("返回聆听")){Go(Page.Listen);End();return;}
            if(!start && Btn("清空选择")){
                while(targets.Count>0)ToggleCity(targets[targets.Count-1]);
            }
            End();
            if(start) {
                GUILayout.Label("选择模拟起点",label);
                if(Btn("用本机定位",gpsOrigin)){LocateOrigin();return;}
                Line("仅前台定位，用于计算距离与真北，不保存坐标");
            }else{
                GUILayout.Label($"选择目标城市     {targets.Count} / {Capacity}",label);
                Line(notice!=""?notice:"绿色为已选，再点取消。起点与目标相同时居中播放");
            }
            for(int i=0;i<Cities.Length;i+=4){
                Row();
                for(int k=i;k<i+4 && k<Cities.Length;k++){
                    bool on=start?(!gpsOrigin && k==origin):targets.Contains(k);
                    if(GUILayout.Button(Cities[k].Name,on?active:button,GUILayout.Width(130))){
                        if(start){SelectOrigin(k);End();return;}
                        ToggleCity(k);
                    }
                }
                End();
            }
            Line("省会、首府、直辖市和特别行政区共 34 个代表点");
            Line("坐标来源  GeoNames   /   WGS-84");
        }

        void SoundPage(){
            var p=PaletteFor(editing);
            Row();
            if(Btn("返回聆听")){Go(Page.Listen);End();return;}
            if(Btn(soloCity==editing?"正在独听 · 取消":"只听这座城",soloCity==editing))Solo(editing);
            End();
            GUILayout.Label(Cities[editing].Name+"  /  三层音色",title);
            if(!blind)Line(Describe(editing));
            for(int i=0;i<3;i++){
                Row();
                if(Btn(layerNames[i]+(p.enabled[i]?" 开":" 关"),p.enabled[i])){p.enabled[i]=!p.enabled[i];Remember();}
                if(Btn("只听这层")){
                    for(int j=0;j<3;j++)p.enabled[j]=i==j;
                    Remember();
                }
                GUILayout.Label($"{p.gain[i]:0%}",label,GUILayout.Width(88));
                End();
                for(int first=0;first<Variants(i);first+=4){
                    Row();
                    for(int j=first;j<Math.Min(first+4,Variants(i));j++){
                        if(Btn(CityNameForSound(i,j),p.sound[i]==j)){
                            p.sound[i]=j;p.enabled[i]=true;Remember();
                        }
                    }
                    End();
                }
                float gain=Slider(p.gain[i],0,1);
                if(gain!=p.gain[i]){p.gain[i]=gain;Remember();}
            }
            Row();
            if(Btn("三层全开")){for(int i=0;i<3;i++)p.enabled[i]=true;Remember();}
            if(Btn("套用北向配方"))ApplyRecipeToOpenCity();
            End();
            Line("音色和音量按城市保存。关闭独听后可同时听其他城市");
        }
        void CityPanel(){
            if(page==Page.Origin || page==Page.Targets){Picker();return;}
            if(page==Page.Mix){SoundPage();return;}
            Row();
            if(Btn("选择起点"))Go(Page.Origin);
            if(Btn(phone.Locating?"定位中…":gpsOrigin?"重新定位":"本机定位"))LocateOrigin();
            if(Btn($"选城市 {targets.Count}/5"))Go(Page.Targets);
            End();
            Line(OriginText+(gpsOrigin?"  ·  "+phone.PositionMessage:"   ·   本机定位仅用于本地计算"));
            DirectionPanel();
            Row();
            if(Btn(binaural?"双耳定位 开":"双耳定位 关",binaural))binaural=!binaural;
            if(Btn(focus?"方向聚焦 开":"方向聚焦 关",focus))focus=!focus;
            if(soloCity>=0 && Btn(blind?"显示方向":"隐藏方向",blind))blind=!blind;
            End();
            if(!resolved)Line("等待有效起点，暂时静音。也可以手选起点");
            else if(!blind)Line($"航向 {heading:000.0}°    "+(hardware?"距离及方位从起点计算":"转动手机请开启「手机跟随」"));
            if(soloCity>=0)Line("正在独听   "+Cities[soloCity].Name);
            if(targets.Count==0)Line("点「选城市」添加要寻找的声音");
            foreach(int n in targets){
                var p=palettes[n];
                Row();
                GUILayout.Label(Cities[n].Name,label,GUILayout.Width(117),GUILayout.Height(57));
                if(Btn(CityNameForSound(1,p.sound[1])+" / 调音")){editing=n;Go(Page.Mix);}
                if(Btn(soloCity==n?"取消独听":"独听",soloCity==n))Solo(n);
                End();
                if(!blind && resolved)Line(Describe(n));
                GUILayout.Space(6);
            }
            Line($"总音量 {master:0%}   ·   戴耳机，手机与头一起转动");
            master=Slider(master,0,1);
            Line("坐标  GeoNames   ·   城市代表点");
        }
        void DirectionPanel(){
            Row();
            if(Btn("手动模拟",!hardware) && hardware)SetHardware(false);
            if(Btn("手机跟随",hardware) && !hardware)SetHardware(true);
            End();
            if(hardware){
                Row();
                if(Btn("校正真北"))phone.RequestFix();
                if(Btn(reverse?"充电口朝前":"上沿朝前"))reverse=!reverse;
                End();
                Line((phone.TrueNorth?"真北 · ":"磁北 · ")+phone.Status);
                Line(phone.Fix);
                if(!blind){
                    Line($"姿态平滑 {smoothingMs:0} ms");
                    smoothingMs=Slider(smoothingMs,0,60);
                }
            }else if(!blind){
                Row();
                if(Btn("西"))manualYaw=-90;
                if(Btn("北"))manualYaw=0;
                if(Btn("东"))manualYaw=90;
                if(Btn("南"))manualYaw=180;
                End();
                manualYaw=Slider(manualYaw,-180,180);
            }
        }
    }
}
