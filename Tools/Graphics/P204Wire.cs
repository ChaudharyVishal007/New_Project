// P2-04 wiring (EDIT MODE), idempotent: import settings for the generated ambience clips and the AmbienceManager.
//   unity command script run --file Tools/Graphics/P204Wire.cs --entry P204Wire.Run
// Loops: forced mono, Vorbis quality 0.45, compressed in memory. One-shots (< 1 s): PCM-free ADPCM, decompress on load.
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P204Wire
{
    const string Dir = "Assets/BharatBus/Audio/Ambience/";

    static AudioClip Clip(string name, bool loop)
    {
        string p = Dir + name + ".wav";
        var ai = (AudioImporter)AssetImporter.GetAtPath(p);
        ai.forceToMono = true; ai.loadInBackground = loop;
        var s = ai.defaultSampleSettings;
        s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        s.quality = 0.45f; s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        ai.defaultSampleSettings = s; ai.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
    }

    public static string Run()
    {
        var go = GameObject.Find("Ambience") ?? new GameObject("Ambience");
        var am = go.GetComponent<AmbienceManager>() ?? go.AddComponent<AmbienceManager>();
        am.birds = Clip("Amb_Birds_Day", true); am.insects = Clip("Amb_Night_Insects", true); am.wind = Clip("Amb_Wind_Trees", true);
        am.trafficFar = Clip("Amb_Traffic_Far", true); am.rain = Clip("Amb_Rain", true); am.bazaar = Clip("Amb_Bazaar", true);
        am.engine = Clip("Traffic_Engine", true);
        am.hornCar = Clip("Traffic_Horn_Car", false); am.hornTruck = Clip("Traffic_Horn_Truck", false); am.hornBike = Clip("Traffic_Horn_Bike", false);
        EditorUtility.SetDirty(am);
        // DayNightWeather's old rain source (if any) is superseded at runtime by the ambience rain bed
        EditorSceneManager.MarkSceneDirty(go.scene); EditorSceneManager.SaveScene(go.scene);
        return "AmbienceManager wired: 7 loops, 3 horns";
    }
}
