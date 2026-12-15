// P2-03: build the person prefabs and put StandCrowd in the scene (EDIT MODE).
//   unity command script run --file Tools/Graphics/P203Wire.cs --entry P203Wire.Run
using BharatBus.EditorTools;
public static class P203Wire { public static string Run() => PeoplePrefabBuilder.Build(); }
