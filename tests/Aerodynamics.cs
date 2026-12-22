using System;
using System.IO;
using KSL;

static partial class Tests
{
    static void CheckAero()
    {
        const string probe=@"install(new Map([['main.ts',(require,m)=>m.exports.main=async()=>{
            const {aero,vessel,terminal}=require('ksl');
            await aero.prepare();
            if(vessel.heat!==.875) throw Error('Thermal limit fraction');
            const sample=aero.sample(500,100,92.5);
            const coast=aero.coast({targetAltitude:100,duration:120,step:0.2});
            if(Math.abs(sample.dynamicPressure-5)>0.0001 || Math.abs(sample.drag-14.25)>0.0001 ||
                Math.abs(sample.mach-0.5)>0.001 || sample.lift!==0) throw Error('Interpolation or units');
            if(aero.sample(71000,100,180).drag!==0 || vessel.aero.angleOfAttack!==180) throw Error('Vacuum or angle');
            if(!coast.reached || coast.altitude!==100 || coast.seconds<7 || coast.seconds>19) throw Error('Coast');
            if(aero.coast({duration:1}).reached) throw Error('Premature impact');
            const future=aero.coast({duration:1,initial:{altitude:70000,eastSpeed:500}});
            if(future.altitude<69000 || future.longitude<=0 || vessel.altitude!==1000) throw Error('Alternate initial state');
            let invalidLift=false;
            try {aero.coast({liftDirection:'side'});} catch(e) {invalidLift=true;}
            if(!invalidLift) throw Error('Invalid lift direction accepted');
            let threw=false;
            try {aero.sample(0,-20,0);} catch(e) {threw=true;}
            if(!threw) throw Error('Invalid speed accepted');
            terminal.print('predicted',coast.seconds);
        }]]))";
        using(var flight=new Flight(probe))
        {
            var frame=new Frame{Altitude=1000,Latitude=0,Longitude=0,Vertical=-10,Speed=10,
                Density=1, Heat=.875, NoseUp=1,Mass=100, Delta=.02};
            Check(flight.Step(frame).SampleAero,"scripts request aero sampling on demand");
            frame.AeroTable=@"{radius:600000,mu:3.5316e12,spin:0.00029157,ceiling:70000,
                atmosphere:Array.from({length:141},()=>[1,100,200]).flat(),re:Array(91).fill(1),
                mach:[0,1],coeff:Array.from({length:74},(_,i)=>[0.5+(i%37)/10+Math.floor(i/37),0]).flat()}";
            var result=flight.Step(frame);
            Check(result.Done && result.Lines.Count==1 && !result.SampleAero,"aero interpolation, units, angle, coast, vacuum and limits");
        }
        const string lift=@"install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{
            const {aero,terminal}=r('ksl');
            await aero.prepare();
            const options={duration:1,angleOfAttack:135,step:.1};
            const up=aero.coast(options),down=aero.coast({...options,liftDirection:'down'});
            if(up.verticalSpeed-down.verticalSpeed<1.5 || down.altitude>=up.altitude)throw Error('Expected opposing lift');
            terminal.print('ok');
        }]]))";
        using(var flight=new Flight(lift))
        {
            var frame=new Frame{Altitude=1000,Latitude=0,Longitude=0,Vertical=0,East=100,Speed=100,
                Density=1, NoseUp=1,Mass=10, Delta=.02};
            flight.Step(frame);
            frame.AeroTable=@"{radius:600000,mu:3.5316e12,spin:0.00029157,ceiling:70000,
                atmosphere:Array.from({length:141},()=>[1,100,200]).flat(),re:Array(91).fill(1),
                mach:[0,1],coeff:Array.from({length:74},()=>[0.5,2]).flat()}";
            var result=flight.Step(frame);
            Check(result.Done && result.Lines.Count==1,"forecast supports either lift direction");
        }
        Check(File.ReadAllText("Programs/deorbit/landing.ts")==File.ReadAllText("Programs/hoverslam/main.ts"),
            "deorbit includes current hoverslam");

        using(var eco=new Flight(Compile("Programs/orbitalSlam")))
        {
            var f=new Frame{Active=true,Body="Kerbin",Mass=97.18,Available=4000,East=1951,Altitude=150000,LiquidFuel=50,Oxidizer=60};
            var result=eco.Step(f);
            Check(result.Done && !result.Stage && result.Throttle==null,"orbitalSlam refuses empty tanks");
        }
        using(var flight=new Flight(Compile("Programs/deorbit")))
        {
            var result=flight.Step(new Frame{Active=true,Body="Kerbin",Landed=true});
            Check(result.Done && !result.Stage && result.Throttle==null,"deorbit rejects ground start");
        }
    }
}
