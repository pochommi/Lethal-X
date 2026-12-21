using BepInEx;
using HarmonyLib;
using UnityEngine;
namespace CelestiX.MaskedRules {
 [BepInDependency("VirusTLNR.LethalIntelligence")]
 [BepInDependency("coderCleric.Poltergeist",BepInDependency.DependencyFlags.SoftDependency)]
 [BepInPlugin("celestix.maskedrules","CelestiX Masked Rules","1.0.0")]
 public sealed class Plugin:BaseUnityPlugin {
  float next;
  void Start(){
   var h=new Harmony("celestix.maskedrules");
   MaskRules.Install(h,Logger);
   var t=AccessTools.TypeByName("Poltergeist.GhostInteractibles.Specific.EnemyInteractible");
   if(t==null)return;
   foreach(var method in new[]{"Interact","InteractLocallyOnly","InteractServerRpc","InteractClientRpc"})
    h.Patch(AccessTools.DeclaredMethod(t,method),prefix:new HarmonyMethod(typeof(Plugin),nameof(Allow)));
   Logger.LogInfo("LXMASK Poltergeist protection active");
  }
  static bool Allow(EnemyAI ___enemy)=>!(___enemy is MaskedPlayerEnemy);
  void Update(){
   if(Time.unscaledTime<next)return;
   next=Time.unscaledTime+.2f;
   var r=StartOfRound.Instance;
   if(r && r.IsServer)MaskRules.Prune(r);
  }
  void OnDestroy(){MaskRules.Reset();}
 }
}
