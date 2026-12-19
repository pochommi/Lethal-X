using System.Globalization;

namespace LethalIntelligence.Patches
{
    internal enum RoundStep { Idle, Begin, Continue, End }

    // Policy is independent of the Unity scene. The same code runs in the offline tests.
    internal sealed class CrewRound
    {
        public bool Active { get; private set; }
        public int Seed { get; private set; }
        public bool Issued, Received;
        public RoundStep Step(bool landed, int seed)
        {
            if (landed == Active && (!Active || seed == Seed))
                return Active ? RoundStep.Continue : RoundStep.Idle;
            Seed=seed;
            Active=landed;
            Issued=Received=false;
            return landed ? RoundStep.Begin : RoundStep.End;
        }

        public bool CanIssue(bool server, bool pair, int nodeCount) =>
            Active && server && !Issued && pair && nodeCount>0;

        public bool TryReadSwap(string data, bool owner, ulong clientId, out float x, out float y, out float z)
        {
            x=y=z=0;
            if (!Active || !owner || Received || string.IsNullOrEmpty(data) || data.Length>144) return false;
            var fields=data.Split('|');
            return fields.Length==5 &&
                int.TryParse(fields[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out var seed) &&
                seed==Seed && ulong.TryParse(fields[1],out var client) && clientId==client &&
                Finite(fields[2],out x) && Finite(fields[3],out y) && Finite(fields[4],out z);
        }
        private static bool Finite(string value,out float f) =>
            float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out f) &&
            !float.IsNaN(f) && !float.IsInfinity(f);

        public static bool CanSwap(bool alive, bool inside, bool busy, bool falling, bool pairedCargo) =>
            alive && inside && !busy && !falling && !pairedCargo;

        public static bool CanInherit(bool available, float distanceSquared, bool pairedCargo) =>
            available && distanceSquared<=64 && !pairedCargo;
    }

    internal sealed class CrewDeath
    {
        // Ignore players who were already dead when the host first observed the slot.
        public bool Converted=true;
        public float Deadline { get; private set; }
        private float retryAt;
        public void Alive()
        {
            Deadline=retryAt=0;
            Converted=false;
        }

        public bool Due(float now,bool server,bool redirected,bool busy,bool masked,bool unseen,int staleDelay)
        {
            if (!server || Converted) return false;
            if (redirected) { Converted=true; return false; }
            if (Deadline==0)
            {
                Deadline=now+(masked ? 6f : unseen ? .35f : staleDelay);
                return false;
            }
            if (now<Deadline || now<retryAt || busy) return false;
            retryAt=now+3f;
            return true;
        }
    }
}
