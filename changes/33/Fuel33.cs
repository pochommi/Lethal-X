using System;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Object=UnityEngine.Object;

public sealed partial class Gameplay {
 static void InstallFuel33()=>Fuel33.Install();
 static class Fuel33 {
  const string NS="Y4NGZCompany.ShipSystems.";
  const string Channel="celestix.fuel.pose.1";
  static Type chute;
  static FieldInfo active,cost,available;
  static MethodInfo configure,quote,find,adopt,create;
  static Func<bool> placing,fuelOnly;
  static PropertyInfo enabled,opened,balance,capacity;
  static StartOfRound round;
  static NetworkManager net;
  static CustomMessagingManager wire;
  static Vector3 local;
  static Quaternion facing;
  static float retry,absent,sendAt,probeAt;
  static int count=-1;
  static Component proxy;
  static bool valid,failed,noted,routeWarning;
  internal static void Install(){
   var owner=AccessTools.TypeByName(NS+"Layout.ShipSystemsController");
   if(owner==null)return;
   var a=owner.Assembly;
   try{
    fuelOnly=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),AccessTools.Method(owner,"IsFuelOnlyTravelActive"));
    quote=AccessTools.Method(owner,"GetServerRouteQuote");
    var singleton=AccessTools.PropertyGetter(owner,"Instance");
    getOwner=(Func<object>)Delegate.CreateDelegate(typeof(Func<object>),singleton);
    cost=AccessTools.Field(quote.ReturnType,"TotalFuelCost");
    available=AccessTools.Field(quote.ReturnType,"FuelSystemAvailable");
    h.Patch(AccessTools.DeclaredMethod(typeof(Terminal),"TextPostProcess"),postfix:new HarmonyMethod(typeof(Fuel33),nameof(RouteLabel)){priority=Priority.Last});
   }catch(Exception e){log.LogWarning("LXFUEL route label "+e);}
   try{
    var reg=a.GetType(NS+"Fuel.FuelChuteFurnitureRegistry",true);
    chute=a.GetType(NS+"Fuel.FuelChuteController",true);
    active=AccessTools.Field(owner,"_fuelChute");
    enabled=AccessTools.Property(owner,"FuelSystemEnabled");
    opened=AccessTools.Property(owner,"FuelChuteOpen");
    balance=AccessTools.Property(owner,"Fuel");
    capacity=AccessTools.Property(owner,"FuelCapacity");
    configure=AccessTools.Method(chute,"Configure");
    create=AccessTools.Method(a.GetType(NS+"Fuel.FuelChuteControllerFactory",true),"Create");
    placing=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),AccessTools.Method(reg,"IsLocallyPlacing"));
    find=AccessTools.Method(reg,"TryFindSpawnedReplica");
    adopt=AccessTools.Method(owner,"AdoptReplicatedFuelChute");
    h.Patch(AccessTools.DeclaredMethod(owner,"EnsureWorldSystems"),postfix:new HarmonyMethod(typeof(Fuel33),nameof(Tick)));
    log.LogInfo("LXFUEL host pose sync enabled");
   }catch(Exception e){log.LogWarning("LXFUEL install "+e);}
  }
  static Func<object> getOwner;
  static readonly Regex Money=new Regex(@"(?:[$＄]\s*[0-9]+(?:[.,]\d+)*|[0-9]+(?:[.,]\d+)*\s*(?:[$＄]|credits?\b|кредит(?:а|ов)?\b))",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  // Restrict changes to individual route prompts, never the shop, unlockables or purchases.
  static void RouteLabel(TerminalNode __1,ref string __result){
   if(!__1||string.IsNullOrEmpty(__result)||routeWarning)return;
   int id=__1.buyRerouteToMoon;
   if(id==-2&&__1.terminalOptions!=null)
    foreach(var opt in __1.terminalOptions)if(opt!=null&&opt.result&&opt.result.buyRerouteToMoon>=0){id=opt.result.buyRerouteToMoon;break;}
   if(id<0||!Money.IsMatch(__result))return;
   try{
    if(!fuelOnly())return;
    var c=getOwner();if(c==null)return;
    var q=quote.Invoke(c,new object[]{id});
    if(!(bool)available.GetValue(q))return;
    string label=((float)cost.GetValue(q)).ToString("0.##")+" л";
    __result=Money.Replace(__result,label,1);
   }catch(Exception ex){routeWarning=true;log.LogWarning("LXFUEL prompt "+ex.Message);}
  }
  static void Reset(StartOfRound s,NetworkManager n,CustomMessagingManager w){
   if(wire!=null)try{wire.UnregisterNamedMessageHandler(Channel);}catch(ObjectDisposedException){}
   if(proxy){proxy.gameObject.SetActive(false);Object.Destroy(proxy.gameObject);}
   round=s;net=n;wire=w;valid=failed=noted=false;
   retry=absent=sendAt=probeAt=0;count=-1;proxy=null;
   wire.RegisterNamedMessageHandler(Channel,Receive);
  }
  static void Receive(ulong sender,FastBufferReader reader){
   if(!net||net.IsServer||sender!=NetworkManager.ServerClientId||reader.Length!=28)return;
   reader.ReadValueSafe(out Vector3 p);
   reader.ReadValueSafe(out Quaternion q);
   float norm=Quaternion.Dot(q,q);
   if(!(p.sqrMagnitude<10000f&&norm>.99f&&norm<1.01f))return;
   local=p;facing=q.normalized;valid=true;
  }
  // The only authority is the spawned host object, including ships with a modified layout.
  static void Broadcast(Component obj,Transform ship,float now){
   if(!obj||placing())return;
   var parent=obj.GetComponent<AutoParentToShip>();
   if(parent&&parent.disableObject)return;
   var inverse=Quaternion.Inverse(ship.rotation);
   var pos=inverse*(obj.transform.position-ship.position);
   var rot=inverse*obj.transform.rotation;
   if(!(pos.sqrMagnitude<10000f))return;
   var ids=net.ConnectedClientsIds;
   if(ids.Count<2){count=ids.Count;return;}
   if(valid&&now<sendAt&&count==ids.Count&&(local-pos).sqrMagnitude<.000004f&&Mathf.Abs(Quaternion.Dot(facing,rot))>.999999f)return;
   using(var writer=new FastBufferWriter(32,Allocator.Temp)){
    writer.WriteValueSafe(pos);writer.WriteValueSafe(rot);
    foreach(ulong id in ids)if(id!=NetworkManager.ServerClientId)wire.SendNamedMessage(Channel,id,writer,NetworkDelivery.ReliableSequenced);
   }
   local=pos;facing=rot;valid=true;count=ids.Count;sendAt=now+3f;
   if(!noted){noted=true;log.LogInfo("LXFUEL authoritative local position "+pos);}
  }
  static void Apply(Component obj,Transform ship){
   if(!obj||placing())return;
   var parent=obj.GetComponent<AutoParentToShip>();
   if(parent){
    if(parent.disableObject)return;
    // MoveToOffset runs on every LateUpdate. Correct the inputs, not just the transient transform.
    if((parent.positionOffset-local).sqrMagnitude>.000001f||Mathf.Abs(Quaternion.Dot(Quaternion.Euler(parent.rotationOffset),facing))<.999999f){
     parent.overrideOffset=true;
     parent.positionOffset=local;
     parent.rotationOffset=facing.eulerAngles;
     parent.MoveToOffset();
    }
   }else{
    obj.transform.SetPositionAndRotation(ship.position+ship.rotation*local,ship.rotation*facing);
   }
   if(!noted){noted=true;log.LogInfo("LXFUEL received local position "+local);}
  }
  static void Tick(object __instance){
   var s=StartOfRound.Instance;var n=NetworkManager.Singleton;
   if(!s||!n||!n.IsListening||(!n.IsServer&&!n.IsConnectedClient)||!s.elevatorTransform||s.suckingFurnitureOutOfShip)return;
   var w=n.CustomMessagingManager;if(w==null)return;
   var now=Time.unscaledTime;
   if(now<retry)return;
   try{
    if(s!=round||n!=net||w!=wire)Reset(s,n,w);
    if(!(bool)enabled.GetValue(__instance))return;
    var obj=(Component)active.GetValue(__instance);
    var ship=s.elevatorTransform;
    if(n.IsServer){Broadcast(obj,ship,now);return;}
    if(!valid)return;
    if(obj&&obj!=proxy){
     if(proxy){proxy.gameObject.SetActive(false);Object.Destroy(proxy.gameObject);proxy=null;}
     absent=0;
    }else if(!proxy){
     if(absent==0){absent=now;return;}
     if(now-absent<5f)return;
     var go=(GameObject)create.Invoke(null,null);
     try{
      go.transform.SetParent(ship,false);
      proxy=go.GetComponent(chute);
      Apply(proxy,ship);
      configure.Invoke(proxy,new object[]{__instance,opened.GetValue(__instance),(float)balance.GetValue(__instance)/Mathf.Max(1,(float)capacity.GetValue(__instance))});
      active.SetValue(__instance,proxy);obj=proxy;
      log.LogInfo("LXFUEL client fallback at host pose");
     }catch{Object.Destroy(go);proxy=null;throw;}
    }else if(now>=probeAt){
     probeAt=now+1f;
     object[] args={null,null};
     if((bool)find.Invoke(null,args)){
      proxy.gameObject.SetActive(false);Object.Destroy(proxy.gameObject);
      proxy=null;active.SetValue(__instance,null);absent=0;
      adopt.Invoke(__instance,null);obj=(Component)active.GetValue(__instance);
     }
    }
    Apply(obj,ship);
   }catch(Exception ex){
    retry=now+5;
    if(!failed){failed=true;log.LogWarning("LXFUEL retrying "+ex);}
   }
  }
 }
}
