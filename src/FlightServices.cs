using System;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Computer
    {
        static string Vector(Vector3d p)=>FormattableString.Invariant($"[{p.x:R},{p.y:R},{p.z:R}]");
        static string State(Orbit orbit,double t)=>"{r:"+Vector(orbit.getRelativePositionAtUT(t))+",v:"+Vector(orbit.getOrbitalVelocityAtUT(t))+"}";
        static string SolarSystem(){
            var data=new System.Text.StringBuilder("{");
            foreach(var b in FlightGlobals.Bodies){
                if(b==null)continue;
                data.Append(Engine.Quote(b.bodyName)).Append(":{mu:").Append(b.gravParameter.ToString("R",System.Globalization.CultureInfo.InvariantCulture))
                    .Append(",radius:").Append(b.Radius.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                if(b.referenceBody!=null && b.referenceBody!=b && b.orbit!=null){
                    data.Append(",parent:").Append(Engine.Quote(b.referenceBody.bodyName)).Append(",epoch:").Append(State(b.orbit,0))
                        .Append(",soi:").Append(b.sphereOfInfluence.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                }
                data.Append("},");
            }
            return data.Append('}').ToString();
        }
        bool sentSystem;
        bool ownsWarp;
        double warpTarget;

        // TimeWarp is global. A background vessel never receives permission to change it.
        void WarpCommand(Output result)
        {
            if (!result.Rate.HasValue && !result.WarpTo.HasValue) return;
            if (!frame.Active || TimeWarp.fetch==null) throw new Exception("Warp requires the active craft");
            if (result.WarpTo.HasValue)
            {
                double ut=result.WarpTo.Value;
                if (!(ut>frame.UT) || double.IsInfinity(ut)) throw new Exception("Invalid warp target");
                warpTarget=ut;
                ownsWarp=true;
                TimeWarp.fetch.WarpTo(ut);
                return;
            }
            float requested=result.Rate.Value;
            var rates=frame.PhysicsWarp ? TimeWarp.fetch.physicsWarpRates : TimeWarp.fetch.warpRates;
            int index=Array.IndexOf(rates,requested);
            if(index<0) throw new Exception("Choose a rate in the current mode: "+string.Join(", ",rates));
            TimeWarp.fetch.CancelAutoWarp();
            warpTarget=0;
            ownsWarp=index>0;
            TimeWarp.SetRate(index,true);
        }
        void StopOwnedWarp()
        {
            if (ownsWarp && TimeWarp.fetch!=null && HighLogic.LoadedSceneIsFlight)
            {
                TimeWarp.fetch.CancelAutoWarp();
                TimeWarp.SetRate(0,true);
            }
            ownsWarp=false;
            warpTarget=0;
        }
        void ReadFlightData()
        {
            frame.UT=Planetarium.GetUniversalTime();
            frame.Rate=TimeWarp.CurrentRate;
            frame.PhysicsWarp=TimeWarp.WarpMode==TimeWarp.Modes.LOW;
            frame.AutoWarp=ownsWarp && warpTarget>frame.UT && (TimeWarp.fetch.setAutoWarp || frame.Rate>1);
            if(ownsWarp && warpTarget>0 && frame.UT>=warpTarget) StopOwnedWarp();
            frame.Body=vessel.mainBody.bodyName;
            var orbit=vessel.orbit;
            frame.State=State(orbit,frame.UT);
            frame.Ephemeris=sentSystem?null:SolarSystem();
            sentSystem=true;
            frame.SampleKg=0;frame.SampleSubject="";frame.StoredSample=false;
            foreach(var p in vessel.parts){
                var collector=p.FindModuleImplementing<KSLSampleCollector>();
                if(collector==null || string.IsNullOrEmpty(collector.subject))continue;
                frame.SampleSubject=collector.subject;
                frame.SampleKg=p.Resources.Get("KSLRegolith")?.amount??0;
                foreach(var hold in vessel.FindPartModulesImplementing<ModuleScienceContainer>())
                    foreach(var record in hold.GetData())if(record.subjectID==collector.subject)frame.StoredSample=true;
                break;
            }
            frame.TimeToPe=orbit.timeToPe;
            frame.Period=orbit.period;
            frame.OrbitEast=Vector3d.Dot(vessel.obt_velocity,vessel.east.normalized);
            frame.OrbitNorth=Vector3d.Dot(vessel.obt_velocity,vessel.north.normalized);
            frame.NextBody=null;
            var next=orbit.nextPatch;
            if(next!=null && next.activePatch && next.referenceBody!=null && next.referenceBody!=vessel.mainBody){
                frame.NextBody=next.referenceBody.bodyName;
                frame.Transition=orbit.EndUT-frame.UT;
                frame.NextPe=next.PeA;
                frame.NextAp=next.ApA;
            }
            frame.Bearings.Clear();
            var axis=(Vector3d)vessel.mainBody.transform.up;
            var meridian=Vector3d.Cross(axis,vessel.east.normalized);
            foreach(var body in FlightGlobals.Bodies){
                if(body==vessel.mainBody || (body.referenceBody!=vessel.mainBody && body!=vessel.mainBody.referenceBody))continue;
                var rel=body.position-vessel.mainBody.position;
                frame.Bearings[body.bodyName]=Math.Atan2(Vector3d.Dot(rel,vessel.east.normalized),Vector3d.Dot(rel,meridian))*180/Math.PI;
            }
            vessel.GetConnectedResourceTotals(PartResourceLibrary.Instance.GetDefinition("LiquidFuel").id,
                out frame.LiquidFuel, out _);
            vessel.GetConnectedResourceTotals(PartResourceLibrary.Instance.GetDefinition("Oxidizer").id,
                out frame.Oxidizer, out _);
            frame.Gravity=FlightGlobals.getGeeForceAtPosition(vessel.CoMD).magnitude;
            frame.East=Vector3d.Dot(vessel.srf_velocity,vessel.east.normalized);
            frame.North=Vector3d.Dot(vessel.srf_velocity,vessel.north.normalized);
            frame.Available=0;
            double offset=0;
            Vector3 up=vessel.upAxis;
            Vector3 absUp=new Vector3(Mathf.Abs(up.x),Mathf.Abs(up.y),Mathf.Abs(up.z));
            foreach(var p in vessel.parts)
            {
                if(p==null) continue;
                // Approximate support point of the craft, including deployed legs.
                if(frame.Radar<10000)
                {
                    foreach(var c in p.GetPartColliders())
                    {
                        if(c==null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                        var b=c.bounds;
                        double down=frame.Altitude-vessel.mainBody.GetAltitude((Vector3d)b.center)+Vector3.Dot(b.extents,absUp);
                        offset=Math.Max(offset,down);
                    }
                }
                for(int i=0;i<p.Modules.Count;i++)
                {
                    if(!(p.Modules[i] is ModuleEngines motor) || !motor.isEnabled || !motor.EngineIgnited ||
                       motor.flameout || motor.throttleLocked || motor.nonThrustMotor) continue;
                    float maximum=motor.MaxThrustOutputAtm(false,true,(float)(vessel.staticPressurekPa/101.325),
                        vessel.atmosphericTemperature,vessel.atmDensity);
                    if(maximum>0) frame.Available+=maximum;
                }
            }
            frame.Clearance=Math.Max(0,frame.Radar-offset);
            // A vessel can retain the prelaunch flag briefly after leaving rails.
            if (frame.Clearance>2 && !vessel.Splashed) frame.Landed=false;
        }
    }
}
