using System;
using System.Collections.Generic;
using System.Text;
using Expansions.Serenity;

namespace KSL
{
    internal sealed partial class Computer
    {
        readonly RadioBuffer signals=new RadioBuffer();
        readonly Dictionary<uint,BaseServo> servos=new Dictionary<uint,BaseServo>();

        void ReadLinks()
        {
            frame.Packets=frame.Servos=null;
            if(Current!=null && Current.Listeners.Count>0){
                var b=new StringBuilder("[");
                foreach(ushort port in Current.Listeners){
                    RadioBuffer.Packet best=null;
                    foreach(var other in FlightGlobals.VesselsLoaded){
                        if(other==null || other==vessel || other.packed || other.HoldPhysics || other.mainBody!=vessel.mainBody)continue;
                        var host=other.GetComponent<Computer>();
                        if(host==null || !host.Powered || host.program==null)continue;
                        var p=host.signals.Read(port,frame.UT);
                        if(p!=null && (best==null || p.Sent>best.Sent || (p.Sent==best.Sent && p.Sender<best.Sender)))best=p;
                    }
                    if(best!=null)b.Append("{port:").Append(port).Append(",from:").Append(best.Sender)
                        .Append(",age:").Append(DecimalText(frame.UT-best.Sent)).Append(",json:").Append(Engine.Quote(best.Json)).Append("},");
                }
                frame.Packets=b.Append(']').ToString();
            }
            servos.Clear();
            StringBuilder list=null;
            foreach(var p in vessel.parts){
                var m=p.FindModuleImplementing<BaseServo>();
                var hinge=m as ModuleRoboticServoHinge;
                var rotor=m as ModuleRoboticRotationServo;
                if((hinge==null && rotor==null) || p.flightID==0)continue;
                var limits=hinge!=null?hinge.softMinMaxAngles:rotor.softMinMaxAngles;
                var offset=(Vector3d)p.transform.position-vessel.CoMD;
                var axes=vessel.ReferenceTransform;
                if(list==null)list=new StringBuilder("[");
                servos[p.flightID]=m;
                list.Append("{id:").Append(p.flightID).Append(",kind:").Append(hinge!=null?"'hinge'":"'rotation'")
                    .Append(",axial:").Append(DecimalText(Vector3d.Dot(offset,axes.up)))
                    .Append(",lateral:").Append(DecimalText(Vector3d.Dot(offset,axes.right)))
                    .Append(",position:").Append(DecimalText(hinge!=null?MeasuredHinge(hinge):MeasuredAngle(rotor)))
                    .Append(",target:").Append(DecimalText(hinge!=null?hinge.targetAngle:rotor.targetAngle))
                    .Append(",min:").Append(DecimalText(limits.x)).Append(",max:").Append(DecimalText(limits.y))
                    .Append(",speed:").Append(DecimalText(hinge!=null?hinge.traverseVelocity:rotor.traverseVelocity))
                    .Append(",minSpeed:").Append(DecimalText(m.traverseVelocityLimits.x)).Append(",maxSpeed:").Append(DecimalText(m.traverseVelocityLimits.y))
                    .Append(",locked:").Append(m.servoIsLocked?"true":"false").Append("},");
            }
            if(list!=null)frame.Servos=list.Append(']').ToString();
        }

        // The PAW's currentAngle may stay at its editor value while the UI is closed.
        internal static float MeasuredAngle(ModuleRoboticRotationServo m)
        {
            var rotor=m.MovingObject();
            if(!rotor)return m.currentAngle;
            var q=UnityEngine.Quaternion.Inverse(m.part.transform.rotation)*rotor.transform.rotation;
            return UnityEngine.Mathf.DeltaAngle(0,q.eulerAngles.y);
        }

        internal static float MeasuredHinge(ModuleRoboticServoHinge hinge)
        {
            var leaf=hinge.MovingObject();
            if(!leaf)return hinge.currentAngle;
            var q=UnityEngine.Quaternion.Inverse(hinge.part.transform.rotation)*leaf.transform.rotation;
            // Extract the twist about the joint axis, avoiding Euler wrap at the ends.
            var axis=hinge.GetMainAxis().normalized;
            var twist=UnityEngine.Vector3.Dot(axis,new UnityEngine.Vector3(q.x,q.y,q.z));
            float degrees=UnityEngine.Mathf.DeltaAngle(0,2*UnityEngine.Mathf.Atan2(twist,q.w)*UnityEngine.Mathf.Rad2Deg);
            return hinge.modelInitialAngle+(hinge.mirrorRotation?-degrees:degrees);
        }

        void ApplyLinks(Output o)
        {
            foreach(var kv in o.ServoMoves){
                var x=kv.Value;
                if(!servos.TryGetValue(kv.Key,out var m) || m.part.vessel!=vessel || m.servoIsLocked)
                    throw new Exception("Servo unavailable");
                var limits=m is ModuleRoboticServoHinge hinge?hinge.softMinMaxAngles:((ModuleRoboticRotationServo)m).softMinMaxAngles;
                if(x[0]<limits.x || x[0]>limits.y ||
                    x[1]<m.traverseVelocityLimits.x || x[1]>m.traverseVelocityLimits.y)
                    throw new Exception("Servo unavailable or beyond travel limits");
            }
            foreach(var kv in o.ServoMoves){
                var m=servos[kv.Key];
                var hinge=m as ModuleRoboticServoHinge;
                var rotor=m as ModuleRoboticRotationServo;
                SetServo(m,"traverseVelocity",hinge!=null?hinge.traverseVelocity:rotor.traverseVelocity,kv.Value[1]);
                SetServo(m,"targetAngle",hinge!=null?hinge.targetAngle:rotor.targetAngle,kv.Value[0]);
            }
            foreach(var kv in o.Sends)signals.Send(kv.Key,frame.UT,first.part.flightID,kv.Value);
        }
        static void SetServo(BaseServo m,string key,float old,float value)
        {
            if(old==value)return;
            var field=m.Fields[key];
            field.SetValue(value,m);
            field.uiControlFlight?.onFieldChanged?.Invoke(field,old);
        }
    }
}
