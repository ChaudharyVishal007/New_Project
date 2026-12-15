// P2-01: build the traffic vehicle prefabs (EDIT MODE).
//   unity command script run --file Tools/Graphics/P201Wire.cs --entry P201Wire.Run
using BharatBus.EditorTools;
public static class P201Wire { public static string Run() => TrafficPrefabBuilder.Build(); }
