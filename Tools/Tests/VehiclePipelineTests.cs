// Vehicle pipeline (Edit or Play mode): every traffic vehicle built by Tools/Blender/build_vehicle.py, i.e. every
// Traffic_<Name>.traffic.json sidecar in Assets/BharatBus/Art/Traffic/Living, arrives in Unity as a working traffic prefab
// that matches its spec.
//   unity command script run --file Tools/Tests/VehiclePipelineTests.cs --entry VehiclePipelineTests.Run --timeout 300
// Per vehicle:
//   P1 prefab with TrafficVehicle, LODGroup (3 LODs), BoxCollider, kinematic Rigidbody, TrafficLights, layer Vehicles
//   P2 size: collider length / height within 3 % of the spec, width within 3 % of 92 % of the spec width
//   P3 wheels: the built count, every axle at its spec position (3 cm), front and rearmost track (3 cm), radius (1.5 cm)
//   P4 the front wheel(s) steer: steer pivots ahead of the centre (two for cars, buses, trucks; the fork for two-wheelers)
//   P5 triangles within the spec's LOD0 / LOD1 / LOD2 budgets (wheels counted in LOD0 and LOD1, lamps in LOD0)
//   P6 lamps: 4 submeshes; head lamps in the front half, tail lamps in the rear half (prefab space, +Z forward)
//   P7 materials: body slot 0 is a shared traffic paint, the glass slot is transparent, paint variants present
//   P8 wheel tyre treads face outward
// No sidecars at all is a FAIL (nothing was integrated).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BharatBus;
using UnityEditor;
using UnityEngine;

public static class VehiclePipelineTests
{
    [System.Serializable] class Sidecar
    {
        public string name, id, kind, audioProfile; public float length, width, height, wheelbase, wheelRadius, trackFront, trackRear;
        public int lod0Budget, lod1Budget, lod2Budget, wheelCount; public string[] paintNames; public float[] paintWeights; public float[] axleZ;
    }

    const string Dir = "Assets/BharatBus/Art/Traffic/Living";

    static int Tris(Renderer r) { if (!r) return 0; var m = r.GetComponent<MeshFilter>().sharedMesh; int t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (int)m.GetIndexCount(i) / 3; return t; }

    public static string Run()
    {
        int pass = 0, fail = 0; var lines = new List<string>();
        void Check(bool ok, string what) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {what}"); }
        var files = Directory.GetFiles(Dir, "Traffic_*.traffic.json");
        Check(files.Length > 0, $"pipeline vehicles found: {files.Length}");
        foreach (var f in files)
        {
            var sc = JsonUtility.FromJson<Sidecar>(File.ReadAllText(f)); string n = sc.name;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/Traffic_{n}.prefab");
            if (!prefab) { Check(false, $"P1 {n}: prefab missing"); continue; }
            var tv = prefab.GetComponent<TrafficVehicle>(); var lg = prefab.GetComponent<LODGroup>(); var bc = prefab.GetComponent<BoxCollider>();
            var rb = prefab.GetComponent<Rigidbody>(); var tl = prefab.GetComponent<TrafficLights>();
            Check(tv && lg && lg.GetLODs().Length == 3 && bc && rb && rb.isKinematic && tl && prefab.layer == LayerMask.NameToLayer("Vehicles"),
                  $"P1 {n}: TrafficVehicle {(bool)tv}, LODs {(lg ? lg.GetLODs().Length : 0)}, collider {(bool)bc}, kinematic {(rb && rb.isKinematic)}, lights {(bool)tl}");
            if (!tv || !lg || !bc) continue;
            Vector3 s = bc.size;
            Check(Mathf.Abs(s.z - sc.length) <= 0.03f * sc.length && Mathf.Abs(s.y - sc.height) <= 0.03f * sc.height && Mathf.Abs(s.x - 0.92f * sc.width) <= 0.03f * sc.width,
                  $"P2 {n}: collider {s.x:0.00} x {s.y:0.00} x {s.z:0.00} m vs spec L {sc.length:0.00} W {sc.width:0.00} (x0.92) H {sc.height:0.00}");
            var root = prefab.transform; var wp = tv.wheels.Select(w => root.InverseTransformPoint(w.position)).ToArray();
            if (wp.Length == sc.wheelCount && wp.Length >= 2)
            {
                // the prefab may be offset along z from the model origin: compare axle spacing, anchored at the front axle
                float zf = wp.Max(p => p.z); float off = zf - sc.axleZ[0];
                bool axlesOk = sc.axleZ.All(az => wp.Any(p => Mathf.Abs(p.z - off - az) <= 0.03f));
                var front = wp.Where(p => p.z > zf - 0.3f).ToArray(); float zr = wp.Min(p => p.z); var rear = wp.Where(p => p.z < zr + 0.3f).ToArray();
                float tf = front.Max(p => p.x) - front.Min(p => p.x), tr = rear.Max(p => p.x) - rear.Min(p => p.x);
                bool two = tv.twoWheeler || wp.Length == 3;
                bool trackOk = two || (Mathf.Abs(tf - sc.trackFront) <= 0.03f && Mathf.Abs(tr - sc.trackRear) <= 0.03f);
                Check(axlesOk && trackOk && Mathf.Abs(tv.wheelRadius - sc.wheelRadius) <= 0.015f,
                      $"P3 {n}: {wp.Length} wheels, axles {(axlesOk ? "at spec" : "OFF")} ({string.Join(", ", sc.axleZ.Select(a => a.ToString("0.00")))}), track {tf:0.000}/{tr:0.000} ({sc.trackFront:0.000}/{sc.trackRear:0.000}), radius {tv.wheelRadius:0.000} ({sc.wheelRadius:0.000})");
                int want = tv.twoWheeler ? 1 : front.Length;
                Check(tv.steerPivots != null && tv.steerPivots.Length == want && tv.steerPivots.All(p => root.InverseTransformPoint(p.position).z > 0f),
                      $"P4 {n}: {(tv.steerPivots == null ? 0 : tv.steerPivots.Length)} steer pivots ahead of the centre (expected {want})");
            }
            else Check(false, $"P3 {n}: {wp.Length} wheels (spec {sc.wheelCount})");
            var lods = lg.GetLODs(); var wheels = tv.wheels.Select(w => w.GetComponent<Renderer>()).ToArray();
            int t0 = lods[0].renderers.Sum(Tris), t1 = lods[1].renderers.Sum(Tris), t2 = lods[2].renderers.Sum(Tris);
            Check(t0 <= sc.lod0Budget && t1 <= sc.lod1Budget && t2 <= sc.lod2Budget, $"P5 {n}: LOD0 {t0}/{sc.lod0Budget}, LOD1 {t1}/{sc.lod1Budget}, LOD2 {t2}/{sc.lod2Budget}");
            var lamps = tl.lamps.FirstOrDefault(); var lm = lamps ? lamps.GetComponent<MeshFilter>().sharedMesh : null;
            if (lm && lm.subMeshCount == 4)
            {
                Vector3 C(int sm) { var idx = lm.GetTriangles(sm); var v = lm.vertices; var c = Vector3.zero; foreach (var i in idx) c += v[i]; return root.InverseTransformPoint(lamps.transform.TransformPoint(c / Mathf.Max(1, idx.Length))); }
                Vector3 head = C(0), tail = C(1);
                Check(head.z > 0.2f * sc.length && tail.z < -0.2f * sc.length, $"P6 {n}: head lamps at z {head.z:+0.00;-0.00}, tail lamps at z {tail.z:+0.00;-0.00} (length {sc.length:0.00})");
            }
            else Check(false, $"P6 {n}: lamp mesh with {(lm ? lm.subMeshCount : 0)} submeshes (expected 4)");
            var body = lods[0].renderers.FirstOrDefault(r => r.name == "Body");
            var mats = body ? body.sharedMaterials : new Material[0];
            bool paint0 = mats.Length > 0 && mats[0] && mats[0].name.StartsWith("M_TrafficPaint_");
            var glass = mats.FirstOrDefault(m => m && m.name == "M_TrafficGlass");
            bool transparent = glass && glass.renderQueue >= 3000 && glass.GetFloat("_Surface") > 0.5f;
            var tp = prefab.GetComponent<TrafficPaint>();
            Check(paint0 && transparent && tp && tp.paints.Length == sc.paintNames.Length,
                  $"P7 {n}: slot 0 {(mats.Length > 0 && mats[0] ? mats[0].name : "-")}, glass {(glass ? (transparent ? "transparent" : "OPAQUE") : "missing")}, paints {(tp ? tp.paints.Length : 0)}/{sc.paintNames.Length}");
            // P8: tyres face outward (a mirrored wheel once came out inside out; Blender draws both sides and hides it)
            var badW = new List<string>();
            foreach (var w in prefab.GetComponentsInChildren<MeshFilter>(true).Where(x => x.name.StartsWith("Wheel_")))
            {
                var vs = w.sharedMesh.vertices; var ts = w.sharedMesh.triangles; float outA = 0f, inA = 0f; float r = sc.wheelRadius;
                for (int t = 0; t < ts.Length; t += 3)
                {
                    Vector3 P(int k) => prefab.transform.InverseTransformVector(w.transform.TransformVector(vs[ts[t + k]]));
                    Vector3 a = P(0), b = P(1), c = P(2), m = (a + b + c) / 3f, cr = Vector3.Cross(b - a, c - a); m.x = 0f;
                    if (m.magnitude < r * 0.93f) continue;                       // tread only
                    float d = Vector3.Dot(cr, m.normalized) * 0.5f; if (d > 0) outA += d; else inA -= d;
                }
                if (outA <= 0f || inA > outA * 0.05f) badW.Add($"{w.name} out {outA:0.000} in {inA:0.000} m2");
            }
            Check(badW.Count == 0, $"P8 {n}: tyre treads face outward{(badW.Count > 0 ? ": " + string.Join(", ", badW) : "")}");
        }
        return $"Vehicle pipeline tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
