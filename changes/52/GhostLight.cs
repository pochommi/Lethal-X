using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
namespace CelestiX {
 [BepInPlugin("celestix.ghostlight","CelestiX Ghost Light","1.0.0")]
 [BepInDependency("coderCleric.Poltergeist")]
 public sealed class GhostLight:BaseUnityPlugin {
  void Awake(){
   var type=AccessTools.TypeByName("Poltergeist.SpectatorCamController");
   var h=new Harmony("celestix.ghostlight");
   h.Patch(AccessTools.DeclaredMethod(type,"Awake"),postfix:new HarmonyMethod(typeof(GhostLight),nameof(Attach)));
  }
  static void Attach(Camera ___cam, ref Light[] ___lights){
   if(!___cam||___lights==null||___lights.Length!=4||!___lights[0])return;
   var old=___lights;
   var go=new GameObject("CelestiX GhostLight");
   go.SetActive(false);
   try{
    go.transform.SetParent(___cam.transform,false);
    var light=go.AddComponent<Light>();
    light.type=LightType.Point;
    light.shadows=LightShadows.None;
    light.enabled=false;
    var hd=go.AddComponent<HDAdditionalLightData>();
    hd.type=HDLightType.Point;
    hd.SetRange(65f);
    hd.SetIntensity(Mathf.Clamp(old[0].intensity*80f,0f,4000f),LightUnit.Candela);
    hd.affectsVolumetric=false;
    light.renderingLayerMask=-1;
    go.SetActive(true);
    light.enabled=false;
    ___lights=new[]{light};
   }catch(System.Exception e){Destroy(go);Debug.LogWarning("LX52 original ghost lights retained "+e.Message);return;}
   foreach(var l in old)if(l){l.enabled=false;Destroy(l.gameObject);}
   Debug.Log("LX52 ghost camera light ready");
  }
 }
}

