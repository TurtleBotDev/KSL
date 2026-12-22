using KSL;

static partial class Tests
{
    static void CheckTinyDrone()
    {
        var code=Compile("experiments/TinyDrone/overdrive");
        var pad=new Frame{Body="Kerbin",Active=true,Landed=true,Delta=.02,Mass=9.41,LiquidFuel=378,
            Latitude=-.09720777,Longitude=-74.5576754,Altitude=74.7,NoseUp=1};
        using(var flight=new Flight(code))
        {
            var ready=flight.Step(pad);
            Check(ready.ChaseCamera && ready.Throttle==0 && !ready.Stage,"Overdrive enables chase view before ignition");
            pad.Sim=.58;
            Check(!flight.Step(pad).Stage,"Overdrive waits for the countdown");
            pad.Sim=.60;
            var ignition=flight.Step(pad);
            Check(ignition.Stage && ignition.Throttle>0 && !ignition.Done,"Overdrive launches from the pad");
            pad.Sim=.62;
            Check(!flight.Step(pad).Stage,"Overdrive stages once");
        }
        pad.Sim=0;
        using(var flight=new Flight(code))
        {
            flight.Step(pad);
            pad.Sim=.62;
            pad.Active=false;
            var cancelled=flight.Step(pad);
            Check(cancelled.Done && !cancelled.Stage,"cancel if pilot switches craft before ignition");
        }
        pad.Active=true;
        pad.Longitude+=.001;
        using(var flight=new Flight(code))
        {
            var stopped=flight.Step(pad);
            Check(stopped.Done && !stopped.Stage && !stopped.Throttle.HasValue,"reject a start away from the pad");
        }
    }
}
