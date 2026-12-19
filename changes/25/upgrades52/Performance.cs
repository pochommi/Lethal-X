using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using Time=UnityEngine.Time;

namespace CelestiX.LGU {
    [BepInPlugin("celestix.lgu","Lategame Upgrades FIXED","1.0.0")]
    [BepInDependency("com.malco.lethalcompany.moreshipupgrades",BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Performance:BaseUnityPlugin {
        const string Target="com.malco.lethalcompany.moreshipupgrades";
        const string Version="35df8336-7386-4f34-beed-c3a0b3fea6f2";
        readonly Harmony harmony=new Harmony("celestix.lgu");
        static readonly ConditionalWeakTable<Component,GpsState> GPS=new ConditionalWeakTable<Component,GpsState>();
        static readonly ConditionalWeakTable<Component,TimerState> Timers=new ConditionalWeakTable<Component,TimerState>();
        static readonly string[] ChargeTips=new string[300];
        static int gpsSkips,timerSkips,chargeHits,calls;
        static long peakTicks;
        static string peakMethod;
        sealed class GpsState {
            public Vector3 Position;
            public int Minute;
            public float Until;
        }
        sealed class TimerState {
            public int Minute=int.MinValue;
            public int Second;
        }

        void Awake() {
            if(!Chainloader.PluginInfos.TryGetValue(Target,out var entry)||!entry.Instance)return;
            var target=entry.Instance.GetType().Assembly;
            if(target.ManifestModule.ModuleVersionId.ToString()!=Version) {
                Logger.LogWarning("LXLGU версия LGU не поддерживается, оптимизации пропущены.");
                return;
            }
            Install(target,"UpgradeComponents.OneTimeUpgrades.Items.WalkieGPS","Update",nameof(Gps));
            Install(target,"UpgradeComponents.Items.Contracts.BombDefusal.BombDefusalScript","Update",null,null,nameof(OptimizeBomb));
            Install(target,"UpgradeComponents.Items.RadarBooster.ChargingStationManager","Update",null,null,nameof(OptimizeCharging));
            bool stats=Config.Bind("Diagnostics","ReportCounters",true,"Раз в минуту писать в журнал счётчики работы интерфейса LGU при наличии данных.").Value;
            if(!stats)return;
            Install(target,"UI.Application.UpgradeStoreApplication","BuildUpgradePage",nameof(Begin),nameof(End));
            Install(target,"Managers.ContractManager","RandomLevel",nameof(Begin),nameof(End));
            foreach(string scan in new[]{"ExecuteScanHivesCommand","ExecuteScanScrapCommand","ExecuteScanPlayerCommand","ExecuteScanEnemiesCommand","ExecuteScanDoorsCommand"})
                Install(target,"Misc.CommandParser",scan,nameof(Begin),nameof(End));
            InvokeRepeating(nameof(Report),60f,60f);
        }

        void Install(Assembly target,string type,string method,string prefix=null,string postfix=null,string transpiler=null) {
            try {
                var m=AccessTools.DeclaredMethod(target.GetType("MoreShipUpgrades."+type,true),method);
                harmony.Patch(m,prefix:H(prefix),postfix:H(postfix),transpiler:H(transpiler));
            } catch(Exception e) { Logger.LogWarning("LXLGU "+method+" оставлен в исходном виде. "+e.Message); }
        }
        static HarmonyMethod H(string method)=>method==null?null:new HarmonyMethod(typeof(Performance),method);

        // These are all the data used by the original read-only GPS view. Motion updates at full frame rate.
        static bool Gps(Component __instance,bool ___walkieUIActive) {
            var state=GPS.GetOrCreateValue(__instance);
            if(!___walkieUIActive) {state.Until=0;return false;}
            var game=GameNetworkManager.Instance;
            var clock=TimeOfDay.Instance;
            if(!game||!game.localPlayerController||!clock)return false;
            var pos=game.localPlayerController.transform.position;
            int minute=(int)(clock.normalizedTimeOfDay*(60f*clock.numberOfHours));
            float now=Time.unscaledTime;
            if(state.Until>now&&state.Minute==minute&&state.Position.Equals(pos)) {gpsSkips++;return false;}
            state.Until=now+1;
            state.Minute=minute;
            state.Position=pos;
            return true;
        }

        static bool Refresh(Component self,int min,int sec) {
            var state=Timers.GetOrCreateValue(self);
            if(state.Minute==min&&state.Second==sec){timerSkips++;return false;}
            state.Minute=min;state.Second=sec;
            return true;
        }

        // Skip string building only. Keep the decrement, the detonation test and damage on every frame.
        static IEnumerable<CodeInstruction> OptimizeBomb(IEnumerable<CodeInstruction> instructions,ILGenerator generator) {
            var il=instructions.ToList();
            int a=il.FindIndex(i=>i.opcode==OpCodes.Stloc_1);
            int b=il.FindIndex(i=>(i.operand as MethodInfo)?.Name=="set_text");
            if(a<0||b<=a||b+3>=il.Count||il[a+1].opcode!=OpCodes.Ldloc_1||il[b+2].opcode!=OpCodes.Ldarg_0||
                (il[b+3].operand as FieldInfo)?.Name!="BombTimer"||il[a+1].labels.Count!=0)
                throw new InvalidOperationException("Неизвестный формат таймера.");
            var skip=generator.DefineLabel();
            il[b+2].labels.Add(skip);
            il.InsertRange(a+1,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldloc_0),new CodeInstruction(OpCodes.Ldloc_1),
                new CodeInstruction(OpCodes.Call,typeof(Performance).GetMethod(nameof(Refresh),BindingFlags.Static|BindingFlags.NonPublic)),
                new CodeInstruction(OpCodes.Brfalse,skip)
            });
            return il;
        }

        static string Charging(string format,int seconds) {
            if((uint)seconds>=(uint)ChargeTips.Length)return string.Format(format,seconds);
            if(ChargeTips[seconds]!=null){chargeHits++;return ChargeTips[seconds];}
            return ChargeTips[seconds]=string.Format(format,seconds);
        }

        static IEnumerable<CodeInstruction> OptimizeCharging(IEnumerable<CodeInstruction> instructions) {
            var il=instructions.ToList();
            int first=il.FindIndex(i=>i.opcode==OpCodes.Ldstr&&i.operand as string=="On cooldown... [{0}s]");
            int fmt=il.FindIndex(i=>(i.operand as MethodInfo)?.Name=="Format");
            if(first<0||fmt<=first||il[fmt-1].opcode!=OpCodes.Box||il[fmt-1].operand as Type!=typeof(int))
                throw new InvalidOperationException("Неизвестный формат зарядки.");
            il[first].operand="Перезарядка [{0} с]";
            il[fmt-1].opcode=OpCodes.Nop;il[fmt-1].operand=null;
            il[fmt].operand=typeof(Performance).GetMethod(nameof(Charging),BindingFlags.Static|BindingFlags.NonPublic);
            return il;
        }

        static void Begin(out long __state)=>__state=Stopwatch.GetTimestamp();
        static void End(long __state,MethodBase __originalMethod) {
            if(__state==0)return;
            long elapsed=Stopwatch.GetTimestamp()-__state;
            calls++;
            if(elapsed>peakTicks) { peakMethod=__originalMethod.Name; peakTicks=elapsed; }
        }
        void Report() {
            if(calls+gpsSkips+timerSkips+chargeHits==0)return;
            Logger.LogInfo($"LXLGUPROF gpsSame={gpsSkips} timerSame={timerSkips} chargeCached={chargeHits} calls={calls} peak={peakMethod??"-"} ms={peakTicks*1000d/Stopwatch.Frequency:F2}");
            gpsSkips=timerSkips=chargeHits=calls=0;
            peakTicks=0; peakMethod=null;
        }
        void OnDestroy() {
            Report();
            harmony.UnpatchSelf();
        }
    }
}
