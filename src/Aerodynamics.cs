using System;
using System.Text;
using System.Globalization;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Computer
    {
        internal static readonly double[] MachNodes = {0,.4,.7,.85,.95,1,1.1,1.25,1.5,2,3,4,5,6,8,10};
        // Sample stock drag cubes in their own part frames. Never call SetDrag on
        // flight parts: all output goes into a temporary CubeData struct.
        string BuildAeroTable()
        {
            var v=vessel;
            var b=v.mainBody;
            var data = new StringBuilder(24000);
            void Append(double value) {
                data.Append(double.IsNaN(value)||double.IsInfinity(value) ? "0" :
                    value.ToString("G8",CultureInfo.InvariantCulture)).Append(',');
            }
            data.Append("{radius:"); Append(b.Radius);
            data.Append("mu:"); Append(b.gravParameter);
            data.Append("spin:"); Append(2*Math.PI/b.rotationPeriod);
            data.Append("ceiling:"); Append(b.atmosphereDepth);
            data.Append("atmosphere:[");
            for(int i=0;i<=140;i++)
            {
                double h=i*b.atmosphereDepth/140, p=b.GetPressure(h), temp=b.GetTemperature(h);
                double rho=p>0?b.GetDensity(p,temp):0;
                Append(rho); Append(p); Append(rho>0 ? b.GetSpeedOfSound(p,rho) : 0);
            }
            data.Append("],re:[");
            for(int i=-50;i<=40;i++) Append(PhysicsGlobals.DragCurvePseudoReynolds.Evaluate((float)Math.Pow(10,i/10.0)));
            data.Append("],mach:[");
            foreach(double m in MachNodes) Append(m);
            data.Append("],coeff:[");
            var t=v.ReferenceTransform;
            bool wing=false;
            foreach(float mach in MachNodes)
            {
                for(int angle=0;angle<=180;angle+=5)
                {
                    float a=angle*Mathf.Deg2Rad;
                    Vector3 flow=t.up*Mathf.Cos(a)+t.forward*Mathf.Sin(a);
                    Vector3 normal=t.up*Mathf.Sin(a)-t.forward*Mathf.Cos(a);
                    double drag=0, lift=0;
                    foreach(var p in v.parts)
                    {
                        if (p==null || p.ShieldedFromAirstream || p.DragCubes==null) continue;
                        var local = p.transform.InverseTransformDirection(-flow);
                        var d=new DragCubeList.CubeData();
                        p.DragCubes.AddSurfaceDragDirection(local,mach,ref d);
                        drag+=d.areaDrag;
                        wing|=p.hasLiftModule;
                        if(!p.hasLiftModule)
                            lift+=p.bodyLiftMultiplier*Vector3.Dot(p.transform.TransformDirection(d.liftForce),normal);
                    }
                    Append(drag*PhysicsGlobals.DragCubeMultiplier*PhysicsGlobals.DragMultiplier);
                    Append(lift*PhysicsGlobals.BodyLiftMultiplier*PhysicsGlobals.BodyLiftCurve.liftMachCurve.Evaluate(mach));
                }
            }
            data.Append("],wings:").Append(wing?"true":"false").Append('}');
            return data.ToString();
        }

        void ReadAero()
        {
            var nose=vessel.ReferenceTransform.up;
            frame.NoseEast=Vector3d.Dot(nose,vessel.east.normalized);
            frame.NoseNorth=Vector3d.Dot(nose,vessel.north.normalized);
            frame.NoseUp=Vector3d.Dot(nose,vessel.upAxis);
            // KSP's reference transform points up the nose and forward through
            // the floor of a cockpit. A right bank lowers the right wing.
            var axes=vessel.ReferenceTransform;
            frame.HeadingDeg=(360+System.Math.Atan2(frame.NoseEast,frame.NoseNorth)*180/System.Math.PI)%360;
            frame.PitchDeg=System.Math.Atan2(frame.NoseUp,System.Math.Sqrt(frame.NoseEast*frame.NoseEast+frame.NoseNorth*frame.NoseNorth))*180/System.Math.PI;
            frame.BankDeg=System.Math.Atan2(-Vector3d.Dot(axes.right,vessel.upAxis),-Vector3d.Dot(axes.forward,vessel.upAxis))*180/System.Math.PI;
            frame.Q=vessel.dynamicPressurekPa;
            frame.Density=vessel.atmDensity;
            frame.Mach=vessel.mach;
            frame.Pressure=vessel.staticPressurekPa;
            frame.Sound=vessel.speedOfSound;
            frame.Drag=0;
            frame.Heat=0;
            var lift=Vector3.zero;
            double weightedPosition=0;
            var centre=vessel.CoMD;
            foreach(var part in vessel.parts)
            {
                if(part==null) continue;
                if(part.skinMaxTemp>0) frame.Heat=Math.Max(frame.Heat,part.skinTemperature/part.skinMaxTemp);
                if(part.maxTemp>0) frame.Heat=Math.Max(frame.Heat,part.temperature/part.maxTemp);
                if(part.ShieldedFromAirstream || frame.Q<=0) continue;
                frame.Drag+=part.dragScalar;
                double position=Vector3d.Dot((Vector3d)part.transform.TransformPoint(part.CoPOffset)-centre,nose);
                weightedPosition+=position*part.dragScalar;
                if(!part.hasLiftModule) lift+=part.transform.TransformDirection(part.bodyLiftLocalVector);
                for(int i=0; i<part.Modules.Count; i++)
                {
                    if(part.Modules[i] is ModuleLiftingSurface wing && wing.isEnabled)
                    {
                        frame.Drag+=wing.dragForce.magnitude;
                        weightedPosition+=position*wing.dragForce.magnitude;
                        lift+=wing.liftForce;
                    }
                }
            }
            frame.DragOffset=frame.Drag>0.01?weightedPosition/frame.Drag:0;
            frame.Lift=lift.magnitude;
        }
    }
}
