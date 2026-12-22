using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.HighDefinition;
namespace CelestiX.Memory {
 public sealed partial class Bootstrap {
  static void InstallBudget(){
   try{
    uint old=AssetBundle.memoryBudgetKB;
    if(old>4096)AssetBundle.memoryBudgetKB=4096;
    log.LogInfo($"LX55 bundleKB={old}->{AssetBundle.memoryBudgetKB}");
   }catch(Exception e){log.LogWarning("LX55 bundle "+e.Message);}
   try{
    h.Patch(AccessTools.Method(typeof(EnemyAI),"DoAIInterval"),transpiler:new HarmonyMethod(typeof(Bootstrap),nameof(Route)));
   }catch(Exception e){log.LogWarning("LX55 AI "+e);}
   try{
    h.Patch(AccessTools.Method(typeof(RoundManager),"RefreshLightsList"),postfix:new HarmonyMethod(typeof(Bootstrap),nameof(Lights)));
    log.LogInfo("LX55 HDRP ready");
   }catch(Exception e){log.LogWarning("LX55 lights "+e);}
  }
  static IEnumerable<CodeInstruction> Route(IEnumerable<CodeInstruction> code){
   var original=AccessTools.Method(typeof(NavMeshAgent),"SetDestination",new[]{typeof(Vector3)});
   var wrapper=AccessTools.Method(typeof(Bootstrap),nameof(Move));
   int sites=0;
   foreach(var op in code){
    if(op.Calls(original)){op.opcode=OpCodes.Call;op.operand=wrapper;sites++;}
    yield return op;
   }
   log.LogInfo("LX55 route sites="+sites);
  }
  static int skipped,attempts;
  static bool Move(NavMeshAgent agent,Vector3 target){
   attempts++;
   // False keeps prevDestination at the last accepted target, so small changes accumulate.
   if(Policy.Small((target-agent.destination).sqrMagnitude) && agent.hasPath && !agent.pathPending &&
      !agent.isPathStale && agent.pathStatus==NavMeshPathStatus.PathComplete &&
      !agent.isOnOffMeshLink && Policy.Far(agent.remainingDistance,agent.stoppingDistance)){
    skipped++;return false;
   }
   return agent.SetDestination(target);
  }
  static void Lights(RoundManager __instance){
   int changed=0;
   foreach(var light in __instance.allPoweredLights){
    if(!light || (light.type!=LightType.Point && light.type!=LightType.Spot) ||
       !light.TryGetComponent<HDAdditionalLightData>(out var hd))continue;
    float range=light.range;
    float shadow=Policy.Cap(hd.shadowFadeDistance,range,18);
    float volume=Policy.Cap(hd.volumetricFadeDistance,range,24);
    float fade=Policy.Cap(hd.fadeDistance,range,42);
    if(shadow==hd.shadowFadeDistance && volume==hd.volumetricFadeDistance && fade==hd.fadeDistance)continue;
    hd.shadowFadeDistance=shadow;hd.volumetricFadeDistance=volume;hd.fadeDistance=fade;changed++;
   }
   log.LogInfo($"LX55 adjusted={changed} routesSkipped={skipped}/{attempts}");
  }
 }
}
