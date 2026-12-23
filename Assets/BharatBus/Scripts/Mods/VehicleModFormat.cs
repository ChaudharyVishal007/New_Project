using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>manifest.json (format version 1). See Docs/VEHICLE_MOD_FORMAT.md.</summary>
    [Serializable]
    public class ModManifest
    {
        public int formatVersion; public string vehicleId, displayName, author, version, description, licence, model, vehicleConfig, preview;
    }

    [Serializable] public class AxleConfig { public float z, track, wheelRadius, maxSteerDeg = 40f; public bool steering, drive, dual; }
    [Serializable] public class DoorConfig { public string node; public Vector3 openOffset; public float openSeconds = 1.2f; }

    /// <summary>Optional vehicle.json 'powertrain' (P5-04). Null fields take <see cref="FormatDefaults"/>.</summary>
    public class PowertrainConfig
    {
        public Keyframe[] torqueCurve; public float? idleRpm, maxRpm, engineBrakeNm;
        public float[] gearRatios; public float? reverseRatio, finalDrive, shiftTime;
        public float? retarderNm, brakeTorque, maxSpeedKmh;

        /// <summary>What an imported vehicle gets for the values it leaves out (format version 1). Fixed, so retuning the built-in bus never changes a mod.</summary>
        public static BusController.Powertrain FormatDefaults => new BusController.Powertrain
        {
            torqueCurve = new[] { new Keyframe(600, 800), new Keyframe(1000, 1250), new Keyframe(1200, 1400), new Keyframe(1600, 1400), new Keyframe(1900, 1250), new Keyframe(2200, 1000), new Keyframe(2350, 0) },
            idleRpm = 600, maxRpm = 2200, engineBrakeNm = 380, gearRatios = new[] { 3.36f, 1.91f, 1.42f, 1.00f, 0.75f, 0.62f }, reverseRatio = 4.0f, finalDrive = 5.29f, shiftTime = 0.45f,
            retarderNm = 2400, brakeTorque = 17200, maxSpeedKmh = 80, manual = false,
        };

        /// <summary>This powertrain on top of <paramref name="b"/>. Imported vehicles are automatics (the format has no manual gearbox).</summary>
        public BusController.Powertrain Over(BusController.Powertrain b) => new BusController.Powertrain
        {
            torqueCurve = torqueCurve ?? b.torqueCurve, idleRpm = idleRpm ?? b.idleRpm, maxRpm = maxRpm ?? b.maxRpm, engineBrakeNm = engineBrakeNm ?? b.engineBrakeNm,
            gearRatios = gearRatios ?? b.gearRatios, reverseRatio = reverseRatio ?? b.reverseRatio, finalDrive = finalDrive ?? b.finalDrive, shiftTime = shiftTime ?? b.shiftTime,
            retarderNm = retarderNm ?? b.retarderNm, brakeTorque = brakeTorque ?? b.brakeTorque, maxSpeedKmh = maxSpeedKmh ?? b.maxSpeedKmh,
        };

        /// <summary>Short text for the garage, e.g. "600 Nm · 5-speed automatic · exhaust brake".</summary>
        public static string Summary(BusController.Powertrain p) =>
            $"{p.PeakNm:#,0} Nm · {p.gearRatios.Length}-speed {(p.manual ? "manual" : "automatic")} · {(p.retarderNm > 0 ? "retarder" : "exhaust brake")}";
    }

    /// <summary>vehicle.json (format version 1), validated. Positions are in the vehicle frame (+X right, +Y up, +Z forward; origin on the ground at the centre).</summary>
    [Serializable]
    public class VehicleConfig
    {
        public float length, width, height;
        public Vector3 modelPosition, modelRotation; public float modelScale = 1f;
        public float mass; public Vector3 centreOfMass;
        public List<AxleConfig> axles = new List<AxleConfig>();
        public float travel, rideFrequencyFront, rideFrequencyRear, dampingRatio, antiRollFront, antiRollRear;
        public Vector3 colliderCenter, colliderSize, driverEye;
        public bool useBuiltInWheels; public Dictionary<string, string> wheelNodes = new Dictionary<string, string>();
        public Dictionary<string, List<string>> lightNodes = new Dictionary<string, List<string>>();
        public List<Vector3> headlightBeams = new List<Vector3>();
        public List<DoorConfig> doors = new List<DoorConfig>();
        /// <summary>Optional passenger seats (8–90); 0 = not given, the game's default capacity applies (P5-02).</summary>
        public int seats;
        /// <summary>Optional engine, gearbox and brakes (P5-04); null = the HRTC bus's powertrain.</summary>
        public PowertrainConfig powertrain;
    }

    /// <summary>Strict parsing + validation of the two JSON files. Collects every problem; never guesses physics values.</summary>
    public static class ModSchema
    {
        public const string BuiltInId = "hrtc_himsuta";
        static readonly Regex IdRx = new Regex("^[a-z0-9_]{3,48}$");
        public static readonly string[] LightGroups = { "headlights", "brake", "reverse", "indicatorLeft", "indicatorRight" };

        public static ModManifest ParseManifest(string json, List<string> errors, List<string> warnings)
        {
            var d = Obj(json, "manifest.json", errors); if (d == null) return null;
            var m = new ModManifest
            {
                formatVersion = (int)Num(d, "formatVersion", errors, "manifest.json", 1, 1000),
                vehicleId = Str(d, "vehicleId", errors, "manifest.json", 3, 48, true),
                displayName = Str(d, "displayName", errors, "manifest.json", 1, 40, true),
                author = Str(d, "author", errors, "manifest.json", 0, 60, false),
                version = Str(d, "version", errors, "manifest.json", 0, 16, false),
                description = Str(d, "description", errors, "manifest.json", 0, 200, false),
                licence = Str(d, "licence", errors, "manifest.json", 0, 60, false),
                model = Str(d, "model", errors, "manifest.json", 1, 128, true),
                vehicleConfig = Str(d, "vehicleConfig", errors, "manifest.json", 1, 128, true),
                preview = Str(d, "preview", errors, "manifest.json", 0, 128, false),
            };
            if (m.formatVersion > 1) errors.Add($"This mod uses format version {m.formatVersion}; this game supports version 1. Update the game.");
            if (m.vehicleId != null && !IdRx.IsMatch(m.vehicleId)) errors.Add("manifest.json: vehicleId must be 3–48 characters of a–z, 0–9 or _.");
            if (m.vehicleId == BuiltInId) errors.Add($"manifest.json: '{BuiltInId}' is reserved for the built-in bus.");
            Unknown(d, warnings, "manifest.json", "formatVersion", "vehicleId", "displayName", "author", "version", "description", "licence", "model", "vehicleConfig", "preview");
            return m;
        }

        public static VehicleConfig ParseVehicle(string json, List<string> errors, List<string> warnings)
        {
            const string F = "vehicle.json";
            var d = Obj(json, F, errors); if (d == null) return null;
            var c = new VehicleConfig();
            if ((int)Num(d, "formatVersion", errors, F, 1, 1000) > 1) errors.Add("vehicle.json uses a newer format version; update the game.");
            var dim = Sub(d, "dimensions", errors, F, true);
            if (dim != null) { c.length = Num(dim, "length", errors, F, 6, 15); c.width = Num(dim, "width", errors, F, 2.0, 2.6); c.height = Num(dim, "height", errors, F, 2.5, 4.3); }
            var mt = Sub(d, "modelTransform", errors, F, false);
            if (mt != null)
            {
                if (mt.ContainsKey("position")) c.modelPosition = Vec(mt, "position", errors, F, 5);
                if (mt.ContainsKey("rotationEuler")) c.modelRotation = Vec(mt, "rotationEuler", errors, F, 360);
                if (mt.ContainsKey("scale")) c.modelScale = Num(mt, "scale", errors, F, 0.01, 100);
            }
            c.mass = Num(d, "mass", errors, F, 3000, 30000);
            c.centreOfMass = Vec(d, "centreOfMass", errors, F, 20);
            var axles = Arr(d, "axles", errors, F);
            if (axles != null)
            {
                if (axles.Count < 2 || axles.Count > 3) errors.Add($"vehicle.json: {axles.Count} axles; 2 or 3 are supported (3 = unpowered tag axle).");
                foreach (var o in axles)
                {
                    if (!(o is Dictionary<string, object> a)) { errors.Add("vehicle.json: each axle must be an object."); continue; }
                    var ax = new AxleConfig
                    {
                        z = Num(a, "z", errors, F, -8, 8), track = Num(a, "track", errors, F, 1.6, 2.4), wheelRadius = Num(a, "wheelRadius", errors, F, 0.35, 0.65),
                        steering = Bool(a, "steering", errors, F), drive = Bool(a, "drive", errors, F), dual = a.TryGetValue("dual", out var du) && du is bool db && db,
                    };
                    if (a.ContainsKey("maxSteerDeg")) ax.maxSteerDeg = Num(a, "maxSteerDeg", errors, F, 20, 50);
                    c.axles.Add(ax);
                }
            }
            var su = Sub(d, "suspension", errors, F, true);
            if (su != null)
            {
                c.travel = Num(su, "travel", errors, F, 0.10, 0.50); c.rideFrequencyFront = Num(su, "rideFrequencyFront", errors, F, 0.8, 2.5);
                c.rideFrequencyRear = Num(su, "rideFrequencyRear", errors, F, 0.8, 2.5); c.dampingRatio = Num(su, "dampingRatio", errors, F, 0.2, 0.8);
                c.antiRollFront = Num(su, "antiRollFront", errors, F, 0, 60000); c.antiRollRear = Num(su, "antiRollRear", errors, F, 0, 60000);
            }
            var bc = Sub(d, "bodyCollider", errors, F, true);
            if (bc != null) { c.colliderCenter = Vec(bc, "center", errors, F, 20); c.colliderSize = Vec(bc, "size", errors, F, 20); }
            c.driverEye = Vec(d, "driverEye", errors, F, 20);
            if (d.ContainsKey("seats")) c.seats = Mathf.RoundToInt(Num(d, "seats", errors, F, 8, 90));
            var wh = Sub(d, "wheels", errors, F, true);
            if (wh != null)
            {
                c.useBuiltInWheels = Bool(wh, "useBuiltInWheels", errors, F);
                var wn = Sub(wh, "nodes", errors, F, false);
                if (wn != null) foreach (var kv in wn) if (kv.Value is string s) c.wheelNodes[kv.Key] = s;
            }
            var li = Sub(d, "lights", errors, F, false);
            if (li != null)
            {
                foreach (var g in LightGroups)
                    if (li.TryGetValue(g, out var lv) && lv is List<object> ll) { var names = new List<string>(); foreach (var x in ll) if (x is string s) names.Add(s); c.lightNodes[g] = names; }
                if (li.TryGetValue("headlightBeams", out var hb) && hb is List<object> hl)
                    foreach (var x in hl) { if (x is List<object> v3 && v3.Count == 3 && v3[0] is double a && v3[1] is double b && v3[2] is double cc) c.headlightBeams.Add(new Vector3((float)a, (float)b, (float)cc)); }
                if (c.headlightBeams.Count > 2) errors.Add("vehicle.json: at most 2 headlightBeams.");
            }
            var doors = d.TryGetValue("doors", out var dv) ? dv as List<object> : null;
            if (doors != null)
            {
                if (doors.Count > 2) errors.Add("vehicle.json: at most 2 doors.");
                foreach (var o in doors)
                    if (o is Dictionary<string, object> dd)
                    {
                        var door = new DoorConfig { node = Str(dd, "node", errors, F, 1, 128, true), openOffset = Vec(dd, "openOffset", errors, F, 1.5) };
                        if (dd.ContainsKey("openSeconds")) door.openSeconds = Num(dd, "openSeconds", errors, F, 0.3, 5);
                        c.doors.Add(door);
                    }
            }
            var pt = Sub(d, "powertrain", errors, F, false);
            if (pt != null) c.powertrain = ParsePowertrain(pt, c, errors, warnings);
            Unknown(d, warnings, F, "formatVersion", "dimensions", "modelTransform", "mass", "centreOfMass", "axles", "suspension", "bodyCollider", "driverEye", "seats", "wheels", "lights", "doors", "powertrain", "engine", "audio");
            if (errors.Count == 0) CrossCheck(c, errors);
            return c;
        }

        /// <summary>Physical consistency between fields (no silent corrections).</summary>
        static void CrossCheck(VehicleConfig c, List<string> errors)
        {
            float halfL = c.length / 2f, halfW = c.width / 2f;
            int steer = 0, drive = 0;
            for (int i = 0; i < c.axles.Count; i++)
            {
                var a = c.axles[i];
                if (a.steering) steer++; if (a.drive) drive++;
                if (Mathf.Abs(a.z) + a.wheelRadius > halfL) errors.Add($"Axle {i + 1} (z {a.z:0.00} m) sticks out of the {c.length:0.0} m body.");
                if (a.track > c.width) errors.Add($"Axle {i + 1} track {a.track:0.00} m is wider than the body ({c.width:0.00} m).");
                if (a.track / 2f + 0.15f > halfW + 0.05f) errors.Add($"Axle {i + 1}: wheels at ±{a.track / 2f:0.00} m stick out of the body sides.");
                if (a.steering && a.drive) errors.Add($"Axle {i + 1}: a steering axle cannot also be the drive axle in this game.");
                if (i > 0 && a.steering) errors.Add($"Axle {i + 1}: only the first (front) axle may steer.");
                if (i > 0 && c.axles[i - 1].z - a.z < (i == 2 ? 1.2f : 2.5f)) errors.Add($"Axles {i} and {i + 1} are too close or out of order (front axle first; ≥ 2.5 m wheelbase, ≥ 1.2 m tandem).");
                if (i == 2 && a.drive) errors.Add("Axle 3 (tag axle) must not be driven.");
            }
            if (c.axles.Count >= 2 && steer != 1) errors.Add("Exactly one axle (the front) must steer.");
            if (c.axles.Count >= 2 && drive < 1) errors.Add("At least one axle must be driven.");
            var cs = c.colliderSize; var cc = c.colliderCenter;
            if (cs.x <= 0 || cs.y <= 0 || cs.z <= 0) errors.Add("bodyCollider size must be positive.");
            if (cs.x > c.width + 0.2f || cs.y > c.height + 0.2f || cs.z > c.length + 0.2f) errors.Add("bodyCollider is larger than the vehicle dimensions.");
            if (cc.y - cs.y / 2f < 0.15f) errors.Add("bodyCollider reaches the ground; its bottom must be at least 0.15 m up (wheels carry the bus).");
            var com = c.centreOfMass;
            if (Mathf.Abs(com.x) > cs.x / 2f || Mathf.Abs(com.z - cc.z) > cs.z / 2f || com.y < 0.4f || com.y > 2.0f) errors.Add("centreOfMass must be inside the body and 0.4–2.0 m high.");
            var e = c.driverEye;
            if (Mathf.Abs(e.x) > halfW || Mathf.Abs(e.z) > halfL || e.y < 1.2f || e.y > 3.2f) errors.Add("driverEye must be inside the body and 1.2–3.2 m high.");
            if (!c.useBuiltInWheels)
            {
                string[] need = c.axles.Count == 3 ? new[] { "FL", "FR", "RL", "RR", "TL", "TR" } : new[] { "FL", "FR", "RL", "RR" };
                foreach (var k in need) if (!c.wheelNodes.ContainsKey(k)) errors.Add($"wheels.nodes.{k} is required when useBuiltInWheels is false.");
            }
        }

        // ---- typed accessors (all failures are collected, never defaulted)
        static PowertrainConfig ParsePowertrain(Dictionary<string, object> pt, VehicleConfig c, List<string> errors, List<string> warnings)
        {
            const string P = "vehicle.json powertrain";
            var p = new PowertrainConfig();
            float? Opt(Dictionary<string, object> d, string k, double min, double max) => d.ContainsKey(k) ? Num(d, k, errors, P, min, max) : (float?)null;
            var en = Sub(pt, "engine", errors, P, false);
            if (en != null)
            {
                if (en.ContainsKey("torqueCurve"))
                {
                    var l = Arr(en, "torqueCurve", errors, P);
                    if (l != null)
                    {
                        var keys = new List<Keyframe>();
                        foreach (var o in l)
                            if (o is List<object> q && q.Count == 2 && q[0] is double r && q[1] is double nm)
                            {
                                if (r < 300 || r > 4000 || nm < 0 || nm > 4000) errors.Add($"{P}: torqueCurve point [{r}, {nm}] is outside 300–4000 rpm, 0–4000 Nm.");
                                if (keys.Count > 0 && r <= keys[keys.Count - 1].time) errors.Add($"{P}: torqueCurve rpm values must increase.");
                                keys.Add(new Keyframe((float)r, (float)nm));
                            }
                            else errors.Add($"{P}: each torqueCurve point must be [rpm, Nm].");
                        if (keys.Count < 3 || keys.Count > 16) errors.Add($"{P}: torqueCurve needs 3–16 points.");
                        p.torqueCurve = keys.ToArray();
                    }
                    if (!en.ContainsKey("idleRpm") || !en.ContainsKey("maxRpm")) errors.Add($"{P}: a torqueCurve needs idleRpm and maxRpm.");
                }
                p.idleRpm = Opt(en, "idleRpm", 400, 1000); p.maxRpm = Opt(en, "maxRpm", 1500, 4000); p.engineBrakeNm = Opt(en, "engineBrakeNm", 0, 1500);
                if (p.idleRpm.HasValue && p.maxRpm.HasValue && p.idleRpm >= p.maxRpm - 500) errors.Add($"{P}: maxRpm must be at least 500 above idleRpm.");
                if (p.torqueCurve != null && p.torqueCurve.Length >= 3 && p.idleRpm.HasValue && p.maxRpm.HasValue
                    && (p.torqueCurve[0].time > p.idleRpm || p.torqueCurve[p.torqueCurve.Length - 1].time < p.maxRpm))
                    errors.Add($"{P}: torqueCurve must cover idleRpm to maxRpm.");
                Unknown(en, warnings, P + ".engine", "torqueCurve", "idleRpm", "maxRpm", "engineBrakeNm");
            }
            var gb = Sub(pt, "gearbox", errors, P, false);
            if (gb != null)
            {
                if (gb.ContainsKey("ratios"))
                {
                    var l = Arr(gb, "ratios", errors, P);
                    if (l != null)
                    {
                        var r = new List<float>();
                        foreach (var o in l) if (o is double x) { if (x < 0.4 || x > 8) errors.Add($"{P}: gear ratio {x} is outside 0.4–8."); r.Add((float)x); } else errors.Add($"{P}: gear ratios must be numbers.");
                        if (r.Count < 4 || r.Count > 8) errors.Add($"{P}: the automatic gearbox needs 4–8 forward ratios.");
                        for (int i = 1; i < r.Count; i++) if (r[i] >= r[i - 1]) { errors.Add($"{P}: gear ratios must decrease from 1st to top."); break; }
                        p.gearRatios = r.ToArray();
                    }
                }
                p.reverseRatio = Opt(gb, "reverseRatio", 2, 8); p.finalDrive = Opt(gb, "finalDrive", 2, 10); p.shiftTime = Opt(gb, "shiftTime", 0.2, 1.5);
                Unknown(gb, warnings, P + ".gearbox", "type", "ratios", "reverseRatio", "finalDrive", "shiftTime");
                if (gb.TryGetValue("type", out var ty) && !(ty is string ts && ts == "automatic")) errors.Add($"{P}: gearbox type must be \"automatic\" (the only type in format version 1).");
            }
            p.retarderNm = Opt(pt, "retarderNm", 0, 6000); p.brakeTorque = Opt(pt, "brakeTorque", 5000, 60000); p.maxSpeedKmh = Opt(pt, "maxSpeedKmh", 40, 100);
            Unknown(pt, warnings, P, "engine", "gearbox", "retarderNm", "brakeTorque", "maxSpeedKmh");
            // a vehicle that cannot reach 60 km/h on the flat is allowed (slow buses exist), with a warning
            if (errors.Count == 0 && p.maxRpm.HasValue && p.gearRatios != null && p.finalDrive.HasValue && c.axles.Count > 0)
            {
                float r = c.axles[c.axles.Count - 1].wheelRadius;
                float kmh = p.maxRpm.Value * Mathf.PI / 30f * r / (p.gearRatios[p.gearRatios.Length - 1] * p.finalDrive.Value) * 3.6f;
                if (kmh < 60f) warnings.Add($"{P}: top gear at maxRpm gives only {kmh:0} km/h.");
            }
            return p;
        }

        static Dictionary<string, object> Obj(string json, string file, List<string> errors)
        {
            try { if (MiniJson.Parse(json) is Dictionary<string, object> d) return d; errors.Add($"{file} must be a JSON object."); }
            catch (FormatException e) { errors.Add($"{file} is not valid JSON: {e.Message}"); }
            return null;
        }
        static Dictionary<string, object> Sub(Dictionary<string, object> d, string k, List<string> e, string f, bool req)
        {
            if (d.TryGetValue(k, out var v) && v is Dictionary<string, object> s) return s;
            if (req || d.ContainsKey(k)) e.Add($"{f}: '{k}' must be an object."); return null;
        }
        static List<object> Arr(Dictionary<string, object> d, string k, List<string> e, string f)
        { if (d.TryGetValue(k, out var v) && v is List<object> l) return l; e.Add($"{f}: '{k}' must be an array."); return null; }
        static float Num(Dictionary<string, object> d, string k, List<string> e, string f, double min, double max)
        {
            if (!d.TryGetValue(k, out var v) || !(v is double x)) { e.Add($"{f}: '{k}' is required and must be a number."); return 0; }
            if (x < min || x > max) e.Add($"{f}: '{k}' = {x} is outside {min}–{max}.");
            return (float)x;
        }
        static bool Bool(Dictionary<string, object> d, string k, List<string> e, string f)
        { if (d.TryGetValue(k, out var v) && v is bool b) return b; e.Add($"{f}: '{k}' must be true or false."); return false; }
        static string Str(Dictionary<string, object> d, string k, List<string> e, string f, int min, int max, bool req)
        {
            if (!d.TryGetValue(k, out var v) || v == null) { if (req) e.Add($"{f}: '{k}' is required."); return null; }
            if (!(v is string s)) { e.Add($"{f}: '{k}' must be text."); return null; }
            if (s.Length < min || s.Length > max) e.Add($"{f}: '{k}' must be {min}–{max} characters.");
            return s;
        }
        static Vector3 Vec(Dictionary<string, object> d, string k, List<string> e, string f, double lim)
        {
            if (d.TryGetValue(k, out var v) && v is List<object> l && l.Count == 3 && l[0] is double a && l[1] is double b && l[2] is double c)
            {
                if (Math.Abs(a) > lim || Math.Abs(b) > lim || Math.Abs(c) > lim) e.Add($"{f}: '{k}' values must be within ±{lim}.");
                return new Vector3((float)a, (float)b, (float)c);
            }
            e.Add($"{f}: '{k}' must be [x, y, z]."); return Vector3.zero;
        }
        static void Unknown(Dictionary<string, object> d, List<string> w, string f, params string[] known)
        { var set = new HashSet<string>(known); foreach (var k in d.Keys) if (!set.Contains(k)) w.Add($"{f}: unknown field '{k}' ignored."); }
    }
}
