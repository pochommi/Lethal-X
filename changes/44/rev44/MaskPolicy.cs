namespace CelestiX.MaskedRules {
 // Decisions use integer tickets. There is one natural roll per landing, not
 // one trial per vent, per enemy type or per frame. Deaths use independent rolls.
 internal sealed class LandingGate {
  internal bool Open {get;private set;}
  internal bool Rolled {get;private set;}
  internal void Roll(int ticket){
   if(Rolled)return;
   Rolled=true;
   Open=ticket==0; // 1 in 100; still subject to the level and power budget.
  }
  internal void Consume(){Open=false;}
 }
 internal enum MaskAction {None,Lost,Corpse}
 internal sealed class DeathGate {
  internal bool Done,Locked;
  internal readonly float Deadline;
  readonly bool rare;
  internal DeathGate(int ticket,float now,int delay){
   rare=ticket==0; // 1 in 500
   Deadline=now+delay;
  }
  internal MaskAction Check(float now,bool invalid,bool managed,bool busy,bool lost,bool exists){
   if(Done||Locked)return MaskAction.None;
   if(invalid||managed){Done=true;return MaskAction.None;}
   if(busy)return MaskAction.None;
   if(lost)return MaskAction.Lost;
   return exists&&rare&&now>=Deadline?MaskAction.Corpse:MaskAction.None;
  }
  internal static bool Abyss(int misses,float fall,bool hasNearbyFloor,bool hasNearbyNav){
   return misses>2 || (fall>=8f&&!hasNearbyFloor&&!hasNearbyNav);
  }
  // The vanilla masked kill has its own SpawnEnemyGameObject and redirect RPC.
  internal static bool Infection(bool spawnBody,int cause,int animation,bool masked){
   return masked || (!spawnBody&&cause==4&&animation==4);
  }
 }
}

