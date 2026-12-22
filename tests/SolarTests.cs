using KSL;
using System;

static partial class Tests
{
    static void CheckSolar()
    {
        string code="install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {vessel:v,controls:c,wait}=r('ksl');";
        string end="}]]))";
        var sample=new Frame{Rotors=2,Blades=8,BladePitch=15,RotorRPM=320,BladeAoA=4,PropThrust=1.7,Capacity=210,Solar=3.3,SunHeight=60};
        using(var vm=new Flight(code+"let p=v.propeller,w=v.power; console.log(p.rotors,p.blades,p.pitch,p.rpm,p.angleOfAttack,p.thrust,w.capacity,w.solar,w.sunElevation); c.propeller(380,12,65); await wait.tick(); c.propeller(0,-15);"+end)){
            var o=vm.Step(sample);
            Check(o.Lines[0]=="2 8 15 320 4 1.7 210 3.3 60","solar and propeller telemetry");
            Check(o.PropRPM==380 && o.BladePitch==12 && o.MotorLimit==65 && !o.Throttle.HasValue,"independent propeller command");
            o=vm.Step(sample);
            Check(o.PropRPM==0 && o.BladePitch==-15 && o.MotorLimit==100,"reverse pitch and default motor limit");
        }
        foreach(var value in new[]{"461,5","NaN,0","50,61","50,-61","0,0,101"}){
            bool rejected=false;
            using(var vm=new Flight(code+"c.propeller("+value+");"+end)){
                try{vm.Step(sample);}catch(Exception e){rejected=e.Message.Contains("Expected");}
            }
            Check(rejected,"invalid propeller input "+value);
        }
    }
}
