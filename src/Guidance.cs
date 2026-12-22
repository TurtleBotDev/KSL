using UnityEngine;

namespace KSL
{
    // Align the nose to a local compass bearing. Roll is deliberately independent.
    internal sealed class Guidance
    {
        Vector3 previousNose;
        Vector2 rate;
        // Estimate angular acceleration at full control input. A gimbal's lever
        // arm and thrust, and the craft's pitch/yaw inertia, all vary in flight.
        internal static Vector2 Authority(Vessel v)
        {
            Vector2 torque = Vector2.zero;
            foreach (var part in v.parts)
            {
                if (part == null) continue;
                for (int i=0; i<part.Modules.Count; i++)
                {
                    var module = part.Modules[i];
                    if (!module.isEnabled) continue;
                    if (module is ModuleRCS rcs && rcs.rcsEnabled && v.ActionGroups[KSPActionGroup.RCS])
                    {
                        // Block jets share work around the circumference. Estimate
                        // usable pitch/yaw torque conservatively during a coast.
                        float lever=Mathf.Abs(Vector3.Dot((Vector3)(part.transform.position-(Vector3)v.CoMD),v.ReferenceTransform.up));
                        float moment=lever*rcs.thrusterPower*0.42f;
                        torque+=new Vector2(moment,moment);
                        continue;
                    }
                    if (!(module is ITorqueProvider source)) continue;
                    if (!(module is ModuleGimbal || module is ModuleReactionWheel || module is ModuleControlSurface)) continue;
                    source.GetPotentialTorque(out Vector3 positive, out Vector3 negative);
                    torque.x += (Mathf.Abs(positive.x) + Mathf.Abs(negative.x)) * 0.5f;
                    torque.y += (Mathf.Abs(positive.z) + Mathf.Abs(negative.z)) * 0.5f;
                }
            }
            return new Vector2(torque.x / Mathf.Max(v.MOI.x,0.001f), torque.y / Mathf.Max(v.MOI.z,0.001f));
        }

        static float Drive(float error, float speed, float authority)
        {
            // A probe wheel may need tens of seconds to stop a heavy vehicle.
            // Limit angular speed by its remaining braking angle while coasting.
            if (authority>0 && authority<0.15f)
            {
                float goal = Mathf.Sign(error)*Mathf.Min(Mathf.Abs(error), Mathf.Sqrt(1.6f*authority*Mathf.Abs(error)));
                float change=goal-speed;
                if(Mathf.Abs(error)<0.002f && Mathf.Abs(speed)<0.0015f) return 0;
                return Mathf.Clamp(change/(authority*0.62f),-1,1);
            }
            // Bound the gains for coasting, igniting or unmodelled actuators.
            float a = authority > 0 && !float.IsInfinity(authority) ? Mathf.Clamp(authority,0.55f,8f) : 1f;
            float frequency = Mathf.Min(2.6f, 2.2f * Mathf.Sqrt(a));
            return Mathf.Clamp((frequency*frequency*error - 1.85f*frequency*speed)/a, -1, 1);
        }

        readonly System.Collections.Generic.List<ModuleGimbal> held =
            new System.Collections.Generic.List<ModuleGimbal>();
        Vessel owner;
        int count;
        // During a zero-throttle coast the wheels can issue fine corrections.
        // Release only the gimbals we locked, including on a pilot takeover.
        public void Coast(Vessel vessel, bool idle)
        {
            if (!idle || owner!=vessel || count!=vessel.parts.Count)
            {
                foreach(var gimbal in held)
                    if(gimbal!=null) gimbal.gimbalLock=false;
                held.Clear();
                owner=null;
            }
            if (!idle || owner!=null) return;
            owner=vessel;
            count=vessel.parts.Count;
            foreach(var part in vessel.parts)
            {
                var engine=part.FindModuleImplementing<ModuleEngines>();
                if(engine==null || engine.throttleLocked) continue;
                if(engine.finalThrust>0.01f) { count=-1; continue; }
                var gimbal=part.FindModuleImplementing<ModuleGimbal>();
                if(gimbal==null || gimbal.gimbalLock) continue;
                held.Add(gimbal);
                gimbal.gimbalLock=true;
            }
        }
        bool tracking;
        public void Reset() { Coast(null,false); tracking = false; rate = Vector2.zero; }

        public void Steer(Vessel v, FlightCtrlState s, float heading, float pitch)
        {
            var t = v.ReferenceTransform;
            Vector3 up = ((Vector3)(v.CoM - v.mainBody.position)).normalized;
            var north = Vector3.ProjectOnPlane(v.mainBody.transform.up, up).normalized;
            if (north.sqrMagnitude < 0.5f) north = Vector3.ProjectOnPlane(t.right,up).normalized;
            var east = Vector3.Cross(up,north).normalized;
            float h = heading * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
            var horizontal = north * Mathf.Cos(h) + east * Mathf.Sin(h);
            var target = horizontal * Mathf.Cos(p) + up * Mathf.Sin(p);
            var error = new Vector2(-Vector3.Dot(target,t.forward),Vector3.Dot(target,t.right));
            float ahead = Vector3.Dot(target,t.up);
            if (ahead < 0 && error.sqrMagnitude < 1e-8f) error = Vector2.up;
            error = error.normalized * Mathf.Atan2(error.magnitude,ahead);
            float dt = Mathf.Max(Time.fixedDeltaTime,0.001f);
            // Damping is based on how the nose actually moves. A change of
            // requested heading must not look like a large angular velocity.
            if (tracking)
            {
                var change = (t.up - previousNose) / dt;
                var measured = new Vector2(-Vector3.Dot(change,t.forward),Vector3.Dot(change,t.right));
                rate = Vector2.Lerp(rate,measured,dt/(dt+0.04f));
            }
            previousNose = t.up;
            tracking = true;
            var a = Authority(v);
            s.pitch = Drive(error.x, rate.x, a.x);
            s.yaw = Drive(error.y, rate.y, a.y);
        }
    }
}
