using System.Collections.Generic;
using UnityEngine;

namespace KSL
{
    // Physical terminals are just access points. A single host on the vessel
    // owns the VM, controls, log and power draw, even if a terminal breaks off.
    public sealed class KSLFlightComputer : PartModule
    {
        [KSPField(isPersistant=true)]
        public string loadedPrograms = "assent";

        [KSPField(guiActive=true,guiName="Computer")]
        public string status = "Idle";

        [KSPEvent(guiActive=true,guiActiveEditor=true,guiName="Open KSL")]
        public void OpenComputer() => Desk.Show(Host);

        [KSPEvent(guiActive=true,guiName="Stop KSL")]
        public void StopComputer() => Host?.StopComputer();

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            Events[nameof(StopComputer)].active=false;
            if (HighLogic.LoadedSceneIsFlight && vessel!=null) Computer.For(vessel.gameObject);
        }

        internal Computer Host => HighLogic.LoadedSceneIsEditor ?
            Computer.For(EditorLogic.fetch.gameObject) : vessel==null ? null : Computer.For(vessel.gameObject);

        // Rebind after staging. The old vessel keeps its own execution state.
        Vessel lastVessel;
        void Update()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel==null || vessel==lastVessel) return;
            lastVessel=vessel;
            Computer.For(vessel.gameObject).RefreshTerminals();
        }
    }

    internal sealed partial class Computer
    {
        internal Loadout Loaded { get; private set; }
        readonly List<KSLFlightComputer> terminals=new List<KSLFlightComputer>();
        internal bool Attached => terminals.Count>0 && terminals[0]!=null;
        internal static Computer For(GameObject go)
        {
            var host=go.GetComponent<Computer>() ?? go.AddComponent<Computer>();
            host.RefreshTerminals();
            return host;
        }
        internal static Computer Active()
        {
            if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch!=null) return For(EditorLogic.fetch.gameObject);
            var v=FlightGlobals.ActiveVessel;
            return v==null ? null : For(v.gameObject);
        }
        int partCount=-1;
        KSLFlightComputer first;
        internal void RefreshTerminals()
        {
            if(HighLogic.LoadedSceneIsFlight && vessel!=null && (!vessel.loaded || vessel.packed))return;
            terminals.Clear();
            var parts=HighLogic.LoadedSceneIsEditor ? EditorLogic.fetch?.ship?.parts : vessel?.parts;
            partCount=parts?.Count ?? 0;
            if (parts!=null) foreach (var p in parts)
            {
                if (p==null) continue;
                var terminal=p.FindModuleImplementing<KSLFlightComputer>();
                if (terminal!=null) terminals.Add(terminal);
            }
            if (!Attached)
            {
                if (Busy) {
                    Debug.LogWarning($"[KSL] Terminal lost on {CraftName}, {partCount} parts, loaded={vessel.loaded} packed={vessel.packed} situation={vessel.situation}");
                    Stop("Last terminal removed");
                }
                first=null;
                return;
            }
            if (first==null || !terminals.Contains(first))
            {
                first=terminals[0];
                Loaded=new Loadout(first.loadedPrograms);
                // Preserve old craft selections unless the pilot kept a custom copy.
                if (Loaded.Contains("ReturnToPad") &&
                    !System.IO.File.Exists(System.IO.Path.Combine(Root,"ReturnToPad","main.ts")) &&
                    System.IO.File.Exists(System.IO.Path.Combine(Root,"hoverslam","main.ts")))
                {
                    Loaded.Set("ReturnToPad",false);
                    Loaded.Set("hoverslam",true);
                }
            }
            SyncSelection();
            SyncStatus();
        }
        void SyncSelection()
        {
            string encoded=Loaded.Serialize();
            foreach (var t in terminals) if (t!=null) t.loadedPrograms=encoded;
        }
        void SyncStatus()
        {
            foreach (var t in terminals)
            {
                if (t==null) continue;
                if (t.status!=status) t.status=status;
                var ev=t.Events?[nameof(KSLFlightComputer.StopComputer)];
                if(ev!=null && ev.active!=Busy) ev.active=Busy;
            }
        }
        void Update()
        {
            if (HighLogic.LoadedSceneIsEditor)
            {
                var parts=EditorLogic.fetch?.ship?.parts;
                if (partCount!=(parts?.Count ?? 0) || (first==null && terminals.Count>0)) RefreshTerminals();
            }
            else if (HighLogic.LoadedSceneIsFlight && vessel!=null)
            {
                // A vessel can be on rails with no instantiated parts. Resume the VM on unpack.
                if (!vessel.loaded || vessel.packed) return;
                if (vessel.parts.Count!=partCount || (first==null && terminals.Count>0)) RefreshTerminals();
                SyncStatus();
                if (ownsWarp && vessel!=FlightGlobals.ActiveVessel) StopOwnedWarp();
                if (Busy && vessel==FlightGlobals.ActiveVessel && Input.GetKeyDown(KeyCode.F8)) StopComputer();
            }
        }
        internal void SetLoaded(string name, bool load)
        {
            if (!load && Busy && string.Equals(name,RunningName,System.StringComparison.OrdinalIgnoreCase))
                throw new System.Exception("Stop "+name+" before unloading it.");
            Loaded.Set(name,load);
            SyncSelection();
            if (HighLogic.LoadedSceneIsEditor) GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }
    }
}
