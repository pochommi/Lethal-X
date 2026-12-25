using System;

// Pitch is visual only. Keep the navmesh root and the enemy's sight ray level.
internal struct Gaze {
    bool ready;
    float lastYaw, arc, drift, direction;
    public float Pitch { get; private set; }

    public void Step(float yaw, float dt, double time, ulong id) {
        if (dt <= 0) return;
        float delta = yaw - lastYaw;
        if (delta > 180) delta -= 360;
        if (delta < -180) delta += 360;
        lastYaw = yaw;
        double phase = time + (id % 997) * 1.618034;
        if (!ready || dt > .25f || Math.Abs(delta) > 85) {
            ready = true;
            delta = arc = drift = Pitch = 0;
            direction = (id & 1) == 0 ? 1 : -1;
        }
        // Filter signed velocity first, so packet interpolation jitter doesn't look like a nod.
        float speed = Math.Max(-300,Math.Min(300,delta / dt));
        drift += (speed - drift) * (1 - (float)Math.Exp(-dt * 12));
        float bend = Math.Min(1,Math.Abs(drift) / 155);
        if (bend > .11f && arc < .055f)
            direction = Math.Sin(phase * 1.37) < 0 ? -1 : 1;
        arc += (bend - arc) * (1 - (float)Math.Exp(-dt * (bend > arc ? 11 : 5)));
        float scan = (float)(2.1 * Math.Sin(phase * 1.83) + 1.15 * Math.Sin(phase * 3.19 + .8));
        float glance = (float)Math.Round(Math.Sin(phase * 4.7) + .55 * Math.Sin(phase * 8.3));
        float target = 9 + .55f * scan + glance * 1.7f + direction * arc * 5.2f;
        Pitch += (target - Pitch) * (1 - (float)Math.Exp(-dt * 26));
    }
}

