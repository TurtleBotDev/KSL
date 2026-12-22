using System;
using System.Globalization;
using System.Text;

namespace KSL
{
    internal sealed partial class Computer
    {
        static string DecimalText(double value) => value.ToString("R",CultureInfo.InvariantCulture);
        static void DescribeResource(StringBuilder text,string key,PartResource resource)
        {
            if(resource==null) return;
            text.Append(',').Append(key).Append(":{amount:").Append(DecimalText(resource.amount));
            text.Append(",capacity:").Append(DecimalText(resource.maxAmount));
            text.Append(",enabled:").Append(resource.flowState?"true":"false").Append('}');
        }

        string ReadTanks()
        {
            var text=new StringBuilder("[");
            var centre=vessel.CoMD;
            var axis=vessel.ReferenceTransform.up;
            foreach(var p in vessel.parts)
            {
                if(p==null || p.vessel!=vessel || p.flightID==0) continue;
                var fuel=p.Resources.Get("LiquidFuel");
                var ox=p.Resources.Get("Oxidizer");
                if(fuel==null && ox==null) continue;
                var offset=Vector3d.Dot((Vector3d)p.transform.position-centre,axis);
                text.Append("{id:").Append(p.flightID).Append(",name:").Append(Engine.Quote(p.partInfo.title));
                text.Append(",position:").Append(DecimalText(offset));
                DescribeResource(text,"liquidFuel",fuel);
                DescribeResource(text,"oxidizer",ox);
                text.Append("},");
            }
            return text.Append(']').ToString();
        }

        // Resolve the IDs against the live vessel. Staging and docking can
        // invalidate a snapshot between the read and the requested transfer.
        double TransferFuel(Output command)
        {
            if(command.Propellant==null || command.Stage || !vessel.loaded || vessel.packed) return 0;
            if(HighLogic.CurrentGame.Mode==Game.Modes.CAREER &&
               !GameVariables.Instance.UnlockedFuelTransfer(
                    ScenarioUpgradeableFacilities.GetFacilityLevel(SpaceCenterFacility.ResearchAndDevelopment))) return 0;
            Part from=null,to=null;
            foreach(var p in vessel.parts)
            {
                if(p==null || p.vessel!=vessel) continue;
                if(p.flightID==command.SourceTank) from=p;
                if(p.flightID==command.TargetTank) to=p;
            }
            if(from==null || to==null || from==to || !from.fuelCrossFeed || !to.fuelCrossFeed) return 0;
            var a=from.Resources.Get(command.Propellant);
            var b=to.Resources.Get(command.Propellant);
            if(a==null || b==null || !a.flowState || !b.flowState ||
                a.info.resourceTransferMode!=ResourceTransferMode.PUMP ||
                a.flowMode==PartResource.FlowMode.None || a.flowMode==PartResource.FlowMode.In ||
                b.flowMode==PartResource.FlowMode.None || b.flowMode==PartResource.FlowMode.Out ||
                from.crossfeedPartSet==null || !from.crossfeedPartSet.ContainsPart(to)) return 0;
            double moved=Math.Min(command.Units,Math.Min(a.amount,b.maxAmount-b.amount));
            if(!(moved>0) || double.IsInfinity(moved)) return 0;
            // Both changes happen on the same physics tick. No resource creation
            // and no ongoing pump left behind when the program stops.
            a.amount-=moved;
            b.amount+=moved;
            return moved;
        }
    }
}
