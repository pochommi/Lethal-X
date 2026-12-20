using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using TMPro;

public sealed partial class Gameplay {
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int RankTerrain(IntPtr a,IntPtr b,int n,IntPtr ship,int limit,int best,IntPtr output);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int UnionBoxes(IntPtr b,int n,IntPtr output);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Points(IntPtr c,IntPtr p,int n,int flip);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Sight(IntPtr v,int range,float width,float near);
 static RankTerrain rankTerrain;
 static UnionBoxes unionBoxes;
 static Points points;
 static Sight sight;
 static Vector3 radarShip;
 static T Entry31<T>(IntPtr lib,string name) where T:Delegate =>
   (T)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,name),typeof(T));
 static void InstallDisplay(IntPtr lib){
  if(Marshal.SizeOf(typeof(Vector3))!=12||Marshal.SizeOf(typeof(Bounds))!=24)return;
  rankTerrain=Entry31<RankTerrain>(lib,"lx_terrain_choices");
  unionBoxes=Entry31<UnionBoxes>(lib,"lx_skin_bounds");
  points=Entry31<Points>(lib,"lx_hud_points");
  sight=Entry31<Sight>(lib,"lx_sight_gate");
  var radar=AccessTools.TypeByName("UniversalRadar.Patches.RadarContourPatches");
  if(radar!=null&&radar.Module.ModuleVersionId.ToString()=="592d281e-3202-4f46-8852-73bb9b3b3096"){
   radarShip=(Vector3)AccessTools.Field(radar,"shipPos").GetValue(null);
   Bind(radar,"NavMeshBest",nameof(Terrain31));
  }
  var los=AccessTools.DeclaredMethod(typeof(PlayerControllerB),"HasLineOfSightToPosition");
  var other=Harmony.GetPatchInfo(los);
  if(other==null||other.Transpilers.Count==0)
   h.Patch(los,prefix:new HarmonyMethod(typeof(Gameplay),nameof(Sight31)){priority=Priority.Last});
  else log?.LogInfo("LX31 sight kept existing transpiler");
  var hud=AccessTools.DeclaredMethod(typeof(HUDManager),"UpdateScanNodes");
  h.Patch(hud,prefix:new HarmonyMethod(typeof(Gameplay),nameof(ClearScan)),
   postfix:new HarmonyMethod(typeof(Gameplay),nameof(PlaceScan)){priority=Priority.First},
   transpiler:new HarmonyMethod(typeof(Gameplay),nameof(ScanIL)){priority=Priority.Last});
 }
 static unsafe bool Terrain31(Bounds __0,Bounds[] __1,bool __2,int __3,ref List<int> __result){
  if(__1==null||__1.Length==0||__1.Length>100000)return true;
  var dest=new int[__1.Length];var ship=radarShip;
  fixed(Bounds* items=__1)fixed(int* o=dest){
   int n=rankTerrain((IntPtr)(&__0),(IntPtr)items,__1.Length,(IntPtr)(&ship),__3,__2?1:0,(IntPtr)o);
   if(n<0||n>dest.Length)return true;
   var result=new List<int>(n);
   for(int i=0;i<n;i++)result.Add(dest[i]);
   __result=result;return false;
  }
 }
 static unsafe bool Sight31(PlayerControllerB __instance,Vector3 __0,float __1,int __2,float __3,int __4,ref RaycastHit ___hit,ref bool __result,bool __runOriginal){
  if(!__runOriginal||!__instance||!__instance.playerEye)return true;
  var eye=__instance.playerEye;
  Vector3* v=stackalloc Vector3[4];
  v[0]=__instance.transform.position;v[1]=eye.position;v[2]=eye.forward;v[3]=__0;
  int hit=sight((IntPtr)v,__2,__1,__3);
  if(hit<0)return true;
  if(__4==-1){if(!StartOfRound.Instance)return true;__4=StartOfRound.Instance.collidersRoomDefaultAndFoliage;}
  __result=hit==1&&!Physics.Linecast(v[1],__0,out ___hit,__4,QueryTriggerInteraction.Ignore);
  return false;
 }
 static unsafe bool Merge31(Skin c){
  if(unionBoxes==null||c.renderers.Count>4096)return false;
  if(c.boxes==null||c.boxes.Length<c.renderers.Count)c.boxes=new Bounds[c.renderers.Count];
  int n=0;
  foreach(var r in c.renderers)if(r is SkinnedMeshRenderer&&r&&r.gameObject.activeInHierarchy)c.boxes[n++]=r.bounds;
  if(n==0)return false;
  if(n==1){c.box=c.boxes[0];return true;}
  Bounds result=default;
  fixed(Bounds* b=c.boxes)if(unionBoxes((IntPtr)b,n,(IntPtr)(&result))!=1)return false;
  c.box=result;return true;
 }
 sealed class ScanCache {
  public int count;
  public Vector3[] xy;
  public RectTransform[] target;
 }
 static readonly ConditionalWeakTable<HUDManager,ScanCache> scans=new ConditionalWeakTable<HUDManager,ScanCache>();
 static void ClearScan(HUDManager __instance){
  if(scans.TryGetValue(__instance,out var s))s.count=0;
 }
 static void QueueScan(HUDManager hud,RectTransform rect,Vector3 xy){
  var s=scans.GetOrCreateValue(hud);
  int n=hud.scanElements.Length;
  if(s.xy==null||s.xy.Length<n){s.xy=new Vector3[n];s.target=new RectTransform[n];}
  s.xy[s.count]=xy;s.target[s.count++]=rect;
 }
 static unsafe void PlaceScan(HUDManager __instance){
  if(!scans.TryGetValue(__instance,out var s)||s.count==0)return;
  int n=s.count;s.count=0;
  var c=__instance.playerScreenCorners;
  if(!__instance.playerScreenRectTransform||c==null||c.Length<4||!IngamePlayerSettings.Instance)return;
  __instance.playerScreenRectTransform.GetWorldCorners(c);
  bool flip=IngamePlayerSettings.Instance.flipCamera;
  fixed(Vector3* a=c,b=s.xy)if(points((IntPtr)a,(IntPtr)b,n,flip?1:0)!=n){
   for(int i=0;i<n;i++){
    var p=s.xy[i];
    s.xy[i]=Vector3.Lerp(Vector3.Lerp(c[flip?3:0],c[flip?0:3],p.x),Vector3.Lerp(c[flip?2:1],c[flip?1:2],p.x),p.y);
   }
  }
  for(int i=0;i<n;i++){if(s.target[i])s.target[i].position=s.xy[i];s.target[i]=null;}
 }
 sealed class Labels {public TextMeshProUGUI[] value;public int next;}
 static readonly ConditionalWeakTable<GameObject,Labels> labels=new ConditionalWeakTable<GameObject,Labels>();
 static TextMeshProUGUI[] Labels31(GameObject go){
  var l=labels.GetOrCreateValue(go);
  if(l.value==null||l.value.Length<2||!l.value[0]||!l.value[1]||Time.frameCount>=l.next){
   l.value=go.GetComponentsInChildren<TextMeshProUGUI>();l.next=Time.frameCount+90;
  }
  return l.value;
 }
 static IEnumerable<CodeInstruction> ScanIL(IEnumerable<CodeInstruction> instructions){
  var code=new List<CodeInstruction>(instructions);
  int corner=code.FindIndex(x=>x.operand is MethodInfo m&&m.Name=="GetWorldCorners");
  int view=code.FindIndex(x=>x.operand is MethodInfo m&&m.Name=="WorldToViewportPoint");
  int start=corner-4;
  int end=corner<0?-1:code.FindIndex(corner,x=>x.operand is MethodInfo m&&m.Name=="set_position");
  if(start<1||view<0||view+1>=start||end-start<25||code[start].opcode!=OpCodes.Ldarg_0||
     !(code[start+1].operand is FieldInfo f)||f.Name!="playerScreenRectTransform"||
     !(code[end-4].operand is FieldInfo a)||a.Name!="scanElements"||code[end-2].opcode!=OpCodes.Ldelem_Ref||
     code.GetRange(start,end-start).FindAll(x=>x.operand is MethodInfo m&&m.Name=="Lerp").Count!=6){
    log?.LogWarning("LX31 HUD original layout");return code;
  }
  // Preserve branch labels, handler blocks, original viewport clipping and all game scan events.
  var load=code.FindIndex(corner,x=>x.operand is FieldInfo v&&v.DeclaringType==typeof(Vector3)&&v.Name=="x")-1;
  if(load<=corner||load>=end||!code[load].IsLdloc()||!code[end-3].IsLdloc())return code;
  var repl=new[]{new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldarg_0),
    new CodeInstruction(OpCodes.Ldfld,a),code[end-3],new CodeInstruction(OpCodes.Ldelem_Ref),code[load],
    new CodeInstruction(OpCodes.Call,typeof(Gameplay).GetMethod(nameof(QueueScan),BindingFlags.NonPublic|BindingFlags.Static))};
  for(int i=start;i<=end;i++){
   int j=i-start;
   code[i].opcode=j<repl.Length?repl[j].opcode:OpCodes.Nop;
   code[i].operand=j<repl.Length?repl[j].operand:null;
  }
  foreach(var op in code)if(op.operand is MethodInfo m&&m.DeclaringType==typeof(GameObject)&&m.Name=="GetComponentsInChildren"&&m.ReturnType==typeof(TextMeshProUGUI[])&&m.GetParameters().Length==0){
   op.opcode=OpCodes.Call;op.operand=typeof(Gameplay).GetMethod(nameof(Labels31),BindingFlags.NonPublic|BindingFlags.Static);
  }
  log?.LogInfo("LX31 HUD batch enabled");return code;
 }
}


