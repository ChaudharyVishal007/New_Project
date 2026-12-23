using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>Imports the engine sets made by Tools/Audio/synth_engines.py and writes the per-vehicle profiles into BusAudioConfig.</summary>
    public static class EngineAudioBuilder
    {
        const string Dir = "Assets/BharatBus/Audio/Engines";

        // sound set, reference speeds (as rendered), engine place, cabin sound, vehicles, basis
        static readonly (string set, int[] rpm, float along, float gain, float cut, string[] ids, string basis)[] Table =
        {
            ("volvo_d8k", new[] { 600, 950, 1450, 2050 }, 0.06f, 0.60f, 900f, new[] { "hrtc_himsuta" }, "Volvo D8K, inline 6, 7.7 l, rear engine (maker data). Sound SYNTHESISED."),
            ("tata_697", new[] { 600, 1050, 1650, 2350 }, 0.88f, 1.00f, 3200f, new[] { "hill_ordinary" }, "Tata 5.7 l inline 6, front engine (dealer listings; exact version not confirmed). Sound SYNTHESISED."),
            ("leyland_h6", new[] { 600, 1000, 1550, 2250 }, 0.88f, 0.95f, 2600f, new[] { "shimla_ordinary" }, "Ashok Leyland H series inline 6, front engine (maker page and listings). Sound SYNTHESISED."),
            ("midi_4cyl", new[] { 650, 1100, 1700, 2450 }, 0.88f, 0.90f, 2600f, new string[0], "Generic 4-cylinder turbo diesel (ESTIMATED): Hill Midi and any vehicle without its own set. Sound SYNTHESISED."),
        };

        [MenuItem("Bharat Bus/Audio/Build Engine Profiles")]
        public static void BuildMenu() => Debug.Log(Build());

        /// <summary>Import settings plus profiles; safe to run again.</summary>
        public static string Build()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Dir }))
            {
                var ai = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)); var ss = ai.defaultSampleSettings;
                if (!ai.forceToMono && ss.compressionFormat == AudioCompressionFormat.Vorbis && ss.loadType == AudioClipLoadType.DecompressOnLoad) continue;
                ai.forceToMono = false;                                  // already mono; forcing it would also normalise away the loudness differences
                ss.loadType = AudioClipLoadType.DecompressOnLoad; ss.compressionFormat = AudioCompressionFormat.Vorbis; ss.quality = 0.6f; ss.preloadAudioData = true;
                ai.defaultSampleSettings = ss; ai.SaveAndReimport();
            }
            var cfg = AssetDatabase.LoadAssetAtPath<BusAudioConfig>("Assets/BharatBus/Audio/BusAudioConfig.asset");
            AudioClip C(string set, string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{set}/{n}.wav");
            cfg.engines = Table.Select(t => new VehicleAudioProfile
            {
                name = t.set, vehicleIds = t.ids, basis = t.basis, refRpm = t.rpm.Select(r => (float)r).ToArray(), along = t.along, cabinGain = t.gain, cabinCutoffHz = t.cut,
                load = t.rpm.Select(r => C(t.set, "Load_" + r)).ToArray(), coast = t.rpm.Select(r => C(t.set, "Coast_" + r)).ToArray(), start = C(t.set, "Start"),
            }).ToArray();
            EditorUtility.SetDirty(cfg); AssetDatabase.SaveAssets();
            int missing = cfg.engines.Sum(e => e.load.Count(c => !c) + e.coast.Count(c => !c) + (e.start ? 0 : 1));
            return $"{cfg.engines.Length} engine profiles, {missing} clips missing";
        }
    }
}
