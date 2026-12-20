using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Globalization;
using HarmonyLib;
using BepInEx.Bootstrap;
using Y4NGZCompany.ShipSystems.Fuel;

namespace CelestiX.StarMap {
 internal static class RoutePrices {
  const string SS="com.y4ngz.company.shipsystems";
  static Func<bool> only;
  static Func<int,ShipFuelQuote> quote;
  static FieldInfo level,price,discount,locked;
  [ThreadStatic] static object last;
  static readonly Dictionary<int,ShipFuelQuote> current=new Dictionary<int,ShipFuelQuote>();
  static int tick;
  internal static void Install(Harmony h,Assembly bacon,Type ui){
   var source=Chainloader.PluginInfos[SS].Instance.GetType().Assembly;
   var controller=source.GetType("Y4NGZCompany.ShipSystems.Layout.ShipSystemsController",true);
   only=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),AccessTools.Method(controller,"IsFuelOnlyTravelActive"));
   var provider=source.GetType("Y4NGZCompany.ShipSystems.ShipTerminal.MoonDataProvider",true);
   quote=(Func<int,ShipFuelQuote>)Delegate.CreateDelegate(typeof(Func<int,ShipFuelQuote>),AccessTools.Method(provider,"GetLevelFuelQuote"));
   var moon=bacon.GetType("BaconTerminal.StarMapMoon",true);
   level=AccessTools.Field(moon,"Level");price=AccessTools.Field(moon,"Price");
   locked=AccessTools.Field(moon,"IsLocked");discount=AccessTools.Field(moon,"FuelDiscountPct");
   foreach(var name in new[]{"PopulateBriefingPanel","RefreshCloseupBox","RebuildMapLayout","<RefreshSideList>g__MakeMoonRow|200_0"})
    h.Patch(AccessTools.DeclaredMethod(ui,name),transpiler:new HarmonyMethod(typeof(RoutePrices),nameof(MapIL)){priority=Priority.First});
   h.Patch(AccessTools.DeclaredMethod(bacon.GetType("BaconTerminal.ModernPages",true),"MoonsPage"),transpiler:new HarmonyMethod(typeof(RoutePrices),nameof(ListIL)));
   h.Patch(AccessTools.DeclaredMethod(bacon.GetType("BaconTerminal.StarMapHooks",true),"SubmitArrowSelectedMoon"),transpiler:new HarmonyMethod(typeof(RoutePrices),nameof(ArrowIL)));
  }
  static bool Active(){
   try{return StartOfRound.Instance&&only();}catch{return false;}
  }
  static string Litres(SelectableLevel target,bool colored){
   if(!target)return "—";
   try{
    var levels=StartOfRound.Instance.levels;
    int i=target.levelID;
    if(i<0||i>=levels.Length||levels[i]!=target)i=Array.IndexOf(levels,target);
    if(i<0)return "—";
    int frame=UnityEngine.Time.frameCount;
    if(tick!=frame){current.Clear();tick=frame;}
    if(!current.TryGetValue(i,out var q))current.Add(i,q=quote(i));
    if(!q.FuelSystemAvailable)return "—";
    string text=q.TotalFuelCost.ToString("0.#",CultureInfo.InvariantCulture)+" л";
    return colored?"<color=#"+(q.IsAffordable?"74DCC7":"FF8B7D")+">"+text+"</color>":text;
   }catch{return "—";}
  }
  // Alter only display reads. Keep route IDs, original prices, weather, locks and sorting intact.
  static int Cost(object m){
   if(!Active()){last=null;return (int)price.GetValue(m);}
   last=m;return 0;
  }
  static int Discount(object m)=>Active()?0:(int)discount.GetValue(m);
  static string FreeLabel(string original){
   var m=last;last=null;
   if(m==null||!Active())return original;
   return (bool)locked.GetValue(m)?"???":Litres(level.GetValue(m) as SelectableLevel,original.Contains("<color"));
  }
  static string PriceCell(string text,SelectableLevel target)=>Active()?Litres(target,false):text;
  static int ArrowPrice(TerminalNode node)=>Active()&&node.buyRerouteToMoon==-2?0:node.itemCost;
  static MethodInfo Method(string name)=>typeof(RoutePrices).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic);
  static IEnumerable<CodeInstruction> MapIL(IEnumerable<CodeInstruction> instructions){
   foreach(var op in instructions){
    if(op.opcode==OpCodes.Ldfld&&op.operand is FieldInfo f&&(f==price||f==discount)){
     op.opcode=OpCodes.Call;op.operand=Method(f==price?nameof(Cost):nameof(Discount));
    }
    yield return op;
    if(op.opcode==OpCodes.Ldstr&&(op.operand is string s)&&(s=="FREE"||s.Contains("FREE ($0)")))
     yield return new CodeInstruction(OpCodes.Call,Method(nameof(FreeLabel)));
   }
  }
  static IEnumerable<CodeInstruction> ListIL(IEnumerable<CodeInstruction> instructions){
   var code=new List<CodeInstruction>(instructions);
   for(int i=4;i<code.Count;i++){
    if(!(code[i].operand is MethodInfo m)||m.Name!="Value"||m.ReturnType!=typeof(string)||
       !(code[i-1].operand is FieldInfo f)||f.FieldType!=typeof(SelectableLevel)||!code[i-2].IsLdloc()||
       !Equals(code[i-4].operand,"Price"))continue;
    code.InsertRange(i+1,new[]{new CodeInstruction(code[i-2].opcode,code[i-2].operand),
     new CodeInstruction(OpCodes.Ldfld,f),new CodeInstruction(OpCodes.Call,Method(nameof(PriceCell)))});
    break;
   }
   return code;
  }
  static IEnumerable<CodeInstruction> ArrowIL(IEnumerable<CodeInstruction> instructions){
   foreach(var op in instructions){
    if(op.opcode==OpCodes.Ldfld&&op.operand is FieldInfo f&&f.Name=="itemCost"&&f.DeclaringType==typeof(TerminalNode)){
     op.opcode=OpCodes.Call;op.operand=Method(nameof(ArrowPrice));
    }
    yield return op;
   }
  }
 }
}
