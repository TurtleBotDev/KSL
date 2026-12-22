using System;
using KSL;

static partial class Tests
{
    static void CheckHopper()
    {
        var code = Compile("Programs/grassHopper");
        TestHop(code, false);
        TestHop(code, true);
    }

    static void TestHop(string code, bool lowFuel)
    {
        const double dt = 0.02, rad = Math.PI / 180, pad = 72.47, roof = 175.55;
        var f = new Frame { Active=true, Body="Kerbin", Landed=true, Gravity=9.81, Mass=97,
            LiquidFuel=lowFuel ? 2000 : 6480, Oxidizer=7920, Delta=dt, Latitude=-0.09720777, Longitude=-74.5576754, Altitude=pad+9 };
        using (var noFlight = new Flight(code))
        {
            f.Longitude=15;
            var invalid=noFlight.Step(f);
            Check(invalid.Done && !invalid.Stage && !invalid.Throttle.HasValue,"grassHopper checks the launch site");
            f.Longitude=-74.5576754;
        }
        using (var cancel = new Flight(code))
        {
            var start=cancel.Step(f);
            f.Sim=1.1;
            var stop=cancel.Step(f,2);
            Check(!start.Stage && !stop.Stage && stop.Done,"grassHopper countdown cancellation");
        }
        using (var flight = new Flight(code))
        {
            double x=0,y=0,h=pad,tx=0,ty=0,throttle=0,lastContact=-10;
            int landings=0, stages=0;
            bool airborne=false,stopping=false;
            for(int i=0;i<20000;i++)
            {
                f.Sim=i*dt;
                f.Latitude=-0.09720777+y/(600000*rad);
                f.Longitude=360-74.5576754+x/(600000*rad);
                f.Altitude=h+9;
                double deck=Math.Abs(x+626)<13 && Math.Abs(y-4.4)<9 ? roof : pad;
                f.Radar=f.Altitude-deck;
                f.Clearance=h-deck;
                f.Speed=Math.Sqrt(f.Vertical*f.Vertical+f.East*f.East+f.North*f.North);
                bool click=landings==2 && airborne && !stopping;
                if(click) stopping=true;
                var o=flight.Step(f,click ? 2 : -1);
                if(o.Stage)
                {
                    stages++;
                    Check(f.Sim>=3 && stages==1,"grassHopper stages once after countdown");
                    f.Available=3750;
                }
                if(o.Done)
                {
                    Check(landings==(lowFuel ? 1 : 3) && f.Landed && o.Throttle==0 && !o.Heading.HasValue,
                        lowFuel ? "grassHopper stays landed on low fuel" : "grassHopper repeats then stops on the requested landing");
                    return;
                }
                double tilt=Math.Cos((o.Elevation??90)*rad);
                tx+=(tilt*Math.Sin((o.Heading??0)*rad)-tx)*dt/0.85;
                ty+=(tilt*Math.Cos((o.Heading??0)*rad)-ty)*dt/0.85;
                throttle+=((o.Throttle??0)-throttle)*dt/0.08;
                double force=throttle*f.Available;
                double used=force*dt/3100;
                f.Mass-=used;
                f.LiquidFuel-=used*90;
                f.Oxidizer-=used*110;
                f.Vertical+=(force/f.Mass*Math.Sqrt(1-tx*tx-ty*ty)-f.Gravity)*dt;
                f.East+=force/f.Mass*tx*dt;
                f.North+=force/f.Mass*ty*dt;
                h+=f.Vertical*dt; x+=f.East*dt; y+=f.North*dt;
                if(h>deck)
                {
                    if(!airborne && f.Sim-lastContact<3) throw new Exception("Premature liftoff");
                    airborne=true; f.Landed=false;
                    if(x < -560 && x > -610 && h < roof) throw new Exception("Hit VAB wall");
                }
                else
                {
                    if(airborne)
                    {
                        bool onRoof=landings%2==0;
                        double dx=x+(onRoof ? 625.85 : 0),dy=y-(onRoof ? 4.4 : 0);
                        double error=Math.Sqrt(dx*dx+dy*dy);
                        Console.WriteLine($"grassHopper contact at {f.Sim:F1}s, error {error:F2} m, vertical speed {f.Vertical:F2} m/s");
                        Check(error<2 && f.Vertical > -3 && (deck==roof)==onRoof,"grassHopper on target");
                        lastContact=f.Sim; landings++;
                    }
                    airborne=false; f.Landed=true; h=deck; f.Vertical=f.East=f.North=0;
                }
            }
            throw new Exception("grassHopper failed to finish three legs");
        }
    }
}
