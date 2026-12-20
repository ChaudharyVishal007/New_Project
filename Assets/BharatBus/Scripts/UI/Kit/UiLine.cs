using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus.UI
{
    /// <summary>
    /// A thick polyline drawn as UI geometry (no texture): route maps and elevation profiles (UI stage 5). Points are
    /// normalised 0..1 inside the rect (y up). The mesh is rebuilt only when the points change.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class UiLine : MaskableGraphic
    {
        public float thickness = 6f;
        readonly List<Vector2> points = new List<Vector2>();
        public IReadOnlyList<Vector2> Points => points;

        public void SetPoints(IEnumerable<Vector2> normalised) { points.Clear(); points.AddRange(normalised); SetVerticesDirty(); }

        /// <summary>Fits world XZ points into 0..1 keeping their aspect inside a rect of the given aspect (w/h), with a margin.</summary>
        public static List<Vector2> Fit(IList<Vector2> world, float rectAspect, float margin = 0.06f)
        {
            var r = new List<Vector2>(world.Count); if (world.Count == 0) return r;
            Vector2 mn = world[0], mx = world[0];
            foreach (var p in world) { mn = Vector2.Min(mn, p); mx = Vector2.Max(mx, p); }
            var size = mx - mn; size.x = Mathf.Max(size.x, 1e-3f); size.y = Mathf.Max(size.y, 1e-3f);
            float s = Mathf.Min((1f - 2f * margin) * rectAspect / size.x, (1f - 2f * margin) / size.y);   // in rect-height units
            var used = size * s;
            var off = new Vector2((rectAspect - used.x) * 0.5f, (1f - used.y) * 0.5f);
            foreach (var p in world) { var q = (p - mn) * s + off; r.Add(new Vector2(q.x / rectAspect, q.y)); }
            return r;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (points.Count < 2) return;
            var rect = rectTransform.rect; float h = thickness * 0.5f;
            Vector2 P(int i) => new Vector2(rect.xMin + points[i].x * rect.width, rect.yMin + points[i].y * rect.height);
            var c = (Color32)color; int v = 0;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector2 a = P(i), b = P(i + 1), d = b - a; if (d.sqrMagnitude < 1e-6f) continue;
                var n = new Vector2(-d.y, d.x).normalized * h; var e = d.normalized * h * 0.5f;   // small overlap hides joints
                vh.AddVert(a - n - e, c, Vector2.zero); vh.AddVert(a + n - e, c, Vector2.zero); vh.AddVert(b + n + e, c, Vector2.zero); vh.AddVert(b - n + e, c, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2); vh.AddTriangle(v, v + 2, v + 3); v += 4;
            }
        }
    }
}
