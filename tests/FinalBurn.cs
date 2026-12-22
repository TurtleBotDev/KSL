using System;
using System.IO;
using KSL;

static partial class Tests
{
    // Replay the transition from retrograde braking on a representative
    // stock Vector booster.
    static void CheckFinalBurn()
    {
        var dir=Directory.CreateDirectory(Path.Combine(".build","Checks-"+Guid.NewGuid())).FullName;
        File.Copy("Programs/orbitalSlam/landing.ts",Path.Combine(dir,"main.ts"));
        File.Copy("Programs/orbitalSlam/predict.ts",Path.Combine(dir,"predict.ts"));
        var code=Compile(dir);
        foreach(var lag in new[]{0.45,0.8})
        using(var vm=new Flight(code))
        {
            const double dt=.02, rad=Math.PI/180;
            var f=new Frame { Active=true, Body="Kerbin", Mass=50.5, Gravity=9.8, Delta=dt,
                Vertical=-48, East=30, North=-.6, Available=3800 };
            double x=-43, y=-190,h=4580, throttle=.55, tx=-.58, ty=0, coast=0, ignition=0;
            bool burning=false;
            for(int i=0;i<6000;i++)
            {
                f.Sim=dt*i;
                f.Altitude=h+81.6; f.Clearance=h; f.Radar=h+9.2;
                f.Latitude=y/(600000*rad)-.09720777;
                f.Longitude=x/(600000*rad)-74.5576754;
                f.NoseUp=Math.Sqrt(1-tx*tx-ty*ty);
                f.Speed=Math.Sqrt(f.Vertical*f.Vertical+f.East*f.East+f.North*f.North);
                f.Drag=0.5*1.22*Math.Exp(-h/8000)*f.Speed*f.Speed*9/1000;
                var o=vm.Step(f);
                if(o.Stage || o.Done || !o.Heading.HasValue || !o.Throttle.HasValue) throw new Exception("Unexpected final burn output");
                if(o.Throttle==0)
                {
                    if(burning) throw new Exception("Interrupted final burn");
                    coast+=dt;
                }
                else if(coast>0 && !burning)
                {
                    burning=true;
                    ignition=h;
                }
                throttle+=(o.Throttle.Value-throttle)*.3;
                var tilt=Math.Cos(o.Elevation.Value*rad);
                tx+=(tilt*Math.Sin(o.Heading.Value*rad)-tx)*dt/lag;
                ty+=(tilt*Math.Cos(o.Heading.Value*rad)-ty)*dt/lag;
                var accel=throttle*f.Available/f.Mass;
                var drag=f.Drag/f.Speed/f.Mass;
                f.Vertical+=(accel*f.NoseUp-9.8-drag*f.Vertical)*dt;
                f.East+=(tx*accel-drag*f.East)*dt;
                f.North+=(ty*accel-drag*f.North)*dt;
                x+=dt*f.East; y+=dt*f.North; h+=dt*f.Vertical;
                f.Mass-=throttle*f.Available*dt/2960;
                if(h<=0) break;
            }
            double miss=Math.Sqrt(x*x+y*y);
            Console.WriteLine($"Final burn: {coast:F1}s free, lit at {ignition:F1} m, miss {miss:F2} m, drift {f.East:F2},{f.North:F2}, vertical {f.Vertical:F2}");
            Check(coast>12 && burning && ignition<1800 && h<=0 && f.Vertical>-2 &&
                miss<5 && Math.Abs(f.East)<1.5 && Math.Abs(f.North)<1.5,"ballistic coast then single landing burn");
            f.Landed=true;
            var end=vm.Step(f);
            Check(end.Done && end.Throttle==0 && end.Heading==null,"orbitalSlam cuts on contact");
        }
    }
}
