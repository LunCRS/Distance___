using System;
using UnityEngine;
using DistanceMusic;
using DistanceNorth;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        // Retained for old diaries.
        public enum ShareMode { Off, Follow, Fixed }
        [Serializable] class PublicProject { public string url="",publishableKey=""; }
        bool locatingForShare;
        static int MatchCity(double lat,double lon){
            double best=50000;
            int id=0;
            foreach(var c in Cities){
                double d=GeoPath.From(lat,lon,c).Meters;
                if(d<best){best=d;id=c.Id;}
            }
            // Small additional footprints near the airport and Lingang, not a city-wide radius increase.
            if(id==0&&(GeoPath.From(lat,lon,new City(0,"",30.91,121.91)).Meters<17000||
                       GeoPath.From(lat,lon,new City(0,"",31.14,121.80)).Meters<16000))return 1796236;
            return id;
        }
        int NearbyCity(){
            if(!phone.HasPosition||phone.PositionAge>120||phone.Accuracy>10000)return 0;
            return MatchCity(phone.Latitude,phone.Longitude);
        }
        void LocateShare(bool prompt){
            locatingForShare=true;
            if(!phone.Locating)phone.Locate(prompt);
        }
        string LocationInfo(){
            if(!phone.HasPosition)return phone.PositionMessage;
            if(phone.PositionAge>120)return "定位已过期，请重新定位";
            if(phone.Accuracy>10000)return "定位误差过大，请重试";
            int id=NearbyCity();
            return id==0?"暂未匹配收录城市，可手选固定城市":"当前匹配  "+CityName(id);
        }
        void ChooseCity(int id,bool follow){
            sendCity=id;sendFollow=follow;pending="confirm";
            Go(Page.Peers);
        }
        Page personBack=Page.Notes;
        void OpenPerson(string id){
            personBack=page==Page.Connections?Page.Connections:Page.Notes;
            targetLink=id;pending="";pairNote="";Go(Page.Peers);
        }
        void ConnectionsView(){
            Header("添加");if(page!=Page.Connections)return;
            Heading("留一盏声音",diary.people.Count>=Capacity?"已满五盏，新朋友会留在其他联系人中":"邀请朋友，或只把记忆留在自己这里");
            if(diary.people.Count<Capacity&&Row("自己留一盏","选择声音",176)){New();return;}
            if(Row("邀请朋友","生成邀请码",236)){Invite(true);return;}
            if(Row("输入邀请码","加入朋友",296)){Invite(false);return;}
            var extras=diary.contacts.FindAll(c=>!diary.people.Exists(l=>l.linkId==c.id));
            if(extras.Count>0){
                Word("其他联系人",30,373,320,32,14,fog);
                contactOffset=Math.Min(contactOffset,(extras.Count-1)/3*3);
                for(int j=0;j<3&&contactOffset+j<extras.Count;j++){
                    var c=extras[contactOffset+j];
                    if(Row(ContactName(c),FromPeer(FindPeer(c.id)),409+j*57)){OpenPerson(c.id);return;}
                }
                if(extras.Count>3&&Button("下一组",120,590,150))contactOffset=contactOffset+3>=extras.Count?0:contactOffset+3;
            }
            if(syncError&&Button("重新同步",117,height-68,156))nextSync=0;
        }
        int contactOffset;
        string ContactName(Contact c){
            var l=diary.people.Find(x=>x.linkId==c.id);
            return !string.IsNullOrEmpty(c.alias)?c.alias:l!=null?l.Label:"新朋友";
        }
        Peer FindPeer(string id)=>peers==null||string.IsNullOrEmpty(id)?null:Array.Find(peers,p=>p.id==id);
        void Withdraw(Contact c){
            if(pairBusy)return;
            c.follow=c.region=false;c.withdraw=true;Save();
            sendCity=0;sendFollow=false;pending="";
            PairAction("share");nextSync=t+5;
        }
        void ListenTo(Lamp lamp){
            if(lamp.hidden){lamp.hidden=false;Save();BuildLights();}
            var l=lights.Find(v=>v.original==lamp);
            if(l==null)return;
            solo=l;stopped=false;Go(Page.Far);
        }
        void PeersView(){
            Header(pending=="choose"||pending=="locate"||pending=="region"||pending=="confirm"?"我的分享":"朋友");
            if(page!=Page.Peers)return;
            var peer=FindPeer(targetLink);
            var c=diary.contacts.Find(x=>x.id==targetLink);
            if(peer==null||c==null){
                Label(pairBusy?"正在同步":c==null?"连接已解除":"连接暂不可用",height*.32f,18);
                if(c!=null&&Button(c.withdraw?"撤回等待确认":"撤回我的分享",85,height*.51f,220)&&!pairBusy){pending="withdraw";return;}
                if(pending=="withdraw"&&c!=null&&Button("确认撤回",95,height*.62f,200,true))Withdraw(c);
                if(Main(c==null?"回到手记":"重新获取")){pending="";if(c==null)Go(Page.Notes);else nextSync=0;}
                return;
            }
            if(pending=="alias"){AliasView();return;}
            var lamp=diary.people.Find(l=>l.linkId==peer.id);
            string name=ContactName(c);
            if(pending==""){
                Heading(name,"对方分享 · "+FromPeer(peer));
                var light=lights.Find(x=>x.original==lamp);
                string hint=HasArea(peer)&&!RealPosition?"使用当前位置后，可估算区域方向":
                    light!=null&&light.hearing==Hearing.Around?"无需转向，可直接聆听":
                    light!=null&&light.hearing==Hearing.Wide?"大致方向 · 不必精确对准":"";
                Word(hint,30,165,338,28,12,ash);
                if(Row("本机称呼","编辑",203)){aliasInput=c.alias;pending="alias";return;}
                if(Row("声音与话语",lamp==null?"留一盏":lamp.line<0?"留一句话":"编辑",262)){
                    if(lamp==null){
                        if(diary.people.Count>=Capacity){pairNote="已满五盏，请先腾出一盏";return;}
                        CreateLamp(c);Save();BuildLights();lamp=diary.people.Find(l=>l.linkId==peer.id);
                    }
                    Edit(diary.people.IndexOf(lamp));return;
                }
                if(Row("我的分享",c.withdraw?"撤回待确认":MyRange(c,peer),321)){pending="choose";pairNote="";return;}
                if(Row("共同聆听",c.mutual?(Now<mutualRetry?"暂不可用":"已开启"):"关闭",379)){pending="mutual";pairNote="";return;}
                if(HasArea(peer)&&(!RealPosition||phone.PositionAge>120||phone.Accuracy>500)&&Row("我的位置","选择聆听起点",437)){OpenHere();return;}
                if(Button("解除连接",110,Mathf.Min(height-185,515),170))pending="unlink";
                if(lamp!=null&&Main("去聆听")){ListenTo(lamp);return;}
            }else if(pending=="mutual"){
                Heading("共同聆听","仅对"+name+"生效");
                Label("彼此都在听时，音乐里会多出一件乐器",height*.32f,15,white);
                Label("轻触光点，给对方一声回应",height*.32f+40,15,white);
                Label("同步短暂的聆听状态与轻触，不传录音",height*.32f+102,13,ash);
                Label("双方都开启才会相和，随时可关闭",height*.32f+133,13,ash);
                if(Main(c.mutual?"关闭共同聆听":"开启共同聆听")){
                    c.mutual=!c.mutual;Save();pending="";pairNote="";
                }
            }else if(pending=="choose"){
                Heading("分享给"+name,"仅对这个人设置，随时可撤回");
                if(Row("不分享",peer.mine==0&&!OwnArea(peer)&&!c.withdraw&&!syncError?"已关闭":"撤回",188)){
                    if(peer.mine==0&&!OwnArea(peer)&&!c.withdraw&&!syncError)pending="";else ChooseCity(0,false);return;
                }
                if(Row("固定城市","手动选择",246)){Go(Page.SharedCity);return;}
                if(Row("跟随城市","打开时更新",304)){pending="locate";LocateShare(true);return;}
                if(Row("附近区域",areasLive?"约 500 米 · 24 小时":"服务器待更新",362)){
                    if(!areasLive){pairNote="请先安装 004 区域分享脚本";return;}
                    pending="region";LocateShare(true);return;
                }
                Label("目前 · "+MyRange(c,peer),455,14,ash);
            }else if(pending=="locate"||pending=="region"){
                bool area=pending=="region";
                Heading(area?"附近区域":"跟随城市","仅分享给"+name+" · 打开或回到前台时更新");
                Label(area?AreaInfo():LocationInfo(),height*.34f,14,white);
                Label(area?"对方会收到约 500 米方格，可能推断常去区域":"只发送城市编号，同城时无需寻找方向",height*.34f+66,13);
                Label(area?"24 小时后停止，更新不会自动延长授权":"若没有匹配的城市，可以手动选择",height*.34f+105,13);
                bool ok=area?CanSendArea:NearbyCity()!=0;
                if(Application.platform!=RuntimePlatform.Android&&Main("改用固定城市")){Go(Page.SharedCity);return;}
                if(Application.platform==RuntimePlatform.Android&&!phone.Locating&&!pairBusy&&Main(ok?area?"确认分享 24 小时":"分享 "+CityName(NearbyCity()):"重新定位")){
                    if(!ok){LocateShare(true);return;}
                    sendFollow=!area;sendCity=area?0:NearbyCity();PairAction(area?"area":"share");
                }
            }else{
                bool remove=pending=="unlink";
                Heading(remove?"解除与"+name+"的连接？":sendCity==0?"撤回我的分享？":"分享给"+name,remove?"双方将停止共享位置":"只修改我分享给这个人的位置");
                Label(remove?"保留本机称呼与话语":sendCity==0?"停止更新并撤回之前的分享":"固定城市 · "+CityName(sendCity),height*.38f,18,white);
                if(!pairBusy&&Button("取消",120,height*.55f,150))pending="";
                if(!pairBusy&&Main(remove?"确认解除":sendCity==0?"确认撤回":"确认分享")){
                    if(!remove&&sendCity==0)Withdraw(c);
                    else PairAction(remove?"unlink":"share");
                }
            }
            if(pending=="mutual")return;
            if(pending==""){
                if(!string.IsNullOrEmpty(pairNote)&&!quietSync)Label(pairNote,height-127,12,ash);
                return;
            }
            Label(c.withdraw?"撤回尚未确认，联网后重试":pairBusy&&!quietSync?"正在同步…":pairNote,height-154,13,ash);
        }
    }
}
