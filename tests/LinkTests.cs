using KSL;
using System;

static partial class Tests
{
    static void CheckLinks()
    {
        var messages=new RadioBuffer();
        messages.Send(7101,1,77,"1");
        Check(messages.Read(7101,1)==null && messages.Read(7102,1.1)==null,"radio defers delivery and respects port");
        messages.Send(7101,1.02,77,"2");
        Check(messages.Read(7101,1.02).Json=="1" && messages.Read(7101,1.04).Json=="2","same tick order independent");
        Check(messages.Read(7101,3.05)==null,"stale telemetry expires");
        messages.Clear();
        Check(messages.Read(7101,1.04)==null,"clear both snapshots when stopping");
        string pre="install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {radio,robotics,wait}=r('ksl');";
        string end="}]]))";
        var f=new Frame{Servos="[{id:17,position:0,min:-60,max:60,speed:11,minSpeed:1,maxSpeed:180,locked:false}]"};
        using(var vm=new Flight(pre+@"radio.broadcast(42,{pin:'ab\tcd\n%'});radio.read(8);
            robotics.rotate(17,-34);await wait.tick();
            const received=radio.read(8);console.log(received.from,received.data.bay,radio.read(8,.01)===undefined);"+end)){
            var a=vm.Step(f);
            Check(a.ServoMoves[17][0]==-34 && a.ServoMoves[17][1]==11 && a.Listeners.Contains(8),"bidirectional rotation and subscription");
            Check(a.Sends[42]=="{\"pin\":\"ab\\tcd\\n%\"}","radio JSON cannot split output");
            f.Packets="[{port:8,from:99,json:'{\"bay\":1}',age:.02}]";
            var b=vm.Step(f);
            Check(b.Lines[0]=="99 1 true" && b.ServoMoves.Count==0 && b.Sends.Count==0,"radio freshness and single-tick commands");
        }
        foreach(string cmd in new[]{"robotics.rotate(17,61)","robotics.rotate(17,-34,200)","robotics.rotate(18,0)",
            "radio.read(0)","radio.read(1.5)","radio.broadcast(65536,{})","radio.broadcast(1,'x'.repeat(512))"}){
            bool rejected=false;
            using(var vm=new Flight(pre+cmd+";"+end)){
                try{vm.Step(f);}catch(Exception){rejected=true;}
            }
            Check(rejected,"reject invalid link command: "+cmd);
        }
    }
}
