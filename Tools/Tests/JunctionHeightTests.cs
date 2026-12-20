// Road repair R2 regression (EDIT MODE): OSMImporter.MatchJunctionHeights must put every road meeting at a junction on
// the same height there, also when junctions are closer together than the 40 m blend.
//   unity command script run --file Tools/Tests/JunctionHeightTests.cs --entry JunctionHeightTests.Run
// The fixture: a flat main road crossed by two side roads 12 m apart, at +5 m and -3 m. The OLD routine (one 40 m taper
// per junction, summed) is reproduced here and must FAIL the same fixture, so the test is known to detect the bug.
using System.Collections.Generic;
using System.Linq;
using BharatBus.EditorTools;
using UnityEngine;

public static class JunctionHeightTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }

    static RoadDressing.Road Line(Vector3 a, Vector3 b, float step, string kind)
    {
        var pts = new List<Vector3>(); int n = Mathf.RoundToInt(Vector3.Distance(a, b) / step);
        for (int i = 0; i <= n; i++) pts.Add(Vector3.Lerp(a, b, i / (float)n));
        return new RoadDressing.Road { pts = pts, width = 6f, kind = kind };
    }

    // main road along x (0..80 m, y = 0); side roads crossing at x = 20 (y = +5) and x = 32 (y = -3), 12 m apart
    static (List<RoadDressing.Road> roads, Dictionary<long, List<(RoadDressing.Road r, int i)>> uses) Fixture()
    {
        var main = Line(new Vector3(0, 0, 0), new Vector3(80, 0, 0), 4f, "tertiary");
        var b = Line(new Vector3(20, 5, -40), new Vector3(20, 5, 40), 4f, "unclassified");
        var c = Line(new Vector3(32, -3, -40), new Vector3(32, -3, 40), 4f, "unclassified");
        var uses = new Dictionary<long, List<(RoadDressing.Road, int)>>
        {
            [1] = new List<(RoadDressing.Road, int)> { (main, 5), (b, 10) },   // x = 20
            [2] = new List<(RoadDressing.Road, int)> { (main, 8), (c, 10) },   // x = 32
        };
        return (new List<RoadDressing.Road> { main, b, c }, uses);
    }

    static float WorstMismatch(Dictionary<long, List<(RoadDressing.Road r, int i)>> uses) =>
        uses.Values.Max(l => l.Max(u => u.r.pts[u.i].y) - l.Min(u => u.r.pts[u.i].y));

    // the pre-R2 routine, verbatim in behaviour: a 40 m linear taper per junction, corrections summed
    static void OldMatch(List<RoadDressing.Road> roads, Dictionary<long, List<(RoadDressing.Road r, int i)>> uses)
    {
        float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
        var corr = roads.ToDictionary(r => r, r => new float[r.pts.Count]);
        foreach (var kv in uses)
        {
            float target = kv.Value.Average(u => u.r.pts[u.i].y);
            foreach (var (r, i) in kv.Value)
            {
                float delta = target - r.pts[i].y; var c = corr[r]; float s = 0f;
                for (int j = i; j < r.pts.Count; j++) { if (j > i) s += Flat(r.pts[j] - r.pts[j - 1]); if (s > 40f) break; c[j] += delta * (1f - s / 40f); }
                s = 0f;
                for (int j = i - 1; j >= 0; j--) { s += Flat(r.pts[j + 1] - r.pts[j]); if (s > 40f) break; c[j] += delta * (1f - s / 40f); }
            }
        }
        foreach (var r in roads) for (int i = 0; i < r.pts.Count; i++) r.pts[i] += Vector3.up * corr[r][i];
    }

    public static string Run()
    {
        lines.Clear(); pass = fail = 0;

        // Arrange / act: the old routine on the fixture (expected to show the bug)
        var (oldRoads, oldUses) = Fixture(); OldMatch(oldRoads, oldUses);
        float oldWorst = WorstMismatch(oldUses);
        Check("01 the fixture reproduces the bug with the old routine (mismatch > 0.5 m)", oldWorst > 0.5f, $"old routine: worst junction mismatch {oldWorst:0.00} m");

        // new routine
        var (roads, uses) = Fixture(); OSMImporter.MatchJunctionHeights(roads, uses);
        float worst = WorstMismatch(uses);
        Check("02 every junction is matched exactly with junctions 12 m apart", worst < 0.001f, $"worst junction mismatch {worst:0.0000} m");

        // targets are the mean of the meeting heights
        float t1 = uses[1][0].r.pts[uses[1][0].i].y, t2 = uses[2][0].r.pts[uses[2][0].i].y;
        Check("03 junction height is the mean of the roads meeting there", Mathf.Abs(t1 - 2.5f) < 0.001f && Mathf.Abs(t2 + 1.5f) < 0.001f, $"x=20: {t1:0.00} m (expected 2.50), x=32: {t2:0.00} m (expected -1.50)");

        // between the junctions the main road is interpolated (no overshoot), and it tapers to 0 beyond 40 m
        var main = roads[0];
        float mid = main.pts[6].y, mid2 = main.pts[7].y;   // x = 24, 28
        Check("04 between junctions: straight interpolation, no overshoot", mid <= 2.5f + 1e-3f && mid >= -1.5f - 1e-3f && mid > mid2, $"x=24: {mid:0.00} m, x=28: {mid2:0.00} m");
        Check("05 beyond the outermost junction the change tapers to zero within 40 m", Mathf.Abs(main.pts[20].y) < 1e-3f && Mathf.Abs(main.pts[0].y - 2.5f * (1f - 20f / 40f)) < 1e-3f,
              $"x=80: {main.pts[20].y:0.000} m, x=0: {main.pts[0].y:0.00} m (expected 1.25)");

        // a single isolated junction behaves like before (40 m taper)
        var a = Line(new Vector3(0, 0, 0), new Vector3(100, 0, 0), 4f, "tertiary"); var b = Line(new Vector3(48, 4, -40), new Vector3(48, 4, 40), 4f, "service");
        var u1 = new Dictionary<long, List<(RoadDressing.Road, int)>> { [1] = new List<(RoadDressing.Road, int)> { (a, 12), (b, 10) } };
        OSMImporter.MatchJunctionHeights(new List<RoadDressing.Road> { a, b }, u1);
        Check("06 an isolated junction: matched, 40 m taper on both sides", Mathf.Abs(a.pts[12].y - b.pts[10].y) < 1e-3f && Mathf.Abs(a.pts[7].y - 2f * 0.5f) < 1e-3f && Mathf.Abs(a.pts[2].y) < 1e-3f,
              $"junction {a.pts[12].y:0.00}/{b.pts[10].y:0.00} m, 20 m away {a.pts[7].y:0.00} m (expected 1.00), 40 m away {a.pts[2].y:0.000} m");

        return $"Junction height tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
