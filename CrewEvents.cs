using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using LethalNetworkAPI;
using UnityEngine;
using UnityEngine.AI;

namespace LethalIntelligence.Patches
{
    // One observer per round. No per-mimic subscriptions or frame-by-frame object searches.
    [HarmonyPatch(typeof(StartOfRound))]
    internal sealed class CrewEvents : MonoBehaviour
    {
        internal static CrewEvents Current;
        internal PlayerControllerB LeverUser;
        internal EnemyAI Watched;
        private sealed class Life
        {
            public bool Inside;
            public readonly CrewDeath Death=new();
            public Vector3 Position, Ground;
            public bool HasGround;
            public GrabbableObject Item;
            public EnemyAI Camera;
        }

        private readonly Dictionary<PlayerControllerB,Life> lives=new();
        private readonly System.Random random=new();
        private static LNetworkMessage<string> swaps;
        private StartMatchLever lever;
        private GameObject prefab;
        private float nextScan, nextSwap;
        private readonly CrewRound status=new();
        private MethodInfo refreshCams;
        private static readonly FieldInfo screenOn=AccessTools.Field(typeof(ManualCameraRenderer),"isScreenOn");
        private NavMeshPath swapPath;

        [HarmonyPostfix, HarmonyPatch("Start")]
        private static void Install(StartOfRound __instance)
        {
            if (!Plugin.enableMaskedFeatures || __instance.GetComponent<CrewEvents>()) return;
            Current=__instance.gameObject.AddComponent<CrewEvents>();
            swaps ??= LNetworkMessage<string>.Connect("celestix.crew.swap.1",null,SwapLocal,null);
        }

        private void OnDestroy()
        {
            if (Current==this) Current=null;
            lives.Clear();
        }

        private void Update()
        {
            if (Time.time<nextScan) return;
            nextScan=Time.time+.2f;
            var round=StartOfRound.Instance;
            bool landed=round && round.shipHasLanded && !round.shipIsLeaving && RoundManager.Instance;
            var step=status.Step(landed,round ? round.randomMapSeed : 0);
            if (step==RoundStep.End || step==RoundStep.Begin)
            {
                lives.Clear();
                Watched=null;
                LeverUser=null;
                lever=null;
            }
            if (!landed) return;
            if (step==RoundStep.Begin)
            {
                lever=FindObjectOfType<StartMatchLever>();
                nextSwap=Time.time+random.Next(65,145);
                var cams=AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
                refreshCams=cams?.GetMethod("MarkTargetDirtyUntilRenderForAllBodyCams",
                    BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
            }
            bool shipObserver=false;
            var map=round.mapScreen;
            LeverUser=null;
            foreach (var player in round.allPlayerScripts)
            {
                if (!player) continue;
                if (!lives.TryGetValue(player,out var life))
                {
                    if (!player.isPlayerControlled && !player.isPlayerDead) continue;
                    lives[player]=life=new Life();
                }
                if (life.Camera != player.redirectToEnemy)
                {
                    life.Camera=player.redirectToEnemy;
                    if (refreshCams!=null)
                    {
                        try { refreshCams.Invoke(null,null); }
                        catch (Exception ex) { refreshCams=null; Plugin.mls.LogWarning("Camera refresh: "+ex.Message); }
                    }
                }
                if (!round.IsServer) continue;
                if (player.isPlayerDead)
                {
                    if (!life.Death.Converted) CheckDeath(player,life);
                    continue;
                }
                if (!player.isPlayerControlled) continue;
                if (life.Death.Deadline!=0 || life.Inside!=player.isInsideFactory) life.HasGround=false;
                life.Death.Alive();
                life.Position=player.transform.position;
                life.Inside=player.isInsideFactory;
                life.Item=player.currentlyHeldObjectServer;
                if (life.Inside && !player.isFallingNoJump && !player.isFallingFromJump && !player.isJumping)
                {
                    life.Ground=life.Position;
                    life.HasGround=true;
                }
                if (player.isInHangarShipRoom)
                {
                    if (!player.gameplayCamera) continue;
                    var eye=player.gameplayCamera.transform;
                    if (map && map.mesh)
                    {
                        var screen=map.mesh.bounds.center-eye.position;
                        if (screen.sqrMagnitude<49 && Vector3.Dot(eye.forward,screen.normalized)>.42f)
                            shipObserver=true;
                    }
                    else shipObserver=true;
                    if (!lever || !lever.triggerScript) continue;
                    var dir=lever.triggerScript.transform.position-eye.position;
                    if (dir.sqrMagnitude<5.76f && (lever.triggerScript.isBeingHeldByPlayer ||
                        Vector3.Dot(eye.forward,dir.normalized)>.89f))
                        LeverUser=player;
                }
            }
            Watched=shipObserver && map && map.targetedPlayer && map.targetedPlayer.isPlayerDead &&
                (screenOn==null || (bool)screenOn.GetValue(map))
                ? map.targetedPlayer.redirectToEnemy : null;
            if (round.IsServer && !status.Issued && Time.time>=nextSwap)
            {
                nextSwap=Time.time+random.Next(20,40);
                if (random.Next(100)<38) TrySwap(round);
            }
        }

        private bool Witnessed(PlayerControllerB player, Life life)
        {
            var point=life.Position+Vector3.up;
            foreach(var other in StartOfRound.Instance.allPlayerScripts)
            {
                if (!other || other==player || !other.isPlayerControlled || other.isPlayerDead ||
                    other.isInsideFactory!=life.Inside || !other.gameplayCamera) continue;
                var eye=other.gameplayCamera.transform;
                var line=point-eye.position;
                if (line.sqrMagnitude<900 && Vector3.Dot(eye.forward,line.normalized)>.45f &&
                    !Physics.Linecast(eye.position,point,StartOfRound.Instance.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore))
                    return true;
            }
            return false;
        }

        private void CheckDeath(PlayerControllerB player, Life life)
        {
            var body=player.deadBody;
            bool first=life.Death.Deadline==0;
            bool busy=player.inAnimationWithEnemy || (body && (body.isInShip || body.attachedTo || body.parentedToShip ||
                (body.grabBodyObject && body.grabBodyObject.isHeld)));
            if (!life.Death.Due(Time.time, StartOfRound.Instance.IsServer,
                player.redirectToEnemy || (body && body.deactivated), busy,
                player.inAnimationWithEnemy is MaskedPlayerEnemy,first && life.Inside && !Witnessed(player,life),
                first ? random.Next(90,141) : 0)) return;
            var point=body ? body.transform.position : life.Position;
            if (!NavMesh.SamplePosition(point,out var hit,3,NavMesh.AllAreas) &&
                !NavMesh.SamplePosition(life.HasGround?life.Ground:life.Position,out hit,6,NavMesh.AllAreas)) return;
            var item=life.Item;
            bool near=CrewRound.CanInherit(item && item.IsSpawned && !item.playerHeldBy && !item.isHeld &&
                !item.isInShipRoom && !item.isPocketed && item.grabbable,
                item ? Mathf.Min((item.transform.position-life.Position).sqrMagnitude,
                    (item.transform.position-point).sqrMagnitude) : float.MaxValue,
                MaskedAIRevamp.MultiCarrier(item));
            var mimic=Spawn(player,hit.position,hit.position,near ? item : null);
            if (!mimic) return;
            life.Death.Converted=true;
            player.redirectToEnemy=mimic;
            if (body) body.DeactivateBody(false);
            mimic.SetSuit(player.currentSuitID);
            mimic.CreateMimicClientRpc(mimic.NetworkObject,life.Inside,(int)player.playerClientId);
            Plugin.mls.LogInfo($"Crew replacement for slot {player.playerClientId}, enemy {mimic.NetworkObjectId}");
        }

        private MaskedPlayerEnemy Spawn(PlayerControllerB player,Vector3 from,Vector3 to,GrabbableObject inherited)
        {
            if (!prefab)
            {
                foreach(var level in StartOfRound.Instance.levels)
                {
                    if (!level || level.Enemies==null) continue;
                    foreach(var entry in level.Enemies)
                    {
                        if (entry?.enemyType && entry.enemyType.enemyPrefab &&
                            entry.enemyType.enemyPrefab.name=="MaskedPlayerEnemy")
                        { prefab=entry.enemyType.enemyPrefab; break; }
                    }
                    if (prefab) break;
                }
            }
            if (!prefab) return null;
            var obj=Instantiate(prefab,from,Quaternion.Euler(0,player.transform.eulerAngles.y,0));
            var mimic=obj.GetComponent<MaskedPlayerEnemy>();
            var net=obj.GetComponentInChildren<Unity.Netcode.NetworkObject>();
            if (!mimic || !net || !obj.TryGetComponent<MaskedAIRevamp>(out var brain))
            {
                Destroy(obj);
                return null;
            }
            // Mirage reads mimickingPlayer during network spawn. Set it before Spawn, never afterward.
            mimic.mimickingPlayer=player;
            brain.inheritItem=inherited;
            if (to!=from)
            {
                if (mimic.agent && mimic.agent.enabled && mimic.agent.isOnNavMesh) mimic.agent.Warp(to);
                obj.transform.position=to;
            }
            net.Spawn(true);
            RoundManager.Instance.SpawnedEnemies.Add(mimic);
            return mimic;
        }

        private static bool CanSwap(PlayerControllerB player) => player && CrewRound.CanSwap(
            player.isPlayerControlled && !player.isPlayerDead,player.isInsideFactory,
            player.inSpecialInteractAnimation || player.isClimbingLadder || player.inAnimationWithEnemy ||
                player.isGrabbingObjectAnimation,player.isJumping || player.isFallingFromJump || player.isFallingNoJump,
            MaskedAIRevamp.MultiCarrier(player.currentlyHeldObjectServer));

        private void TrySwap(StartOfRound round)
        {
            var nodes=RoundManager.Instance.insideAINodes;
            if (nodes==null || nodes.Length==0 || round.allPlayerScripts.Length<2) return;
            int first=random.Next(round.allPlayerScripts.Length);
            for (int i=0;i<round.allPlayerScripts.Length;i++)
            {
                var player=round.allPlayerScripts[(i+first)%round.allPlayerScripts.Length];
                if (!CanSwap(player)) continue;
                var origin=player.transform.position;
                bool pair=false;
                foreach(var other in round.allPlayerScripts)
                {
                    if (other==player || !CanSwap(other)) continue;
                    if ((other.transform.position-origin).sqrMagnitude<64 &&
                        !Physics.Linecast(other.transform.position+Vector3.up,origin+Vector3.up,
                            round.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore))
                    { pair=true; break; }
                }
                if (!status.CanIssue(round.IsServer,pair,nodes.Length) ||
                    !NavMesh.SamplePosition(origin,out var local,1.3f,NavMesh.AllAreas)) continue;
                int start=random.Next(nodes.Length), probes=0;
                for (int j=0;j<nodes.Length && probes<4;j++)
                {
                    var node=nodes[(start+j)%nodes.Length];
                    if (!node) continue;
                    var pos=node.transform.position;
                    float dist=(pos-origin).sqrMagnitude;
                    if (dist<144 || dist>1024 || !NavMesh.SamplePosition(pos,out var remote,1,NavMesh.AllAreas)) continue;
                    probes++;
                    var dest=remote.position;
                    if (Physics.CheckCapsule(dest+Vector3.up*.4f,dest+Vector3.up*1.6f,.28f,
                            round.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore)) continue;
                    swapPath ??= new NavMeshPath();
                    if (!NavMesh.CalculatePath(local.position,dest,NavMesh.AllAreas,swapPath) ||
                        swapPath.status!=NavMeshPathStatus.PathComplete) continue;
                    var mimic=Spawn(player,dest,local.position,null);
                    if (!mimic) return;
                    status.Issued=true;
                    var data=FormattableString.Invariant($"{status.Seed}|{player.actualClientId}|{dest.x:R}|{dest.y:R}|{dest.z:R}");
                    if (player.IsOwner) SwapLocal(data);
                    else swaps.SendClient(data,player.actualClientId);
                    Plugin.mls.LogInfo($"Crew swap with slot {player.playerClientId}");
                    return;
                }
            }
        }

        private static void SwapLocal(string data)
        {
            var player=GameNetworkManager.Instance?.localPlayerController;
            if (!Current || !CanSwap(player) || !Current.status.TryReadSwap(data,player.IsOwner,
                    player.actualClientId,out var x,out var y,out var z)) return;
            var dest=new Vector3(x,y,z);
            if ((dest-player.transform.position).sqrMagnitude>1600) return;
            Current.status.Received=true;
            player.TeleportPlayer(dest,false,0,false,true);
            player.JumpToFearLevel(.95f,true);
            var sounds=SoundManager.Instance;
            if (sounds && sounds.heartbeatClips?.Length>0 && HUDManager.Instance && HUDManager.Instance.UIAudio)
                HUDManager.Instance.UIAudio.PlayOneShot(sounds.heartbeatClips[sounds.heartbeatClips.Length-1]);
        }
    }
}
