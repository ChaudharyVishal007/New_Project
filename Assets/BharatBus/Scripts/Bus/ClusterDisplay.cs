using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Brief 4 (cockpit), step 1: the instrument cluster's centre display, built at start between the two dials on the
    /// surface of the existing display box (geometry from Tools/Blender/hrtc_interior.py is unchanged).
    ///   gear (the existing GearText, moved onto the screen) · bar gauges for air circuits 1 and 2, fuel and coolant · warning lamps.
    /// Every value comes from the live simulation: <see cref="BusSystems"/> (VehicleSystemsModel: air, fuel, coolant),
    /// <see cref="BusController"/> (engine state), <see cref="BusInput"/> (parking brake). Nothing has a fixed value.
    /// Lamp check: while the engine cranks every lamp lights and both needles sweep to full scale and back
    /// (<see cref="CockpitInstruments.needleSweep01"/>). Engine off = ignition on, engine stopped: oil and charge lamps on.
    /// Replaces the text line SystemsGauges wrote on the display (its <c>cockpitText</c> is detached here).
    /// Unlit quads with one material from Resources (kept in the Android build); colours via MaterialPropertyBlock.
    /// Display only: never changes vehicle state.
    /// </summary>
    public class ClusterDisplay : MonoBehaviour
    {
        [Tooltip("Display surface, as an offset from the GearDisplay origin along its local axes (metres).")]
        public Vector3 surface = Vector3.zero;
        public Vector2 size = new Vector2(0.164f, 0.111f);
        [Tooltip("Layout scale: the 9600 cluster window is 92 x 62 mm, the layout is drawn at 164 x 111 mm.")]
        public float scale = 0.56f;
        [Tooltip("How far the screen stands in front of the old display window, toward the driver (m): the window is recessed and smaller than the screen.")]
        public float lift = 0f;

        /// <summary>A warning lamp: name, label, colour when lit, condition.</summary>
        public struct Lamp { public string id, label; public Color color; public System.Func<bool> on; public Renderer r; public TextMesh t; public bool lit; }

        CockpitInstruments ci; BusController bus; BusSystems systems;
        Transform root; Material mat; MaterialPropertyBlock mpb; static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        readonly List<Lamp> lamps = new List<Lamp>();
        Transform airFill, air2Fill, fuelFill, tempFill; Renderer airR, air2R, fuelR, tempR; TextMesh airT, air2T, fuelT, tempT;
        float startT = -1f, textT; bool built;

        static readonly Color Screen = new Color(0.03f, 0.035f, 0.04f), Track = new Color(0.16f, 0.18f, 0.19f), Ok = new Color(0.31f, 0.78f, 0.66f),
            Amber = new Color(1f, 0.62f, 0.1f), Red = new Color(1f, 0.16f, 0.1f), Cold = new Color(0.4f, 0.62f, 1f), Text = new Color(0.86f, 0.88f, 0.86f), Dim = new Color(0.10f, 0.11f, 0.11f);

        /// <summary>For tests: the lamps that are lit now, by id (LOW AIR, LOW FUEL, TEMP, OIL, CHARGE, PARK, STOP, SIDE, HIGH, FOG).</summary>
        public IEnumerable<string> LitLamps { get { foreach (var l in lamps) if (l.lit) yield return l.id; } }
        /// <summary>For tests: bar fills 0..1 as shown (air of 10 bar, fuel, coolant 40-120 °C).</summary>
        public float AirShown { get; private set; } = -1f;
        public float Air2Shown { get; private set; } = -1f;
        public float FuelShown { get; private set; } = -1f;
        public float TempShown { get; private set; } = -1f;
        /// <summary>For tests: true during the start-up lamp check.</summary>
        public bool LampCheck { get; private set; }
        /// <summary>For tests: how many warning lamps the display has.</summary>
        public int LampCount => lamps.Count;
        public bool Built => built;

        void Start()
        {
            ci = GetComponent<CockpitInstruments>(); bus = GetComponent<BusController>(); systems = GetComponent<BusSystems>();
            mat = Resources.Load<Material>("Cockpit/ClusterUnlit");
            if (!ci || !ci.gearText || !mat) { enabled = false; return; }
            mpb = new MaterialPropertyBlock();
            Build();
            if (bus) bus.OnEngineStateChanged += s => { if (s == BusController.EngineState.Starting) startT = 0f; };
        }

        Renderer Quad(string n, Transform parent, Vector2 centre, Vector2 sz, float z, Color c)
        {
            // no CreatePrimitive: its MeshCollider would sit, for a frame, inside the bus's dynamic Rigidbody (PhysX error, and a
            // compound-collider change); a shared quad mesh with no collider instead
            var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = QuadMesh;
            go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(centre.x, centre.y, z); go.transform.localScale = new Vector3(sz.x, sz.y, 1f);
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            Paint(r, c); return r;
        }

        TextMesh Label(string n, Transform parent, Vector2 pos, string s, float height, TextAnchor anchor, Color c)
        {
            var go = new GameObject(n); go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(pos.x, pos.y, -0.0004f);
            var t = go.AddComponent<TextMesh>(); t.font = ci.gearText.font; t.GetComponent<MeshRenderer>().sharedMaterial = ci.gearText.GetComponent<MeshRenderer>().sharedMaterial;
            t.fontSize = 64; t.characterSize = height / 6.4f; t.anchor = anchor; t.alignment = TextAlignment.Left; t.text = s; t.color = c;
            return t;
        }

        static Mesh quadMesh;
        /// <summary>1×1 quad in the XY plane facing -Z (as Unity's built-in quad), shared by every cluster element.</summary>
        static Mesh QuadMesh
        {
            get
            {
                if (quadMesh) return quadMesh;
                quadMesh = new Mesh { name = "ClusterQuad" };
                quadMesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
                quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                quadMesh.triangles = new[] { 0, 3, 1, 3, 0, 2 };
                quadMesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                quadMesh.RecalculateBounds(); return quadMesh;
            }
        }

        void Paint(Renderer r, Color c) { r.GetPropertyBlock(mpb); mpb.SetColor(BaseColor, c); r.SetPropertyBlock(mpb); }

        void Build()
        {
            var gd = ci.gearText.transform.parent; var g = ci.gearText.transform;
            // the text plane is the GearText's own frame (x right, y up as the driver reads it); the surface offset is in the
            // GearDisplay frame, where the old systems line sat on the display box
            root = new GameObject("ClusterDisplay").transform; root.SetParent(gd, false);
            root.localScale = Vector3.one * scale; root.localRotation = g.localRotation; root.localPosition = g.localPosition + surface + g.localRotation * new Vector3(0f, 0f, -lift);
            float w = size.x, h = size.y, x0 = -w / 2 + 0.008f;
            Quad("Screen", root, Vector2.zero, size, 0.0006f, Screen);

            // gear, top centre (the existing TextMesh keeps being written by CockpitInstruments)
            g.SetParent(root, false); g.localPosition = new Vector3(0f, h / 2 - 0.018f, -0.0004f); g.localRotation = Quaternion.identity;
            ci.gearText.characterSize = 0.0042f;

            // three bar gauges
            float y = h / 2 - 0.042f, bw = w - 0.016f - 0.036f;
            (Transform fill, Renderer r, TextMesh t) Bar(string n, string label)
            {
                Label(n + "Label", root, new Vector2(x0, y + 0.0045f), label, 0.0062f, TextAnchor.LowerLeft, Text);
                var val = Label(n + "Value", root, new Vector2(w / 2 - 0.008f, y + 0.0045f), "", 0.0062f, TextAnchor.LowerRight, Text);
                Quad(n + "Track", root, new Vector2(x0 + bw / 2 + 0.036f, y), new Vector2(bw, 0.0035f), 0.0002f, Track);
                var f = Quad(n + "Fill", root, new Vector2(x0 + 0.036f, y), new Vector2(bw, 0.0035f), 0f, Ok);
                var piv = new GameObject(n + "Pivot").transform; piv.SetParent(root, false); piv.localPosition = new Vector3(x0 + 0.036f, y, 0f);
                f.transform.SetParent(piv, true); f.transform.localPosition = new Vector3(bw / 2, 0f, 0f);
                y -= 0.0125f;
                return (piv, f, val);
            }
            (airFill, airR, airT) = Bar("Air", "AIR 1");
            (air2Fill, air2R, air2T) = Bar("Air2", "AIR 2");
            (fuelFill, fuelR, fuelT) = Bar("Fuel", "FUEL");
            (tempFill, tempR, tempT) = Bar("Temp", "TEMP");

            // warning lamps, two rows of four along the bottom
            var inp = (System.Func<BusInput>)(() => BusInput.I);
            bool EngineStopped() => bus && bus.Engine != BusController.EngineState.Running;
            lamps.Add(new Lamp { id = "LOW AIR", label = "AIR", color = Red, on = () => systems && systems.Model != null && systems.Model.LowAir });
            lamps.Add(new Lamp { id = "LOW FUEL", label = "FUEL", color = Amber, on = () => systems && systems.Model != null && systems.Model.LowFuel });
            lamps.Add(new Lamp { id = "TEMP", label = "TEMP", color = Red, on = () => systems && systems.Model != null && systems.Model.Overheat });
            lamps.Add(new Lamp { id = "OIL", label = "OIL", color = Red, on = EngineStopped });          // no oil model: no pressure while not running
            lamps.Add(new Lamp { id = "CHARGE", label = "BATT", color = Red, on = EngineStopped });      // alternator only charges while running
            lamps.Add(new Lamp { id = "PARK", label = "P", color = Red, on = () => (inp() && inp().Handbrake) || (systems && systems.Model != null && systems.Model.SpringApplied) });   // parking or spring brakes
            lamps.Add(new Lamp { id = "STOP", label = "STOP", color = Red, on = () => systems && systems.Model != null && (systems.Model.LowAir || systems.Model.Overheat) });
            var bl = GetComponent<BusLights>();   // brief 4 step 4: light switches
            lamps.Add(new Lamp { id = "SIDE", label = "SIDE", color = new Color(0.25f, 0.85f, 0.35f), on = () => bl && bl.SideLamps });
            lamps.Add(new Lamp { id = "HIGH", label = "HIGH", color = new Color(0.2f, 0.45f, 1f), on = () => bl && bl.HighBeam });
            lamps.Add(new Lamp { id = "FOG", label = "FOG", color = new Color(0.25f, 0.85f, 0.35f), on = () => bl && bl.FogLights });
            const int perRow = 5;
            float lw = (w - 0.016f - 0.002f * (perRow - 1)) / perRow, lh = 0.0095f, ly = -h / 2 + 0.006f + lh / 2 + lh + 0.003f;
            for (int i = 0; i < lamps.Count; i++)
            {
                int row = i / perRow, col = i % perRow;
                var c = new Vector2(x0 + lw / 2 + col * (lw + 0.002f), ly - row * (lh + 0.003f));
                var l = lamps[i];
                l.r = Quad("Lamp_" + l.id, root, c, new Vector2(lw, lh), 0.0002f, Dim);
                l.t = Label("LampText_" + l.id, root, c, l.label, 0.0058f, TextAnchor.MiddleCenter, new Color(0.3f, 0.3f, 0.3f));
                lamps[i] = l;
            }

            // the old text line goes: SystemsGauges stops writing it
            var sg = FindFirstObjectByType<SystemsGauges>();
            if (sg && sg.cockpitText) { sg.cockpitText.gameObject.SetActive(false); sg.cockpitText = null; }
            built = true;
        }

        void LateUpdate()
        {
            if (!built) return;
            // start-up lamp check while the engine cranks: lamps on, needles sweep to full scale and back
            LampCheck = false;
            if (startT >= 0f && bus)
            {
                startT += Time.deltaTime;
                float crank = bus.crankTime;
                if (startT < crank) { LampCheck = true; ci.needleSweep01 = Mathf.Sin(Mathf.PI * startT / crank); }
                else { ci.needleSweep01 = -1f; startT = -1f; }
            }
            
            var m = systems ? systems.Model : null;
            if (m != null)
            {
                AirShown = Mathf.Clamp01(m.PrimaryBar / 10f); Air2Shown = Mathf.Clamp01(m.SecondaryBar / 10f); FuelShown = m.Fuel01; TempShown = Mathf.InverseLerp(40f, 120f, m.CoolantC);
                airFill.localScale = new Vector3(LampCheck ? 1f : AirShown, 1f, 1f);
                air2Fill.localScale = new Vector3(LampCheck ? 1f : Air2Shown, 1f, 1f);
                fuelFill.localScale = new Vector3(LampCheck ? 1f : FuelShown, 1f, 1f);
                tempFill.localScale = new Vector3(LampCheck ? 1f : TempShown, 1f, 1f);
                Paint(airR, m.PrimaryBar < m.cfg.lowAirWarning ? Red : Ok);
                Paint(air2R, m.SecondaryBar < m.cfg.lowAirWarning ? Red : Ok);
                Paint(fuelR, m.LowFuel ? Amber : Ok);
                Paint(tempR, m.Overheat ? Red : m.CoolantC < m.cfg.thermostatOpen - 15f ? Cold : Ok);
                textT -= Time.unscaledDeltaTime;
                if (textT <= 0f) { textT = 0.2f; SetText(airT, $"{m.PrimaryBar:0.0} bar"); SetText(air2T, $"{m.SecondaryBar:0.0} bar"); SetText(fuelT, $"{m.Fuel01 * 100f:0} %"); SetText(tempT, $"{m.CoolantC:0} °C"); }   // 5 Hz: no per-frame strings
            }
            for (int i = 0; i < lamps.Count; i++)
            {
                var l = lamps[i]; bool on = LampCheck || (l.on != null && l.on());
                if (on == l.lit && Time.frameCount > 2) continue;
                l.lit = on; lamps[i] = l;
                Paint(l.r, on ? l.color : Dim);
                l.t.color = on ? new Color(0.05f, 0.05f, 0.05f) : new Color(0.32f, 0.33f, 0.33f);
            }
        }

        static void SetText(TextMesh t, string s) { if (t && t.text != s) t.text = s; }
    }
}
