using System;

namespace DistanceNorth
{
    public readonly struct City
    {
        public readonly int Id;
        public readonly string Name;
        public readonly double Lat, Lon;
        public City(int id, string name, double lat, double lon) {
            Id=id; Name=name; Lat=lat; Lon=lon;
        }
    }

    public readonly struct GeoPath
    {
        public readonly double Meters, Bearing;
        public readonly bool Directional;
        GeoPath(double distance,double bearing,double error) {
            Meters=distance;
            Directional=distance>Math.Max(1,error);
            Bearing=Directional?(bearing+360)%360:0;
        }

        // A remembered direction only. The virtual range is used solely for the mix.
        public static GeoPath ByBearing(double azimuth,double virtualRange)
            => new GeoPath(virtualRange,azimuth,0);

        // Vincenty's inverse on WGS84. Angles in degrees at the boundary, radians inside.
        public static GeoPath From(double lat,double lon,City target,double error=0) {
            if(!(Math.Abs(lat)<=90 && Math.Abs(lon)<=180 && Math.Abs(target.Lat)<=90 &&
                 Math.Abs(target.Lon)<=180 && error>=0)) throw new ArgumentOutOfRangeException();
            const double rad=Math.PI/180, a=6378137, f=1/298.257223563, b=a*(1-f);
            double p=lat*rad, q=target.Lat*rad, L=((target.Lon-lon+540)%360-180)*rad;
            double u=Math.Atan((1-f)*Math.Tan(p)), v=Math.Atan((1-f)*Math.Tan(q));
            double su=Math.Sin(u), cu=Math.Cos(u), sv=Math.Sin(v), cv=Math.Cos(v);
            double lambda=L;
            for(int i=0;i<100;i++) {
                double x=cv*Math.Sin(lambda), y=cu*sv-su*cv*Math.Cos(lambda);
                double s=Math.Sqrt(x*x+y*y), c=su*sv+cu*cv*Math.Cos(lambda);
                if(s<1e-15) return new GeoPath(c<0?20003931.459:0,0,double.PositiveInfinity);
                double sigma=Math.Atan2(s,c), alpha=cu*x/s;
                double k=Math.Max(0,1-alpha*alpha);
                double m=k<1e-15?0:c-2*su*sv/k;
                double C=f/16*k*(4+f*(4-3*k));
                double next=L+(1-C)*f*alpha*(sigma+C*s*(m+C*c*(2*m*m-1)));
                if(Math.Abs(next-lambda)<1e-12) {
                    double z=k*(a*a-b*b)/(b*b);
                    double A=1+z/16384*(4096+z*(-768+z*(320-175*z)));
                    double B=z/1024*(256+z*(-128+z*(74-47*z)));
                    double delta=B*s*(m+B/4*(c*(2*m*m-1)-B/6*m*(4*s*s-3)*(4*m*m-3)));
                    return new GeoPath(b*A*(sigma-delta),Math.Atan2(x,y)/rad,error);
                }
                lambda=next;
            }
            // Nearly antipodal points have poorly conditioned bearings. Avoid a false direction.
            double dot=Math.Sin(p)*Math.Sin(q)+Math.Cos(p)*Math.Cos(q)*Math.Cos(L);
            return new GeoPath(6371008.8*Math.Acos(Math.Min(1,Math.Max(-1,dot))),0,double.PositiveInfinity);
        }
    }
}
