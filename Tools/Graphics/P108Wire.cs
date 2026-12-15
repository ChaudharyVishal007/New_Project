// P1-08 wiring (EDIT MODE): petrol pumps at OSM amenity=fuel locations.
//   unity command script run --file Tools/Graphics/P108Wire.cs --entry P108Wire.Fuel --timeout 600
//   unity command script run --file Tools/Graphics/P108Wire.cs --entry P108Wire.Retaining --timeout 600   (bus-station retaining walls)
using BharatBus.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P108Wire
{
    public static string Fuel()
    {
        string log = FuelStations.Build("MapData/kangra.osm");
        var scene = GameObject.Find("FuelStations").scene;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return log;
    }

    public static string Retaining()
    {
        string log = StationRetaining.Build();
        var scene = GameObject.Find("StationRetaining").scene;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return log;
    }
}
