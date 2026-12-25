using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using HarmonyLib;

namespace CelestiX {
public sealed partial class ShipBridge {
 static Type monitorHelper;
 static MethodInfo initWall,hideStock,controllerInstance,upgradeLevel;
 static object bank;
 static object[] wallArgs;
 static StartOfRound wallRound;
 static GameObject newWall,auxTank;
 static bool expandedHull,buildingWall;
 static readonly List<Action> showStock=new List<Action>();

 static void InstallWall(Assembly ship){
    var fuel=ship.GetType("Y4NGZCompany.ShipSystems.Upgrades.FuelEfficiency.FuelEfficiencyEffect",true);
    Hook(M(fuel,"ReconcileVisual"),after:nameof(TankMounted));
    var controller=ship.GetType("Y4NGZCompany.ShipSystems.Layout.ShipCommandController",true);
    controllerInstance=M(controller,"get_Instance");
    upgradeLevel=M(controller,"GetUpgradeLevel");
    bank=Enum.Parse(upgradeLevel.GetParameters()[0].ParameterType,"MonitorBank");
    monitorHelper=AccessTools.TypeByName("GeneralImprovements.Utilities.MonitorsHelper");
    quotaLabels=F(monitorHelper,"_totalQuotasMonitorTexts");
    aliveLabels=F(monitorHelper,"_playersAliveMonitorTexts");
    quotaUpdate=M(monitorHelper,"UpdateTotalQuotasMonitors");
    Hook(M(monitorHelper,"UpdateGenericTextList"),nameof(WallLabel));
    Hook(M(typeof(StartOfRound),"ChangeLevel"),after:nameof(RefreshQuotaDisplay));
    initWall=M(monitorHelper,"InitializeMonitors");
    hideStock=M(monitorHelper,"HideOldMonitors");
    Hook(initWall,nameof(PrepareWall));
    Hook(hideStock,nameof(AllowHide));
    // Hook the commit and receive paths directly. NotifyLevelsChanged is a tiny forwarding method.
    foreach(var name in new[]{"ApplyRefresh","OnReceiveRefitState","LoadOwnedRefits","ApplyOwnedLayoutAtStart"})
        Hook(M(controller,name),after:nameof(SyncWall));
    Hook(M(controller,"ResetRunState"),after:nameof(SyncWall));
 }
 static MethodInfo quotaUpdate;
 static FieldInfo quotaLabels,aliveLabels;
 static void RefreshQuotaDisplay(){
    if(newWall && newWall.activeInHierarchy)quotaUpdate.Invoke(null,null);
 }
 static void WallLabel(object __0,ref string __1){
    if(ReferenceEquals(__0,aliveLabels.GetValue(null))){
        __1="ЭКИПАЖ"+Environment.NewLine+"НЕТ ДАННЫХ";
    }else if(ReferenceEquals(__0,quotaLabels.GetValue(null))){
        var round=StartOfRound.Instance;
        int q=Curve67.Quota;
        float rate=Curve67.Rate(q,round?round.currentLevel?.riskLevel:null);
        __1=$"КВОТА №{q}\nСЛОЖНОСТЬ {rate*100:0.#}%";
    }
 }
 static void TankMounted(object __instance){
    auxTank=Read(__instance,"_visual") as GameObject;
    if(auxTank)auxTank.SetActive(!expandedHull);
 }
 static bool PrepareWall(object[] __args){
    if(buildingWall)return true;
    if(wallRound!=StartOfRound.Instance){
        wallRound=StartOfRound.Instance;
        newWall=null;showStock.Clear();
    }
    wallArgs=(object[])__args.Clone();
    SyncWall();
    return false;
 }
 static bool AllowHide()=>newWall && newWall.activeSelf;
 static void SyncWall(){
    if(buildingWall || !wallRound || wallRound!=StartOfRound.Instance || wallArgs==null)return;
    try{
        var host=controllerInstance.Invoke(null,null);
        bool bought=host!=null && (int)upgradeLevel.Invoke(host,new[]{bank})>0;
        if(!bought){
            if(newWall && newWall.activeSelf){
                newWall.SetActive(false);
                foreach(var restoreState in showStock)restoreState();
                showStock.Clear();
            }
            return;
        }
        if(newWall && newWall.activeSelf)return;
        buildingWall=true;
        if(!newWall){
            initWall.Invoke(null,wallArgs);
            var wall=F(monitorHelper,"_newMonitors").GetValue(null) as Component;
            if(!wall){log.LogWarning("GeneralImprovements monitor prefab unavailable");return;}
            newWall=wall.gameObject;
        }
        foreach(string name in new[]{"_oldMonitorsObject","_oldBigMonitors"}){
            var obj=F(monitorHelper,name).GetValue(null) as Transform;
            if(!obj)continue;
            var mesh=obj.GetComponent<MeshRenderer>();
            var box=obj.GetComponent<Collider>();
            if(mesh && mesh.enabled)showStock.Add(()=>{if(mesh)mesh.enabled=true;});
            if(box && box.enabled)showStock.Add(()=>{if(box)box.enabled=true;});
        }
        var ui=F(monitorHelper,"_UIContainer").GetValue(null) as Transform;
        if(ui)foreach(Transform child in ui){
            Behaviour element=child.GetComponent<UnityEngine.UI.Image>();
            if(!element)element=child.GetComponent<TMPro.TextMeshProUGUI>();
            if(element && element.enabled)showStock.Add(()=>{if(element)element.enabled=true;});
        }
        newWall.SetActive(true);
        hideStock.Invoke(null,null);
    }catch(Exception ex){log.LogError(ex);}
    finally{buildingWall=false;}
 }
}
}


