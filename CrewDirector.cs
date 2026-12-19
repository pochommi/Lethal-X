using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace LethalIntelligence.Patches
{
    public partial class MaskedAIRevamp
    {
        private const int Nod=32, Shake=64;
        private int answer;
        private float answerUntil, nextAnswer, nextGlance, glanceEnd, nextPatrol, nextEscortCheck;
        private float rushUntil, escortEnd, cargoDeadline, nextPatrolCheck;
        private Vector3 patrolStep, patrolOrigin, behind;
        private PlayerControllerB rushTarget;
        private bool escorting, toShip, onWatch;
        internal GrabbableObject inheritItem;

        private bool CrewPriorities()
        {
            var round = StartOfRound.Instance;
            var director = CrewEvents.Current;
            if (maskedEnemy.isOutside && director && Valid(director.LeverUser) &&
                (Here - director.LeverUser.transform.position).sqrMagnitude < 900 &&
                (round.shipInnerRoomBounds.bounds.Contains(Here + Vector3.up) ||
                    Visible(maskedEnemy.eye.position, director.LeverUser.transform.position + Vector3.up)))
            {
                rushTarget = director.LeverUser;
                rushUntil = Now + 4f;
            }
            if (Now < rushUntil && Valid(rushTarget) && SameSide(rushTarget))
            {
                companion = rushTarget;
                if (isHoldingObject) ReleaseCargo(round.shipInnerRoomBounds.bounds.Contains(Here+Vector3.up*.5f));
                if (act != Act.Chase) Change(Act.Chase,4);
                Attack(Vector3.Distance(Here, Partner));
                return true;
            }

            var lift = RoundManager.Instance.currentMineshaftElevator;
            if (!maskedEnemy.isOutside && lift && lift.elevatorInsidePoint)
            {
                var point = lift.elevatorInsidePoint.position;
                if ((Here-point).sqrMagnitude < 4 && (!lift.elevatorFinishedMoving || !lift.elevatorDoorOpen))
                {
                    StopAndLook(Partner + Vector3.up);
                    return true;
                }
                if (SameSide(companion) && (Partner - point).sqrMagnitude < 12 && (Here-point).sqrMagnitude < 225 &&
                    lift.elevatorFinishedMoving && lift.elevatorDoorOpen)
                {
                    if ((Here-point).sqrMagnitude > .75f) Walk(point, true);
                    else StopAndLook(Partner + Vector3.up);
                    return true;
                }
            }

            bool watching = director && director.Watched == maskedEnemy;
            if (watching != onWatch)
            {
                onWatch = watching;
                nextGlance = Now + Range(2, 5);
                nextPatrol = glanceEnd = 0;
            }
            if (!toShip && !escorting && Now >= nextEscortCheck && act != Act.Chase && !delivered)
            {
                nextEscortCheck = Now + .75f;
                PlayerControllerB carrier = null;
                float best = 100;
                foreach (var other in round.allPlayerScripts)
                {
                    if (!Valid(other) || !SameSide(other) || other.isInHangarShipRoom ||
                        !other.currentlyHeldObjectServer || !other.currentlyHeldObjectServer.itemProperties ||
                        !other.currentlyHeldObjectServer.itemProperties.isScrap) continue;
                    var point = other.transform.position;
                    float dist = (point-Here).sqrMagnitude;
                    if (dist >= best) continue;
                    bool headedOut = maskedEnemy.isOutside
                        ? (point - round.shipBounds.bounds.center).sqrMagnitude < 900 ||
                            Vector3.Dot(other.transform.forward, (round.shipBounds.bounds.center - point).normalized) > .65f
                        : NearDoor(point);
                    if (!headedOut || !Visible(maskedEnemy.eye.position,point+Vector3.up)) continue;
                    best=dist;
                    carrier=other;
                }
                if (carrier)
                {
                    companion=carrier;
                    escorting=true;
                    escortEnd=Now+50;
                    cargoDeadline=Now+4;
                    nextLoot=0;
                    wanted=null;
                    Change(Act.Follow,0);
                }
            }
            if (escorting && Now > escortEnd) escorting = false;
            if (escorting && !isHoldingObject && Now < cargoDeadline && TryCollect()) return true;
            if (escorting && !companion.isInsideFactory) toShip = true;
            if (toShip || (isHoldingObject && (returning || companion.isInHangarShipRoom)))
            {
                if (!maskedEnemy.isOutside)
                {
                    if (act != Act.Exit) { door=null; nextExit=Now; Change(Act.Exit,0); }
                    CrossDoor();
                }
                else if (isHoldingObject) Deliver();
                else if (!round.shipInnerRoomBounds.bounds.Contains(Here + Vector3.up*.5f))
                    Walk(round.insideShipPositions[0].position,true);
                else { delivered=true; ReturnOrStay(); }
                return true;
            }
            if (escorting && SameSide(companion))
            {
                if (act != Act.Follow) Change(Act.Follow,0);
                Follow(Vector3.Distance(Here,Partner));
                return true;
            }
            if (watching && act != Act.Chase && !delivered)
            {
                if (maskedEnemy.isOutside)
                {
                    if (act != Act.Exit) { door=null; nextExit=Now; Change(Act.Exit,0); }
                    CrossDoor();
                    return true;
                }
                if (Now >= nextGlance)
                {
                    nextGlance=Now+Range(5,11);
                    glanceEnd=Now+Range(.55f,1.05f);
                    behind=Here - transform.forward*4 + transform.right*side + Vector3.up*1.6f;
                }
                if (Now < glanceEnd) { StopAndLook(behind); return true; }
                if (!isHoldingObject && TryCollect()) return true;
                if (!SameSide(companion) || (Here-Partner).sqrMagnitude < 16) Patrol();
                else Walk(Partner,(Here-Partner).sqrMagnitude>100);
                return true;
            }
            // Continue a delivery even if the carrier has just left through the main door.
            if (isHoldingObject && !companion.isInsideFactory && !maskedEnemy.isOutside) toShip=true;
            if (maskedEnemy.isOutside && companion.isInHangarShipRoom && !isHoldingObject &&
                !round.shipInnerRoomBounds.bounds.Contains(Here + Vector3.up*.5f) && act != Act.Chase)
            {
                if (act!=Act.Follow) Change(Act.Follow,0);
                Walk(round.insideShipPositions[0].position,true);
                return true;
            }
            return false;
        }

        private bool NearDoor(Vector3 point)
        {
            if (entrancesTeleportArray == null) return false;
            foreach (var exit in entrancesTeleportArray)
                if (exit && !exit.isEntranceToBuilding && exit.entrancePoint &&
                    (exit.entrancePoint.position-point).sqrMagnitude < 144) return true;
            return false;
        }

        private bool TryCollect()
        {
            if (wanted && (act==Act.Fetch || act==Act.Notice))
            {
                if (Fetch()) return true;
                wanted=null;
                Change(Act.Follow,0);
                return isHoldingObject;
            }
            if (Now < nextLoot) return false;
            nextLoot = Now + Range(.8f,1.4f);
            wanted=FindLoot(true);
            if (!wanted) return false;
            Change(Act.Fetch,4);
            return Fetch();
        }

        private void ReturnOrStay()
        {
            toShip=returning=escorting=false;
            wanted=null;
            foreach (var other in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Valid(other) || !other.isInsideFactory) continue;
                companion=other;
                delivered=met=false;
                door=null;
                nextExit=Now+.5f;
                Change(Act.Exit,0);
                return;
            }
            var partner=ChoosePartner();
            if (Valid(partner)) companion=partner;
            if (!met)
            {
                met=true;
                trustUntil=Now+Range(15,35);
            }
            Change(Act.Betray,Range(.7f,1.4f));
        }

        private bool Excursion()
        {
            if (delivered || companion.isInHangarShipRoom || !PickReachableNode(7,18)) return false;
            waypoint=patrolStep;
            Change(Act.Pass,Range(4,6));
            return true;
        }

        private bool PickReachableNode(float min, float max)
        {
            var nodes=maskedEnemy.allAINodes;
            if (nodes==null || nodes.Length==0) return false;
            int first=rng.Next(nodes.Length), probes=0;
            for (int i=0; i<nodes.Length && probes<3; i++)
            {
                var node=nodes[(first+i)%nodes.Length];
                if (!node) continue;
                var point=node.transform.position;
                float d=(point-Here).sqrMagnitude;
                if (d<min*min || d>max*max) continue;
                probes++;
                if (!agent.CalculatePath(point,destinationProbe) ||
                    destinationProbe.status!=NavMeshPathStatus.PathComplete) continue;
                patrolStep=point;
                return true;
            }
            return false;
        }

        private void Patrol()
        {
            if (Now >= nextPatrolCheck)
            {
                if ((patrolOrigin-Here).sqrMagnitude<.36f) nextPatrol=0;
                patrolOrigin=Here;
                nextPatrolCheck=Now+2;
            }
            if (Now>=nextPatrol || (patrolStep-Here).sqrMagnitude<1.6f)
            {
                if (Now<nextNodeScan) return;
                nextNodeScan=Now+1;
                if (!PickReachableNode(6,23))
                {
                    if (SameSide(companion)) Follow(Vector3.Distance(Here,Partner));
                    return;
                }
                nextPatrol=Now+9;
            }
            Walk(patrolStep,true);
        }
        private float nextNodeScan;
    }
}
