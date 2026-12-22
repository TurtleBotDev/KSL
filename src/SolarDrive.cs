using System;
using System.Collections.Generic;
using UnityEngine;
using Expansions.Serenity;

namespace KSL
{
    internal sealed partial class Computer
    {
        readonly List<ModuleRoboticServoRotor> motors=new List<ModuleRoboticServoRotor>();
        readonly List<ModuleControlSurface> propellers=new List<ModuleControlSurface>();
        // Leave unrelated robotic joints (for example rotating science mounts) alone.
        static bool HasPropeller(Part p)
        {
            foreach(var child in p.children)
                if(child.name.EndsWith("Propeller",StringComparison.Ordinal))return true;
            return false;
        }
        void ReadSolarDrive()
        {
            motors.Clear();
            propellers.Clear();
            frame.Solar=frame.RotorRPM=frame.BladePitch=frame.BladeAoA=frame.PropThrust=0;
            var sun=(FlightGlobals.Bodies[0].position-vessel.CoMD).normalized;
            frame.SunHeight=90-Vector3d.Angle(sun,vessel.upAxis);
            foreach(var p in vessel.parts){
                foreach(PartModule module in p.Modules){
                    if(module is ModuleDeployableSolarPanel panel && panel.resourceName=="ElectricCharge"){
                        frame.Solar+=panel.flowRate;
                    }else if(module is ModuleRoboticServoRotor motor && p.name.StartsWith("rotor.",StringComparison.Ordinal) && HasPropeller(p)){
                        motors.Add(motor);
                        var hub=p.servoRb;
                        var omega=hub!=null && p.rb!=null?Vector3.Dot(hub.angularVelocity-p.rb.angularVelocity,p.transform.up):0;
                        frame.RotorRPM+=Math.Abs(omega)*30/Math.PI;
                    }else if(module is ModuleControlSurface blade && p.name.EndsWith("Propeller",StringComparison.Ordinal)
                        && p.parent!=null && p.parent.name.StartsWith("rotor.",StringComparison.Ordinal)){
                        propellers.Add(blade);
                        frame.BladePitch+=Math.Abs(blade.currentDeployAngle);
                        // liftDot describes the flow at the blade's offset before deployment.
                        // The two handed blade variants use opposite local signs.
                        double inflow=Math.Asin(Math.Min(1,Math.Abs(blade.liftDot)))*180/Math.PI;
                        frame.BladeAoA+=Math.Abs(blade.currentDeployAngle)-inflow;
                        frame.PropThrust+=Vector3.Dot(blade.liftForce+blade.dragForce,vessel.ReferenceTransform.up);
                    }
                }
            }
            frame.Rotors=motors.Count;
            frame.Blades=propellers.Count;
            if(frame.Rotors>0)frame.RotorRPM/=frame.Rotors;
            if(frame.Blades>0){frame.BladePitch/=frame.Blades;frame.BladeAoA/=frame.Blades;}
        }
        void SetSolarDrive(Output result)
        {
            if(!result.PropRPM.HasValue)return;
            if(motors.Count==0 || propellers.Count==0)throw new Exception("No electric propellers on this vessel");
            foreach(var motor in motors){
                if(!motor.servoMotorIsEngaged && result.MotorLimit>0)motor.EngageMotor();
                ChangeMotor(motor,"rpmLimit",motor.rpmLimit,result.PropRPM.Value);
                ChangeMotor(motor,"servoMotorLimit",motor.servoMotorLimit,result.MotorLimit.Value);
            }
            foreach(var blade in propellers){
                blade.deploy=true;
                blade.deployAngle=result.BladePitch.Value;
            }
        }
        static void ChangeMotor(ModuleRoboticServoRotor motor,string key,float old,float value)
        {
            if(Math.Abs(old-value)<.01f)return;
            var field=motor.Fields[key];
            field.SetValue(value,motor);
            field.uiControlFlight?.onFieldChanged?.Invoke(field,old);
        }
    }
}
