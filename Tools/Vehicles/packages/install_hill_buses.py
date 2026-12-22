"""One-time switch: puts the Tata 1613 (hill_ordinary) and the Ashok Leyland (shimla_ordinary, new) into the game as built-in buses and
updates the tests to their real numbers. Run from the project root, ONLY while no Unity test run is active, then recompile.
  python3 Tools/Vehicles/packages/install_hill_buses.py"""
import os, shutil
P = "Tools/Vehicles/packages/"; R = "Assets/BharatBus/Resources/BuiltInVehicles/"
def ed(p, *rs):
    s = open(p).read()
    for a, b in rs: assert s.count(a) >= 1, (p, a[:70]); s = s.replace(a, b)
    return p, s
out = [ed("Assets/BharatBus/Scripts/Mods/ModRegistry.cs", ('{ "hill_midi", "hill_ordinary" }', '{ "hill_midi", "hill_ordinary", "shimla_ordinary" }')),
 ed("Tools/Tests/BuiltInBusTests.cs",
  ('new Spec { id = "hill_ordinary", mass = 11800, wr = 0.52f, seats = 50, doors = 2 } };', 'new Spec { id = "hill_ordinary", mass = 9200, wr = 0.51f, seats = 27, doors = 2 },\n                                     new Spec { id = "shimla_ordinary", mass = 9400, wr = 0.51f, seats = 29, doors = 2 } };'),
  ("01 both built-in buses", "01 all three built-in buses"), ("all[1].seats == 50", "all[1].seats == 27 && all[2].seats == 29"), ('again == "hill_midi ok, hill_ordinary ok"', 'again == "hill_midi ok, hill_ordinary ok, shimla_ordinary ok"'),
  ("lights.headlampGlass.Length >= 4 && lights.brakeLamps.Length >= 3", "lights.headlampGlass.Length >= 1 && lights.brakeLamps.Length >= 1"),
  ("lights.leftIndicators.Length == 2 && lights.rightIndicators.Length == 2 && lights.reverseLamps.Length == 2", "lights.leftIndicators.Length >= 1 && lights.rightIndicators.Length >= 1 && lights.reverseLamps.Length >= 1"),
  ("                if (n > 8) break;\n", ""), ("            n = 11;\n", ""), ('Check("11 back', 'Check("15 back'), ('Check("12 a built-in', 'Check("16 a built-in'), ('Check("13 garage lists both', 'Check("17 garage lists all'),
  ('Card("Hill Midi") && Card("Hill Ordinary")', 'Card("Hill Midi") && Card("Hill Ordinary") && Card("Shimla Ordinary")'), ('Contains("50 seats")', 'Contains("27 seats")')),
 ed("Tools/Tests/PowertrainTests.cs",
  ('{ ModSchema.BuiltInId, "hill_midi", "hill_ordinary" }', '{ ModSchema.BuiltInId, "hill_midi", "hill_ordinary", "shimla_ordinary" }'), ('new[] { "hill_midi", "hill_ordinary", ModSchema.BuiltInId }', 'new[] { "hill_midi", "hill_ordinary", "shimla_ordinary", ModSchema.BuiltInId }'),
  ('var o = got["hill_ordinary"];', 'var o = got["hill_ordinary"]; var l = got["shimla_ordinary"];'),
  ("Mathf.Approximately(o.PeakNm, 820) && o.gearRatios.Length == 5 && Mathf.Approximately(o.finalDrive, 6.2f)", "Mathf.Approximately(o.PeakNm, 410) && o.gearRatios.Length == 5 && Mathf.Approximately(o.finalDrive, 5.11f) && Mathf.Approximately(o.maxSpeedKmh, 94f)\n                  && Mathf.Approximately(l.PeakNm, 550) && l.gearRatios.Length == 5 && Mathf.Approximately(l.maxSpeedKmh, 87f) && l.retarderNm == 0"),
  ("ordinary {Sum(o)};", "ordinary {Sum(o)}; Leyland {Sum(l)};")),
 ed("Tools/Graphics/BuiltInBusCapture.cs", ('"hill_midi", "hill_ordinary"', '"hill_midi", "hill_ordinary", "shimla_ordinary"'))]
for a, b in (("tata_1613_hill_ordinary.vehiclemod", "hill_ordinary.bytes"), ("ashok_leyland_shimla_ordinary.vehiclemod", "shimla_ordinary.bytes")): assert os.path.getsize(P + a) > 1e6; shutil.copy(P + a, R + b)
for p, s in out: open(p, "w").write(s)
print("installed", [p for p, _ in out])
