using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>Imports the engine sets made by Tools/Audio/synth_engines.py and writes the per-vehicle profiles into BusAudioConfig.</summary>
    public static class EngineAudioBuilder
    {
        const string Dir = "Assets/BharatBus/Audio/Engines/Real";

        // sound set, reference speeds (as rendered), engine place, cabin sound, vehicles, basis
        static readonly (string set, int[] rpm, float along, float gain, float cut, string[] ids, string basis)[] Table =
        {
            ("volvo_d8k", new[] { 600, 1300, 1550, 1850 }, 0.06f, 0.60f, 1600f, new[] { "hrtc_himsuta" }, "REAL recordings, CC0: Volvo B8R coach (same 7.7 l D8K engine family) pulling through its gears; Volvo bus idling."),
            ("tata_697", new[] { 600, 1100, 1500, 1900 }, 0.88f, 1.00f, 3200f, new[] { "hill_ordinary" }, "REAL recordings, CC0: an old manual diesel bus pulling away; a coach idling. Makes not stated: not a confirmed Tata."),
            ("leyland_h6", new[] { 600, 1100, 1800, 2150 }, 0.88f, 0.95f, 3200f, new[] { "shimla_ordinary" }, "REAL recordings, CC0: buses in India and Nepal. Makes not stated: not a confirmed Leyland."),
            ("midi_4cyl", new[] { 650, 1300, 1650, 2100 }, 0.88f, 0.90f, 3000f, new string[0], "REAL recordings, CC0: an old truck pulling away; a bus idling. Hill Midi and any vehicle without its own set."),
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
