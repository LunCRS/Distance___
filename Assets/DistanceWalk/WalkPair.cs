using System;
using System.Collections;
using System.Text;
using DistanceMusic;
using UnityEngine;
using UnityEngine.Networking;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        [Serializable] class SessionReply { public string access_token="",refresh_token=""; public int expires_in=0; }
        [Serializable] class RefreshRequest { public string refresh_token; }
        [Serializable] class LinkRequest { public string action,ticket; }
        [Serializable] class LinkReply { public string status="",code=""; public int count=0,remaining=0; }
        string pairInput="",pin="",pairNote="",bearer="";
        bool pairBusy,hasSession;
        float tokenUntil,pinUntil;
        int connections=-1;
        bool inviting;
        void Invite(bool issue){
            inviting=issue;pairInput=pairNote="";Go(Page.Pair);
            if(issue&&hasSession&&Time.realtimeSinceStartup>=pinUntil&&!pairBusy)PairAction("issue");
        }
        void PairView(){
            Header(inviting?"邀请朋友":"输入邀请码");if(page!=Page.Pair)return;
            if(!hasSession){
                Heading("和朋友连接","第一次连接需要创建匿名身份");
                Label("身份保存在这台设备上",height*.36f,17,white);
                Label("卸载或清除应用数据后可能无法找回",height*.36f+49,13,fog);
                Label("不上传位置、手记或声音",height*.36f+91,13,fog);
                if(Main(pairBusy?"请稍候…":"创建身份并继续")&&!pairBusy)PairAction("create");
            }else if(inviting){
                Heading("把邀请交给对方","对方输入这组邀请码后，双方自动建立连接");
                if(Time.realtimeSinceStartup>=pinUntil)pin="";
                if(pin.Length==12){
                    Label(pin.Substring(0,4)+"   "+pin.Substring(4,4)+"   "+pin.Substring(8),height*.35f,24,white);
                    Label("一次有效 · 剩余 "+Mathf.CeilToInt(pinUntil-Time.realtimeSinceStartup)+" 秒",height*.35f+57,13,fog);
                    if(Button("撤销邀请",121,height*.35f+118,148)&&!pairBusy)PairAction("cancel");
                    if(Main("复制邀请码")){GUIUtility.systemCopyBuffer=pin;pairNote="已复制";}
                }else if(Main(pairBusy?"请稍候…":"生成邀请码")&&!pairBusy)PairAction("issue");
            }else{
                Heading("输入邀请码","请向朋友索取十二位邀请码");
                float fy=height*.35f;
                Fill(35,fy,320,58,rule,16);
                if(TouchScreenKeyboard.isSupported){
                    if(Hit(35,fy,320,58)&&keyboard==null)
                        keyboard=TouchScreenKeyboard.Open(pairInput,TouchScreenKeyboardType.ASCIICapable,false,false,false,false,"",16);
                    Label(pairInput,fy,18,white,false,58);
                }else{
                    field??=new GUIStyle{font=body,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip};
                    field.fontSize=Mathf.RoundToInt(18*scale);field.normal.textColor=field.focused.textColor=white;
                    pairInput=GUI.TextField(Box(35,fy,320,58),pairInput,16,field);
                }
                if(Button("粘贴",135,fy+79,120)){
                    pairInput=(GUIUtility.systemCopyBuffer??"").Trim().Replace(" ","");
                    if(pairInput.Length>12)pairInput="";
                    if(keyboard!=null)keyboard.text=pairInput;
                }
                if(Main(pairBusy?"请稍候…":"确认连接")&&!pairBusy)PairAction("accept");
            }
            if(hasSession)Label("连接后默认不分享位置",height-206,13,fog);
            Label(quietSync?"":pairNote,height-158,13,ash);
        }
        void PairAction(string action){
            if(testing)return;
            if(pairBusy){pairNote="同步中，请稍后再试";return;}
            if(action=="accept")pairInput=pairInput.Replace(" ","").Trim().ToUpperInvariant();
            if(action=="accept"&&pairInput.Length!=12){pairNote="请输入十二位邀请码";return;}
            if(keyboard!=null){keyboard.active=false;keyboard=null;}
            StartCoroutine(PairCall(action,action=="share"||action=="unlink"||action=="area"?targetLink:pairInput.Trim(),sendCity,sendFollow));
        }
        static T Decode<T>(string text) where T:class{
            try{return JsonUtility.FromJson<T>(text);}catch(ArgumentException){return null;}
        }
        // 限定为托管的 Supabase 项目根地址，避免误把会话发到不相关的域名。
        static bool ValidProject(PublicProject cfg) =>
            cfg!=null && !string.IsNullOrEmpty(cfg.url) &&
            System.Text.RegularExpressions.Regex.IsMatch(cfg.url,@"\Ahttps://[a-z0-9-]+\.supabase\.co\z") &&
            !string.IsNullOrEmpty(cfg.publishableKey) &&
            cfg.publishableKey.StartsWith("sb_publishable_",StringComparison.Ordinal);
        IEnumerator PairCall(string action,string ticket,int selectedCity=0,bool? selectedFollow=null){
            var file=Resources.Load<TextAsset>("DistanceSupabase");
            var cfg=file?Decode<PublicProject>(file.text):null;
            if(!ValidProject(cfg)){pairNote="请检查项目配置";yield break;}
            pairBusy=true;pairNote="正在连接…";
            try{
                if(bearer==""||Time.realtimeSinceStartup>=tokenUntil){
                    string refresh="";
                    if(hasSession){
                        try{refresh=WalkSession.Load();}catch(Exception){pairNote="无法读取本机身份";yield break;}
                        if(string.IsNullOrEmpty(refresh)){pairNote="本机身份不可用";yield break;}
                    }else if(action!="create")yield break;
                    string path=hasSession?"/auth/v1/token?grant_type=refresh_token":"/auth/v1/signup";
                    string payload=hasSession?JsonUtility.ToJson(new RefreshRequest{refresh_token=refresh}):"{}";
                    using(var auth=PostPair(cfg,path,payload,"")){
                        yield return auth.SendWebRequest();
                        if(auth.result!=UnityWebRequest.Result.Success){
                            pairNote=auth.responseCode==0?"网络不可用，请重试":auth.responseCode==429?"请求过于频繁，请稍后再试":
                                hasSession?"身份续期失败，请稍后重试":"注册失败，请检查匿名登录设置";yield break;
                        }
                        var reply=Decode<SessionReply>(auth.downloadHandler.text);
                        if(reply==null||string.IsNullOrEmpty(reply.refresh_token)||string.IsNullOrEmpty(reply.access_token)){
                            pairNote="无法取得身份，请检查匿名登录";yield break;
                        }
                        try{WalkSession.Store(reply.refresh_token);}catch(Exception){pairNote="保存身份失败，请检查本机存储";yield break;}
                        bearer=reply.access_token;tokenUntil=Time.realtimeSinceStartup+Mathf.Max(0,reply.expires_in-60);hasSession=true;
                    }
                }
                if(action=="auto"){
                    int city=NearbyCity();
                    if(!asleep&&city>0&&diary.contacts.Exists(c=>c.follow&&c.id==ticket))
                        yield return PeopleCall(cfg,"share",ticket,city);
                    yield break;
                }
                if(action=="list"||action=="share"||action=="unlink"||action=="area"||action=="refresh"){
                    yield return PeopleCall(cfg,action,action=="list"?null:ticket,selectedCity,action=="refresh"?null:selectedFollow);yield break;
                }
                var data=new LinkRequest{action=action=="create"?"status":action,ticket=action=="accept"?ticket:""};
                using(var req=PostPair(cfg,"/rest/v1/rpc/distance_link",JsonUtility.ToJson(data),bearer)){
                    yield return req.SendWebRequest();
                    if(req.result!=UnityWebRequest.Result.Success){
                        if(req.responseCode==401)bearer="";
                        pairNote=req.responseCode==404?"请先安装邀请函数":"连接失败，请刷新确认";yield break;
                    }
                    var result=Decode<LinkReply>(req.downloadHandler.text);
                    if(result==null||result.status!="ok"){pairNote="邀请码无效、已使用或已过期";yield break;}
                    connections=result.count;
                    pin=result.code??"";pinUntil=Time.realtimeSinceStartup+result.remaining;
                    if(action=="cancel")pin="";
                    if(action=="issue")nextSync=t+5;
                    if(action=="create"&&page==Page.Pair&&inviting&&!asleep){yield return IssueAfterSignup(cfg);yield break;}
                    if(action=="accept"){
                        pairInput="";lastAdded=null;
                        yield return PeopleCall(cfg,"list");
                        if(page==Page.Pair){if(lastAdded!=null)OpenPerson(lastAdded);else Go(Page.Connections);}
                    }
                    pairNote=action=="accept"?"已连接":action=="issue"?"十分钟有效，使用一次后失效":action=="cancel"?"已撤销":"已同步";
                }
            }finally{pairBusy=false;}
        }
        IEnumerator IssueAfterSignup(PublicProject cfg){
            using(var req=PostPair(cfg,"/rest/v1/rpc/distance_link",JsonUtility.ToJson(new LinkRequest{action="issue",ticket=""}),bearer)){
                yield return req.SendWebRequest();
                var result=req.result==UnityWebRequest.Result.Success?Decode<LinkReply>(req.downloadHandler.text):null;
                if(result?.status!="ok"){pairNote="身份已创建，请重试生成邀请码";yield break;}
                pin=result.code??"";pinUntil=Time.realtimeSinceStartup+result.remaining;
                nextSync=t+5;pairNote="邀请码已生成";
            }
        }
        [Serializable] class Peer {
            public string id="",lease="";
            public int mine=0,theirs=0,gx=0,gy=0,uncertainty=0,areaLeft=0,mineLeft=0,age=0;
            [NonSerialized]public double received;
        }
        [Serializable] class PeerList { public Peer[] items=null; public int protocol=0; }
        Peer[] peers;
        int sendCity;
        string pending="",targetLink="";
        string PeerCity(int id)=>DistanceMusic.JourneyCities.Find(id)<0?"未分享":CityName(id);
        Lamp ListeningLamp(Lamp original){
            if(peers==null||string.IsNullOrEmpty(original.linkId))return original;
            var match=Array.Find(peers,p=>p.id==original.linkId);
            if(HasArea(match)){
                var at=Center(match.gx,match.gy);
                int nearby=MatchCity(at.Lat,at.Lon);
                var target=original.Copy();
                target.byHand=target.unplaced=false;
                if(nearby>0)target.place=nearby;
                return target;
            }
            if(match==null||JourneyCities.Find(match.theirs)<0)return original;
            var projected=original.Copy();
            projected.unplaced=false;projected.place=match.theirs;projected.byHand=false;
            return projected;
        }
        [Serializable] public class Contact {
            public string id,alias="";
            public bool follow,offered,region,withdraw,mutual;
        }
        bool wasPaused,sendFollow;
        int syncEpoch;
        string aliasInput="";
        Contact ContactFor(string id){
            var c=diary.contacts.Find(x=>x.id==id);
            if(c==null){c=new Contact{id=id};diary.contacts.Add(c);}
            return c;
        }
        float nextSync;
        bool quietSync,syncError;
        string lastAdded;
        void CreateLamp(Contact c){
            c.offered=true;
            if(diary.people.Count>=Capacity||diary.people.Exists(l=>l.linkId==c.id))return;
            int actor=diary.people.Count%8;
            diary.people.Add(new Lamp{place=diary.origin,actor=actor,line=-1,unplaced=true,
                name=string.IsNullOrEmpty(c.alias)?"朋友 "+(actor+1):c.alias,linkId=c.id});
        }
        void BeginPeerSync(){
            if(!hasSession||testing)return;
            nextSync=t+20;
            StartCoroutine(ForegroundSync(++syncEpoch,true));
        }
        void PollPeers(){
            if(!hasSession||testing||asleep||pairBusy||t<nextSync||pressing||throwing)return;
            if(page==Page.Name||page==Page.Under||page==Page.Cast||page==Page.Forget||
                page==Page.Restart||page==Page.SharedCity||page==Page.Story||
                (page==Page.Peers&&pending!="")||(page==Page.Listen&&editing>=0))return;
            nextSync=t+20;StartCoroutine(ForegroundSync(syncEpoch,false));
        }
        IEnumerator ForegroundSync(int epoch,bool publish){
            while(pairBusy&&epoch==syncEpoch)yield return null;
            if(epoch!=syncEpoch||asleep)yield break;
            string note=pairNote;var before=peers;
            quietSync=true;
            yield return PairCall("list","");
            quietSync=false;
            syncError=before==peers;
            nextSync=t+(syncError?8:page==Page.Pair?5:20);
            if(syncError){ExpireAreas(true);yield break;}
            pairNote=note;
            foreach(var c in diary.contacts.ToArray()){
                if(epoch!=syncEpoch||asleep||pairBusy)yield break;
                if(c.withdraw){yield return PairCall("share",c.id,0,false);if(c.withdraw)nextSync=t+8;}
            }
            if(!publish||epoch!=syncEpoch||!diary.contacts.Exists(c=>!c.withdraw&&(c.follow||c.region&&OwnArea(FindPeer(c.id)))))yield break;
            if(!phone.Locating&&(!phone.HasPosition||phone.PositionAge>10))LocateShare(false);
            while(epoch==syncEpoch&&phone.Locating)yield return null;
            foreach(var c in diary.contacts.ToArray()){
                if(epoch!=syncEpoch||asleep||pairBusy||page==Page.Peers&&pending!="")yield break;
                if(c.withdraw)continue;
                if(c.region&&CanSendArea&&OwnArea(FindPeer(c.id))){
                    yield return PairCall("refresh",c.id);continue;
                }
                int id=NearbyCity();
                if(id==0||!c.follow||!Array.Exists(peers,p=>p.id==c.id&&p.mine!=0&&p.mine!=id))continue;
                yield return PairCall("auto",c.id);
            }
        }
        void AliasView(){
            Label("你怎么称呼这个人",height*.23f,20,white);
            float y=height*.37f;
            Fill(52,y,286,56,rule,14);
            if(TouchScreenKeyboard.isSupported){
                if(Hit(52,y,286,56)&&keyboard==null)keyboard=TouchScreenKeyboard.Open(aliasInput,TouchScreenKeyboardType.Default,false,false,false,false,"",8);
                Label(aliasInput,y,18,white,false,56);
            }else{
                field??=new GUIStyle{font=body,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip};
                field.fontSize=Mathf.RoundToInt(18*scale);field.normal.textColor=field.focused.textColor=white;
                aliasInput=GUI.TextField(Box(52,y,286,56),aliasInput,8,field);
            }
            Label("只保存在本机，不发送给对方",y+75,13,fog);
            if(Main("保存称呼")){
                if(keyboard!=null){keyboard.active=false;keyboard=null;}
                ContactFor(targetLink).alias=aliasInput.Trim();
                var l=diary.people.Find(v=>v.linkId==targetLink);
                if(l!=null&&l.unplaced){l.name=aliasInput.Trim();BuildLights();}
                Save();pending="";pairNote="已保存在本机";
            }
        }
        IEnumerator PeopleCall(PublicProject cfg,string op,string recipient=null,int city=0,bool? follow=null){
            string json=op=="list"?"{\"op\":\"list\"}":
                "{\"op\":\""+op+"\",\"target\":\""+Guid.Parse(recipient)+"\",\"city\":"+
                (op=="share"&&city>0?city.ToString():"null")+"}";
            bool cell=op=="area"||op=="refresh";
            if(cell){
                json=AreaJson(op,recipient);
                if(json==null){pairNote="定位失效，请重新获取";yield break;}
            }
            bool legacy=false;
            PeerList list;
            double requested=Now;
            int requestEpoch=syncEpoch;
            while(true){
                using(var r=PostPair(cfg,"/rest/v1/rpc/"+(legacy?"distance_people":"distance_areas"),json,bearer)){
                    yield return r.SendWebRequest();
                    if(requestEpoch!=syncEpoch||asleep){nextSync=0;yield break;}
                    if(r.result!=UnityWebRequest.Result.Success){
                        if(r.responseCode==401)bearer="";
                        if(r.responseCode==404&&!legacy&&!cell){legacy=true;continue;}
                        pairNote=cell&&r.responseCode==404?"服务器尚未启用区域分享":"未收到服务器确认，请重试";
                        ExpireAreas(true);nextSync=t+5;yield break;
                    }
                    list=Decode<PeerList>(r.downloadHandler.text);
                    if(list?.items==null||Array.Exists(list.items,p=>p==null||!Guid.TryParse(p.id,out _))){
                        pairNote="无法读取连接";ExpireAreas(true);yield break;
                    }
                    areasLive=list.protocol==4;
                    foreach(var p in list.items)p.received=requested;
                    break;
                }
            }
            {
                bool changed=false,save=false;
                lastAdded=null;
                foreach(var entry in list.items){
                    var c=ContactFor(entry.id);
                    if(!c.offered){
                        if(!diary.people.Exists(l=>l.linkId==entry.id)){
                            lastAdded=entry.id;CreateLamp(c);changed=true;
                        }
                        c.offered=true;save=true;
                    }
                }
                if(lastAdded!=null&&pin.Length>0&&quietSync){pin="";pinUntil=0;}
                
                foreach(var lamp in diary.people){
                    if(string.IsNullOrEmpty(lamp.linkId))continue;
                    var other=Array.Find(list.items,p=>p.id==lamp.linkId);
                    if(other==null){
                        lamp.linkId="";save=changed=true;
                    }
                }
                peers=list.items;connections=peers.Length;
                if(diary.contacts.RemoveAll(c=>!Array.Exists(peers,x=>x.id==c.id))>0)save=true;
                if((op=="share"||op=="area")&&follow.HasValue&&FindPeer(recipient)!=null){
                    var contact=ContactFor(recipient);
                    contact.follow=op=="share"&&follow.Value&&city>0;
                    contact.region=op=="area"&&OwnArea(FindPeer(recipient));
                    contact.withdraw=false;save=true;
                }
                foreach(var c in diary.contacts){
                    if(c.region&&!OwnArea(FindPeer(c.id))){c.region=false;save=true;}
                    if(c.follow&&FindPeer(c.id)?.mine==0){c.follow=false;save=true;}
                }
                if(NeedsRoute())changed=true;
                syncError=false;
                if(save)Save();
                if(lastAdded!=null&&page==Page.Pair&&op=="list"&&quietSync&&pairInput.Length==0&&keyboard==null)
                    OpenPerson(lastAdded);
                if(changed){CancelTouch();destination=null;wash=0;BuildLights(true);}
                if(recipient==targetLink&&page==Page.Peers&&(follow.HasValue||op=="unlink")){
                    pending="";if(op=="unlink")Go(Page.Notes);
                }
                pairNote=op=="unlink"?"已解除连接":op=="list"?"已刷新":cell?"已分享附近区域":city==0?"已撤回":"已分享城市";
            }
        }
        static UnityWebRequest PostPair(PublicProject cfg,string path,string json,string token){
            var r=new UnityWebRequest(cfg.url+path,"POST");
            r.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            r.downloadHandler=new DownloadHandlerBuffer();r.redirectLimit=0;r.timeout=12;
            r.SetRequestHeader("Content-Type","application/json");
            r.SetRequestHeader("apikey",cfg.publishableKey);
            if(token!="")r.SetRequestHeader("Authorization","Bearer "+token);
            return r;
        }
    }
}
