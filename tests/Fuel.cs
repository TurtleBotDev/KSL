using System;
using KSL;

static partial class Tests
{
    static void CheckFuel()
    {
        const string code=@"install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{
           const {fuel,terminal,wait}=r('ksl');
           const tanks=await fuel.read();
           if(tanks.length!==2||tanks[0].position!==2||tanks[1].oxidizer.amount!==0)throw Error('wrong tanks');
           const n=await fuel.transfer(tanks[0].id,tanks[1].id,'Oxidizer',10);
           if(n!==4)throw Error('wrong receipt');
           for(const args of [[2,2,'Oxidizer',1],[2,3,'LiquidFuel',-1],[2,3,'Invalid',3]]){
               let blocked=false;
               try {await fuel.transfer(...args);} catch(e){blocked=true;}
               if(!blocked)throw Error('transfer should be rejected');
           }
           terminal.print('ok');
        }]]))";
        using(var flight=new Flight(code))
        {
            var f=new Frame();
            Check(flight.Step(f).ReadTanks,"request tank telemetry only on demand");
            f.TankData="[{id:2,position:2},{id:3,oxidizer:{amount:0}}]";
            var pump=flight.Step(f);
            Check(!pump.ReadTanks && pump.SourceTank==2 && pump.TargetTank==3 &&
                pump.Propellant=="Oxidizer" && pump.Units==10,"one requested fuel transfer");
            f.TankData=null;
            f.Pumped=4;
            var done=flight.Step(f);
            Check(done.Done && done.Propellant==null && done.Lines[0]=="ok","reports actual amount, rejects invalid requests, never repeats");
        }
        foreach(var command in new[]{"1,1,Oxidizer,9","1,2,Oxidizer,NaN","1,2,LiquidFuel,Infinity","1,2,ElectricCharge,10"})
        {
            bool rejected=false;
            try { new Output("pump "+command); }catch(Exception){ rejected=true; }
            Check(rejected,"host refuses invalid pump command "+command);
        }
    }
}
