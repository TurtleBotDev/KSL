using System;
using KSL;

static partial class Tests
{
    static void CheckHoverslam()
    {
        var code = Compile("Programs/hoverslam");
        TestApproach(code, 500, -280, 120, 27, -5, -46, 1.7, 0.55);
        TestApproach(code, 250, 90, -65, -19, 13, -25, 2.1, 0.35);
        TestApproach(code, 105, 0, 0, -7, 3, -11, 1.4, 0.6);
        TestApproach(code, 120, 0, 0, 0, 0, -18, 2, 0.5);
        TestApproach(code, 750, -480, -270, 17, 25, -65, 1.55, 0.95);
        TestApproach(code, 150, 50, 30, 8, -3, -18, 4, 0.68);
        TestApproach(code, 260, -165, 16, 25, 1, -35, 4.2, 0.5);
        TestApproach(code, 300, -100, -70, -12, -10, -35, 3.5, 0.5);
        TestApproach(code, 300, -50, -12, -6, -3, 24, 4, 0.72);
        foreach(var f in new[]{new Frame{Active=true,Landed=true,Latitude=-0.097207,Longitude=-74.557673},
            new Frame{Active=true,Latitude=0,Longitude=0}})
        using(var flight=new Flight(code))
        {
            var output=flight.Step(f);
            Check(output.Done && !output.Stage && output.Throttle==null && output.Heading==null,
                "hoverslam refuses grounded or distant start");
        }
    }

    // Simplified stock Kerbin point mass. Delay engine and attitude changes.
    static void TestApproach(string code, double h, double x, double y, double vx, double vy,
                             double vz, double twr, double lag)
    {
        const double dt=0.02, deg=Math.PI/180;
        double throttle=0, east=0, north=0;
        var f=new Frame{Active=true,Delta=dt};
        using(var flight=new Flight(code))
        {
            bool coasted=false,lit=false;
            for(int i=0;i<9000;i++)
            {
                f.Sim=i*dt;
                f.Altitude=h+73;
                f.Radar=h;
                f.Body="Kerbin"; f.Gravity=9.81; f.Mass=10*(1-0.0015*f.Sim);
                f.Available=98.1*twr;
                f.Clearance=Math.Max(0,h-6);
                f.East=vx;f.North=vy;
                f.Longitude=(x/(600000*deg))-74.557673+(lag>0.5 ? 360 : 0);
                f.Latitude=y/(600000*deg)-0.097207;
                f.Vertical=vz;
                f.Speed=Math.Sqrt(vx*vx+vy*vy+vz*vz);
                f.Landed=h<=6;
                var o=flight.Step(f);
                if(o.Stage) throw new Exception("Unexpected staging");
                if(f.Landed)
                {
                    var miss=Math.Sqrt(x*x+y*y);
                    var drift=Math.Sqrt(vx*vx+vy*vy);
                    Console.WriteLine($"hoverslam at {f.Sim:F2}s: {miss:F2} m off centre, vertical {vz:F2}, drift {drift:F2} m/s");
                    Check(lit && (twr!=2 || coasted) && o.Done && o.Throttle==0 && o.Elevation==null && miss<4 && Math.Abs(vz)<2 && drift<1,
                        "touchdown and throttle cut");
                    return;
                }
                if(o.Done || !o.Heading.HasValue || !o.Throttle.HasValue) throw new Exception("Unexpected exit");
                if (o.Throttle==0 && !lit) coasted=true;
                else if(o.Throttle>0 && !lit) {lit=true; Console.WriteLine($"First burn h={h:F1} v={vz:F1} coast={coasted}");}
                throttle+=(o.Throttle.Value-throttle)*0.25;
                var tilt=Math.Cos(o.Elevation.Value*deg);
                east+=(tilt*Math.Sin(o.Heading.Value*deg)-east)*dt/lag;
                north+=(tilt*Math.Cos(o.Heading.Value*deg)-north)*dt/lag;
                var accel=9.81*throttle*twr/(1-0.0015*f.Sim);
                vx+=accel*east*dt;
                vy+=accel*north*dt;
                vz+=(accel*Math.Sqrt(1-east*east-north*north)-9.81)*dt;
                x+=vx*dt; y+=vy*dt; h+=vz*dt;
            }
            throw new Exception($"Didn't land: {x}, {y}, {h}");
        }
    }
}
