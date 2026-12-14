using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    public enum ManeuverType
    {
        None, Straight, KeepLeft, KeepRight, TurnLeft, TurnRight, SharpLeft, SharpRight,
        UTurnLeft, UTurnRight, BendLeft, BendRight, HairpinLeft, HairpinRight, Arrive
    }

    /// <summary>One instruction on the route, at distance s (m from the route start).</summary>
    public struct Maneuver
    {
        public ManeuverType type;
        public float s;
        public float angle;          // signed heading change, + = right (deg)
        public int junction;         // index into NavMapData.junctions, -1 = geometry only (bend/hairpin)
        public string text;          // "Turn left onto Civil Lines Road"
        public string shortText;     // "Turn left"
        public string road;          // road after the maneuver
        public bool IsTurn => type >= ManeuverType.KeepLeft && type <= ManeuverType.UTurnRight;
        public bool IsBend => type >= ManeuverType.BendLeft && type <= ManeuverType.HairpinRight;
    }

    public struct Section { public float s0, s1, avgGrade, maxGrade; }
    public struct RouteJunction { public float s; public int index; }

    /// <summary>
    /// Navigation view of the authoritative RoutePath: built ONCE (≈ 10 ms) and then only read.
    /// Every value comes from the route geometry, its OSM metadata and the terrain-snapped heights —
    /// nothing is invented: if a value has no source it is left empty.
    /// </summary>
    public class NavigationRoute
    {
        public const float Step = 2f;               // sample spacing (m)
        public readonly RoutePath path;
        public readonly NavMapData data;
        public float Length { get; private set; }
        public int N { get; private set; }
        public Vector2[] pos;                        // world XZ per sample
        public float[] elev;                         // m above sea level (road surface; DERIVED from DEM)
        public float[] grade;                        // % over ±25 m
        public float[] expTime;                      // s, cumulative expected driving time at limit / curve speed
        public string Destination = "";
        public float ElevMin, ElevMax, TotalClimb, TotalDescent;
        public readonly List<Maneuver> maneuvers = new List<Maneuver>();
        public readonly List<Section> steep = new List<Section>();
        public readonly List<RouteJunction> junctions = new List<RouteJunction>();
        public readonly List<(float s, string name)> roadChanges = new List<(float, string)>();

        public NavigationRoute(RoutePath path, NavMapData data, string destination)
        {
            this.path = path; this.data = data; Destination = destination ?? "";
            Sample();
            Expected();
            Junctions();
            Maneuvers();
            Steep();
            Roads();
        }

        public int Index(float s) => Mathf.Clamp(Mathf.RoundToInt(s / Step), 0, N - 1);
        public float ElevationAt(float s) => elev[Index(s)];
        public float GradeAt(float s) => grade[Index(s)];
        public float ExpectedTimeAt(float s)
        {
            float f = Mathf.Clamp(s / Step, 0, N - 1); int i = Mathf.Min((int)f, N - 2);
            return Mathf.Lerp(expTime[i], expTime[i + 1], f - i);
        }

        /// <summary>Readable road name: OSM name, else ref (NH503), else the road class.</summary>
        public string RoadName(float s)
        {
            var r = path.RoadAt(s);
            if (r == null) return "";
            if (!string.IsNullOrEmpty(r.name)) return r.name;
            if (!string.IsNullOrEmpty(r.refTag)) return r.refTag.Replace(";", " / ");
            return r.highway == "service" ? "Service road" : "";
        }

        public string RoadRef(float s)
        {
            var r = path.RoadAt(s);
            return r != null && !string.IsNullOrEmpty(r.refTag) && !string.IsNullOrEmpty(r.name) ? r.refTag.Replace(";", " / ") : "";
        }

        // ------------------------------------------------------------------ samples
        void Sample()
        {
            Length = path.Length;
            N = Mathf.FloorToInt(Length / Step) + 1;
            pos = new Vector2[N]; elev = new float[N]; grade = new float[N]; expTime = new float[N];
            float datum = data ? data.elevationDatum : 0f;
            for (int i = 0; i < N; i++)
            {
                path.Sample(Mathf.Min(i * Step, Length), 0f, out var p, out _);
                pos[i] = new Vector2(p.x, p.z);
                elev[i] = p.y + datum;
            }
            int w = Mathf.RoundToInt(25f / Step);
            ElevMin = float.MaxValue; ElevMax = float.MinValue;
            for (int i = 0; i < N; i++)
            {
                int a = Mathf.Max(0, i - w), b = Mathf.Min(N - 1, i + w);
                grade[i] = b > a ? (elev[b] - elev[a]) / ((b - a) * Step) * 100f : 0f;
                ElevMin = Mathf.Min(ElevMin, elev[i]); ElevMax = Mathf.Max(ElevMax, elev[i]);
            }
            // climb / descent on a 20 m smoothed profile (raw samples count every tiny bump twice)
            int k = Mathf.RoundToInt(20f / Step); float prev = elev[0];
            for (int i = k; i < N; i += k) { float d = elev[i] - prev; if (d > 0) TotalClimb += d; else TotalDescent -= d; prev = elev[i]; }
        }

        Vector2 Dir(int i)
        {
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(N - 1, i + 1);
            var d = pos[b] - pos[a];
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.up;
        }

        /// <summary>Mean travel direction over [s0, s1].</summary>
        Vector2 MeanDir(float s0, float s1)
        {
            int a = Index(Mathf.Max(0, s0)), b = Index(Mathf.Min(Length, s1));
            var d = pos[b] - pos[a];
            return d.sqrMagnitude > 1e-4f ? d.normalized : Dir(a);
        }

        /// <summary>Signed angle a→b in degrees, + = clockwise seen from above = a right turn.</summary>
        public static float Signed(Vector2 a, Vector2 b) => -Vector2.SignedAngle(a, b);

        // ------------------------------------------------------------------ expected driving time
        void Expected()
        {
            int w = Mathf.RoundToInt(10f / Step);
            expTime[0] = 0;
            for (int i = 1; i < N; i++)
            {
                float s = i * Step;
                var r = path.RoadAt(s);
                float limit = r != null && r.maxSpeedKmh > 1f ? r.maxSpeedKmh : 50f;
                limit = path.SpeedLimitAt(s, limit);
                float ang = Mathf.Abs(Signed(Dir(Mathf.Max(0, i - w)), Dir(Mathf.Min(N - 1, i + w)))) * Mathf.Deg2Rad;
                float curve = ang > 1e-3f ? Mathf.Sqrt(1.6f * (2f * w * Step) / ang) * 3.6f : 999f;   // 1.6 m/s² lateral
                float v = Mathf.Max(8f, Mathf.Min(limit * 0.9f, curve)) / 3.6f;
                expTime[i] = expTime[i - 1] + Step / v;
            }
        }

        // ------------------------------------------------------------------ junctions (OSM topology)
        void Junctions()
        {
            if (!data || data.junctions == null) return;
            for (int j = 0; j < data.junctions.Length; j++)
            {
                var jp = data.junctions[j].pos;
                int hint = -1;
                float s = path.Project(new Vector3(jp.x, 0, jp.y), ref hint, out _, out float d);
                if (d > 12f) continue;
                junctions.Add(new RouteJunction { s = s, index = j });
            }
            junctions.Sort((a, b) => a.s.CompareTo(b.s));
        }

        // ------------------------------------------------------------------ maneuvers
        void Maneuvers()
        {
            var taken = new List<float>();
            foreach (var rj in junctions)
            {
                if (rj.s < 15f || rj.s > Length - 15f) continue;
                if (taken.Count > 0 && rj.s - taken[taken.Count - 1] < 30f)
                {
                    // one maneuver per junction cluster: a real turn replaces a 'continue straight' just before it
                    int last = maneuvers.Count - 1;
                    if (last < 0 || maneuvers[last].type != ManeuverType.Straight) continue;
                    maneuvers.RemoveAt(last); taken.RemoveAt(taken.Count - 1);
                }
                var jn = data.junctions[rj.index];
                Vector2 hin = MeanDir(rj.s - 35f, rj.s - 8f), hout = MeanDir(rj.s + 8f, rj.s + 35f);
                float a = Signed(hin, hout);
                // fork: another branch leaves within 40° of the way we go
                bool fork = false; float forkSide = 0; NavRoadClass best = NavRoadClass.Water;
                for (int b = jn.branchStart; b < jn.branchStart + jn.branchCount; b++)
                {
                    var br = data.branches[b];
                    if (br.cls < best) best = br.cls;
                    float ab = Vector2.Angle(br.dir, hout);
                    if (ab < 40f && Vector2.Angle(br.dir, -hin) > 30f) { fork = true; forkSide = Signed(br.dir, hout); }
                }
                ManeuverType t;
                float aa = Mathf.Abs(a);
                if (aa >= 160f) t = a > 0 ? ManeuverType.HairpinRight : ManeuverType.HairpinLeft;   // a through route never reverses onto the same road: a 160°+ turn here is a hairpin junction
                else if (aa >= 115f) t = a > 0 ? ManeuverType.SharpRight : ManeuverType.SharpLeft;
                else if (aa >= 35f) t = a > 0 ? ManeuverType.TurnRight : ManeuverType.TurnLeft;
                else if (fork) t = forkSide > 0 ? ManeuverType.KeepRight : ManeuverType.KeepLeft;
                else
                {
                    // straight through: announce only when the road changes or a road of equal/higher class crosses
                    var rIn = path.RoadAt(rj.s - 20f); var rOut = path.RoadAt(rj.s + 20f);
                    bool nameChange = rIn != null && rOut != null && RoadName(rj.s - 20f) != RoadName(rj.s + 20f) && RoadName(rj.s + 20f) != "";
                    bool majorCross = best <= NavRoadClass.Secondary;
                    if (!nameChange && !majorCross) continue;
                    t = ManeuverType.Straight;
                }
                Add(t, rj.s, a, rj.index);
                taken.Add(rj.s);
            }
            // mountain bends and hairpins (no junction): from geometry only
            int w = Mathf.RoundToInt(20f / Step);
            var turn = new float[N];
            for (int i = w; i < N - w; i++) turn[i] = Signed(Dir(i - w), Dir(i + w));
            for (int i = w; i < N - w; i++)
            {
                if (Mathf.Abs(turn[i]) < 45f) continue;
                int i0 = i; while (i < N - w && Mathf.Abs(turn[i]) >= 45f && Mathf.Sign(turn[i]) == Mathf.Sign(turn[i0])) i++;
                int i1 = i - 1, peak = i0; for (int k = i0; k <= i1; k++) if (Mathf.Abs(turn[k]) > Mathf.Abs(turn[peak])) peak = k;
                float total = Signed(MeanDir(i0 * Step - 30f, i0 * Step - 10f), MeanDir(i1 * Step + 10f, i1 * Step + 30f));
                float s = peak * Step;
                if (Mathf.Abs(total) < 70f) continue;
                bool nearJunction = false;
                foreach (var m in maneuvers) if (Mathf.Abs(m.s - s) < 40f) { nearJunction = true; break; }
                if (nearJunction) continue;
                Add(Mathf.Abs(total) >= 135f ? (total > 0 ? ManeuverType.HairpinRight : ManeuverType.HairpinLeft)
                                             : (total > 0 ? ManeuverType.BendRight : ManeuverType.BendLeft), s, total, -1);
            }
            Add(ManeuverType.Arrive, Length, 0, -1);
            maneuvers.Sort((x, y) => x.s.CompareTo(y.s));
        }

        void Add(ManeuverType t, float s, float angle, int junction)
        {
            string after = t == ManeuverType.Arrive ? Destination : RoadName(Mathf.Min(Length, s + 40f));
            string before = RoadName(Mathf.Max(0, s - 40f));
            string shortText = ShortText(t);
            string text = shortText;
            if (t == ManeuverType.Arrive) text = string.IsNullOrEmpty(Destination) ? "Arrive at destination" : "Arrive at " + Destination;
            else if (!t.ToString().Contains("Bend") && !t.ToString().Contains("Hairpin") && after != "" && after != before) text += " onto " + after;
            maneuvers.Add(new Maneuver { type = t, s = s, angle = angle, junction = junction, text = text, shortText = shortText, road = after });
        }

        public static string ShortText(ManeuverType t)
        {
            switch (t)
            {
                case ManeuverType.Straight: return "Continue straight";
                case ManeuverType.KeepLeft: return "Keep left";
                case ManeuverType.KeepRight: return "Keep right";
                case ManeuverType.TurnLeft: return "Turn left";
                case ManeuverType.TurnRight: return "Turn right";
                case ManeuverType.SharpLeft: return "Sharp left";
                case ManeuverType.SharpRight: return "Sharp right";
                case ManeuverType.UTurnLeft: case ManeuverType.UTurnRight: return "Make a U-turn";
                case ManeuverType.BendLeft: return "Sharp bend left";
                case ManeuverType.BendRight: return "Sharp bend right";
                case ManeuverType.HairpinLeft: return "Hairpin bend left";
                case ManeuverType.HairpinRight: return "Hairpin bend right";
                case ManeuverType.Arrive: return "Arrive";
                default: return "Follow the route";
            }
        }

        // ------------------------------------------------------------------ steep sections (≥ 7 % for ≥ 150 m)
        void Steep()
        {
            const float Min = 7f, MinLen = 150f, Gap = 20f;
            int i = 0;
            while (i < N)
            {
                if (Mathf.Abs(grade[i]) < Min) { i++; continue; }
                float sign = Mathf.Sign(grade[i]); int i0 = i, last = i;
                while (i < N && (Mathf.Sign(grade[i]) == sign && Mathf.Abs(grade[i]) >= Min || (i - last) * Step < Gap))
                {
                    if (Mathf.Sign(grade[i]) == sign && Mathf.Abs(grade[i]) >= Min) last = i;
                    i++;
                }
                if ((last - i0) * Step < MinLen) continue;
                float sum = 0, mx = 0;
                for (int k = i0; k <= last; k++) { sum += grade[k]; if (Mathf.Abs(grade[k]) > Mathf.Abs(mx)) mx = grade[k]; }
                steep.Add(new Section { s0 = i0 * Step, s1 = last * Step, avgGrade = sum / (last - i0 + 1), maxGrade = mx });
            }
        }

        void Roads()
        {
            string prev = null;
            for (float s = 0; s < Length; s += 10f)
            {
                string n = RoadName(s);
                if (n != prev) { roadChanges.Add((s, n)); prev = n; }
            }
        }
    }
}
