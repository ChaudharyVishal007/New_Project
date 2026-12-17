using System.Collections.Generic;
using BharatBus.Mods;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Bus condition at runtime (P5-03, design/gdd/maintenance.md): wears the brakes, tyres and engine of the vehicle being
    /// driven, applies the effects (brake torque, tyre friction stiffness, engine torque) and keeps body damage in step with
    /// <see cref="GameManager.damage"/>. Records live in <see cref="SaveData.conditions"/>, one per vehicle id.
    /// Added to the bus by <see cref="VehicleHost"/>. No allocations per physics step.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class BusCondition : MonoBehaviour
    {
        BusController bus; Rigidbody rb; VehicleHost host;
        Vector3 lastPos, lastVel; bool primed;
        float appliedGrip = -1f; int warnedBrakes, warnedTyres, warnedEngine;
        readonly Dictionary<WheelCollider, (WheelFrictionCurve f, WheelFrictionCurve s)> baseFriction = new Dictionary<WheelCollider, (WheelFrictionCurve, WheelFrictionCurve)>();

        /// <summary>The record of the vehicle being driven. Re-bound when the save is reloaded (a load replaces every
        /// record object), so the bus and the garage always work on the record that is saved.</summary>
        public SaveData.VehicleCondition Current
        {
            get
            {
                if (cur != null && curSave != SaveData.Current) Rebind();
                return cur;
            }
        }
        SaveData.VehicleCondition cur; SaveData curSave; string curId;

        void Rebind()
        {
            curSave = SaveData.Current; cur = curSave.ConditionOf(curId);
            if (GameManager.I) GameManager.I.damage = cur.damage;   // the loaded record is authoritative
            warnedBrakes = Level(cur.brakes); warnedTyres = Level(cur.tyres); warnedEngine = Level(cur.engine);
            appliedGrip = -1f; Apply();
        }
        /// <summary>Paused wear (tests, cut-scenes).</summary>
        public bool frozen;

        (WheelFrictionCurve f, WheelFrictionCurve s) refFriction; bool haveRef;

        void Awake()
        {
            bus = GetComponent<BusController>(); rb = GetComponent<Rigidbody>(); host = GetComponent<VehicleHost>();
            // the built-in wheels' friction as set up, before any wear scaling: the base for every wheel, including the
            // wheels a mod vehicle clones from them (a clone copies already-scaled values)
            foreach (var a in bus.axles)
                foreach (var w in new[] { a.left, a.right })
                    if (w) { baseFriction[w] = (w.forwardFriction, w.sidewaysFriction); if (!haveRef) { refFriction = baseFriction[w]; haveRef = true; } }
        }

        void OnEnable() { if (host) host.OnVehicleChanged += OnVehicleChanged; }
        void OnDisable() { if (host) host.OnVehicleChanged -= OnVehicleChanged; }

        void Start() => OnVehicleChanged(host ? host.ActiveId : ModSchema.BuiltInId);

        void OnVehicleChanged(string id)
        {
            if (cur != null && curSave == SaveData.Current && GameManager.I) cur.damage = GameManager.I.damage;   // keep the outgoing bus's damage
            curId = id; curSave = SaveData.Current; cur = curSave.ConditionOf(id);
            if (GameManager.I) GameManager.I.damage = Current.damage;
            warnedBrakes = Level(Current.brakes); warnedTyres = Level(Current.tyres); warnedEngine = Level(Current.engine);   // no warning for an old state
            appliedGrip = -1f; primed = false;
            Apply();
        }

        static int Level(float v) => v < ConditionModel.WarnWorn ? 2 : v < ConditionModel.WarnSoon ? 1 : 0;

        /// <summary>Applies the current condition to the bus (factors and tyre stiffness). Called after a vehicle change or a repair.</summary>
        public void Apply()
        {
            if (Current == null || !bus) return;
            bus.brakeFactor = ConditionModel.BrakeFactor(Current.brakes);
            bus.engineFactor = ConditionModel.EngineFactor(Current.engine);
            float grip = ConditionModel.GripFactor(Current.tyres);
            if (Mathf.Abs(grip - appliedGrip) < 0.002f) return;
            appliedGrip = grip;
            foreach (var a in bus.axles)
                foreach (var w in new[] { a.left, a.right })   // rare (≤ once per 0.7 % of tyre wear), not per step
                {
                    if (!w) continue;
                    if (!baseFriction.TryGetValue(w, out var b)) { b = haveRef ? refFriction : (w.forwardFriction, w.sidewaysFriction); baseFriction[w] = b; }
                    var f = b.f; f.stiffness = b.f.stiffness * grip; w.forwardFriction = f;
                    var s = b.s; s.stiffness = b.s.stiffness * grip; w.sidewaysFriction = s;
                }
        }

        /// <summary>Tyre grip multiplier in use (tests).</summary>
        public float AppliedGrip => appliedGrip;

        void FixedUpdate()
        {
            if (Current == null || !bus) return;
            if (GameManager.I) Current.damage = GameManager.I.damage;
            float dt = Time.fixedDeltaTime; Vector3 p = rb.position, v = rb.linearVelocity;
            if (!primed || frozen || (GameManager.I && GameManager.I.Paused)) { lastPos = p; lastVel = v; primed = true; return; }
            float ds = Vector3.Distance(p, lastPos); lastPos = p;
            Vector3 acc = (v - lastVel) / dt; lastVel = v;
            if (ds > ConditionModel.MaxStepMetres || ds < 1e-4f) return;   // teleport or standing still
            float lat = Vector3.Dot(acc, transform.right);
            Current.brakes = Mathf.Max(0f, Current.brakes - ConditionModel.BrakeWear(ds, bus.Brake01));
            Current.tyres = Mathf.Max(0f, Current.tyres - ConditionModel.TyreWear(ds, lat));
            Current.engine = Mathf.Max(0f, Current.engine - ConditionModel.EngineWear(ds, dt, bus.Rpm01));
            Current.km += ds / 1000f;
            Apply();
            Warn(ref warnedBrakes, Current.brakes, "Brakes"); Warn(ref warnedTyres, Current.tyres, "Tyres"); Warn(ref warnedEngine, Current.engine, "Engine");
        }

        void Warn(ref int warned, float v, string part)
        {
            int l = Level(v); if (l <= warned) return;
            warned = l;
            GameManager.I?.Message(l == 2 ? $"{part} worn out ({v:0} %): service the bus in the garage" : $"{part} at {v:0} %: service soon", l == 2 ? MsgKind.Bad : MsgKind.Warn);
        }

        /// <summary>Repairs a part of the vehicle being driven or of another vehicle's record; charges the cost. Returns the ₹ paid.</summary>
        public int Repair(SaveData.VehicleCondition c, ConditionModel.Part part)
        {
            int cost = ConditionModel.RepairCost(c, part);
            if (cost <= 0) return 0;
            ConditionModel.Repair(c, part);
            GameManager.I?.AddMoney(-cost, "repair");
            if (c == Current)
            {
                if (part == ConditionModel.Part.Body && GameManager.I) GameManager.I.damage = 0f;
                int l = 0; if (part == ConditionModel.Part.Brakes) warnedBrakes = l; else if (part == ConditionModel.Part.Tyres) warnedTyres = l; else if (part == ConditionModel.Part.Engine) warnedEngine = l;
                Apply();
            }
            return cost;
        }
    }
}
