using System.Collections.Generic;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>
    /// Fits the player's workshop parts to the bus being driven and runs their lamps. Parts are visual only: mass, handling, glass,
    /// colliders and the vehicle files are untouched, and a bus without parts costs nothing. The choice is stored per vehicle
    /// (<see cref="SaveData.VehicleParts"/>). Body parts are merged per material and lamp group to keep draw calls low.
    /// </summary>
    public class WorkshopFitter : MonoBehaviour
    {
        public static WorkshopFitter I { get; private set; }
        /// <summary>In the workshop every fitted lamp is lit, so the player sees what they chose.</summary>
        public bool Preview;
        public SaveData.VehicleParts Record => SaveData.Current.PartsOf(host.ActiveId);
        /// <summary>False for player-imported vehicles: their body has not been measured.</summary>
        public bool Supported => host && WorkshopCatalogue.Buses.ContainsKey(host.ActiveId) && WorkshopSurface.Of(host.ActiveId) != null;
        /// <summary>Everything fitted now (tests).</summary>
        public IReadOnlyList<GameObject> Parts => made;

        VehicleHost host; BusController bus; BusLights lights;
        readonly List<GameObject> made = new List<GameObject>(); readonly List<Object> owned = new List<Object>();
        class Lamp { public string group; public Material m; public Color lit; public bool unlit; }
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly Dictionary<(string, string), List<CombineInstance>> batch = new Dictionary<(string, string), List<CombineInstance>>();
        static readonly int Emission = Shader.PropertyToID("_EmissionColor"), BaseColor = Shader.PropertyToID("_BaseColor");
        WorkshopCatalogue.Mounts mt; WorkshopSurface sf;

        void Awake() { I = this; host = GetComponent<VehicleHost>(); bus = GetComponent<BusController>(); lights = GetComponent<BusLights>(); }
        void OnEnable() { if (host) host.OnVehicleChanged += Changed; }
        void OnDisable() { if (host) host.OnVehicleChanged -= Changed; }
        void Start() => Rebuild();
        void OnDestroy() { Clear(); if (I == this) I = null; }
        void Changed(string _) => Rebuild();

        public bool IsFitted(string id) => Record.fitted.Contains(id);

        /// <summary>Fits or takes off a part; another part in the same place is taken off.</summary>
        public void Toggle(string id)
        {
            var item = WorkshopCatalogue.Find(id); if (item == null || !Supported) return;
            var r = Record; bool had = r.fitted.Contains(id);
            r.fitted.RemoveAll(f => { var o = WorkshopCatalogue.Find(f); return o == null || o.slot == item.slot; });
            if (!had) r.fitted.Add(id);
            SaveData.Save(); Rebuild();
        }
        public void RemoveAll() { Record.fitted.Clear(); Record.horn = ""; SaveData.Save(); Rebuild(); if (WorkshopColours.I) WorkshopColours.I.Reset(); }

        void Clear()
        {
            foreach (var g in made) if (g) { g.SetActive(false); Destroy(g); }
            foreach (var o in owned) if (o) Destroy(o);
            made.Clear(); owned.Clear(); lamps.Clear(); batch.Clear();
        }

        /// <summary>Takes everything off and fits the saved parts of the current bus.</summary>
        public void Rebuild()
        {
            Clear(); if (!Supported) return;
            mt = WorkshopCatalogue.Buses[host.ActiveId]; sf = WorkshopSurface.Of(host.ActiveId);
            foreach (var id in Record.fitted)
                switch (id)
                {
                    case "Wheel_AlloyTen": case "Wheel_AlloyBlack": case "Wheel_ChromeCap": Wheels(id, false); break;
                    case "Tyre_Letters": case "Tyre_RingWhite": case "Tyre_RingRed": case "Tyre_RingYellow": Wheels(id, true); break;
                    case "Lamp_FogYellow": case "Lamp_FogWhite": foreach (var s in new[] { -1f, 1f }) Front(id, "fog", s * mt.fog.x, mt.fog.y, mt.fog.y + 0.1f); break;
                    case "Lamp_RoofBar": Put(id, "bar", new Vector3(0, mt.barFixedY ? mt.bar.y : sf.RoofY(0.42f, mt.bar.z), mt.bar.z)); break;
                    case "Lamp_Marker": foreach (var x in mt.markerX) Put(id, "marker", new Vector3(x, sf.RoofY(x, mt.markerZ) - 0.004f, mt.markerZ), Slope(x, mt.markerZ)); break;
                    case "Lamp_Beacon": foreach (var s in new[] { -1f, 1f }) Put(id, "beacon", new Vector3(s * mt.beacon.x, sf.RoofY(s * mt.beacon.x, mt.beacon.y) - 0.006f, mt.beacon.y)); break;
                    case "Guard_Chrome": Put(id, null, new Vector3(0, mt.guardY, Mathf.Max(sf.FrontZ(0, mt.guardY + 0.05f), sf.FrontZ(0, mt.guardY + 0.15f)) + 0.055f)); break;
                    case "Decor_Garland": Put(id, null, new Vector3(0, mt.garlandY, 0), Quaternion.identity, v => new Vector3(v.x, v.y, v.z + sf.FrontZ(v.x, v.y) + 0.004f)); break;
                    case "Decor_NazarBattu": Front(id, null, 0, mt.garlandY - 0.25f, mt.garlandY - 0.3f); break;
                    case "Decor_Paranda": foreach (var s in new[] { -1f, 1f }) Front(id, null, s * mt.tasselX, mt.hangY, mt.hangY); break;
                    case "Decor_DashTrishul": Put(id, null, sf.dash); break;
                    case "St_Mahadev": Sticker(id, 0, mt.bandY, mt.bandW, mt.bandW / 8f, 0); break;
                    case "St_MataScreen": Sticker(id, 0, mt.bandY, 1.1f, 0.275f, 0); break;
                    case "St_Trishul": foreach (var f in new[] { 1, 2 }) Sticker(id, mt.sideZYH.x, mt.sideZYH.y, mt.sideZYH.z, mt.sideZYH.z, f); break;
                    case "St_Hills": foreach (var f in new[] { 1, 2 }) Sticker(id, mt.hillsZYL.x, mt.hillsZYL.y, mt.hillsZYL.z, mt.hillsZYL.z / 8f, f); break;
                    case "St_Om": Sticker(id, mt.omXYS.x, mt.omXYS.y, mt.omXYS.z, mt.omXYS.z, 3); break;
                    case "St_Devbhoomi": case "St_Mata": Sticker(id, mt.wordXYW.x, mt.wordXYW.y, mt.wordXYW.z, mt.wordXYW.z / 4f, 3); break;
                    case "Led_Side": foreach (var right in new[] { false, true }) SideStrip(right); break;
                    case "Led_Front": Frame(mt.ledFront, true); break;
                    case "Led_Rear": Frame(mt.ledRear, false); break;
                    case "Led_Under": Glow(); break;
                }
            Flush(); Light();
        }

        // ---------------- placing
        Quaternion Slope(float x, float z) => Quaternion.LookRotation(new Vector3(0, sf.RoofY(x, z + 0.1f) - sf.RoofY(x, z - 0.1f), 0.2f), new Vector3(sf.RoofY(x - 0.1f, z) - sf.RoofY(x + 0.1f, z), 0.2f, 0));
        void Front(string id, string group, float x, float y, float ySurface) => Put(id, group, new Vector3(x, y, sf.FrontZ(x, ySurface) - 0.004f));

        static Mesh MeshOf(string id, out Material[] mats)
        {
            var p = Resources.Load<GameObject>("Workshop/" + id); mats = p ? p.GetComponent<MeshRenderer>().sharedMaterials : null; return p ? p.GetComponent<MeshFilter>().sharedMesh : null;
        }

        void Put(string id, string group, Vector3 pos, Quaternion? rot = null, System.Func<Vector3, Vector3> bend = null)
        {
            var mesh = MeshOf(id, out var mats); if (!mesh) return;
            var m = Matrix4x4.TRS(pos, rot ?? Quaternion.identity, Vector3.one);
            if (bend != null)
            {
                mesh = Instantiate(mesh); owned.Add(mesh); var v = mesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = bend(m.MultiplyPoint3x4(v[i]));
                mesh.vertices = v; m = Matrix4x4.identity;
            }
            for (int i = 0; i < mats.Length; i++) Add(mats[i].name, IsLens(mats[i].name) ? group : null, mesh, i, m);
        }
        static bool IsLens(string n) => n == "W_White" || n == "W_Amber" || n == "W_Yellow";
        void Add(string mat, string group, Mesh mesh, int sub, Matrix4x4 m)
        {
            var k = (mat, group); if (!batch.TryGetValue(k, out var l)) batch[k] = l = new List<CombineInstance>();
            l.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = m });
        }

        void Flush()
        {
            foreach (var kv in batch)
            {
                var mesh = new Mesh { name = "Workshop_" + kv.Key.Item1, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.CombineMeshes(kv.Value.ToArray(), true, true); owned.Add(mesh);
                var g = new GameObject("Workshop_" + kv.Key.Item1 + (kv.Key.Item2 != null ? "_" + kv.Key.Item2 : ""), typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(transform, false); g.layer = gameObject.layer; made.Add(g);
                g.GetComponent<MeshFilter>().sharedMesh = mesh; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = Mat(kv.Key.Item1, kv.Key.Item2);
                r.shadowCastingMode = kv.Key.Item1.StartsWith("W_") ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            batch.Clear();
        }
        Material Mat(string name, string group)
        {
            var src = Resources.Load<Material>("Workshop/Materials/" + name); if (group == null) return src;
            var m = new Material(src); owned.Add(m); lamps.Add(new Lamp { group = group, m = m, lit = src.GetColor(BaseColor), unlit = !m.HasProperty(Emission) || name.StartsWith("Led") }); return m;
        }

        /// <param name="tyre">side-wall paint, modelled at its true distance from the wheel centre; covers stand on the rim</param>
        void Wheels(string id, bool tyre)
        {
            var mesh = MeshOf(id, out var mats); if (!mesh) return;
            foreach (var ax in bus.axles) foreach (var (w, left) in new[] { (ax.leftMesh, true), (ax.rightMesh, false) })
            {
                if (!w) continue;
                var g = new GameObject("Workshop_" + id, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(w, false); g.layer = gameObject.layer; made.Add(g);
                g.transform.localPosition = new Vector3((left ? -1f : 1f) * ((tyre ? 0f : ax.steering ? 0.138f : 0.126f) + mt.wheelOut), 0, 0); g.transform.localRotation = Quaternion.Euler(0, left ? 0 : 180, 0);      // the part faces -X as imported
                g.GetComponent<MeshFilter>().sharedMesh = mesh; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---------------- stickers and strips that follow the skin. face: 0 front, 1 left, 2 right, 3 rear; u = x or z
        Vector3 Skin(int face, float u, float y, float lift) => face == 0 ? new Vector3(u, y, sf.FrontZ(u, y) + lift) : face == 3 ? new Vector3(u, y, sf.RearZ(u, y) - lift) : new Vector3(sf.SideX(face == 2, u, y) + (face == 2 ? lift : -lift), y, u);

        void Sticker(string id, float cu, float cy, float w, float h, int face)
        {
            var c = WorkshopCatalogue.Cells[id]; int nu = Mathf.Clamp(Mathf.CeilToInt(w / 0.08f), 4, 60), nv = Mathf.Clamp(Mathf.CeilToInt(h / 0.08f), 3, 14);
            var v = new Vector3[(nu + 1) * (nv + 1)]; var uv = new Vector2[v.Length]; var tri = new List<int>(); float dir = face == 0 || face == 1 ? -1f : 1f;      // reads left to right from outside
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
            {
                float a = i / (float)nu, b = j / (float)nv; int k = j * (nu + 1) + i;
                v[k] = Skin(face, cu + dir * (a - 0.5f) * w, cy + (b - 0.5f) * h, face == 0 ? 0.04f : 0.012f); uv[k] = new Vector2((c.x + a * c.width) / 2048f, 1f - (c.y + (1f - b) * c.height) / 1024f);
                if (i < nu && j < nv) tri.AddRange(new[] { k, k + nu + 1, k + 1, k + 1, k + nu + 1, k + nu + 2 });
            }
            var m = new Mesh { name = id }; m.vertices = v; m.uv = uv; m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); owned.Add(m); Add("Sticker", null, m, 0, Matrix4x4.identity);
        }

        const float Seg = 0.09f, Gap = 0.018f, StripW = 0.034f; int phase;
        /// <summary>A strip of small lit cells along a line; every third cell shares a material, which makes the moving light.</summary>
        void Strip(System.Func<float, Vector3> at, System.Func<float, Vector3> outward, float length, System.Func<float, bool> keep = null)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(length / Seg)); var tris = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            for (int i = 0; i < n; i++)
            {
                float t0 = i * Seg + Gap / 2, t1 = (i + 1) * Seg - Gap / 2; phase++; if (keep != null && !(keep(t0) && keep(t1))) continue;
                Vector3 a = at(t0), b = at(t1), o = outward((t0 + t1) / 2), s = Vector3.Cross(o, b - a).normalized * StripW / 2;
                var q = tris[phase % 3]; q.Add(a - s); q.Add(b - s); q.Add(b + s); q.Add(a + s);
            }
            for (int p = 0; p < 3; p++)
            {
                if (tris[p].Count == 0) continue; var idx = new List<int>(); for (int k = 0; k < tris[p].Count; k += 4) idx.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2, k, k + 1, k + 2, k, k + 2, k + 3 });
                var m = new Mesh { name = "Led" }; m.SetVertices(tris[p]); m.SetTriangles(idx, 0); owned.Add(m); Add("Led", "led" + p, m, 0, Matrix4x4.identity);
            }
        }
        void SideStrip(bool right)
        {
            float z0 = mt.ledSideZ.x, y = mt.ledSideY, s = right ? 1f : -1f;
            Strip(t => new Vector3(s * (mt.half + 0.012f), y, z0 + t), _ => new Vector3(s, 0, 0), mt.ledSideZ.y - z0, t => !OverWheel(z0 + t));      // no strip across the wheel openings
        }
        bool OverWheel(float z) { foreach (var ax in bus.axles) if (ax.right && Mathf.Abs(ax.right.transform.localPosition.z - z) < ax.right.radius + 0.10f) return true; return false; }
        void Frame(Vector3 f, bool front)
        {
            int face = front ? 0 : 3; var o = new Vector3(0, 0, front ? 1 : -1); float w = f.x * 2, h = f.z - f.y;
            Strip(t => Skin(face, -f.x + t, f.z, 0.014f), _ => o, w); Strip(t => Skin(face, -f.x + t, f.y, 0.014f), _ => o, w);
            Strip(t => Skin(face, -f.x, f.y + t, 0.014f), _ => o, h); Strip(t => Skin(face, f.x, f.y + t, 0.014f), _ => o, h);
        }
        void Glow()
        {
            var g = new GameObject("Workshop_Glow", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(transform, false); g.layer = gameObject.layer; made.Add(g);
            float x = mt.half + 0.75f, z = mt.length / 2 + 0.7f; var m = new Mesh { name = "Glow" }; owned.Add(m);
            m.vertices = new[] { new Vector3(-x, 0.045f, -z), new Vector3(-x, 0.045f, z), new Vector3(x, 0.045f, z), new Vector3(x, 0.045f, -z) }; m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals();
            g.GetComponent<MeshFilter>().sharedMesh = m; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = Mat("LedGlow", "glow"); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------- lamps
        void Update() { if (lamps.Count > 0) Light(); }
        /// <summary>The LED colour at a time, for one of the three cell groups.</summary>
        public static Color LedAt(SaveData.VehicleParts r, int cell, float time)
        {
            if (r.ledMode == 0) return Color.black;
            bool rainbow = r.ledColour == WorkshopCatalogue.LedColours.Length - 1;
            Color c = rainbow ? Color.HSVToRGB(Mathf.Repeat((r.ledMode == 2 ? time * 0.12f : 0f) + cell / 3f, 1f), 0.95f, 1f) : WorkshopCatalogue.LedColours[Mathf.Clamp(r.ledColour, 0, WorkshopCatalogue.LedColours.Length - 1)].c;
            float k = r.ledMode == 2 && !rainbow ? 0.12f + 0.88f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos((time * 0.9f - cell / 3f) * Mathf.PI * 2f), 2f) : 1f;      // slow run, under one pass a second: no flashing
            return c * (k * Mathf.Lerp(0.25f, 2.4f, r.ledBrightness));
        }
        static readonly Color Warm = new Color(1f, 0.27f, 0.01f);
        void Light()
        {
            var r = Record; float t = Time.unscaledTime; bool side = Preview || (lights && lights.SideLamps);
            foreach (var l in lamps)
            {
                Color c = l.group switch
                {
                    "fog" => Preview || (lights && lights.FogLights) ? l.lit * 1.6f : Color.black,
                    "bar" => Preview || (lights && lights.HighBeam) ? l.lit * 1.6f : Color.black,
                    "marker" => side ? Warm * 1.15f : Color.black,
                    "beacon" => side ? Warm * (0.3f + 2.2f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(t * 7f), 4f)) : Color.black,
                    "glow" => LedAt(r, 0, r.ledMode == 2 ? t * 0.35f : 0f) * 0.55f,
                    _ => LedAt(r, l.group[l.group.Length - 1] - '0', t),
                };
                if (l.unlit) { c.a = 1f; l.m.SetColor(BaseColor, l.group != "glow" && c.maxColorComponent < 0.05f ? new Color(0.09f, 0.09f, 0.10f) : c); } else l.m.SetColor(Emission, c);
            }
        }
    }
}
