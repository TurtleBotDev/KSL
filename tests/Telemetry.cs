using KSL;

static partial class Tests
{
    static void CheckTelemetry()
    {
        using(var vm=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {vessel:v,wait}=r('ksl');console.log(v.crew.aboard,v.crew.capacity);await wait.tick();console.log(v.crew.aboard,v.crew.capacity);}]]))")){
            var crew=new Frame{Aboard=34,Seats=36};
            Check(vm.Step(crew).Lines[0]=="34 36","crew includes occupied cabin and cockpit seats");
            crew.Aboard=18;crew.Seats=20;
            Check(vm.Step(crew).Lines[0]=="18 20","crew data refreshes after a change");
        }
        using(var vm=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=()=>{const a=r('ksl').vessel.attitude;console.log(a.heading,a.pitch,a.bank);}]]))")){
            var output=vm.Step(new Frame{HeadingDeg=359.5,PitchDeg=3.75,BankDeg=-24});
            Check(output.Lines[0]=="359.5 3.75 -24","surface attitude preserves units and sign");
        }
        using(var vm=new Flight("install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{const {vessel:v,wait}=r('ksl'),o=v.orbit;await wait.tick();console.log(o.system.Duna.mu,o.state.r[0],v.sample.kg,v.sample.subject,v.sample.stored);}]]))"))
        {
            var f=new Frame {Ephemeris="{Duna:{mu:301363211975}}",State="{r:[1,2,3],v:[4,5,6]}"};
            vm.Step(f);
            f.Ephemeris=null;f.State="{r:[8,2,3],v:[4,5,6]}";
            f.SampleKg=5;f.StoredSample=true;f.SampleSubject="surfaceSample@DunaSrfLandedLowlands";
            Check(vm.Step(f).Lines[0]=="301363211975 8 5 surfaceSample@DunaSrfLandedLowlands true",
                "ephemeris persists while state vectors and sample update");
        }
    }
}
