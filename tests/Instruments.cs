using System;
using KSL;

static partial class Tests
{
    static void CheckInstruments()
    {
        const string sample=@"install(new Map([['main.ts',(r,m)=>m.exports.main=async()=>{
            const {ui,wait,vessel,fuel,terminal}=r('ksl');
            ui.label('Legacy',()=>42);
            ui.section('DELTA-V');
            ui.metric('Available',()=>fuel.deltaV(315).toFixed(2),()=>vessel.liquidFuel?'info':'danger');
            ui.button('Cut',()=>terminal.print('clicked'));
            await wait.tick();
            ui.clear();
        }]]))";
        using(var program=new Flight(sample))
        {
            var state=new Frame{Mass=100,LiquidFuel=2700,Oxidizer=2200};
            var output=program.Step(state);
            var rows=output.Widgets;
            Check(rows.Count==4 && rows[0].Value=="Legacy   42" && rows[1].IsSection &&
                rows[2].Title=="Available" && rows[2].Tone=="info" && rows[3].IsButton,
                "aligned metric and section preserve existing label and click indices");
            double dv=double.Parse(rows[2].Reading,System.Globalization.CultureInfo.InvariantCulture);
            Check(Math.Abs(dv-9.80665*315*Math.Log(100.0/80))<.006,
                "stock delta-v accounts for excess fuel when oxidizer is limiting");
            var complete=program.Step(state,3);
            Check(complete.Lines[0]=="clicked" && complete.Widgets.Count==0 && complete.Done,
                "metric panel clears and button still works");
        }
    }
}
