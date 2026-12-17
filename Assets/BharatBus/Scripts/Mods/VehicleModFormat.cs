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
            Unknown(d, warnings, F, "formatVersion", "dimensions", "modelTransform", "mass", "centreOfMass", "axles", "suspension", "bodyCollider", "driverEye", "seats", "wheels", "lights", "doors", "engine", "audio");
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
