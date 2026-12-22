using System;
using UnityEngine;

namespace KSL
{
    // Robotic counterpart to the EVA surface experiment. The sealed resource
    // remains on the sampler. KSP owns the experiment in the science container.
    public sealed class KSLSampleCollector : PartModule
    {
        [KSPField(isPersistant=true,guiActive=true,guiName="Sample")]
        public string origin="Empty";
        [KSPField(isPersistant=true)] public string subject="";
        [KSPField(isPersistant=true)] public double collectedUT;
        [KSPField(isPersistant=true)] public double latitude;
        [KSPField(isPersistant=true)] public double longitude;
        [KSPAction("Collect surface sample")]
        public void CollectAction(KSPActionParam p){if(p.type==KSPActionType.Activate)Collect();}
        [KSPEvent(guiActive=true,guiName="Collect surface sample",active=true)]
        public void Collect(){
            if(!HighLogic.LoadedSceneIsFlight || vessel==null || vessel.packed || !string.IsNullOrEmpty(subject))return;
            string reason=Sample();
            ScreenMessages.PostScreenMessage(reason,5f);
            Debug.Log("[KSL sample] "+reason);
        }
        string Sample(){
            var body=vessel.mainBody;
            var soil=part.Resources.Get("KSLRegolith");
            if(soil==null || soil.amount>0)return "Check canister";
            if(vessel.situation!=Vessel.Situations.LANDED || vessel.srfSpeed>.15 ||
               vessel.radarAltitude>10 || ScienceUtil.GetExperimentSituation(vessel)!=ExperimentSituations.SrfLanded)
                return "Settle on solid ground within reach of the corer";
            var containers=vessel.FindPartModulesImplementing<ModuleScienceContainer>();
            if(containers.Count==0)return "Science container required";
            var experiment=ResearchAndDevelopment.GetExperiment("surfaceSample");
            string biome=ScienceUtil.GetExperimentBiome(body,vessel.latitude,vessel.longitude);
            var s=ResearchAndDevelopment.GetExperimentSubject(experiment,ExperimentSituations.SrfLanded,
                body,biome,ScienceUtil.GetBiomedisplayName(body,biome));
            if(s==null)return "No surface experiment available here";
            foreach(var store in containers)foreach(var data in store.GetData())
                if(data.subjectID==s.id)return "Already sampled this site";
            var capsule=containers[0];
            if(part.RequestResource("ElectricCharge",25d)<24.999)return "Sampler needs 25 EC";
            var sample=new ScienceData(experiment.baseValue*experiment.dataScale,0,0,s.id,s.title,false,capsule.part.flightID);
            if(!capsule.AddData(sample))return "Science storage full";
            soil.amount=soil.maxAmount;
            subject=s.id;origin=body.bodyName+" "+biome;
            latitude=vessel.latitude;longitude=vessel.longitude;collectedUT=Planetarium.GetUniversalTime();
            return $"Sealed {soil.amount} kg from {origin} at {latitude:F5}, {longitude:F5} ({subject})";
        }
    }
}
