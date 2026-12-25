using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using GameNetcodeStuff;

namespace CelestiX {
public sealed partial class ShipBridge {
 static void InstallFeatures(Assembly ship){
    void Edit(MethodInfo method,string name){
        try{Hooks.Patch(method,transpiler:new HarmonyMethod(M(typeof(ShipBridge),name)));}
        catch(Exception ex){log.LogError(ex);}
    }
    Edit(M(typeof(HUDManager),"ApplyPenalty"),nameof(PenaltyIL));
    Edit(M(Session,"AppendLedgerDetail"),nameof(DetailsIL));
    Edit(M(Session,"AppendRefitDetail"),nameof(DetailsIL));
    Edit(AccessTools.EnumeratorMoveNext(M(typeof(StartOfRound),"openingDoorsSequence")) as MethodInfo,nameof(LandingIL));
    Hook(M(ship.GetType("Y4NGZCompany.ShipSystems.Layout.ShipLayoutManager",true),"ApplyLayout"),after:nameof(LayoutChanged));
    Edit(M(typeof(InteractTrigger),"Interact"),nameof(RoofIL));
    Hook(M(typeof(StartOfRound),"Start"),after:nameof(StartRoof));
    Hook(M(typeof(InteractTrigger),"LadderPositionObstructed"),after:nameof(CheckLanding));
 }
 static IEnumerable<CodeInstruction> RoofIL(IEnumerable<CodeInstruction> instructions){
    int edits=0;
    foreach(var i in instructions){
        yield return i;
        if(i.LoadsField(AccessTools.Field(typeof(PlayerControllerB),"isInHangarShipRoom"))){
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(ShipBridge),nameof(BlockInHangar));
            edits++;
        }
    }
    if(edits!=1)throw new InvalidOperationException("Unexpected ladder guard count");
 }
 static bool BlockInHangar(bool inside,InteractTrigger target)=>inside && target!=upper;
 static void StartRoof(StartOfRound __instance){
    __instance.StartCoroutine(RefreshShip(__instance,generation));
 }
 static IEnumerable<CodeInstruction> PenaltyIL(IEnumerable<CodeInstruction> instructions){
    foreach(var i in instructions){
        if(i.opcode==OpCodes.Ldc_R4 && (float)i.operand==.2f){
            yield return i;
            yield return new CodeInstruction(OpCodes.Ldc_R4,3f);
            yield return new CodeInstruction(OpCodes.Div);
            continue;
        }
        if(i.opcode==OpCodes.Ldstr && ((string)i.operand).Contains("casualties"))i.operand=((string)i.operand).Replace("{1}%","{1:0.##}%");
        yield return i;
    }
 }
 static IEnumerable<CodeInstruction> LandingIL(IEnumerable<CodeInstruction> instructions){
    foreach(var i in instructions){
        yield return i;
        if(i.LoadsField(AccessTools.Field(typeof(SelectableLevel),"riskLevel")))
            yield return CodeInstruction.Call(typeof(ShipBridge),nameof(LandingText));
    }
 }
 static string LandingText(string risk){
    var body=HUDManager.Instance.planetInfoSummaryText;
    int q=Curve67.Quota;
    if(body)body.text=$"<color=#FFB65A>Квота №{q}  •  Сложность {Curve67.Rate(q,risk)*100:0.#}%</color>\n"+body.text;
    return risk;
 }
 static IEnumerable<CodeInstruction> DetailsIL(IEnumerable<CodeInstruction> instructions){
    var code=new List<CodeInstruction>(instructions);
    int edits=0;
    for(int n=0;n<code.Count;n++){
        var i=code[n];
        if(i.opcode==OpCodes.Ldfld && (i.operand as FieldInfo)?.Name=="ShortDescription"){
            i.opcode=OpCodes.Call;i.operand=M(typeof(ShipBridge),nameof(DescribeRefit));edits++;
        }
        if(n>=2 && i.opcode==OpCodes.Ldnull && (code[n-2].operand as FieldInfo)?.Name=="IsSection"){
            i.opcode=OpCodes.Ldarg_2;
            yield return i;
            yield return CodeInstruction.Call(typeof(ShipBridge),nameof(DescribeStore));
            edits++;continue;
        }
        yield return i;
    }
    if(edits!=1)throw new InvalidOperationException("Unexpected detail layout: "+edits);
 }
 static string Forecast(object moon){
    var world=level.GetValue(moon) as SelectableLevel;
    var name=Read(moon,"WeatherName") as string;
    if(string.IsNullOrWhiteSpace(name)||name.Contains("?"))name=world?world.currentWeather.ToString():"—";
    switch(name.Trim().ToLowerInvariant()){
        case "none":case "clear":case "sunny":return "Ясно";
        case "rainy":case "rain":return "Дождь";
        case "foggy":case "fog":return "Туман";
        case "stormy":case "storm":return "Гроза";
        case "flooded":return "Потоп";
        case "eclipsed":case "eclipse":return "Затмение";
        case "dustclouds":case "dust clouds":return "Пыльная буря";
        case "meteorshower":case "meteor shower":return "Метеоритный дождь";
        case "tornado":return "Смерч";
        default:return name;
    }
 }
 static readonly List<Action> restore=new List<Action>();
 static InteractTrigger upper;
 static int generation;
 static void LayoutChanged(object[] __args,bool __result){
    if(!__result)return;
    generation++;
    expandedHull=__args[0].ToString()!="Vanilla";
    if(auxTank)auxTank.SetActive(!expandedHull);
    foreach(var reset in restore)reset();
    restore.Clear();upper=null;
    var round=(StartOfRound)__args[2];
    if(round)round.StartCoroutine(RefreshShip(round,generation));
 }
 static IEnumerator RefreshShip(StartOfRound round,int id){
    foreach(float wait in new[]{0f,1f,5f,12f}){
        if(wait>0)yield return new WaitForSecondsRealtime(wait);
        if(!round || generation!=id)yield break;
        if(expandedHull)foreach(string name in new[]{"Poster(Clone)","Poster2(Clone)","Poster3(Clone)","Poster4(Clone)"}){
            var obj=GameObject.Find(name);
            if(!obj)continue;
            foreach(var r in obj.GetComponentsInChildren<Renderer>(true))
                if(r.enabled){r.enabled=false;restore.Add(()=>{if(r)r.enabled=true;});}
            foreach(var c in obj.GetComponentsInChildren<Collider>(true))
                if(c.enabled){c.enabled=false;restore.Add(()=>{if(c)c.enabled=true;});}
        }
        var node=round.elevatorTransform.Find("OutsideShipRoom0/Ladder/LadderTrigger");
        if(!node || !node.TryGetComponent(out InteractTrigger t) || t.usingLadder)continue;
        var bottom=node.Find("BottomPos");var top=node.Find("TopPos");var horizontal=node.Find("HorizontalPosition");
        if(!bottom || !top || !horizontal){log.LogWarning("Roof ladder anchors missing");continue;}
        t.enabled=t.isLadder=t.interactable=true;t.triggerOnce=false;t.useRaycastToGetTopPosition=false;
        // Vanilla moves the snap node on every interaction. Never move an endpoint.
        var snap=node.Find("CelestiXClimbSnap");
        if(!snap){
            snap=new GameObject("CelestiXClimbSnap").transform;
            snap.SetParent(node,false);
            snap.SetPositionAndRotation(bottom.position,bottom.rotation);
        }
        t.bottomOfLadderPosition=bottom;t.ladderPlayerPositionNode=snap;
        t.holdInteraction=false;
        t.topOfLadderPosition=top;t.ladderHorizontalPosition=horizontal;
        node.gameObject.layer=9;node.gameObject.tag="InteractTrigger";
        if(node.TryGetComponent(out BoxCollider box)){
            box.enabled=box.isTrigger=true;
            if(upper!=t){
                var size=box.size;
                box.size+=Vector3.up*(.3f/Mathf.Max(.01f,Mathf.Abs(node.lossyScale.y)));
                restore.Add(()=>{if(box)box.size=size;});
            }
        }
        upper=t;
    }
 }
 static void CheckLanding(InteractTrigger __instance,PlayerControllerB __0,ref bool __result){
    if(!__result || __instance!=upper || !__0)return;
    var top=upper.topOfLadderPosition.position;
    var bottom=upper.bottomOfLadderPosition.position;
    var feet=__0.transform.position;
    var end=feet.y>=top.y-.5f?top:bottom;
    // The added deck can intersect the stock linecast at foot height.
    if((feet-end).sqrMagnitude<4 && !Physics.Linecast(__0.gameplayCamera.transform.position,end+Vector3.up,
       StartOfRound.Instance.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore))__result=false;
 }
}
}





