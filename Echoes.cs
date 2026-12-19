using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Object=UnityEngine.Object;

// Personal hallucinations. Only an allow/deny bit and sender ID cross the network.
// Do not use any microphone or file API here. A sample is taken after Dissonance playback.
internal sealed class Echoes {
    const string Consent="celestix.echo.permission.v1";
    readonly MethodInfo settings;
    readonly PropertyInfo record,mute;
    readonly Dictionary<ulong,float> permitted=new Dictionary<ulong,float>();
    readonly List<Sample> samples=new List<Sample>();
    NetworkManager network;
    CustomMessagingManager messages;
    float nextAdvertise,nextEcho;
    bool lastConsent;
    AudioSource playback;
    Sample current;

    sealed class Sample {
        public PlayerControllerB Player;
        public ulong Id;
        public AudioSource Remote;
        public VoiceEchoTap Tap;
        public float Since;
    }

    public Echoes(Assembly mirage) {
        settings=mirage.GetType("Mirage.Domain.Setting",true).GetMethod("getSettings",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
        record=settings.ReturnType.GetProperty("allowRecordVoice");
        mute=settings.ReturnType.GetProperty("muteVoiceMimic");
        if(record==null||mute==null)throw new MissingMemberException("Mirage.Settings");
    }

    void Publish(ulong id,bool allow) {
        using(var writer=new FastBufferWriter(16,Allocator.Temp)) {
            writer.WriteValueSafe(id);
            writer.WriteValueSafe(allow);
            if(network.IsServer) {
                foreach(var target in network.ConnectedClientsIds)
                    if(target!=NetworkManager.ServerClientId&&target!=id)messages.SendNamedMessage(Consent,target,writer);
            } else messages.SendNamedMessage(Consent,NetworkManager.ServerClientId,writer);
        }
    }

    void OnPermission(ulong sender,FastBufferReader reader) {
        if(reader.Length!=9||!network||!network.IsListening)return;
        if(!network.IsServer&&sender!=NetworkManager.ServerClientId)return;
        reader.ReadValueSafe(out ulong id);
        reader.ReadValueSafe(out bool allow);
        if(network.IsServer) {
            if(id!=sender||!network.ConnectedClients.ContainsKey(sender))return;
            Publish(sender,allow);
        }
        if(allow)permitted[id]=Time.realtimeSinceStartup+22;
        else permitted.Remove(id);
    }

    static bool Audible(PlayerControllerB player) {
        var voice=player.voicePlayerState;
        var source=player.currentVoiceChatAudioSource;
        return voice!=null&&voice.IsConnected&&!voice.IsLocalPlayer&&!voice.IsLocallyMuted&&voice.Volume>0f
            &&source&&source.isActiveAndEnabled&&!source.mute&&source.volume>0.001f;
    }

    void Remove(int i) {
        var s=samples[i];
        if(s==current)EndPlayback();
        if(s.Tap) { s.Tap.Accepting=false; Object.Destroy(s.Tap); }
        samples.RemoveAt(i);
    }

    void EndPlayback() {
        current=null;
        if(!playback)return;
        playback.Stop();
        if(playback.clip)Object.Destroy(playback.clip);
        Object.Destroy(playback.gameObject);
        playback=null;
    }

    void ResetAudio() {
        EndPlayback();
        for(int i=samples.Count-1;i>=0;i--)Remove(i);
        nextEcho=0;
    }

    public void Stop() {
        messages?.UnregisterNamedMessageHandler(Consent);
        messages=null;
        network=null;
        nextAdvertise=0;
        permitted.Clear();
        ResetAudio();
    }

    public void Tick() {
        var net=NetworkManager.Singleton;
        var round=StartOfRound.Instance;
        var game=GameNetworkManager.Instance;
        if(!net||!net.IsListening||!net.IsConnectedClient||!game||!round||!game.localPlayerController||net.CustomMessagingManager==null) {
            if(messages!=null)Stop();
            return;
        }
        if(network!=net||messages!=net.CustomMessagingManager) {
            Stop();
            network=net;
            messages=net.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(Consent,OnPermission);
        }

        float now=Time.realtimeSinceStartup;
        var state=settings.Invoke(null,null);
        bool allow=(bool)record.GetValue(state,null);
        if(now>=nextAdvertise||lastConsent!=allow) {
            lastConsent=allow;
            nextAdvertise=now+9;
            Publish(network.LocalClientId,allow);
        }

        var self=game.localPlayerController;
        if((bool)mute.GetValue(state,null)||!round.shipHasLanded||round.inShipPhase||self.isPlayerDead||!self.isPlayerControlled) {
            ResetAudio();
            return;
        }

        if(current!=null&&(!playback||!playback.isPlaying||!self.isInsideFactory)) EndPlayback();
        for(int i=samples.Count-1;i>=0;i--) {
            var s=samples[i];
            if(!s.Tap||!s.Player||s.Player.actualClientId!=s.Id||!permitted.TryGetValue(s.Id,out var expiry)||expiry<=now
                ||s.Player.currentVoiceChatAudioSource!=s.Remote||!Audible(s.Player)||now-s.Since>150) {
                Remove(i);
                continue;
            }
            // Only a nearby voice already being heard. Don't sample through a muted or distant source.
            s.Tap.Accepting=!s.Player.isPlayerDead&&(s.Player.transform.position-self.transform.position).sqrMagnitude<100;
        }
        foreach(var player in round.allPlayerScripts) {
            if(samples.Count>=4)break;
            if(!player||player==self||!player.isPlayerControlled||player.isPlayerDead||!Audible(player))continue;
            if(!permitted.TryGetValue(player.actualClientId,out var expiry)||expiry<=now)continue;
            var remote=player.currentVoiceChatAudioSource;
            if(remote.GetComponent<VoiceEchoTap>())continue;
            var tap=remote.gameObject.AddComponent<VoiceEchoTap>();
            tap.Prepare(AudioSettings.outputSampleRate);
            samples.Add(new Sample{Player=player,Id=player.actualClientId,Remote=remote,Tap=tap,Since=now});
        }

        if(!self.isInsideFactory){nextEcho=0;return;}
        if(nextEcho==0)nextEcho=now+UnityEngine.Random.Range(35f,75f);
        if(now<nextEcho||current!=null||samples.Count==0)return;
        nextEcho=now+3;
        int offset=UnityEngine.Random.Range(0,samples.Count);
        for(int i=0;i<samples.Count;i++) {
            var sample=samples[(i+offset)%samples.Count];
            if(!sample.Tap.Ready||sample.Player.voicePlayerState.IsSpeaking||now-sample.Since<10)continue;
            Play(self,sample);
            nextEcho=now+UnityEngine.Random.Range(60f,130f);
            break;
        }
    }

    void Play(PlayerControllerB self,Sample sample) {
        var anchor=new GameObject("CelestiX • Эхо");
        var direction=Quaternion.Euler(0,UnityEngine.Random.Range(-75f,75f),0)*(-self.transform.forward);
        anchor.transform.position=self.transform.position+Vector3.up*1.5f+direction*UnityEngine.Random.Range(3f,7f);
        playback=anchor.AddComponent<AudioSource>();
        playback.spatialBlend=1;
        playback.dopplerLevel=0;
        playback.minDistance=2;
        playback.maxDistance=12;
        playback.rolloffMode=AudioRolloffMode.Linear;
        playback.volume=Mathf.Clamp01(0.7f*sample.Remote.volume);
        playback.outputAudioMixerGroup=sample.Remote.outputAudioMixerGroup;
        playback.clip=sample.Tap.Take();
        current=sample;
        playback.Play();
    }
}

public sealed class VoiceEchoTap:MonoBehaviour {
    public volatile bool Accepting;
    public volatile bool Ready;
    float[] buffer;
    int frequency,written,quiet,step;

    public void Prepare(int rate) {
        step=Math.Max(1,rate/16000);
        frequency=rate/step;
        buffer=new float[frequency*5/2];
    }

    // Unity audio thread. No allocation, locks, Unity calls or modifications to the original audio.
    void OnAudioFilterRead(float[] data,int channels) {
        if(Ready||buffer==null||channels<1)return;
        if(!Accepting) { written=quiet=0; return; }
        for(int i=0;i<data.Length;i+=channels*step) {
            float value=data[i];
            if(value<0.003f&&value>-0.003f) {
                if(written==0)continue;
                quiet++;
            } else quiet=0;
            buffer[written++]=value;
            if(written>=buffer.Length||quiet>frequency/4) {
                if(written-quiet>=frequency/2){Ready=true;return;}
                written=quiet=0;
            }
        }
    }

    // Ready publishes a completed sample to the main thread. Take releases it for re-use.
    public AudioClip Take() {
        int count=written;
        var data=new float[count];
        Array.Copy(buffer,data,count);
        int ramp=frequency/40;
        for(int i=0;i<ramp;i++) {
            data[i]*=i/(float)ramp;
            data[count-1-i]*=i/(float)ramp;
        }
        var result=AudioClip.Create("Эхо",count,1,frequency,false);
        result.SetData(data,0);
        written=quiet=0;
        Ready=false;
        return result;
    }
}
