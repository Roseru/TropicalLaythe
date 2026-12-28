using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace TropicalLaythe {
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class LivingOceans : MonoBehaviour {
        // Only the presentation changes. Contract, save and science keys still use Dunes.
        void Start(){
            var b=FlightGlobals.GetBodyByName("Laythe");
            if(b && b.BiomeMap!=null){
                foreach(var attr in b.BiomeMap.Attributes){
                    if(attr.name!="Dunes")continue;
                    attr.displayname="Tropical Lowlands";
                    attr.localizationTag="Tropical Lowlands";
                }
            }
            foreach(var node in GameDatabase.Instance.GetConfigNodes("TROPICAL_LAYTHE_SIGHTING")){
                var key=node.GetValue("subject");
                var text=node.GetValue("report");
                if(!String.IsNullOrEmpty(key)&&key.Contains("@Laythe")&&!String.IsNullOrEmpty(text))
                    encounters[key]=text;
            }
            if(encounters.Count==0)return;
            var harmony=new Harmony("TropicalLaythe.LivingOceans");
            harmony.Patch(AccessTools.Method(typeof(ResearchAndDevelopment),"GetResults",new Type[]{typeof(string)}),
                postfix:new HarmonyMethod(typeof(LivingOceans),"Sightings"));
            Debug.Log("[TropicalLaythe] Localisation active, rare reports "+encounters.Count);
        }
        static readonly Dictionary<string,string> encounters=new Dictionary<string,string>();
        static readonly System.Random roll=new System.Random();
        // Keep the experiment's subject and science value intact. No Unity RNG side effects.
        static void Sightings(string __0,ref string __result){
            string report;
            if(__0!=null && encounters.TryGetValue(__0,out report) && roll.Next(20)==0)
                __result=report;
        }
    }
}
