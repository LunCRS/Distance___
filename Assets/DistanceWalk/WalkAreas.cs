using System;
using UnityEngine;
using DistanceNorth;
using DistanceMusic;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        // Only cell indices and the rounded-up error band leave the phone.
        const int LatitudeRows=40000;
        const double CellRadius=354;
        static int Columns(int gy)=>Math.Max(1,(int)Math.Round(80000*Math.Cos(((gy+.5)*180/LatitudeRows-90)*Math.PI/180)));
        static (int x,int y) Grid(double lat,double lon){
            int y=Math.Clamp((int)Math.Floor((lat+90)*LatitudeRows/180),0,LatitudeRows-1);
            int n=Columns(y);
            return (Math.Clamp((int)Math.Floor((lon+180)*n/360),0,n-1),y);
        }
        static City Center(int x,int y)=>new City(0,"", (y+.5)*180/LatitudeRows-90,(x+.5)*360/Columns(y)-180);
        static int Band(double error)=>error<=25?25:error<=50?50:error<=100?100:error<=200?200:500;
        static bool ValidCell(Peer p)=>p!=null&&p.gy>=0&&p.gy<LatitudeRows&&p.gx>=0&&p.gx<Columns(p.gy)
            &&p.uncertainty>0&&p.uncertainty<=500&&p.age>=0;
        bool CanSendArea=>phone.HasPosition&&phone.PositionAge>=0&&phone.PositionAge<=120&&phone.Accuracy>0&&phone.Accuracy<=500;
        static double Now=>Time.realtimeSinceStartupAsDouble;
        static int Elapsed(Peer p)=>(int)Math.Ceiling(Math.Max(0,Now-p.received));
        static bool OwnArea(Peer p)=>p!=null&&p.mineLeft>Elapsed(p)&&Guid.TryParse(p.lease,out _);
        static bool HasArea(Peer p)=>ValidCell(p)&&p.areaLeft>Elapsed(p);
        static bool RecentArea(Peer p)=>HasArea(p)&&p.age+Elapsed(p)<=120;
        bool areasLive;
        float areaCheck;
        [Serializable] class AreaPacket {
            public string op,target;
            public int gx,gy,uncertainty,age_s;
            public string lease;
        }
        string AreaJson(string op,string target){
            if(asleep||!CanSendArea)return null;
            var cell=Grid(phone.Latitude,phone.Longitude);
            var p=FindPeer(target);
            if(p==null||op=="refresh"&&(!OwnArea(p)||!ContactFor(target).region))return null;
            // Do not log or persist the payload. No exact coordinates or place name.
            return JsonUtility.ToJson(new AreaPacket{op=op,target=target,gx=cell.x,gy=cell.y,
                uncertainty=Band(phone.Accuracy),age_s=phone.PositionAge,
                lease=op=="refresh"?p.lease:Guid.Empty.ToString()});
        }
        public enum Hearing { Focus, Wide, Around }
        static Hearing Tier(double distance,double radius,double compass,bool recent){
            if(distance<=radius||!(distance>0))return Hearing.Around;
            double error=Math.Asin(radius/distance)*180/Math.PI+compass;
            if(error>30)return Hearing.Around;
            return recent&&error<=10?Hearing.Focus:Hearing.Wide;
        }
        static (GeoPath path,Hearing hearing) AreaRoute(double lat,double lon,double accuracy,double headingError,Peer p,bool recent){
            var route=GeoPath.From(lat,lon,Center(p.gx,p.gy));
            var mode=Tier(route.Meters,accuracy+p.uncertainty+CellRadius,headingError,recent);
            return (!route.Directional||mode==Hearing.Around)?(default,Hearing.Around):(route,mode);
        }
        (GeoPath path,Hearing hearing) ListeningRoute(Lamp lamp){
            var p=FindPeer(lamp.linkId);
            if(HasArea(p)){
                if(!RealPosition||phone.PositionAge>120||phone.Accuracy>500||phone.Accuracy<=0)return (default,Hearing.Around);
                double compass=diary.manual?0:!Sensors||phone.Error<0?12:Math.Ceiling(phone.Error/3)*3;
                return AreaRoute(phone.Latitude,phone.Longitude,phone.Accuracy,compass,p,RecentArea(p));
            }
            if(p!=null&&p.theirs!=0&&(RealPosition?MatchCity(phone.Latitude,phone.Longitude):diary.origin)==p.theirs)return (default,Hearing.Around);
            var path=PathOf(lamp);
            return (path,path.Directional?Hearing.Focus:Hearing.Around);
        }
        static bool Precise(Light l)=>l!=null&&l.s.path.Directional&&l.hearing==Hearing.Focus;
        static bool EqualRoute(Light l,Lamp next,(GeoPath path,Hearing hearing) route)=>
            l.lamp.place==next.place&&l.lamp.byHand==next.byHand&&l.lamp.unplaced==next.unplaced&&
            l.lamp.linkId==next.linkId&&l.hearing==route.hearing&&l.s.path.Directional==route.path.Directional&&
            Math.Abs(l.s.path.Bearing-route.path.Bearing)<.001&&Math.Abs(l.s.path.Meters-route.path.Meters)<1;
        bool NeedsRoute(){
            foreach(var l in lights){
                if(string.IsNullOrEmpty(l.original.linkId))continue;
                var next=ListeningLamp(l.original);
                if(!EqualRoute(l,next,ListeningRoute(next)))return true;
            }
            return false;
        }
        void RefreshRoutes(){
            if(!NeedsRoute())return;
            CancelTouch();destination=null;wash=0;BuildLights(true);
        }
        void ExpireAreas(bool offline=false){
            if(peers==null)return;
            foreach(var p in peers){
                if(p.areaLeft>0&&(offline||!HasArea(p)||Elapsed(p)>55)){
                    p.gx=p.gy=p.areaLeft=p.uncertainty=p.age=0;
                }
            }
            RefreshRoutes();
        }
        void CheckAreas(){
            if(t<areaCheck||peers==null)return;
            areaCheck=t+1;
            ExpireAreas();
        }
        string FromPeer(Peer p){
            if(p==null)return "暂未同步";
            if(HasArea(p))return RecentArea(p)?"附近区域 · 刚更新":"上次分享的区域";
            return PeerCity(p.theirs);
        }
        string MyRange(Contact c,Peer p){
            if(OwnArea(p)){
                int minutes=Math.Max(1,(p.mineLeft-Elapsed(p)+59)/60);
                return "区域 · 剩余 "+(minutes>=60?minutes/60+" 小时":minutes+" 分钟");
            }
            return p==null||p.mine==0?"不分享":(c.follow?"跟随 · ":"固定 · ")+PeerCity(p.mine);
        }
        string AreaInfo(){
            if(!phone.HasPosition)return phone.PositionMessage;
            if(!CanSendArea)return "定位不够准确或已过期，请重新定位";
            return "约 500 米方格 · 本次定位误差约 "+Band(phone.Accuracy)+" 米";
        }
    }
}
