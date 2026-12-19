using System;
using System.Globalization;
using GameNetcodeStuff;
using LethalNetworkAPI;
using LethalIntelligence.Modules;
using UnityEngine;
using UnityEngine.AI;

namespace LethalIntelligence.Patches
{
    public partial class MaskedAIRevamp
    {
        private enum Act { Approach, Greet, Circle, Follow, Watch, Pass, Notice, Fetch, Lure, Hide, Breaker, Exit, Deliver, Betray, Chase }
        private Act act;
        private PlayerControllerB companion;
        private GrabbableObject wanted;
        private Vector3 waypoint, gaze, lastDestination;
        private float until, nextThink, nextChoice, trustUntil, nextLoot, nextRoute, nextExit, nextWitness, nextAttack;
        private float nextGesture, jumpUntil, danceUntil, nextSabotage, side, nextDoorCheck;
        private bool met, sawJump, delivered, returning, alone;
        private int lastPose = -1;
        private System.Random rng;
        private EntranceTeleport door;
        private LNetworkVariable<int> crewPose;
        private LNetworkVariable<string> cargo;
        private string appliedCargo = "";
        private const int Run = 1, Duck = 2, DancePose = 4, Hop = 8;
        internal bool CrewActive => crewPose != null && crewPose.Value >= 0;
        private float Now => Time.time;
        private Vector3 Here => transform.position;
        private Vector3 Partner => companion.transform.position;
        private float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);
        private bool Valid(PlayerControllerB player) => player && player.isPlayerControlled && !player.isPlayerDead;
        private bool SameSide(PlayerControllerB player) => player.isInsideFactory != maskedEnemy.isOutside;

        private void InitCrew()
        {
            agent = maskedEnemy.agent ? maskedEnemy.agent : GetComponent<NavMeshAgent>();
            rng = new System.Random(unchecked(StartOfRound.Instance.randomMapSeed + (int)maskedEnemy.NetworkObjectId * 7919));
            crewPose = LNetworkVariable<int>.Connect("crewPose." + maskedId, -1, LNetworkVariableWritePerms.Server);
            cargo = LNetworkVariable<string>.Connect("crewCargo." + maskedId, "", LNetworkVariableWritePerms.Server);
            side = rng.Next(2) == 0 ? -1 : 1;
            nextThink = Now + Range(0, .18f);
        }

        private void Change(Act next, float duration)
        {
            act = next;
            until = Now + duration;
            nextRoute = 0;
            maskedGoal = "Crew/" + next;
            if (Plugin.DebugMode) Plugin.mls.LogInfo($"Crew {maskedId} {maskedPersonality} {next}");
        }

        private PlayerControllerB ChoosePartner()
        {
            PlayerControllerB best = null;
            float score = float.MaxValue;
            foreach (var player in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Valid(player)) continue;
                float cost = SameSide(player) ? (player.transform.position - Here).sqrMagnitude : 1000000f;
                if (cost >= score) continue;
                score = cost;
                best = player;
            }
            return best;
        }

        private bool CrewTick()
        {
            if (crewPose == null) return false;
            Snapshot();
            if (!IsServer)
            {
                if (cargo.Value != appliedCargo) ApplyCargo(cargo.Value);
                if (!CrewActive) return false;
                AnimateCrew();
                return true;
            }
            if (!CrewActive)
            {
                if (!maskedEnemy.enemyEnabled || !maskedEnemy.ventAnimationFinished || isUsingTerminal || isUsingBreakerBox ||
                    maskedEnemy.inSpecialAnimation || Now < nextThink) return false;
                nextThink = Now + .25f;
                companion = ChoosePartner();
                if (!Valid(companion)) return false;
                if (useablePersonalities.Count == 0) return false;
                if (maskedPersonalityInt.Value < 0 || maskedPersonalityInt.Value >= useablePersonalities.Count)
                    maskedPersonalityInt.Value = rng.Next(useablePersonalities.Count);
                maskedPersonality = useablePersonalities[maskedPersonalityInt.Value];
                agent = maskedEnemy.agent;
                if (!agent || !agent.isOnNavMesh) return false;
                if (maskedEnemy.currentSearch != null && maskedEnemy.currentSearch.inProgress)
                    maskedEnemy.StopSearch(maskedEnemy.currentSearch);
                maskedEnemy.movingTowardsTargetPlayer = false;
                maskedEnemy.targetPlayer = null;
                maskedEnemy.moveTowardsDestination = false;
                maskedEnemy.stareAtTransform = null;
                if (maskedEnemy.currentBehaviourStateIndex != 0) maskedEnemy.SwitchToBehaviourState(0);
                crewPose.Value = 0;
                if (!heldGrabbable && inheritItem && !inheritItem.playerHeldBy && !inheritItem.isHeld && inheritItem.IsSpawned &&
                    !inheritItem.isHeldByEnemy && !inheritItem.isInShipRoom && !inheritItem.isPocketed && inheritItem.grabbable)
                    PublishPickup(inheritItem);
                else if (heldGrabbable) PublishPickup(heldGrabbable);
                inheritItem = null;
                Change(Act.Approach, 0);
                Plugin.mls.LogInfo($"Crew {maskedId} started {maskedPersonality}");
            }
            if (!agent || !agent.enabled || !agent.isOnNavMesh || maskedEnemy.inSpecialAnimation ||
                maskedEnemy.stunNormalizedTimer >= 0 || !maskedEnemy.enemyEnabled) return true;
            if (Now >= nextThink)
            {
                nextThink = Now + Range(.14f, .22f);
                Think();
                if(act!=Act.Chase && act!=Act.Betray && agent.enabled && agent.isOnNavMesh){
                    foreach(var other in StartOfRound.Instance.allPlayerScripts){
                        if(!Valid(other)||!SameSide(other))continue;
                        var away=Here-other.transform.position;
                        if(Mathf.Abs(away.y)>1.4f)continue;
                        away.y=0;
                        if(away.sqrMagnitude>=.49f)continue;
                        var target=Here+(away.sqrMagnitude<.001f?transform.right:away.normalized)*.12f;
                        if(!agent.Raycast(target,out var wall))agent.Move(target-Here);
                        break;
                    }
                }
            }
            AnimateCrew();
            return true;
        }

        private void AnimateCrew()
        {
            int pose = crewPose.Value;
            if (pose != lastPose)
            {
                if ((pose & Hop) != 0 && (lastPose & Hop) == 0) creatureAnimator.SetTrigger("FakeJump");
                if ((pose & DancePose) != 0) creatureAnimator.SetTrigger("Dancing");
                else creatureAnimator.ResetTrigger("Dancing");
                maskedEnemy.running = (pose & Run) != 0;
                maskedEnemy.crouching = (pose & Duck) != 0;
                creatureAnimator.SetBool("Running",maskedEnemy.running);
                creatureAnimator.SetBool("Crouching",maskedEnemy.crouching);
                lastPose = pose;
            }
            int visual = pose >> 8;
            var items = StartOfRound.Instance.allItemsList.itemsList;
            Item prop = isHoldingObject && heldGrabbable ? heldGrabbable.itemProperties :
                visual > 0 && visual <= items.Count ? items[visual - 1] : null;
            bool heavy = prop && (prop.twoHanded || prop.twoHandedAnimation) &&
                prop.grabAnim != "HoldShotgun" && prop.grabAnim != "HoldJetpack";
            if (heavy)
            {
                if (!heavyPose)
                {
                    heavyPose = true;
                    creatureAnimator.ResetTrigger("HoldOneItem");
                    creatureAnimator.SetTrigger("HoldLung");
                    itemHolder.transform.localPosition = new Vector3(-.1799f,-.1014f,-.5119f);
                    itemHolder.transform.localRotation = Quaternion.Euler(314.149f,13.06f,305.192f);
                    carryLayer = creatureAnimator.GetLayerIndex("Item");
                }
                upperBodyAnimationsWeight = Mathf.MoveTowards(upperBodyAnimationsWeight,1,Time.fixedDeltaTime*7);
                if (carryLayer >= 0) creatureAnimator.SetLayerWeight(carryLayer,upperBodyAnimationsWeight);
            }
            else
            {
                if (heavyPose) { creatureAnimator.ResetTrigger("HoldLung"); heavyPose = false; }
                if (isHoldingObject || upperBodyAnimationsWeight > .01f) ItemAnimationSelector(creatureAnimator, maskedEnemy);
            }
        }

        private void Pose(bool run, bool crouch = false)
        {
            int pose = run ? Run : 0;
            if (crouch) pose |= Duck;
            if (Now < danceUntil && !run) pose |= DancePose;
            if (Now < jumpUntil) pose |= Hop;
            if (Now < pointUntil && !run && !isHoldingObject) pose |= PointPose;
            if (Now < answerUntil && !run) pose |= answer;
            if (isHoldingObject) replica=0;
            if(replica>0)pose |= replica<<8;
            if (crewPose.Value != pose) crewPose.Value = pose;
        }

        private void StopAndLook(Vector3 point, bool crouch = false)
        {
            agent.isStopped = true;
            Pose(false, crouch);
            maskedEnemy.focusOnPosition = point;
            maskedEnemy.lookAtPositionTimer = .45f;
            sight=point; gazeUntil=Now+.5f;
        }

        private float checkpointTime;
        private Vector3 checkpoint;
        private void CheckOutdoorRoute(Vector3 goal)
        {
            if (Now < checkpointTime) return;
            checkpointTime = Now + 4f;
            bool stalled = (checkpoint - Here).sqrMagnitude < 1;
            checkpoint = Here;
            if (!stalled || (goal - Here).sqrMagnitude < 225 || agent.isOnOffMeshLink) return;
            if (!NavMesh.SamplePosition(goal, out var end, 4, agent.areaMask)) return;
            for (int step = 4; step <= 20; step += 4)
            {
                var point = Vector3.MoveTowards(Here, end.position, step);
                if (!NavMesh.SamplePosition(point, out var hit, 5, agent.areaMask) ||
                    (Here-hit.position).sqrMagnitude < 6 ||
                    !NavMesh.CalculatePath(hit.position, end.position, agent.areaMask, destinationProbe) ||
                    destinationProbe.status != NavMeshPathStatus.PathComplete) continue;
                foreach (var player in StartOfRound.Instance.allPlayerScripts)
                {
                    if (!Valid(player) || !SameSide(player)) continue;
                    var eye = player.gameplayCamera.transform;
                    if ((eye.position-Here).sqrMagnitude < 225 || (eye.position-hit.position).sqrMagnitude < 225 ||
                        (Vector3.Dot(eye.forward, Here-eye.position)>0 && Visible(eye.position,Here+Vector3.up)) ||
                        (Vector3.Dot(eye.forward, hit.position-eye.position)>0 && Visible(eye.position,hit.position+Vector3.up))) return;
                }
                if (agent.Warp(hit.position))
                {
                    nextRoute = 0;
                    agent.SetDestination(end.position);
                    Plugin.mls.LogInfo($"Crew {maskedId} recovered outdoor route from {checkpoint} to {hit.position}");
                }
                return;
            }
        }

        private void Walk(Vector3 point, bool run = false)
        {
            Pose(run);
            agent.isStopped = false;
            if (maskedEnemy.isOutside && (act == Act.Deliver || act == Act.Follow)) CheckOutdoorRoute(point);
            if (Now < nextRoute && (point - lastDestination).sqrMagnitude < 1f) return;
            if (!NavMesh.SamplePosition(point, out var hit, 3f, agent.areaMask)) return;
            if (!agent.hasPath || (lastDestination - hit.position).sqrMagnitude > .16f)
                agent.SetDestination(hit.position);
            nextRoute = Now + .45f;
            lastDestination = hit.position;
        }

        private bool Visible(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);

        private bool HasWitness()
        {
            foreach (var player in StartOfRound.Instance.allPlayerScripts)
            {
                if (player == companion || !Valid(player) || !SameSide(player)) continue;
                var eye = player.gameplayCamera.transform;
                Vector3 delta = Here + Vector3.up - eye.position;
                if (delta.sqrMagnitude < 16 || (delta.sqrMagnitude < 400 && Vector3.Dot(eye.forward, delta.normalized) > .25f &&
                    Visible(eye.position, Here + Vector3.up))) return true;
            }
            return false;
        }

        private void Think()
        {
            if (!Valid(companion))
            {
                companion = ChoosePartner();
                met = returning = delivered = false;
                escorting = toShip = false;
                wanted = null;
                door = null;
                Change(Act.Approach, 0);
                if (!Valid(companion)) { StopAndLook(Here + transform.forward); return; }
            }
            if (CrewPriorities()) return;
            if (!SameSide(companion))
            {
                if (act != Act.Exit)
                {
                    door = null;
                    wanted = null;
                    nextExit = Now + (escorting || returning ? .3f : Range(1.2f, 3));
                    Change(Act.Exit, 0);
                }
                CrossDoor();
                return;
            }
            if (act == Act.Exit) Change(Act.Approach, 0);
            float distance = Vector3.Distance(Here, Partner);
            if (!met)
            {
                if (distance > 8 || !Visible(maskedEnemy.eye.position, companion.gameplayCamera.transform.position))
                {
                    Walk(Partner, distance > 10);
                    return;
                }
                met = true;
                trustUntil = Now + Range(15, 75);
                nextChoice = Now + Range(7, 11);
                nextLoot = Now + Range(4, 6);
                Change(Act.Greet, Range(1.8f, 2.8f));
                Plugin.mls.LogInfo($"Crew {maskedId} met player, trust {(trustUntil-Now):F1}s");
            }
            if (act == Act.Greet && Now < until) { StopAndLook(Partner + Vector3.up * 1.6f); return; }
            if (act == Act.Greet) Change(Act.Circle, Range(3, 5));
            if (act == Act.Circle && Now < until)
            {
                var radial = Vector3.ProjectOnPlane(Here - Partner, Vector3.up).normalized;
                if (radial.sqrMagnitude < .1f) radial = companion.transform.right;
                Walk(Partner + Quaternion.Euler(0, side * 48, 0) * radial * 3.6f, true);
                return;
            }
            if (act == Act.Circle || act == Act.Approach) Change(Act.Follow, 0);
            if (Now >= nextWitness)
            {
                alone = !HasWitness();
                nextWitness = Now + .65f;
            }
            if (maskedEnemy.isOutside && (returning || companion.isInHangarShipRoom) && isHoldingObject && act != Act.Chase)
            {
                Deliver();
                return;
            }
            if (act == Act.Betray && Now < until) { StopAndLook(Partner + Vector3.up); return; }
            if (act == Act.Betray) Change(Act.Follow, 0);
            bool late = TimeOfDay.Instance && TimeOfDay.Instance.normalizedTimeOfDay > .72f;
            bool bold = maskedPersonality == Personality.Aggressive || maskedPersonality == Personality.Insane;
            bool canStrike = Now >= trustUntil && Now >= nextAttack && (alone || (delivered && late) || (bold && Now > trustUntil + 20));
            if (act == Act.Chase)
            {
                if (!canStrike || Now >= until)
                {
                    nextAttack = Now + Range(7, 14);
                    Change(Act.Follow, 0);
                }
                else { Attack(distance); return; }
            }
            if (canStrike && distance < (bold ? 8 : 5) && (delivered || act != Act.Hide || distance < 3 || Now >= until))
            {
                if (isHoldingObject) ReleaseCargo(false);
                Change(Act.Chase, Range(4, 7));
                Attack(distance);
                return;
            }
            if (delivered && companion.isInHangarShipRoom)
            {
                if (act != Act.Follow) Change(Act.Follow,0);
                if (distance > 4) Walk(Partner);
                else StopAndLook(Partner + Vector3.up*1.5f);
                return;
            }
            if (distance > 13 && act != Act.Follow) { wanted = null; Change(Act.Follow, 0); }
            if (act == Act.Fetch || act == Act.Notice)
            {
                if (Fetch()) return;
                Change(Act.Follow, 0);
            }
            if (act == Act.Breaker && breakerBox && Now < until)
            {
                if ((Here - breakerBox.transform.position).sqrMagnitude > 4) { Walk(breakerBox.transform.position); return; }
                Sabotage();
                Change(Act.Follow, 0);
            }
            if (act == Act.Watch && Now < until) { StopAndLook(gaze); return; }
            if ((act == Act.Lure || act == Act.Pass || act == Act.Hide) && Now < until)
            {
                if ((Here - waypoint).sqrMagnitude < 2 || (act == Act.Lure && distance > 8))
                    StopAndLook(Partner + Vector3.up, act == Act.Hide);
                else Walk(waypoint, act == Act.Pass);
                return;
            }
            if (act != Act.Follow) Change(Act.Follow, 0);
            if (!isHoldingObject && !delivered && Now >= nextLoot && distance < 9)
            {
                nextLoot = Now + Range(1.2f, 2.2f);
                wanted = FindLoot();
                if (wanted)
                {
                    Change(Act.Notice, Range(.55f, 1.1f));
                    StopAndLook(wanted.transform.position);
                    return;
                }
            }
            if (Now >= nextChoice && distance < 8)
            {
                nextChoice = Now + Range(6, 12);
                ChooseAction();
                return;
            }
            Follow(distance);
        }

        private void Follow(float distance)
        {
            if (distance > 1.5f && distance < 5f && Now >= nextAnswer &&
                Visible(maskedEnemy.eye.position, companion.gameplayCamera.transform.position))
            {
                answer = rng.Next(2) == 0 ? Nod : Shake;
                nextAnswer = Now + Range(14,32);
                answerUntil = Now + 1.1f;
            }
            if (Now < answerUntil) { StopAndLook(Partner + Vector3.up * 1.55f); return; }
            if(distance<5 && distance>1.5f && Now>=nextPoint && !isHoldingObject){
                nextPoint=Now+Range(15,35);
                if(rng.Next(3)==0)pointUntil=Now+1.6f;
            }
            if(Now<pointUntil){StopAndLook(Partner+Vector3.up*1.4f);return;}
            bool copying = distance < 7 && (maskedPersonality == Personality.Deceiving || rng.Next(4) == 0);
            bool jumping = companion.isJumping || companion.isFallingFromJump;
            if (jumping && !sawJump && distance < 7) jumpUntil = Now + .38f;
            sawJump = jumping;
            if (maskedEnemy.mimickingPlayer && maskedEnemy.mimickingPlayer.performingEmote && Now > nextGesture)
            {
                danceUntil = Now + Range(1.6f, 3.2f);
                nextGesture = Now + 5;
            }
            if (Now < danceUntil || (copying && companion.isCrouching))
            {
                StopAndLook(Partner + Vector3.up, companion.isCrouching);
                return;
            }
            bool trailing = maskedPersonality == Personality.Stealthy || maskedPersonality == Personality.Aggressive;
            if (distance >= 2.4f && distance <= 5.3f && Visible(Here + Vector3.up, Partner + Vector3.up))
            {
                StopAndLook(Partner + Vector3.up * 1.5f);
                return;
            }
            var offset = companion.transform.right * (side * (trailing ? 1.3f : 2.8f)) -
                         companion.transform.forward * (trailing ? 4f : 1.4f);
            if (distance < 2 && distance > .1f) offset = (Here - Partner).normalized * 3;
            Vector3 destination = Partner + offset;
            if (distance > 7 || !NavMesh.SamplePosition(destination, out var hit, 1.5f, agent.areaMask) ||
                !Visible(hit.position + Vector3.up, Partner + Vector3.up)) destination = Partner;
            Walk(destination, distance > 7);
        }

        private void ChooseAction()
        {
            side = -side;
            int roll = rng.Next(100);
            if (maskedPersonality == Personality.Insane && !maskedEnemy.isOutside && breakerBox &&
                breakerBox.isPowerOn && Now >= nextSabotage && (breakerBox.transform.position - Here).sqrMagnitude < 225)
            {
                nextSabotage = Now + 45;
                Change(Act.Breaker, 9);
                return;
            }
            if (roll < 32 && Excursion()) return;
            bool cover = maskedPersonality == Personality.Stealthy || maskedPersonality == Personality.Aggressive;
            if (roll < (cover ? 90 : 68) && PickCorner(cover))
            {
                Change(cover ? Act.Hide : Act.Lure, Range(5, 9));
                return;
            }
            if (!Excursion()) { Change(Act.Follow, 0); Follow(Vector3.Distance(Here, Partner)); }
        }

        private bool PickCorner(bool cover)
        {
            var nodes = maskedEnemy.allAINodes;
            if (nodes == null || nodes.Length == 0) return false;
            int first = rng.Next(nodes.Length);
            int probes = 0;
            for (int i = 0; i < nodes.Length && probes < 4; i++)
            {
                var node = nodes[(first + i) % nodes.Length];
                if (!node) continue;
                var point = node.transform.position;
                float squared = (point - Partner).sqrMagnitude;
                if (squared < 25 || squared > 144 || (point - Here).sqrMagnitude > 144) continue;
                probes++;
                if (Visible(Partner + Vector3.up, point + Vector3.up)) continue;
                if (!agent.CalculatePath(point, destinationProbe) || destinationProbe.status != NavMeshPathStatus.PathComplete) continue;
                waypoint = point;
                return true;
            }
            return false;
        }

        private void Sabotage()
        {
            foreach (var lever in breakerBox.breakerSwitches)
            {
                if (!lever || !lever.TryGetComponent<AnimatedObjectTrigger>(out var trigger) || !trigger.boolValue) continue;
                trigger.UpdateAnimServerRpc(false, false, -1);
                if (breakerBox.isPowerOn) breakerBox.SwitchBreaker(false);
                break;
            }
        }

        private void Attack(float distance)
        {
            Walk(Partner, true);
            if (distance > 1 || maskedEnemy.inKillAnimation || maskedEnemy.startingKillAnimationLocalClient ||
                companion.inAnimationWithEnemy || !Visible(Here + Vector3.up, Partner + Vector3.up)) return;
            if (!maskedEnemy.PlayerIsTargetable(companion) || maskedEnemy.IsSeparatedByMineshaftElevator(Partner)) return;
            nextAttack = Now + 12;
            maskedEnemy.KillPlayerAnimationServerRpc((int)companion.playerClientId);
        }

        // HeavyScrap's cooperative objects need two networked players. A one-agent grab would
        // desynchronise their carry state. Ordinary two-handed items are supported below.
        internal static bool MultiCarrier(GrabbableObject item) => item && item.GetType().FullName == "HeavyScrap.HeavyCargo";

        private bool Available(GrabbableObject item)
        {
            if (!item || !item.isActiveAndEnabled || !item.IsSpawned || !item.grabbable || item.isHeld ||
                item.isHeldByEnemy || item.isInShipRoom || item.isPocketed || item.playerHeldBy || !item.itemProperties) return false;
            if (item is WalkieTalkie) return maskedPersonality == Personality.Deceiving && !item.isBeingUsed;
            return item.itemProperties.isScrap && !(item is LungProp) && !MultiCarrier(item);
        }

        private GrabbableObject FindLoot(bool independent = false)
        {
            if (!GlobalItemList.Instance) return null;
            GrabbableObject best = null;
            float radius2 = independent && escorting ? 324 : 121;
            float score = independent || maskedPersonality == Personality.Cunning ? radius2 : 64;
            var eye = companion.gameplayCamera.transform;
            bool watched = Vector3.Dot(eye.forward, (Here + Vector3.up - eye.position).normalized) > .67f;
            foreach (var item in GlobalItemList.Instance.allitems)
            {
                if (!Available(item)) continue;
                Vector3 point = item.transform.position;
                float cost = (point - Here).sqrMagnitude;
                if (cost > radius2 || (independent ? item is WalkieTalkie : (point - Partner).sqrMagnitude > 144)) continue;
                if (item is WalkieTalkie) cost *= .05f;
                else if (watched && Vector3.Dot(eye.forward, (point - eye.position).normalized) > .45f) cost *= .5f;
                if (cost >= score || !Visible(Here + Vector3.up, point + Vector3.up * .2f)) continue;
                best = item;
                score = cost;
            }
            if (!best || !NavMesh.SamplePosition(best.transform.position, out var hit, 1.3f, agent.areaMask) ||
                !agent.CalculatePath(hit.position, itemProbe) || itemProbe.status != NavMeshPathStatus.PathComplete) return null;
            return best;
        }

        private bool Fetch()
        {
            if (!Available(wanted)) return false;
            Vector3 point = wanted.transform.position;
            if (act == Act.Notice)
            {
                if (Now < until) { StopAndLook(point); return true; }
                Change(Act.Fetch, 6);
            }
            if (Now >= until) return false;
            if ((Here - point).sqrMagnitude > 2.25f) { Walk(point); return true; }
            if (!Visible(Here + Vector3.up, point + Vector3.up * .2f)) return false;
            StopAndLook(point, true);
            PublishPickup(wanted);
            wanted = null;
            return false;
        }

        // A single replicated value keeps the item ID and drop coordinates together.
        private void PublishPickup(GrabbableObject item)
        {
            cargo.Value = item.NetworkObjectId.ToString(CultureInfo.InvariantCulture);
            ApplyCargo(cargo.Value);
        }

        private void ReleaseCargo(bool ship)
        {
            if (!heldGrabbable || !isHoldingObject) return;
            var floor = Here + Vector3.up * .35f;
            var holder = ship ? StartOfRound.Instance.elevatorTransform : StartOfRound.Instance.propsContainer;
            Vector3 local = holder.InverseTransformPoint(floor);
            cargo.Value = FormattableString.Invariant($"{heldGrabbable.NetworkObjectId}|{(ship ? 1 : 0)}|{local.x:R}|{local.y:R}|{local.z:R}|{companion?.playerClientId ?? 0}");
            ApplyCargo(cargo.Value);
        }

        private void ApplyCargo(string packet)
        {
            if (string.IsNullOrEmpty(packet) || packet == appliedCargo) return;
            var fields = packet.Split('|');
            if (!ulong.TryParse(fields[0], out var id)) return;
            if (!Unity.Netcode.NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out var obj) ||
                !obj.TryGetComponent<GrabbableObject>(out var item)) return;
            appliedCargo = packet;
            if (fields.Length == 1)
            {
                if (item.playerHeldBy || heldGrabbable == item) return;
                heldGrabbable = closestGrabbable = item;
                item.EnablePhysics(false);
                ForceGrabCustomItem(item);
                return;
            }
            if (fields.Length != 6 || item != heldGrabbable) return;
            bool ship = fields[1] == "1";
            var round = StartOfRound.Instance;
            var parent = ship ? round.elevatorTransform : round.propsContainer;
            var local = new Vector3(float.Parse(fields[2], CultureInfo.InvariantCulture),
                                    float.Parse(fields[3], CultureInfo.InvariantCulture),
                                    float.Parse(fields[4], CultureInfo.InvariantCulture));
            item.parentObject = null;
            item.transform.SetParent(parent, true);
            item.transform.localPosition = local;
            item.isHeld = item.isHeldByEnemy = false;
            item.grabbable = true;
            item.DiscardItemFromEnemy();
            item.EnablePhysics(true);
            item.startFallingPosition = local;
            item.targetFloorPosition = parent.InverseTransformPoint(item.GetItemFloorPosition());
            item.floorYRot = -1;
            item.fallTime = 0;
            item.hasHitGround = false;
            // Vanilla non-player delivery calls CollectNewScrapForThisRound, including HUD and deduplication.
            EnemyAI.SetItemInElevatorNonPlayer(ship, ship, item);
            heldGrabbable = closestGrabbable = null;
            isHoldingObject = false;
            itemDroped = true;
        }

        private void CrossDoor()
        {
            if (Now < nextExit) { StopAndLook(Here + transform.forward * 3); return; }
            maskedActivity = maskedEnemy.isOutside ? Activity.FireExit : Activity.MainEntrance;
            maskedFocus = Focus.None;
            if (!Elevator.HandleElevators(maskedEnemy, this, currentMoon, currentInterior))
            {
                agent.isStopped = false;
                agent.SetDestination(maskedEnemy.destination);
                return;
            }
            if (!door && Now >= nextDoorCheck && entrancesTeleportArray != null)
            {
                nextDoorCheck = Now + 1;
                float best = float.MaxValue;
                foreach (var exit in entrancesTeleportArray)
                {
                    if (!exit || !exit.entrancePoint || exit.isEntranceToBuilding != maskedEnemy.isOutside ||
                        !getTeleportDestination(exit).HasValue) continue;
                    var point = exit.entrancePoint.position;
                    float cost = (point - Here).sqrMagnitude;
                    if (cost >= best || !NavMesh.SamplePosition(point, out var hit, 3, agent.areaMask) ||
                        !agent.CalculatePath(hit.position, destinationProbe) || destinationProbe.status != NavMeshPathStatus.PathComplete) continue;
                    best = cost;
                    door = exit;
                }
            }
            if (!door)
            {
                if (RoundManager.Instance && !maskedEnemy.isOutside && RoundManager.Instance.insideAINodes?.Length > 0)
                    Patrol();
                return;
            }
            if ((Here - door.entrancePoint.position).sqrMagnitude > 5) { Walk(door.entrancePoint.position, true); return; }
            var other = getTeleportDestination(door);
            if (other.HasValue)
            {
                agent.isStopped = false;
                TeleportMaskedEnemyAndSync(other.Value, !maskedEnemy.isOutside);
                returning = maskedEnemy.isOutside;
                Change(Act.Approach, 0);
            }
            door = null;
        }

        private void Deliver()
        {
            var round = StartOfRound.Instance;
            if (act != Act.Deliver) Change(Act.Deliver, 0);
            if (!round.shipInnerRoomBounds.bounds.Contains(Here + Vector3.up * .5f))
            {
                Walk(round.insideShipPositions[0].position, true);
                return;
            }
            Plugin.mls.LogInfo($"Crew {maskedId} delivered {heldGrabbable.name}");
            ReleaseCargo(true);
            delivered = true;
            returning = escorting = false;
            ReturnOrStay();
        }
    }
}

