using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using KSP.UI.Screens;

[assembly: KSPAssembly("KSL", 0, 10)]

namespace KSL
{
    // Other mods can add numeric telemetry without giving scripts managed object references.
    public static class Telemetry
    {
        static readonly Dictionary<string,Func<Vessel,double>> readers = new Dictionary<string,Func<Vessel,double>>();
        public static void Register(string name, Func<Vessel,double> read) => readers.Add(name,read);
        public static void Unregister(string name) => readers.Remove(name);
        internal static void Read(Vessel craft, Frame frame)
        {
            foreach (var kv in readers) frame.Extra[kv.Key] = kv.Value(craft);
        }
    }

    internal sealed partial class Computer : MonoBehaviour
    {
        internal static string Data => Path.GetFullPath(Path.Combine(KSPUtil.ApplicationRootPath,"GameData/KSL/PluginData"));
        internal static string Root => Path.Combine(Data,"Programs");
        internal readonly Queue<string> Log = new Queue<string>();
        internal Output Current;
        internal string RunningName;
        internal List<Instrument> CompletedPanel;
        internal string CompletedName;
        internal string CraftName => vessel.vesselName.StartsWith("#autoLOC_")
            ? KSP.Localization.Localizer.Format(vessel.vesselName) : vessel.vesselName;
        internal bool Busy => compiling != null || program != null;
        internal int Click = -1;
        internal string Response;
        internal bool Powered { get; private set; }
        internal double SimTime { get; private set; }
        internal double StepLength { get; private set; }
        Compilation compiling;
        Flight program;
        Vessel subscribed;
        float startTime;
        readonly Guidance guidance = new Guidance();
        readonly Frame frame = new Frame();

        internal Vessel vessel;
        internal string status="Idle";
        void Awake() { vessel=GetComponent<Vessel>(); }
        internal void OpenComputer() => Desk.Show(this);
        internal void StopComputer() => Stop("Stopped by pilot");
        internal void Write(string line)
        {
            while (Log.Count >= 160) Log.Dequeue();
            Log.Enqueue(line);
        }

        internal void Run(string folder)
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded || vessel.packed)
                throw new Exception("Run on an unpacked craft in flight");
            if (!Powered) throw new Exception("No ElectricCharge");
            if (Busy) throw new Exception("Stop the current program first");
            if (!Attached || !Loaded.Contains(Path.GetFileName(folder)))
                throw new Exception("Load this program on the craft first.");
            Engine.Load(Data);
            CompletedPanel=null;
            CompletedName=null;
            RunningName = Path.GetFileName(folder);
            Write("Compiling " + RunningName + "/main.ts");
            compiling = new Compilation(folder);
            status = "Compiling";
            SyncStatus();
        }

        internal void Stop(string message)
        {
            if (Busy) Write(message);
            pending=null;
            signals.Clear();
            SetPhysicsRange(0);
            StopOwnedWarp();
            ReleaseCamera();
            if (subscribed != null) subscribed.OnFlyByWire -= Fly;
            subscribed = null;
            program?.Dispose();
            program = null;
            // A cancelled compilation can finish on its worker, but cannot start a flight.
            compiling = null;
            Current = null;
            Response = null;
            Click = -1;
            RunningName = null;
            guidance.Reset();
            status = Powered ? "Idle" : "No power";
            SyncStatus();
        }

        void OnDestroy()
        {
            if (Busy) Stop("Computer removed");
        }

        void Fail(Exception e)
        {
            Stop("Error: " + e.Message);
            status = "Error";
            Debug.LogWarning("[KSL] " + e);
            if (vessel == FlightGlobals.ActiveVessel) ScreenMessages.PostScreenMessage("KSL stopped: " + e.Message.Split('\n')[0], 4f);
        }

        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded || vessel.packed || vessel.HoldPhysics) return;
            try
            {
                double dt = TimeWarp.fixedDeltaTime;
                if (dt <= 0) return;
                CheckSeparation();
                if (partCount!=vessel.parts.Count || !Attached || first.vessel!=vessel) RefreshTerminals();
                if (!Attached) return;
                StepLength = dt;
                double request = dt * 0.001;
                Powered = first.part.RequestResource("ElectricCharge", request) >= request * 0.999;
                if (!Powered)
                {
                    if (Busy) Stop("Power lost. Pilot has control.");
                    status = "No power";
                    return;
                }
                if (status == "No power") status = "Idle";
                if (!Busy) return;
                if (compiling != null)
                {
                    if (!compiling.Finished) return;
                    if (compiling.Error != null) throw new Exception(compiling.Error);
                    program = new Flight(compiling.Code);
                    sentSystem=false;
                    compiling = null;
                    SimTime = 0;
                    startTime = Time.realtimeSinceStartup;
                    status = "Running";
                    Write("Running " + RunningName);
                }
                if (subscribed != vessel)
                {
                    if (subscribed != null) subscribed.OnFlyByWire -= Fly;
                    subscribed = vessel;
                    subscribed.OnFlyByWire += Fly;
                    guidance.Reset();
                }
                Tick(dt);
                SimTime += dt;
            }
            catch (Exception e) { Fail(e); }
        }

        void Tick(double dt)
        {
            frame.Name = CraftName;
            frame.Aboard = vessel.GetCrewCount();
            frame.Seats = vessel.GetCrewCapacity();
            frame.Active = vessel == FlightGlobals.ActiveVessel;
            frame.Landed = vessel.LandedOrSplashed || vessel.situation == Vessel.Situations.PRELAUNCH;
            frame.Altitude = vessel.altitude;
            frame.Radar = vessel.radarAltitude;
            frame.Vertical = vessel.verticalSpeed;
            frame.Speed = vessel.srfSpeed;
            frame.Mass = vessel.GetTotalMass();
            frame.Latitude = vessel.latitude;
            frame.Longitude = vessel.longitude;
            frame.Apoapsis = vessel.orbit.ApA;
            frame.Periapsis = vessel.orbit.PeA;
            frame.TimeToAp = vessel.orbit.timeToAp;
            vessel.GetConnectedResourceTotals(PartResourceLibrary.Instance.GetDefinition("ElectricCharge").id,
                out frame.Charge, out frame.Capacity);
            ReadSolarDrive();
            frame.Delta = dt;
            frame.Sim = SimTime;
            frame.Real = Time.realtimeSinceStartup - startTime;
            ReadFlightData();
            ReadAero();
            frame.AeroTable=Current!=null && Current.SampleAero ? BuildAeroTable() : null;
            frame.TankData=Current!=null && Current.ReadTanks ? ReadTanks() : null;
            if(Current==null) frame.Pumped=0;
            ReadLinks();
            frame.Computers=DescribeComputers();
            frame.Armed=pending!=null && pending.Build.Finished && pending.Build.Error==null;
            frame.Extra.Clear();
            Telemetry.Read(vessel,frame);

            var result = program.Step(frame, Click, Response);
            Click = -1;
            Response = null;
            foreach (var line in result.Lines) Write(line);
            if (result.Stage && !frame.Active) throw new Exception("Staging requires the active craft");
            PrepareLaunch(result);
            if(result.RangeKm.HasValue)SetPhysicsRange(result.RangeKm.Value);
            WarpCommand(result);
            frame.Pumped=TransferFuel(result);
            SetSolarDrive(result);
            ApplyLinks(result);
            guidance.Coast(vessel,result.Heading.HasValue && result.Throttle==0 && !result.Done);
            Current = result;
            // Keep the pilot throttle in sync, so a stop/error doesn't snap it back.
            if (result.Throttle.HasValue && frame.Active)
                FlightInputHandler.state.mainThrottle = result.Throttle.Value;
            foreach (var pair in result.Groups)
            {
                var group = (KSPActionGroup)Enum.Parse(typeof(KSPActionGroup),pair.Key,true);
                if (vessel.ActionGroups[group] != pair.Value) vessel.ActionGroups.SetGroup(group,pair.Value);
            }
            if (result.DecouplePort) {
                if(!frame.Active || result.Stage)throw new Exception("Select the vessel and decouple separately from staging.");
                ModuleDockingNode port=null;
                foreach(var node in vessel.FindPartModulesImplementing<ModuleDockingNode>()){
                    if(node.state!="PreAttached")continue;
                    foreach(var child in node.part.children){
                        var mate=child.FindModuleImplementing<ModuleDockingNode>();
                        if(mate==null || mate.state!="PreAttached")continue;
                        if(port!=null)throw new Exception("Multiple pre-attached docking pairs.");
                        port=node;
                    }
                }
                if(port==null)throw new Exception("No pre-attached docking pair.");
                port.Decouple();
            }
            if (result.Stage) StageManager.ActivateNextStage();
            if (result.Done)
            {
                // Only retain a read-only instrument panel on normal completion.
                if(result.Widgets.Exists(w=>w.Reading!=null))
                {
                    CompletedPanel=result.Widgets.FindAll(w=>!w.IsButton);
                    CompletedName=RunningName;
                }
                Stop("Finished. Pilot has control.");
            }
        }

        void Fly(FlightCtrlState s)
        {
            if (Current == null || vessel != subscribed || !Powered || !vessel.loaded || vessel.packed || vessel.HoldPhysics) return;
            try
            {
                s.mainThrottle = Current.Throttle ?? s.mainThrottle;
                s.roll = Current.Roll ?? s.roll;
                if (Current.Heading.HasValue)
                    guidance.Steer(vessel, s, Current.Heading.Value, Current.Elevation.Value);
                else
                {
                    guidance.Reset();
                    s.pitch = Current.Pitch ?? s.pitch;
                    s.yaw = Current.Yaw ?? s.yaw;
                }
            }
            catch (Exception e) { Fail(e); }
        }
    }
}
