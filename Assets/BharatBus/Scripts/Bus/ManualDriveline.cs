using System;

namespace BharatBus
{
    /// <summary>
    /// Engine, dry clutch and synchromesh gearbox of a manual coach. No Unity types, so it can be tested without the engine.
    /// The clutch is a friction element: it slips while the engine and the gearbox input turn at different speeds and locks when they meet.
    /// With the clutch in and a load the engine cannot carry, the engine stalls. <see cref="AutoClutch"/> works clutch and lever for the driver.
    /// </summary>
    public class ManualDriveline
    {
        /// <summary>Values of one vehicle. Overall ratio = gear ratio × final drive.</summary>
        public class Spec
        {
            /// <summary>Full-load torque (Nm) at an engine speed (rpm).</summary>
            public Func<float, float> torque;
            public float idleRpm = 600f, maxRpm = 2200f, stallRpm = 350f;
            public float[] gears; public float reverse, finalDrive, efficiency = 0.9f;
            /// <summary>Torque the closed clutch can hold (Nm); engine and flywheel inertia (kg m²).</summary>
            public float clutchNm = 2000f, inertia = 3.5f;
            /// <summary>Engine drag at maximum speed with the throttle closed (Nm).</summary>
            public float dragNm = 200f;
            /// <summary>Exhaust brake at maximum speed (Nm): only with the clutch closed, the accelerator released and the engine well above idle.</summary>
            public float exhaustNm = 0f;
            /// <summary>Driving aid: clutch opening + lever + closing time of one shift (s).</summary>
            public float shiftTime = 0.9f;
            /// <summary>Vehicle mass × tyre radius² (kg m²): lets the aid work out what the road demands before it changes up.</summary>
            public float massR2 = 3700f;
        }

        public readonly Spec S;
        /// <summary>Gear in the box: -1 reverse, 0 neutral, 1..n.</summary>
        public int Gear { get; private set; }
        public float Rpm { get; private set; }
        public bool Running { get; private set; }
        public bool Locked { get; private set; }
        /// <summary>Clutch engagement in use, 0 = pedal down, 1 = closed.</summary>
        public float Clutch { get; private set; }
        public bool Shifting => shiftT > 0f;
        /// <summary>Raised when the engine stalls, and when a lever movement is refused (gear grinds: clutch not pressed).</summary>
        public event Action Stalled, Ground;
        /// <summary>The driving aid: automatic clutch and gear changes.</summary>
        public bool AutoClutch = true;

        const float ToRad = (float)Math.PI / 30f;
        float shiftT, cooldown, aidClutch, lastWheel, demand; int target;

        public ManualDriveline(Spec s) { S = s; }
        public void StartEngine() { if (Running) return; Running = true; Rpm = S.idleRpm; Locked = false; aidClutch = 0f; }
        public void StopEngine() { Running = false; Locked = false; }
        /// <summary>Overall ratio of a gear, signed (negative in reverse), 0 in neutral.</summary>
        public float Ratio(int g) => g == 0 ? 0f : g < 0 ? -S.reverse * S.finalDrive : S.gears[g - 1] * S.finalDrive;
        /// <summary>Engine speed a gear would need at this wheel speed (rpm).</summary>
        public float RpmIn(int g, float wheelRad) => wheelRad * Ratio(g) / ToRad;

        /// <summary>Moves the lever. By hand this needs the clutch pedal down (over 70 %); a change that would over-rev the engine is refused.</summary>
        public bool Select(int g, float wheelRad = 0f)
        {
            if (g == Gear && !Shifting) return true;
            if (g < -1 || g > S.gears.Length) return false;
            if (g != 0 && RpmIn(g, wheelRad) > S.maxRpm * 1.05f) return false;
            if (g == -1 && Math.Abs(wheelRad) > 0.5f) { Ground?.Invoke(); return false; }
            if (AutoClutch && Gear > 0 && g > 0) { target = g; shiftT = S.shiftTime; cooldown = S.shiftTime + 1f; return true; }
            if (!AutoClutch && g != 0 && Clutch > 0.3f && Running) { Ground?.Invoke(); return false; }
            Gear = g; target = g; Locked = false; aidClutch = 0f; return true;
        }

        /// <summary>Puts the box straight into the gear that suits this wheel speed (after a reset or a start at speed).</summary>
        public void MatchGear(float wheelRad)
        {
            int g = 1; while (g < S.gears.Length && RpmIn(g, wheelRad) > S.maxRpm * 0.98f) g++;
            Gear = target = g; shiftT = 0f; cooldown = 0.5f; demand = 0f; lastWheel = wheelRad; Locked = false; aidClutch = Clutch = 0f; Rpm = Math.Max(S.idleRpm, Math.Min(S.maxRpm, RpmIn(g, wheelRad)));
        }

        /// <summary>One physics step. Returns the torque at the driven axle (Nm, positive = forward).</summary>
        /// <param name="clutchPedal">0 = released, 1 = fully down; ignored while the aid is on.</param>
        /// <param name="wheelRad">Speed of the driven wheels (rad/s, positive = forward).</param>
        /// <param name="brake">Service brake 0..1: the aid opens the clutch before the engine would stall.</param>
        public float Step(float dt, float throttle, float clutchPedal, float wheelRad, float brake = 0f, float torqueFactor = 1f)
        {
            float thr = Math.Max(0f, Math.Min(1f, throttle)); float ratio = Ratio(Gear); float inRpm = wheelRad * ratio / ToRad;
            if (AutoClutch) { thr = Aid(dt, thr, wheelRad, inRpm, brake); ratio = Ratio(Gear); inRpm = wheelRad * ratio / ToRad; }
            else { float p = 1f - Math.Max(0f, Math.Min(1f, clutchPedal)); Clutch = p * p * (3f - 2f * p); }

            float te = 0f;
            if (Running)
            {
                te = S.torque(Rpm) * thr * torqueFactor;
                float drag = S.dragNm * (0.25f + 0.75f * Rpm / S.maxRpm); te -= drag * (1f - thr);
                if (Locked && thr < 0.02f && Rpm > S.idleRpm * 1.5f) te -= S.exhaustNm * Rpm / S.maxRpm;
                if (Rpm < S.idleRpm + 20f) te = Math.Max(te, Math.Min(S.torque(S.idleRpm) * 0.55f, (S.idleRpm + 20f - Rpm) * 8f));     // idle governor
                if (Rpm > S.maxRpm) te = Math.Min(te, te * Math.Max(0f, 1f - (Rpm - S.maxRpm) / 100f));
            }
            else te = -S.dragNm * 1.5f * Math.Min(1f, Rpm / 50f);

            float cap = Gear == 0 ? 0f : S.clutchNm * Clutch, tc;
            if (cap <= 0f) { Locked = false; tc = 0f; Rpm = Math.Max(0f, Rpm + te / S.inertia * dt / ToRad); }
            else if (Locked && Math.Abs(te) <= cap) { tc = te; Rpm = Math.Max(0f, inRpm); }
            else
            {
                Locked = false; float slip = Rpm - inRpm; tc = slip >= 0f ? cap : -cap;
                float next = Rpm + (te - tc) / S.inertia * dt / ToRad;
                if ((next - inRpm) * slip <= 0f) { Locked = true; tc = Math.Max(-cap, Math.Min(cap, te + (Rpm - inRpm) * ToRad * S.inertia / dt)); next = inRpm; }
                Rpm = Math.Max(0f, next);
            }
            if (Running && Rpm < S.stallRpm && Clutch > 0.05f && Gear != 0) { Running = false; Locked = false; Stalled?.Invoke(); }
            float axle = tc * ratio * S.efficiency, need = axle - S.massR2 * (wheelRad - lastWheel) / dt; lastWheel = wheelRad;
            if (Locked) demand += (need - demand) * Math.Min(1f, dt * 2f);      // what gradient and drag take, smoothed
            return axle;
        }

        /// <summary>True when the gear can carry the present load, with 2 % in hand: without this the box hunts on climbs.</summary>
        bool CanPull(int g, float wheelRad) => S.torque(RpmIn(g, wheelRad)) * Ratio(g) * S.efficiency > demand * 1.02f;

        /// <summary>Pedal down on a climb this gear cannot hold, while the next one down puts more torque on the axle: a driver changes down at once.</summary>
        bool Labours(float thr, float wheelRad) => thr > 0.8f && S.torque(Rpm) * Ratio(Gear) * S.efficiency < demand * 0.97f
            && S.torque(RpmIn(Gear - 1, wheelRad)) * Ratio(Gear - 1) > S.torque(Rpm) * Ratio(Gear);

        /// <summary>The driving aid: pulls away on the clutch, opens it before a stall, and changes gear. Returns the throttle to use.</summary>
        float Aid(float dt, float thr, float wheelRad, float inRpm, float brake)
        {
            cooldown -= dt;
            if (Clutch > 0.05f && Gear != 0 && inRpm < S.idleRpm * 0.6f && Rpm >= S.idleRpm * 0.6f && (Locked || Gear > 1))
            {
                // the bus stopped suddenly (a collision, a reset): the aid opens the clutch before the engine stalls
                Locked = false; shiftT = 0f; aidClutch = Clutch = 0f; Rpm = Math.Max(Rpm, S.idleRpm);
            }
            if (shiftT > 0f)
            {
                if (Gear == target && inRpm < S.idleRpm * 1.1f) { shiftT = 0f; aidClutch = Clutch = 0f; return thr; }      // slowed down too far during the change
                shiftT -= dt; float left = shiftT / S.shiftTime; if (left < 0.6f && Gear != target) { Gear = target; Locked = false; }
                Clutch = left > 0.6f ? (left - 0.6f) / 0.4f : left < 0.35f ? 1f - left / 0.35f : 0f; aidClutch = Clutch;
                if (shiftT <= 0f) { Clutch = aidClutch = 1f; return thr; }
                float need = RpmIn(Gear, wheelRad); return left < 0.6f && Rpm < need - 40f ? 0.5f : left < 0.35f ? thr * (1f - left / 0.35f) : 0f;     // blip to match speeds
            }
            if (Gear == 0) { Clutch = aidClutch = 0f; return thr; }
            // The wheels stood still for a moment (locked under braking, a jolt) and the box went down for it: back to the gear for this speed.
            // Without this the engine is far past its limit, no gear looks able to pull, and the box stays in 1st.
            if (Gear > 0 && Gear < S.gears.Length && inRpm > S.maxRpm * 1.1f) { MatchGear(wheelRad); return thr; }
            if (Gear > 0 && cooldown <= 0f && Locked)
            {
                float after = wheelRad - Math.Max(0f, demand) / S.massR2 * S.shiftTime;      // speed left when the change is done
                float up = 1350f + 650f * thr, down = 850f + 150f * thr;
                if (Gear < S.gears.Length && Rpm > up && RpmIn(Gear + 1, after) > down + 30f && CanPull(Gear + 1, after)) Select(Gear + 1, wheelRad);
                else if (Gear > 1 && (Rpm < down || Labours(thr, wheelRad)) && RpmIn(Gear - 1, wheelRad) < S.maxRpm - 150f) Select(Gear - 1, wheelRad);
            }
            else if (Gear > 1 && inRpm < S.idleRpm * 0.9f) { int g = Gear; while (g > 1 && RpmIn(g, wheelRad) < 900f) g--; Gear = target = g; Locked = false; aidClutch = 0f; }
            // pulling away: the clutch closes as far as the engine can carry, at a speed the throttle asks for
            float want;
            if (inRpm > S.idleRpm * (brake > 0.05f ? 1.25f : 0.95f)) want = 1f;
            else if (thr < 0.02f) want = 0f;
            else { float hold = S.idleRpm + 700f * thr; want = Math.Max(0f, Math.Min(1f, (S.torque(Rpm) * thr + (Rpm - hold) * 3f) / S.clutchNm)); }
            float rate = want > aidClutch ? 2f : 25f; aidClutch += Math.Max(-rate * dt, Math.Min(rate * dt, want - aidClutch)); Clutch = aidClutch;
            return thr;
        }
    }
}
