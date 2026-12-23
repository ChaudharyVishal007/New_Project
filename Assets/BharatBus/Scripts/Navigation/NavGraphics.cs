using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Thick polylines for the navigation map (roads, rivers, route, elevation profile) as one UI mesh.
    /// Geometry is rebuilt only when SetVerticesDirty() is called (zoom change / progress step), never per frame.
    /// Points are shared arrays; each run is a slice drawn with mitred joins. Optional per-point colours.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class NavLineGraphic : MaskableGraphic
    {
        public struct Run { public int start, count; public Color32 color; }
        public Vector2[] points;
        public Color32[] pointColors;              // optional, same length as points (overrides run colour)
        public readonly List<Run> runs = new List<Run>();
        public float width = 4f;                   // local units
        static readonly List<UIVertex> verts = new List<UIVertex>(4096);
        static readonly List<int> idx = new List<int>(8192);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (points == null || runs.Count == 0) return;
            verts.Clear(); idx.Clear();
            float hw = width * 0.5f;
            foreach (var r in runs)
            {
                if (r.count < 2) continue;
                if (verts.Count + r.count * 2 > 64000) break;    // UI mesh limit; callers split into tiles
                int baseV = verts.Count;
                int end = r.start + r.count;
                for (int i = r.start; i < end; i++)
                {
                    Vector2 p = points[i];
                    Vector2 dPrev = i > r.start ? (p - points[i - 1]) : (points[i + 1] - p);
                    Vector2 dNext = i < end - 1 ? (points[i + 1] - p) : dPrev;
                    if (dPrev.sqrMagnitude < 1e-8f) dPrev = dNext; if (dNext.sqrMagnitude < 1e-8f) dNext = dPrev;
                    dPrev.Normalize(); dNext.Normalize();
                    Vector2 nPrev = new Vector2(-dPrev.y, dPrev.x), nNext = new Vector2(-dNext.y, dNext.x);
                    Vector2 miter = (nPrev + nNext); float ml = miter.magnitude;
                    miter = ml > 1e-4f ? miter / ml : nNext;
                    float scale = hw / Mathf.Max(0.35f, Vector2.Dot(miter, nNext));    // clamp very sharp joins
                    Color32 c = pointColors != null && i < pointColors.Length ? pointColors[i] : r.color;
                    c = Mul(c, color);
                    var v = UIVertex.simpleVert; v.color = c;
                    v.position = p + miter * scale; verts.Add(v);
                    v.position = p - miter * scale; verts.Add(v);
                    if (i > r.start)
                    {
                        int k = baseV + (i - r.start) * 2;
                        idx.Add(k - 2); idx.Add(k - 1); idx.Add(k);
                        idx.Add(k - 1); idx.Add(k + 1); idx.Add(k);
                    }
                }
            }
            vh.AddUIVertexStream(verts, idx);
        }

        static Color32 Mul(Color32 a, Color b) => new Color32((byte)(a.r * b.r), (byte)(a.g * b.g), (byte)(a.b * b.b), (byte)(a.a * b.a));
    }

    /// <summary>Vector icons: bus chevron, dots/rings, pins, and maneuver arrows. Built once per shape change.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class NavShape : MaskableGraphic
    {
        public enum Kind { Chevron, Dot, Ring, Pin, Square, Maneuver }
        public Kind kind = Kind.Dot;
        public ManeuverType maneuver = ManeuverType.Straight;
        public Color outline = new Color(0, 0, 0, 0);
        public float outlineWidth = 0f;           // fraction of size
        public float thickness = 0.16f;           // arrow stroke, fraction of size

        public void Set(Kind k, ManeuverType m = ManeuverType.None)
        {
            if (kind == k && maneuver == m) return;
            kind = k; maneuver = m; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float s = Mathf.Min(r.width, r.height) * 0.5f;
            Vector2 c = r.center;
            switch (kind)
            {
                case Kind.Dot: if (outlineWidth > 0) Disc(vh, c, s, outline); Disc(vh, c, s * (1f - outlineWidth), color); break;
                case Kind.Ring: Ring(vh, c, s, s * (1f - Mathf.Max(0.2f, outlineWidth)), color); break;
                case Kind.Square: Quad(vh, c + new Vector2(-s, -s), c + new Vector2(s, -s), c + new Vector2(s, s), c + new Vector2(-s, s), color); break;
                case Kind.Chevron:
                    {
                        Vector2 tip = c + new Vector2(0, s), l = c + new Vector2(-s * 0.78f, -s * 0.85f), rr = c + new Vector2(s * 0.78f, -s * 0.85f), notch = c + new Vector2(0, -s * 0.38f);
                        if (outlineWidth > 0)
                        {
                            float o = s * outlineWidth * 2.2f;
                            Tri(vh, tip + new Vector2(0, o), notch + new Vector2(0, -o * 0.6f), l + new Vector2(-o, -o * 0.6f), outline);
                            Tri(vh, tip + new Vector2(0, o), rr + new Vector2(o, -o * 0.6f), notch + new Vector2(0, -o * 0.6f), outline);
                        }
                        Tri(vh, tip, notch, l, color); Tri(vh, tip, rr, notch, color);
                        break;
                    }
                case Kind.Pin:
                    {
                        Vector2 head = c + new Vector2(0, s * 0.3f);
                        Tri(vh, c + new Vector2(0, -s), head + new Vector2(-s * 0.55f, -s * 0.1f), head + new Vector2(s * 0.55f, -s * 0.1f), outline.a > 0 ? outline : color);
                        Disc(vh, head, s * 0.62f, outline.a > 0 ? outline : color);
                        Disc(vh, head, s * 0.5f, color);
                        Disc(vh, head, s * 0.2f, new Color(1, 1, 1, color.a));
                        break;
                    }
                case Kind.Maneuver: Arrow(vh, c, s); break;
            }
        }

        // ---- maneuver arrows (y up = ahead)
        void Arrow(VertexHelper vh, Vector2 c, float s)
        {
            float t = s * thickness;
            var pts = new List<Vector2>();
            Color dim = new Color(color.r, color.g, color.b, color.a * 0.35f);
            void P(float x, float y) => pts.Add(c + new Vector2(x, y) * s);
            switch (maneuver)
            {
                case ManeuverType.TurnLeft: case ManeuverType.TurnRight:
                    {
                        float d = maneuver == ManeuverType.TurnRight ? 1 : -1, x0 = -0.25f * d, r = 0.32f;
                        P(x0, -0.95f); P(x0, 0f);
                        for (int i = 1; i <= 8; i++) { float a = Mathf.PI * 0.5f * i / 8f; P(x0 + d * (r - Mathf.Cos(a) * r), Mathf.Sin(a) * r); }
                        P(0.82f * d, r);
                        break;
                    }
                case ManeuverType.SharpLeft: case ManeuverType.SharpRight:
                    {
                        float d = maneuver == ManeuverType.SharpRight ? 1 : -1;
                        P(-0.25f * d, -0.95f); P(-0.25f * d, 0.35f); P(0.55f * d, -0.45f);
                        break;
                    }
                case ManeuverType.UTurnLeft: case ManeuverType.UTurnRight: case ManeuverType.HairpinLeft: case ManeuverType.HairpinRight:
                    {
                        float d = maneuver == ManeuverType.UTurnRight || maneuver == ManeuverType.HairpinRight ? 1 : -1;
                        float x0 = -0.35f * d, x1 = 0.35f * d;
                        P(x0, -0.95f); P(x0, 0.15f);
                        for (int i = 1; i < 12; i++) { float a = Mathf.PI * i / 12f; pts.Add(c + new Vector2(-Mathf.Cos(a) * 0.35f * d, 0.15f + Mathf.Sin(a) * 0.45f) * s); }
                        P(x1, 0.15f); P(x1, -0.45f);
                        break;
                    }
                case ManeuverType.BendLeft: case ManeuverType.BendRight:
                    {
                        float d = maneuver == ManeuverType.BendRight ? 1 : -1;
                        for (int i = 0; i <= 12; i++) { float u = i / 12f; pts.Add(c + new Vector2(d * 0.75f * u * u - 0.25f * d, -0.95f + 1.55f * u) * s); }
                        break;
                    }
                case ManeuverType.KeepLeft: case ManeuverType.KeepRight:
                    {
                        float d = maneuver == ManeuverType.KeepRight ? 1 : -1;
                        var other = new List<Vector2> { c + new Vector2(0, -0.1f) * s, c + new Vector2(-0.5f * d, 0.75f) * s };
                        Stroke(vh, other, t, dim, false);
                        P(0, -0.95f); P(0, -0.1f); P(0.5f * d, 0.6f);
                        break;
                    }
                case ManeuverType.Arrive:
                    {
                        Vector2 head = c + new Vector2(0, 0.2f) * s;
                        Tri(vh, c + new Vector2(0, -0.95f) * s, head + new Vector2(-0.55f, -0.1f) * s, head + new Vector2(0.55f, -0.1f) * s, color);
                        Disc(vh, head, s * 0.6f, color);
                        Disc(vh, head, s * 0.24f, new Color(0, 0, 0, 0.55f * color.a));
                        return;
                    }
                default: P(0, -0.95f); P(0, 0.55f); break;
            }
            Stroke(vh, pts, t, color, true);
        }

        void Stroke(VertexHelper vh, List<Vector2> p, float t, Color col, bool head)
        {
            if (p.Count < 2) return;
            int n = p.Count;
            Vector2 last = p[n - 1], dir = (p[n - 1] - p[n - 2]).normalized;
            if (head) p[n - 1] = last - dir * t * 1.6f;   // shaft stops where the head starts
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 a = p[i], b = p[i + 1], d = (b - a).normalized, nn = new Vector2(-d.y, d.x) * t * 0.5f;
                Quad(vh, a - nn, b - nn, b + nn, a + nn, col);
                if (i > 0) Disc(vh, a, t * 0.5f, col, 10);
            }
            if (head)
            {
                Vector2 nn = new Vector2(-dir.y, dir.x);
                Vector2 b = last - dir * t * 2.2f;
                Tri(vh, last + dir * t * 0.2f, b - nn * t * 1.5f, b + nn * t * 1.5f, col);
            }
        }

        static void Tri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero); vh.AddVert(b, col, Vector2.zero); vh.AddVert(c, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
        }

        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero); vh.AddVert(b, col, Vector2.zero); vh.AddVert(c, col, Vector2.zero); vh.AddVert(d, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }

        static void Disc(VertexHelper vh, Vector2 c, float r, Color col, int seg = 28)
        {
            int i0 = vh.currentVertCount;
            vh.AddVert(c, col, Vector2.zero);
            for (int k = 0; k <= seg; k++) { float a = k * Mathf.PI * 2f / seg; vh.AddVert(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, col, Vector2.zero); }
            for (int k = 0; k < seg; k++) vh.AddTriangle(i0, i0 + k + 2, i0 + k + 1);
        }

        static void Ring(VertexHelper vh, Vector2 c, float r0, float r1, Color col, int seg = 32)
        {
            int i0 = vh.currentVertCount;
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(c + d * r0, col, Vector2.zero); vh.AddVert(c + d * r1, col, Vector2.zero);
            }
            for (int k = 0; k < seg; k++) { int a = i0 + k * 2; vh.AddTriangle(a, a + 2, a + 1); vh.AddTriangle(a + 1, a + 2, a + 3); }
        }
    }

    /// <summary>Procedural UI sprites (rounded panels, circles) so the navigation UI needs no texture assets.</summary>
    public static class NavSprites
    {
        static Sprite rounded, circle;

        static Sprite fadeUp;
        /// <summary>White, clear at the bottom and solid at the top (the horizon of the tilted map).</summary>
        public static Sprite FadeUp
        {
            get
            {
                if (fadeUp) return fadeUp;
                var tex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < 32; y++) tex.SetPixel(0, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 0.96f, y / 31f)));
                tex.Apply(false, true); return fadeUp = Sprite.Create(tex, new Rect(0, 0, 1, 32), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        public static Sprite Rounded
        {
            get
            {
                if (rounded) return rounded;
                const int S = 64, R = 20;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "NavRounded" };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, R, S - R), cy = Mathf.Clamp(y + 0.5f, R, S - R);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        byte a = (byte)(Mathf.Clamp01(R - d + 0.5f) * 255);
                        px[y * S + x] = new Color32(255, 255, 255, a);
                    }
                tex.SetPixels32(px); tex.Apply(false, true);
                rounded = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(R + 2, R + 2, R + 2, R + 2));
                return rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle) return circle;
                const int S = 64; float R = S * 0.5f;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "NavCircle" };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(R, R));
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(R - d) * 255));
                    }
                tex.SetPixels32(px); tex.Apply(false, true);
                circle = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
                return circle;
            }
        }
    }
}
