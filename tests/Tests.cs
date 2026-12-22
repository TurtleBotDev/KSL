using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using KSL;

static partial class Tests
{
    static int passed;
    static void Check(bool test, string description)
    {
        if (!test) throw new Exception("Failed: "+description);
        Console.WriteLine("PASS "+description);
        passed++;
    }
    static string Compile(string dir)
    {
        var job = new Compilation(dir);
        while (!job.Finished) Thread.Sleep(5);
        if (job.Error != null) throw new Exception(job.Error);
        return job.Code;
    }
    static void CheckHover()
    {
        var code = Compile("Programs/Hover");
        foreach (double twr in new[]{1.15,1.5,2.5,5.0})
        using (var flight = new Flight(code))
        {
            var f = new Frame {Active=true,Landed=true,Radar=6,Delta=0.02};
            var o = flight.Step(f);
            Check(!o.Stage && o.Throttle==null && !o.Done,"Hover waits for Launch");
            o=flight.Step(f,1);
            Check(o.Stage && o.Throttle>0 && o.Elevation==90,"Launch and point straight up");
            double peak=0, throttle=0;
            for(int i=1;i<=2250;i++)
            {
                // Vertical point mass on Kerbin with fuel burn and a short engine lag.
                f.Sim=i*f.Delta;
                throttle += (o.Throttle.Value-throttle)*0.25;
                f.Vertical += 9.81*(twr*throttle/(1-0.003*f.Sim)-1)*f.Delta;
                if(f.Radar<=6 && f.Vertical<0) f.Vertical=0;
                f.Radar += f.Vertical*f.Delta;
                f.Landed=f.Radar<=6;
                peak=Math.Max(peak,f.Radar);
                if(i==1600) f.Vertical-=3;
                o=flight.Step(f);
                if(o.Stage || o.Elevation!=90 || o.Done) throw new Exception("Lost hold or staged twice");
            }
            Console.WriteLine($"TWR {twr} peak {peak:F2}, final {f.Radar:F2} m, speed {f.Vertical:F3} m/s");
            Check(Math.Abs(f.Radar-100)<0.3 && Math.Abs(f.Vertical)<0.1,"settles after a disturbance");
            o=flight.Step(f,2);
            Check(o.Done && o.Throttle==0 && !o.Heading.HasValue,"cut throttle and release");
        }
        using(var flight=new Flight(code))
        {
            var o=flight.Step(new Frame{Active=true,Radar=130,Vertical=3,Delta=0.02});
            Check(!o.Stage && o.Elevation==90 && o.Throttle<0.5,"airborne start above target without staging");
        }
    }
    static int Main()
    {
        try
        {
            Engine.Load(".build");
            var installed = new Loadout("assent");
            installed.Set("assent",false);
            Check(!new Loadout(installed.Serialize()).Contains("assent"),"empty vessel loadout persists");
            installed.Set("Space | %",true);
            installed.Set("Hover",true);
            var clone=new Loadout(installed.Serialize());
            Check(clone.Contains("Space | %") && clone.Contains("hover") && !clone.Contains("assent"),"loadout names round-trip");
            var clock=new Frame{Active=true,UT=70};
            using(var vm=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {warp,wait}=r('ksl');warp.setRate(3); await wait.tick(); warp.cancel(); await wait.tick(); console.log(await warp.forSeconds(60));}]]))"))
            {
                Check(vm.Step(clock).Rate==3 && vm.Step(clock).Rate==1,"set and cancel warp");
                Check(vm.Step(clock).WarpTo==130,"timed warp uses universal time");
                clock.AutoWarp=true; clock.Rate=5;
                Check(vm.Step(clock).WarpTo==null && !vm.Step(clock).Done,"no duplicate command");
                clock.UT=130; clock.Rate=1; clock.AutoWarp=false;
                var end=vm.Step(clock);
                Check(end.Done && end.Lines[0]=="true","warp resumes after rails");
            }
            using(var vm=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=()=>r('ksl').warp.setRate(2)]]))"))
            {
                bool rejected=false;
                try {vm.Step(new Frame{Active=false});} catch(Exception e){rejected=e.Message.Contains("active vessel");}
                Check(rejected,"inactive vessel cannot set warp");
            }
            using(var vm=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {vessel:{orbit:o},wait}=r('ksl');console.log(o.phase.Mun,o.next.body,o.next.seconds,o.next.periapsis,o.period,o.eastSpeed,o.timeToPeriapsis);await wait.tick();console.log(o.phase.Mun,o.phase.Kerbin,o.next);}]]))"))
            {
                var sample=new Frame {NextBody="Mun",Transition=14935,NextPe=51897,Period=2148,OrbitEast=2975,TimeToPe=900};
                sample.Bearings["Mun"]=124;
                Check(vm.Step(sample).Lines[0]=="124 Mun 14935 51897 2148 2975 900","orbital telemetry is available at ignition");
                sample.Bearings.Clear();sample.Bearings["Kerbin"]=-165;
                sample.NextBody=null;
                Check(vm.Step(sample).Lines[0]=="undefined -165 undefined","old SOI and phase fields clear on handoff");
            }
            CheckTelemetry();
            CheckTinyDrone();
            CheckSolar();
            CheckLinks();
            CheckHoverslam();
            CheckHopper();
            CheckAero();
            CheckInstruments();
            CheckFuel();
            CheckSeparation();
            CheckFinalBurn();
            if (Directory.Exists("Programs/Hover")) CheckHover();
            var sw = Stopwatch.StartNew();
            var code = Compile("Programs/assent");
            Console.WriteLine("TypeScript cold compilation: "+sw.ElapsedMilliseconds+" ms");
            Frame f = new Frame { Active=true, Landed=true, Name="Demo 🚀", Delta=0.02 };
            using (var flight = new Flight(code))
            {
                var o = flight.Step(f);
                Check(!o.Stage && o.Widgets.Count==3 && o.Lines.Count==2,"countdown and panel");
                sw.Restart();
                int stages = 0;
                for (int i=1;i<=150;i++)
                {
                    f.Sim=i*0.02;
                    o=flight.Step(f);
                    if(o.Stage) stages++;
                }
                Check(stages==1 && o.Stage && o.Throttle==1 && o.Heading==90,"one stage at T+3");
                f.Landed=false; f.Active=false;
                for (int i=151;i<1151;i++)
                {
                    f.Radar=(i-150)*20;
                    f.Sim=i*0.02;
                    o=flight.Step(f);
                    if (o.Stage) stages++;
                }
                Check(o.Elevation<60 && o.Elevation>45 && stages==1,"continues turning on loaded inactive craft");
                Console.WriteLine("1150 physics ticks: "+sw.ElapsedMilliseconds+" ms");
                f.Apoapsis=80000;
                o=flight.Step(f);
                Check(o.Done && o.Throttle==0 && o.Heading==null,"cutoff at target");
            }
            using (var flight = new Flight(code))
                Check(flight.Step(f).Done,"refuses launch on inactive or airborne craft");
            f.Active=f.Landed=true;
            using (var flight = new Flight(code))
            {
                flight.Step(f);
                f.Sim+=1;
                var aborted=flight.Step(f,2);
                Check(aborted.Done && !aborted.Stage,"abort button cancels countdown");
            }
            var root=Directory.CreateDirectory(Path.Combine(".build","Checks-"+Guid.NewGuid())).FullName;
            var path=Projects.Create(root,"Alpha",true);
            string dir=Path.GetDirectoryName(path);
            Check(Projects.List(root).Length==1 && Path.GetFileName(path)=="main.ts","folder discovery");
            var doc=new Document();
            doc.Open(path);
            File.WriteAllText(path,"// external");
            doc.Refresh();
            Check(doc.Text=="// external" && !doc.Dirty,"external refresh");
            doc.Text="// local";
            File.WriteAllText(path,"// conflict");
            bool blocked=false;
            try {doc.Save();} catch(IOException) {blocked=true;}
            Check(blocked && doc.Conflict && File.ReadAllText(path)=="// conflict","conflict protects both copies");
            doc.Save(true);
            Check(!doc.Dirty && File.ReadAllText(path)=="// local","explicit overwrite");
            var helper=Projects.Create(dir,"helper",false);
            File.WriteAllText(helper,"export const double = (x: number) => 2*x;");
            File.WriteAllText(path,@"import {double} from './helper';
import {terminal,wait,vessel,extra,controls} from 'ksl';
async function main() {
 controls.chaseCamera = true;
 const msg: string = await terminal.input('Say something');
 await wait.until(() => vessel.altitude > 100);
 console.log(msg,double(extra.value),vessel.name);
 controls.throttle = 0.5;
 controls.chaseCamera = false;
}");
            using (var flight = new Flight(Compile(dir)))
            {
                var prompt=flight.Step(f);
                Check(prompt.Input && prompt.ChaseCamera,"async terminal input with chase camera");
                var waiting=flight.Step(f,-1,"hi 🚀");
                Check(!waiting.Done && waiting.ChaseCamera,"camera persists while awaiting predicate");
                f.Altitude=150; f.Extra["value"]=21;
                var result=flight.Step(f);
                Check(!result.ChaseCamera,"release camera");
                Check(result.Done && result.Lines[0]=="hi 🚀 42 Demo 🚀" && result.Throttle==0.5f,
                    "relative TypeScript import, Unicode, live telemetry, plain main");
            }
            File.WriteAllText(path,"const x: number = ;");
            bool syntax=false;
            try { Compile(dir); } catch(Exception e) {syntax=e.Message.Contains("main.ts:1:");}
            Check(syntax,"syntax diagnostics with location");
            foreach(var failure in new[]{"while(true){}","throw Error('oops')","require('../outside')",
                "require('ksl').controls.throttle=NaN","require('ksl').controls.chaseCamera=1","while(true) await Promise.resolve()"})
            {
                bool failed=false;
                using (var flight=new Flight("install(new Map([['main.ts',(require,m)=>m.exports.main=async()=>{"+failure+"}]]))"))
                {
                    try { flight.Step(f); }
                    catch(Exception e) {failed=failure.StartsWith("while") ? e is TimeoutException : !(e is TimeoutException);}
                }
                Check(failed,"halts: "+failure);
            }
            Console.WriteLine(passed+" checks passed");
            return 0;
        }
        catch (Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}
