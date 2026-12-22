using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Computer
    {
        // Keep one pending launch on the source VM. It cannot outlive a stop,
        // a lost terminal, a changed loadout or an unloaded vessel.
        sealed class LaunchPlan
        {
            internal KSLFlightComputer Target;
            internal Compilation Build;
            internal string Name;
            internal bool Focus;
        }
        LaunchPlan pending;

        VesselRanges previousRanges, ownRanges;
        void SetPhysicsRange(float km)
        {
            if(vessel==null) return;
            if(ownRanges!=null && ReferenceEquals(vessel.vesselRanges,ownRanges))
                vessel.vesselRanges=previousRanges;
            previousRanges=ownRanges=null;
            if(km<=0) return;
            // Copy the per-vessel table. Never edit KSP defaults or terrain distances.
            previousRanges=vessel.vesselRanges;
            ownRanges=new VesselRanges(previousRanges);
            float radius=km*1000;
            foreach(var r in new[]{ownRanges.flying,ownRanges.subOrbital,ownRanges.orbit})
            {
                r.unpack=Math.Max(r.unpack,radius);
                r.pack=Math.Max(r.pack,r.unpack+500);
                r.load=Math.Max(r.load,r.pack+500);
                r.unload=Math.Max(r.unload,r.load+500);
            }
            vessel.vesselRanges=ownRanges;
        }

        string DescribeComputers()
        {
            var b=new StringBuilder("[");
            foreach(var terminal in terminals)
            {
                if(terminal==null || terminal.vessel!=vessel || terminal.part.flightID==0)continue;
                double axial=Vector3d.Dot((Vector3d)terminal.part.transform.position-vessel.CoMD,vessel.ReferenceTransform.up);
                b.Append("{id:").Append(terminal.part.flightID).Append(",position:").Append(DecimalText(axial))
                    .Append(",latitude:").Append(DecimalText(vessel.mainBody.GetLatitude(terminal.part.transform.position)))
                    .Append(",longitude:").Append(DecimalText(vessel.mainBody.GetLongitude(terminal.part.transform.position)))
                    .Append(",rightEast:").Append(DecimalText(Vector3d.Dot(vessel.ReferenceTransform.right,vessel.east)))
                    .Append(",rightNorth:").Append(DecimalText(Vector3d.Dot(vessel.ReferenceTransform.right,vessel.north)))
                    .Append(",altitude:").Append(DecimalText(vessel.mainBody.GetAltitude(terminal.part.transform.position))).Append("},");
            }
            return b.Append(']').ToString();
        }

        void PrepareLaunch(Output command)
        {
            if(command.ArmProgram==null)return;
            if(!frame.Active || pending!=null || command.Stage || command.Done)
                throw new Exception("Arm one terminal before staging and await readiness.");
            var target=terminals.Find(t=>t!=null && t.part.flightID==command.ArmId && t.vessel==vessel);
            if(target==null || terminals.Count<2)throw new Exception("Select a terminal on a detachable stage.");
            // Resolve against actual project folders, never a script-supplied path.
            string folder=Array.Find(Projects.List(Root),p=>string.Equals(Path.GetFileName(p),command.ArmProgram,StringComparison.OrdinalIgnoreCase));
            if(folder==null || !Loaded.Contains(command.ArmProgram))throw new Exception("Load "+command.ArmProgram+" before arming.");
            pending=new LaunchPlan{Target=target,Name=Path.GetFileName(folder),Build=new Compilation(folder),Focus=command.ArmFocus};
        }

        void CheckSeparation()
        {
            var plan=pending;
            if(plan==null)return;
            if(plan.Target==null || plan.Target.part==null || !Loaded.Contains(plan.Name))
                throw new Exception("Armed computer or its program was removed.");
            if(!plan.Build.Finished)return;
            if(plan.Build.Error!=null)throw new Exception(plan.Name+": "+plan.Build.Error);
            var child=plan.Target.part.vessel;
            if(child==null || child==vessel)return;
            if(!child.loaded)throw new Exception("Separated computer is outside physics range.");
            if(child.packed || child.HoldPhysics)return;
            var host=For(child.gameObject);
            if(!host.Attached || !host.Loaded.Contains(plan.Name) || host.Busy)
                throw new Exception("Separated computer unavailable.");
            pending=null;
            host.CompletedName=null;
            host.CompletedPanel=null;
            host.RunningName=plan.Name;
            host.compiling=plan.Build;
            host.status="Starting";
            host.Write("Separated from "+CraftName);
            Write("Started "+plan.Name+" after separation.");
            if(plan.Focus && FlightGlobals.ActiveVessel==vessel)
                FlightGlobals.ForceSetActiveVessel(child);
        }
    }
}
