using System;
using KSL;

static partial class Tests
{
    static void CheckSeparation()
    {
        var frame=new Frame{Active=true,Computers="[{id:1,position:25},{id:4294967294,position:-12}]"};
        const string program=@"install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{
            const {computers,controls,vessel,wait}=r('ksl');
            const terminal=computers.list().find(c=>c.position<0);
            await computers.arm(terminal.id,'dashboard',{focus:true});
            await wait.until(()=>!computers.armed);
            vessel.physicsRange(120);
            controls.actionGroup(1,true);
            await wait.tick();
            vessel.physicsRange(0);
        }]]))";
        using(var flight=new Flight(program))
        {
            var request=flight.Step(frame);
            Check(request.ArmId==4294967294 && request.ArmProgram=="dashboard" && request.ArmFocus &&
                  !request.Stage,"arm selected computer without staging");
            Check(flight.Step(frame).ArmProgram==null,"do not repeat the request during compilation");
            frame.Armed=true;
            Check(!flight.Step(frame).RangeKm.HasValue,"wait for separation");
            frame.Armed=frame.Active=false;
            var background=flight.Step(frame);
            Check(background.Groups["custom01"] && background.RangeKm==120 && !background.Stage,
                  "background vessel commands its own action group after separation");
            var end=flight.Step(frame);
            Check(end.RangeKm==0 && end.Done,"restore the previous physics range");
        }
        using(var flight=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {vessel,wait}=r('ksl');vessel.decouplePort();await wait.tick();}]]))"))
        {
            frame.Active=true;
            Check(flight.Step(frame).DecouplePort && !flight.Step(frame).DecouplePort,
                  "release a docking pair only once");
        }
        foreach(var invalid in new[]{"-1","251","NaN","Infinity"})
        {
            bool rejected=false;
            try{new Output("range "+invalid);}catch(Exception){rejected=true;}
            Check(rejected,"reject invalid physics radius "+invalid);
        }
        foreach(string key in new[]{"0%091%09p","1%092%09p","1%091","1%091%09%20"})
        {
            bool rejected=false;
            try{new Output("arm "+key);}catch(Exception){rejected=true;}
            Check(rejected,"reject invalid handoff "+key);
        }
    }
}
