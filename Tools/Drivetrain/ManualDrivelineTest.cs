using System; using BharatBus;
static class T {
  static int pass, fail; static void Check(string n, bool ok, string d) { if (ok) pass++; else fail++; Console.WriteLine((ok ? "PASS  " : "FAIL  ") + n + ": " + d); }
  static readonly float[] R = {600,1200,1600,2200,2300}, N = {750,1200,1200,959,0};
  static float Tq(float r) { if (r <= R[0]) return Math.Max(0, N[0] * r / R[0]); for (int i = 1; i < R.Length; i++) if (r <= R[i]) return N[i-1] + (N[i]-N[i-1]) * (r-R[i-1]) / (R[i]-R[i-1]); return 0; }
  static ManualDriveline.Spec Spec() => new ManualDriveline.Spec { torque = Tq, gears = new[]{5.95f,3.40f,2.12f,1.49f,1.13f,.93f}, reverse = 5.6f, finalDrive = 3.70f, massR2 = MR, dragNm = 200f, exhaustNm = 180f };
  static float MR = 3700; const float r = .52f, dt = .02f, g = 9.81f;
  class Sim { public ManualDriveline d; public float v, x, min = 0, m, grade; public int shifts; int last;
    public Sim(float m, float grade, bool aid = true) { this.m = m; this.grade = grade; MR = m*r*r; d = new ManualDriveline(Spec()) { AutoClutch = aid }; d.StartEngine(); }
    public void Run(float secs, float thr, float pedal = 0, float brake = 0) { for (float t = 0; t < secs; t += dt) { float ax = d.Step(dt, thr, pedal, v / r, brake); float F = ax / r - m*g*(float)Math.Sin(Math.Atan(grade)) - 3.3f*v*Math.Abs(v); float res = .008f*m*g + brake * m * 6f; if (Math.Abs(v) < .02f && Math.Abs(F) < res) v = 0; else { float a = (F - Math.Sign(v == 0 ? F : v) * res) / m; float nv = v + a*dt; if (v != 0 && nv * v < 0 && Math.Abs(F) < res) nv = 0; v = nv; } x += v*dt; min = Math.Min(min, x); if (d.Gear != last) { shifts++; last = d.Gear; } } } 
    public float Kmh => v * 3.6f; }
  static void Main() {
    var s = new Sim(13500, 0); s.d.Select(1); float t30=0,t60=0; for (int i = 0; i < 4000; i++) { s.Run(dt*.9f, 1); if (t30==0&&s.Kmh>30) t30=i*dt; if (t60==0&&s.Kmh>60) t60=i*dt; } Check("flat 13.5 t reaches 80+", s.Kmh > 80, $"{s.Kmh:0} km/h in {s.d.Gear}, 0-30 {t30:0.0} s, 0-60 {t60:0.0} s, {s.shifts-1} shifts");
    foreach (var (m, gr, calc) in new[]{(13500f,.06f,70f),(13500f,.10f,48f),(18000f,.06f,56f),(18000f,.08f,45f),(18000f,.10f,37f)}) { s = new Sim(m, gr); s.d.Select(1); s.Run(150, 1); int g0=s.shifts; s.Run(30,1); Check($"steady climb {m/1000:0.0} t {gr*100:0} %", s.d.Running && s.Kmh <= calc*1.02f && s.Kmh > calc*.80f && s.shifts-g0 <= 1, $"{s.Kmh:0} km/h in gear {s.d.Gear} at {s.d.Rpm:0} rpm (power limit {calc:0}), hunting shifts {s.shifts-g0}"); }
    float g145 = (float)Math.Tan(13.5*Math.PI/180); s = new Sim(18000, g145); s.d.Select(1); s.Run(2,0,0,1); s.Run(8,1); Check("18 t starts and climbs on 13.5 deg", s.d.Running && s.Kmh > 3, $"{s.Kmh:0.0} km/h, rolled back {-s.min:0.00} m, running {s.d.Running}");
    s = new Sim(18000, .12f); s.d.Select(1); s.Run(2,0,0,1); s.Run(6,.9f); Check("hill start 12 % 18 t with aid", s.Kmh > 5 && s.d.Running, $"{s.Kmh:0.0} km/h after 6 s, rolled back {-s.min:0.00} m without hill hold");
    s = new Sim(13500, 0); s.d.Select(1); s.Run(20,1); s.Run(12,0,0,.5f); Check("aid: braking to a stop does not stall", s.v == 0 && s.d.Running, $"{s.Kmh:0.0} km/h, gear {s.d.Gear}, {s.d.Rpm:0} rpm"); s.Run(8,1); Check("aid: pulls away again", s.Kmh > 10, $"{s.Kmh:0} km/h gear {s.d.Gear}");
    bool st = false; s = new Sim(13500, 0, false); s.d.Stalled += () => st = true; s.Run(.5f,0,1); s.d.Select(3); s.Run(3,0,0); Check("manual: clutch dropped in 3rd at idle stalls", st && !s.d.Running, $"{s.d.Rpm:0} rpm");
    bool gr1 = false; s = new Sim(13500, 0, false); s.d.Ground += () => gr1 = true; s.Run(.5f,0,0); bool ok = s.d.Select(1); Check("manual: lever without clutch refused", !ok && gr1, $"gear {s.d.Gear}");
    s = new Sim(13500, 0, false); s.Run(.3f,0,1); s.d.Select(1); for (int i=0;i<100;i++) s.Run(dt*.9f,.35f,1-i/100f); s.Run(3,.5f); Check("manual: smooth start by hand", s.d.Running && s.Kmh > 5, $"{s.Kmh:0.0} km/h, {s.d.Rpm:0} rpm, locked {s.d.Locked}");
    s.Run(6,1); float rpm=s.d.Rpm; s.Run(.5f,0,1); s.d.Select(2, s.v/r); s.Run(.4f,0,.4f); s.Run(3,1); Check("manual: change up to 2nd", s.d.Gear==2 && s.d.Running && s.d.Locked, $"{rpm:0} -> {s.d.Rpm:0} rpm, {s.Kmh:0} km/h");
    s.v = 22; Check("over-rev change refused", !s.d.Select(1, s.v/r), "1st at 79 km/h");
    s = new Sim(13500, 0); s.d.Select(1); s.Run(40,1); s.Run(1,0); float v0=s.v; s.Run(5,0); Check("engine drag slows the bus", s.v < v0 && s.d.Running, $"{v0*3.6:0.0} -> {s.Kmh:0.0} km/h in 5 s");
    s = new Sim(13500,0); s.d.Select(-1); s.Run(6,.4f); Check("reverse", s.Kmh < -3, $"{s.Kmh:0.0} km/h");
    s = new Sim(13500, 0); s.d.Select(1); s.Run(240,1); Check("top speed on the flat 120-126 km/h", s.Kmh > 120 && s.Kmh < 126, $"{s.Kmh:0.0} km/h, {s.d.Rpm:0} rpm, gear {s.d.Gear}");
    s = new Sim(13500, 0); s.v = 118/3.6f; s.d.MatchGear(s.v/r); s.Run(.2f,1); s.d.Step(dt,1,0,0); s.Run(25,1); Check("driven wheels stop for one step at 118 km/h: back in top gear, no over-rev", s.d.Gear == 6 && s.Kmh > 115 && s.d.Rpm < 2300, $"{s.Kmh:0.0} km/h, gear {s.d.Gear}, {s.d.Rpm:0} rpm");
    s = new Sim(13500, .06f); s.v = 69/3.6f; s.d.MatchGear(s.v/r); s.Run(.2f,1); s.d.Step(dt,1,0,0); s.Run(28,1); Check("same on a 6 % climb: keeps the climbing speed", s.Kmh > 63 && s.Kmh < 75, $"{s.Kmh:0.0} km/h, gear {s.d.Gear}, {s.d.Rpm:0} rpm");
    foreach (var (gr, lo, hi) in new[]{(0f,115f,127f),(.06f,63f,75f),(.10f,41f,53f)}) foreach (int spin in new[]{3,8,15}) {   // in the air with still wheels, then the road spins them up
      float v0k = gr == 0 ? 118f : gr < .08f ? 69f : 47f; s = new Sim(13500, gr); s.v = v0k/3.6f; s.d.MatchGear(s.v/r); for (int i=0;i<20;i++) s.d.Step(dt,1,0,0); for (int i=1;i<=spin;i++) s.d.Step(dt,1,0,s.v/r*i/spin);
      s.Run(22,1); float a1=s.Kmh; s.Run(6,1); Check($"lands with still wheels, {gr*100:0} %, spin-up {spin*20} ms", s.Kmh > lo && s.Kmh < hi && Math.Abs(s.Kmh-a1) < 3, $"{a1:0.0} then {s.Kmh:0.0} km/h, gear {s.d.Gear}, {s.d.Rpm:0} rpm"); }
    foreach (var (kg, gr, lo) in new[]{(13500f,.06f,64f),(13500f,.10f,43f),(18000f,.06f,51f),(18000f,.08f,40f)}) {      // full throttle from the flat into a climb, in top gear
      s = new Sim(kg, 0); s.v = 72/3.6f; s.d.MatchGear(s.v/r); while (s.d.Gear < 6) { s.d.Select(s.d.Gear+1, s.v/r); s.Run(2,.3f); } s.v = 72/3.6f; s.grade = gr; s.Run(12,1); float k12=s.Kmh; int sh=s.shifts; s.Run(60,1); int more=s.shifts-sh; s.Run(30,1);
      Check($"flat into {gr*100:0} % at {kg/1000:0.0} t: changes down in time", k12 > lo && s.Kmh > lo-2 && more <= 2, $"{k12:0.0} km/h after 12 s, {s.Kmh:0.0} steady in gear {s.d.Gear} at {s.d.Rpm:0} rpm, later shifts {more}"); }
    Console.WriteLine($"{pass} PASS, {fail} FAIL");
  } }
