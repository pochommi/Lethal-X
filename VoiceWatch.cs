using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using UnityEngine;
using HarmonyLib;
using GameNetcodeStuff;
using Dissonance;

[assembly: AssemblyVersion("1.1.0.0")]

[BepInPlugin("celestix.voicewatch","CelestiX VoiceWatch FIXED","1.1.0")]
[BepInDependency("qwbarch.Mirage",BepInDependency.DependencyFlags.SoftDependency)]
public sealed class VoiceWatch:BaseUnityPlugin {
    private sealed class Listener { public volatile bool Close; }
    private static readonly ConditionalWeakTable<EnemyAI,Listener> Near = new ConditionalWeakTable<EnemyAI,Listener>();
    private readonly Harmony patches=new Harmony("celestix.voicewatch");
    private int attempts;
    private float retry;
    private bool failed;
    private Echoes echoes;
    private bool echoFault;

    void Awake() {
        patches.Patch(AccessTools.Method(typeof(PlayerControllerB),"ShowNameBillboard"),prefix:new HarmonyMethod(typeof(VoiceWatch),nameof(Hide)));
        try { Directory.CreateDirectory(Path.Combine(Paths.GameRootPath,"Mirage","Recording")); }
        catch(Exception ex) { Logger.LogWarning(ex.Message); }
        Application.logMessageReceived+=Watch;
        InvokeRepeating(nameof(CheckCapture),6,4);
    }

    void Start() {
        var mirage=Array.Find(AppDomain.CurrentDomain.GetAssemblies(),a=>a.GetName().Name=="Mirage");
        if(mirage==null) { Logger.LogWarning("Mirage отсутствует. Адаптивный интервал и эхо выключены."); return; }
        try {
            var routine=mirage.GetType("Mirage.Unity.MimicVoice+startVoiceMimicking@53-1",true);
            patches.Patch(AccessTools.Method(routine,"MoveNext"),transpiler:new HarmonyMethod(typeof(VoiceWatch),nameof(Adapt)));
            InvokeRepeating(nameof(CheckDistances),1,0.3f);
            Logger.LogInfo("Mirage: пауза рядом с игроками 3–5 с, на расстоянии по конфигу.");
        } catch(Exception ex) { Logger.LogWarning("Сохранён стандартный интервал Mirage. "+ex.Message); }

        try {
            echoes=new Echoes(mirage);
            InvokeRepeating(nameof(CheckEchoes),1,0.2f);
        } catch(Exception ex) { Logger.LogWarning("Эхо выключено. "+ex.Message); }
    }

    static bool Hide()=>false;

    // Access the scene on the main thread only. Mirage can resume on a worker thread.
    void CheckDistances() {
        var so=StartOfRound.Instance;
        var rm=RoundManager.Instance;
        if(!rm||!so||rm.SpawnedEnemies==null||so.allPlayerScripts==null)return;
        foreach(var enemy in rm.SpawnedEnemies) {
            if(!(enemy is MaskedPlayerEnemy)||!enemy||enemy.isEnemyDead)continue;
            var at=enemy.transform.position;
            bool close=false;
            foreach(var p in so.allPlayerScripts) {
                if(!p||!p.isPlayerControlled||p.isPlayerDead)continue;
                if((p.transform.position-at).sqrMagnitude<=64f){close=true;break;}
            }
            Near.GetOrCreateValue(enemy).Close=close;
        }
    }

    static int Choose(System.Random random,int minimum,int exclusiveMaximum,EnemyAI enemy) {
        return !ReferenceEquals(enemy,null)&&Near.TryGetValue(enemy,out var entry)&&entry.Close
            ? random.Next(3000,5001) : random.Next(minimum,exclusiveMaximum);
    }

    // Replace only the masked branch's Random.Next. No changes to recordings, speaker ID or netcode.
    static IEnumerable<CodeInstruction> Adapt(IEnumerable<CodeInstruction> instructions,MethodBase original) {
        var code=new List<CodeInstruction>(instructions);
        const BindingFlags all=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var owner=original.DeclaringType.GetField("this",all);
        var enemy=owner.FieldType.GetField("enemyAI",all);
        var random=typeof(System.Random).GetMethod("Next",new[]{typeof(int),typeof(int)});
        int found=0;
        for(int i=3;i<code.Count;i++) {
            if(!code[i].Calls(random)||(code[i-3].operand as FieldInfo)?.Name!="maximumDelayMasked@")continue;
            code[i].opcode=OpCodes.Ldarg_0;
            code[i].operand=null;
            code.InsertRange(i+1,new[]{new CodeInstruction(OpCodes.Ldfld,owner),new CodeInstruction(OpCodes.Ldfld,enemy),
                new CodeInstruction(OpCodes.Call,typeof(VoiceWatch).GetMethod(nameof(Choose),BindingFlags.Static|BindingFlags.NonPublic))});
            found++;
        }
        if(found!=1)throw new InvalidOperationException("Неизвестный формат Mirage.");
        return code;
    }

    void CheckEchoes() {
        try { echoes.Tick(); echoFault=false; }
        catch(Exception ex) {
            if(!echoFault) Logger.LogWarning("Эхо приостановлено. "+ex.Message);
            echoFault=true;
            echoes.Stop();
        }
    }

    void Watch(string msg,string trace,LogType type) {
        if(msg!=null&&(msg.Contains("Failed to start microphone capture")||msg.Contains("Starting microphone failed")))failed=true;
    }

    void CheckCapture() {
        if(!failed||Time.realtimeSinceStartup<retry||!StartOfRound.Instance)return;
        var comms=FindObjectOfType<DissonanceComms>();
        if(!comms||!comms.isActiveAndEnabled||comms.IsMuted||comms.MicrophoneCapture==null)return;
        if(comms.MicrophoneCapture.IsRecording) {
            failed=false; attempts=0; Logger.LogInfo("Микрофон Dissonance снова доступен."); return;
        }
        // Retain the selected device and mute state even after a hardware disconnect.
        attempts++;
        retry=Time.realtimeSinceStartup+Math.Min(120,10*attempts);
        if(attempts==3)Logger.LogWarning("Проверьте выбранный микрофон и доступ Windows. Повторные попытки продолжатся.");
        comms.ResetMicrophoneCapture();
    }

    void OnDestroy() {
        Application.logMessageReceived-=Watch;
        echoes?.Stop();
        patches.UnpatchSelf();
    }
}
