// Terminal bridge for ShipSystems 1.0.4 + BaconTerminal 1.6.0.
// No scene scans, no replacement of the networked purchase or fuel checks.
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Y4NGZCompany.ShipSystems.Fuel;
using Y4NGZCompany.ShipSystems.Layout;

namespace CelestiX
{
    [BepInPlugin("celestix.shipbridge","CelestiX Ship Bridge","1.5.1")]
    [BepInDependency("com.y4ngz.company.shipsystems")]
    [BepInDependency("baconterminal")]
    [BepInDependency("celestix.localization",BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("ShaosilGaming.GeneralImprovements",BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("FlipMods.TooManyEmotes",BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class ShipBridge : BaseUnityPlugin
    {
        const string SS="com.y4ngz.company.shipsystems", BT="baconterminal";
        const string NS="Y4NGZCompany.ShipSystems.ShipTerminal.";
        const BindingFlags Flags=BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        static readonly Harmony Hooks=new Harmony("celestix.shipbridge");
        static ManualLogSource log;
        static Type Session, Driver, Ui, Machine, Moon;
        static object machine;
        static FieldInfo screen, level, locked, current, legend, focus, moons, closeBody, briefBody, sideText;
        static Func<bool> enabledMap, mapOpen, enabledShip;
        static Func<TerminalNode> makeMap;
        static Action hide;
        static Action<Terminal> start;
        static MethodInfo take, execute, back, submit, getController, getSession, fuelCost;
        static Func<int, ShipFuelQuote> quote;
        static Terminal owner;
        static bool ready, warned;
        static MethodInfo M(Type type,string name) => type.GetMethod(name,Flags) ?? throw new MissingMethodException(type.FullName,name);
        static FieldInfo F(Type type,string name) => type.GetField(name,Flags) ?? throw new MissingFieldException(type.FullName,name);
        static T D<T>(MethodInfo m) where T:Delegate => (T)m.CreateDelegate(typeof(T));
        static void Hook(MethodInfo method,string before=null,string after=null)
        {
            HarmonyMethod H(string name) => name==null ? null : new HarmonyMethod(M(typeof(ShipBridge),name));
            Hooks.Patch(method, prefix:H(before),postfix:H(after));
        }
        void Awake()
        {
            log=Logger;
            try
            {
                var ship=Chainloader.PluginInfos[SS].Instance.GetType().Assembly;
                var bacon=Chainloader.PluginInfos[BT].Instance.GetType().Assembly;
                if(ship.ManifestModule.ModuleVersionId!=new Guid("9c0c4846-1996-4734-97a0-5b09bd84b6c8") ||
                   bacon.ManifestModule.ModuleVersionId!=new Guid("ed9f1f40-03c8-40b9-b175-4ca3f526ec4c"))
                { Logger.LogWarning("Unsupported ship or map assembly. Original terminal preserved."); return; }

                Session=ship.GetType(NS+"TerminalSession",true);
                Driver=ship.GetType(NS+"TerminalInputDriver",true);
                Machine=ship.GetType(NS+"TerminalInputMachine",true);
                Ui=bacon.GetType("BaconTerminal.StarMapUi",true);
                Moon=bacon.GetType("BaconTerminal.StarMapMoon",true);
                machine=F(Driver,"Machine").GetValue(null);
                getSession=M(Session,"get_Active"); screen=F(Session,"_terminal");
                take=M(Machine,"ExternalAppDetected"); back=M(Machine,"PollExternalApp");
                submit=M(Machine,"ArmPageSubmit"); execute=M(Driver,"Execute");
                start=D<Action<Terminal>>(M(Driver,"LoadStartNode"));
                enabledMap=D<Func<bool>>(M(bacon.GetType("BaconTerminal.StarMap",true),"get_AutoOpen"));
                enabledShip=D<Func<bool>>(M(ship.GetType("Y4NGZCompany.Bootstrap.TerminalBootstrap",true),"get_CustomPresentationEnabled"));
                mapOpen=D<Func<bool>>(M(Ui,"get_IsOpen"));
                makeMap=D<Func<TerminalNode>>(M(bacon.GetType("BaconTerminal.StarMapHooks",true),"MakeStarMapNode"));
                hide=D<Action>(M(Ui,"Hide"));
                quote=D<Func<int,ShipFuelQuote>>(M(ship.GetType(NS+"MoonDataProvider",true),"GetLevelFuelQuote"));
                var api=ship.GetType("Y4NGZCompany.ShipSystems.Layout.ShipSystemsController",true);
                getController=M(api,"get_Instance");
                fuelCost=M(api,"TryGetCatalogueFuelTotal");
                level=F(Moon,"Level");locked=F(Moon,"IsLocked");current=F(Moon,"IsCurrent");
                legend=F(Ui,"_legendText");focus=F(Ui,"_typedFocusIdx");moons=F(Ui,"_moons");
                closeBody=F(Ui,"_closeupBody");briefBody=F(Ui,"_briefingInfoBody");
                sideText=F(Ui.GetNestedType("SideEntry",Flags),"Text");

                Hook(M(ship.GetType(NS+"ExternalTerminalApps",true),"IsAppOpen"),after:nameof(AppOpen));
                Hook(M(Ui,"ShowOnTerminal"),nameof(TakeInput));
                Hook(M(Ui,"ShowMoonBriefing"),nameof(TakeInput));
                Hook(M(Ui,"HideInternal"),after:nameof(Closed));
                Hook(M(Session,"OpenMoons"),nameof(MenuMoons));
                Hook(M(typeof(Terminal),"QuitTerminal"),after:nameof(Closed));
                Hooks.Patch(M(typeof(Terminal),"PressESC"),prefix:new HarmonyMethod(M(typeof(ShipBridge),nameof(EscapeMap))){priority=Priority.First});
                Hooks.Patch(M(typeof(Terminal),"OnSubmit"),prefix:new HarmonyMethod(M(typeof(ShipBridge),nameof(SubmitCommand))){priority=Priority.First});
                Hook(M(Ui,"RefreshHeaderAndTabs"),after:nameof(NewHeader));
                Hook(M(Ui,"RefreshCloseupBox"),after:nameof(NewFocus));
                Hook(M(Ui,"PopulateBriefingPanel"),after:nameof(NewBriefing));
                Hook(M(Ui,"Update"),after:nameof(OnMapFrame));
                Hook(M(Ui,"<RefreshSideList>g__MakeMoonRow|200_0"),after:nameof(MoonPrice));
                ready=true;
                Logger.LogInfo("ShipSystems input, map and fuel bridge ready");
                InstallTranslations();try{InstallFeatures(ship);InstallWall(ship);}catch(Exception ex){log.LogError(ex);}
                GuardHistory(); try { InstallMouse(); } catch(Exception ex){log.LogWarning(ex);}
            }
            catch(Exception e)
            {
                ready=false;
                Logger.LogError("Bridge disabled. "+e);
            }
        }

        static void GuardHistory()
        {
            try
            {
                if(!Chainloader.PluginInfos.TryGetValue("ShaosilGaming.GeneralImprovements",out var gi) || !gi.Instance ||
                    gi.Metadata.Version.ToString()!="1.5.5")return;
                var type=gi.Instance.GetType().Assembly.GetType("GeneralImprovements.Patches.TerminalPatch",true);
                var method=M(type,"Update");
                if(method.IsStatic && method.GetParameters().Length==1 && method.GetParameters()[0].ParameterType==typeof(Terminal))
                    Hook(method,nameof(GeneralKeys));
            }
            catch(Exception e){log.LogWarning("Optional arrow-key isolation: "+e.Message);}
        }
        // GI 1.5.5 handles history and radar shortcuts in this one method. A page selection
        // must never switch the radar or overwrite the input with a previous command.
        static bool GeneralKeys(Terminal __0)
        {
            if(!ready || !__0 || !__0.terminalInUse || !enabledShip())return true;
            if(owner && mapOpen())return false;
            var node=__0.currentNode;
            return node && (node.persistentImage || node.displayTexture!=null);
        }

        static void Warn(Exception e)
        {
            if(warned)return;
            warned=true; log.LogWarning("Terminal integration: "+e.Message);
        }
        static void Run(object command) => execute.Invoke(null,new object[]{command,"CelestiX moons"});
        static void AppOpen(ref bool __result)
        {
            // Preserve InteractiveTerminalAPI (LGU) and OpenLib decisions.
            if(ready && !__result && owner && mapOpen()) __result=true;
        }
        static void TakeInput(Terminal __0)
        {
            if(!ready || !__0 || !__0.terminalInUse || !enabledShip()) return;
            try
            {
                var active=getSession.Invoke(null,null);
                if(active==null || !ReferenceEquals(screen.GetValue(active),__0)) return;
                if(!ReferenceEquals(owner,__0))
                {
                    ClearQuotes();
                    owner=__0;
                }
                Run(take.Invoke(machine,null));
            }
            catch(Exception e){ Warn(e); }
        }
        static bool MenuMoons(object __instance)
        {
            if(!ready || !enabledMap() || !enabledShip()) return true;
            var t=screen.GetValue(__instance) as Terminal;
            if(!t || !t.terminalInUse || !t.screenText) return true;
            try
            {
                // Use the mod's own map node. Never synthesize a route confirmation.
                var node=makeMap();
                if(!node) return true;
                TakeInput(t);
                t.LoadNewNode(node);
                if(!mapOpen()){ReturnInput(t);return true;}
                t.screenText.ActivateInputField();
                t.screenText.Select();
                return false;
            }
            catch(Exception e){Warn(e);ReturnInput(t);return true;}
        }
        static void ReturnInput(Terminal terminal)
        {
            if(!terminal || !terminal.terminalInUse)return;
            if(mapOpen()) hide();
            // Clear the previous route confirmation before exposing a new command.
            start(terminal);
            Run(back.Invoke(machine,new object[]{false,false}));
        }
        static bool EscapeMap(Terminal __instance,InputAction.CallbackContext __0)
        {
            if(!ready || !ReferenceEquals(owner,__instance) || !mapOpen() || !__0.performed) return true;
            try{ReturnInput(__instance);return false;}
            catch(Exception e){Warn(e);return true;}
        }
        static void SubmitCommand(Terminal __instance)
        {
            if(!ready || !ReferenceEquals(owner,__instance) || !mapOpen() || __instance.textAdded<=0 || !__instance.screenText) return;
            string text=__instance.screenText.text;
            if(string.IsNullOrEmpty(text) || __instance.textAdded>text.Length) return;
            string command=text.Substring(text.Length-__instance.textAdded).Trim();
            if(!Policy.IsShipCommand(command)) return;
            try
            {
                ReturnInput(__instance);
                // The normal ShipSystems prefix prepares vanilla input and resolves LGU or the store.
                if(!(bool)submit.Invoke(machine,new object[]{command}))
                    log.LogWarning("ShipSystems did not accept the requested page.");
            }
            catch(Exception e){Warn(e);}
        }
        static void Closed()
        {
            EndForecast();owner=null; ClearQuotes();
        }

        delegate bool CatalogueCost(int index,out float amount);
        static CatalogueCost catalogue;
        static object boundController;
        static readonly Dictionary<int,float> costs=new Dictionary<int,float>();
        static readonly Dictionary<int,string> chips=new Dictionary<int,string>();
        static object selected;
        static string originalLegend, originalDescription, lastLegend, lastDescription;
        static float nextRefresh, available=-1;
        static TMP_Text currentDescription;
        static void ClearQuotes()
        {
            costs.Clear(); chips.Clear();
            boundController=null;catalogue=null;selected=null;currentDescription=null;
            originalLegend=originalDescription=lastLegend=lastDescription=null;
            nextRefresh=0;available=-1;
        }
        static int Index(object moon)
        {
            if(moon==null || (bool)locked.GetValue(moon))return -1;
            var target=level.GetValue(moon) as SelectableLevel;
            var levels=StartOfRound.Instance?.levels;
            if(!target || levels==null) return -1;
            int id=target.levelID;
            if(id>=0 && id<levels.Length && ReferenceEquals(levels[id],target)) return id;
            return Array.IndexOf(levels,target);
        }
        static void MoonPrice(object __0,object __result)
        {
            if(!ready || !owner || __result==null || __0==null)return;
            forecasts[(string)sideText.GetValue(__result)]=Forecast(__0);
            if((bool)current.GetValue(__0))return;
            try
            {
                int id=Index(__0);
                if(id<0) return;
                if(!chips.TryGetValue(id,out string chip))
                {
                    if(catalogue==null)
                    {
                        boundController=getController.Invoke(null,null);
                        if(boundController==null)return;
                        catalogue=(CatalogueCost)fuelCost.CreateDelegate(typeof(CatalogueCost),boundController);
                    }
                    if(!costs.TryGetValue(id,out float cost))
                    {
                        if(!catalogue(id,out cost)) return;
                        costs[id]=cost;
                    }
                    chip=Policy.Chip(cost,available);
                    chips[id]=chip;
                }
                sideText.SetValue(__result,(string)sideText.GetValue(__result)+chip);
                forecasts[(string)sideText.GetValue(__result)]=Forecast(__0);
            }
            catch(Exception e){Warn(e);}
        }
        static void NewHeader(object __instance)
        {
            if(!ready || !owner) return;
            var title=legend.GetValue(__instance) as TMP_Text;
            if(title)originalLegend=title.text;
            lastLegend=null;
            Paint(__instance);
        }
        static void NewFocus(object __instance)
        {
            if(!ready || !owner)return;
            var list=moons.GetValue(__instance) as IList;
            var i=(int)focus.GetValue(__instance);
            selected=list!=null && i>=0 && i<list.Count ? list[i] : null;
            Capture(__instance,selected==null?null:closeBody);
            Paint(__instance);
        }
        static void NewBriefing(object __instance, object __0)
        {
            if(!ready || !owner)return;
            selected=__0;
            var title=legend.GetValue(__instance) as TMP_Text;
            if(title)originalLegend=title.text;
            lastLegend=null;
            Capture(__instance,briefBody);
            Paint(__instance);
        }
        static void Capture(object ui, FieldInfo field)
        {
            currentDescription=field?.GetValue(ui) as TMP_Text;
            originalDescription=currentDescription ? currentDescription.text : null;
            if(currentDescription && selected!=null){
                string line="Погода — "+Forecast(selected);
                var body=System.Text.RegularExpressions.Regex.Replace(originalDescription??"", @"(?im)^.*(?:WEATHER:|Погода —).*(?:\n|$)", "");
                currentDescription.text=originalDescription=line+"\n"+body;
            }
            lastDescription=null;
        }
        static void OnMapFrame(object __instance)
        {
            if(!ready || !owner)return;
            HoverForecast(__instance);
            if(Time.unscaledTime<nextRefresh)return;
            if(!mapOpen() || !owner.terminalInUse) {Closed();return;}
            Paint(__instance);
        }
        static void Paint(object ui)
        {
            try
            {
                nextRefresh=Time.unscaledTime+1f;
                if(!ShipSystemsApi.IsFuelSystemEnabled() || !StartOfRound.Instance)return;
                int index=Index(selected);
                var q=quote(index<0 ? StartOfRound.Instance.currentLevelID : index);
                if(!q.FuelSystemAvailable)return;
                if(available!=q.FuelAvailable)
                {
                    available=q.FuelAvailable; chips.Clear();
                }
                // Costs are obtained only from ShipSystems, including host prices, perks and entry fees.
                var hud=legend.GetValue(ui) as TMP_Text;
                string balance=Policy.Balance(q.FuelAvailable,q.FuelCapacity,ShipSystemsApi.IsBatteryBroken());
                string text=balance+(string.IsNullOrEmpty(originalLegend)?"":"\n"+originalLegend);
                if(hud && lastLegend!=text){hud.text=text;lastLegend=text;}
                if(!currentDescription || index<0 || string.IsNullOrEmpty(originalDescription))return;
                string summary=Policy.Route(q.TotalFuelCost,q.FuelAfterRoute,q.IsAffordable,q.EntryFuelCost,q.ReservedFuel);
                if(lastDescription!=summary)
                {
                    currentDescription.text=summary+"\n"+originalDescription;
                    lastDescription=summary;
                }
            }
            catch(Exception e){Warn(e);}
        }
    }

    public static class Policy
    {
        public static bool IsShipCommand(string input)
        {
            if(string.IsNullOrWhiteSpace(input))return false;
            string word=input.Trim().Split(' ')[0].ToLowerInvariant();
            switch(word)
            {
                case "store":case "buy":case "upgrades":case "lgu":case "lategame":
                case "help":case "storage":case "scan":case "other":case "decor":
                case "sigurd":case "bestiary":case "view":case "switch":case "ping":
                case "transmit":case "emotes":case "emote":case "contract":case "contractlist":return true;
                default:return false;
            }
        }
        static string Num(float n)=>n.ToString("0.#",CultureInfo.InvariantCulture);
        public static string Chip(float cost,float fuel)
        {
            string color=fuel>=0 && cost>fuel+0.001f?"FF8B7D":"74DCC7";
            return " <color=#"+color+">F"+Num(cost)+"</color>";
        }
        public static string Balance(float fuel,float cap,bool broken)
          => (broken?"<color=#FF8B7D>БАТАРЕЯ! </color>":"")+"<color=#74DCC7>F · ТОПЛИВО "+Num(fuel)+"/"+Num(cap)+"</color>";
        public static string Route(float cost,float after,bool affordable,float fee,float reserved)
        {
            string extra=fee>0 ? " (вход "+Num(fee)+")":"";
            string state=affordable ? "остаток "+Num(Math.Max(0,after)) : "не хватает "+Num(Math.Max(0,-after));
            return "<color=#"+(affordable?"74DCC7":"FF8B7D")+">ТОПЛИВО "+Num(cost)+extra+" · "+state+
                (reserved>0?" · резерв "+Num(reserved):"")+"</color>";
        }
    }
}






