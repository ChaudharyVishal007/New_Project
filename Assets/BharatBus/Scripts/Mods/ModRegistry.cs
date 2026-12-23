using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>One installed (or failed) imported vehicle.</summary>
    [Serializable]
    public class InstalledMod
    {
        public string vehicleId, displayName, author, version, licence, folder;
        public float length, width, height; public int axles;
        public bool hasPreview;
        public long importedUtcTicks;
        /// <summary>Shipped with the game (P5-02): installed from the build, cannot be removed; stamp = content hash of the shipped package.</summary>
        public bool builtIn; public string builtInStamp;
        public int seats;
        /// <summary>Garage text for the engine and gearbox (P5-04); empty = the HRTC bus's powertrain.</summary>
        public string powertrain;
    }

    [Serializable] class RegistryFile { public int version = 1; public List<InstalledMod> mods = new List<InstalledMod>(); }

    /// <summary>Result of an import attempt (never throws to the caller).</summary>
    public class ImportResult
    {
        public bool ok; public string vehicleId, message;
        public readonly List<string> errors = new List<string>(), warnings = new List<string>();
        public override string ToString() => ok ? $"OK {vehicleId}" + (warnings.Count > 0 ? $" ({warnings.Count} warnings)" : "") : "FAILED: " + string.Join(" | ", errors);
    }

    /// <summary>
    /// Offline vehicle mod storage: persistentDataPath/Mods/. Validates and installs .vehiclemod packages, keeps
    /// registry.json (atomic writes), removes mods. Imports never throw: every failure becomes an ImportResult error,
    /// and partial files are deleted. Nothing here touches built-in game assets.
    /// </summary>
    public static class ModRegistry
    {
        public const long MaxJsonBytes = 256 * 1024, MaxPreviewBytes = 2 * 1024 * 1024, MaxGlbBytes = 100L * 1024 * 1024;
        static string rootOverride;
        /// <summary>Tests point the registry at a temporary folder.</summary>
        public static void SetRootForTests(string path) { rootOverride = path; cache = null; }
        public static string Root => rootOverride ?? Path.Combine(Application.persistentDataPath, "Mods");
        public static string IncomingFolder => Path.Combine(Root, "Incoming");
        static string RegistryPath => Path.Combine(Root, "registry.json");

        static RegistryFile cache;
        public static IReadOnlyList<InstalledMod> Installed { get { Load(); return cache.mods; } }
        public static InstalledMod Find(string id) { Load(); return cache.mods.Find(m => m.vehicleId == id); }

        static void Load()
        {
            if (cache != null) return;
            cache = new RegistryFile();
            try
            {
                if (File.Exists(RegistryPath))
                {
                    var r = JsonUtility.FromJson<RegistryFile>(File.ReadAllText(RegistryPath));
                    if (r != null && r.mods != null) cache = r;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Mods] registry.json unreadable, rebuilding from folders: " + e.Message); cache = new RegistryFile(); }
            RecoverInterrupted();
            // drop entries whose folder vanished (user deleted it by hand)
            cache.mods.RemoveAll(m => m == null || string.IsNullOrEmpty(m.vehicleId) || !Directory.Exists(ModFolder(m.vehicleId)));
        }

        /// <summary>
        /// Repairs an install that was interrupted (app killed, phone off): a half-written "&lt;id&gt;.importing" folder is
        /// deleted; if a replace stopped after moving the old copy aside ("&lt;id&gt;.old") but before the new one was in place,
        /// the old copy is restored so the vehicle stays installed.
        /// </summary>
        static void RecoverInterrupted()
        {
            try
            {
                if (!Directory.Exists(Root)) return;
                foreach (var d in Directory.GetDirectories(Root))
                {
                    string name = Path.GetFileName(d);
                    if (name.EndsWith(".importing", StringComparison.Ordinal)) { SafeDelete(d); Debug.LogWarning("[Mods] removed an interrupted import: " + name); }
                    else if (name.EndsWith(".old", StringComparison.Ordinal))
                    {
                        string final = Path.Combine(Root, name.Substring(0, name.Length - 4));
                        if (Directory.Exists(final)) SafeDelete(d);
                        else { Directory.Move(d, final); Debug.LogWarning("[Mods] restored the previous copy after an interrupted replace: " + Path.GetFileName(final)); }
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Mods] could not tidy the Mods folder: " + e.Message); }
        }

        static void Save()
        {
            Directory.CreateDirectory(Root);
            string tmp = RegistryPath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(cache, true));
            if (File.Exists(RegistryPath)) File.Replace(tmp, RegistryPath, null); else File.Move(tmp, RegistryPath);
        }

        public static string ModFolder(string id) => Path.Combine(Root, id);

        /// <summary>Validate everything without installing (used by Import and by the tests).</summary>
        public static ImportResult Validate(string packagePath, out ModManifest manifest, out VehicleConfig config, out GlbInfo glb)
        {
            var r = new ImportResult(); manifest = null; config = null; glb = null;
            try
            {
                using var pkg = ModPackage.Open(packagePath);
                if (!pkg.Has("manifest.json")) { r.errors.Add("manifest.json is missing."); return r; }
                manifest = ModSchema.ParseManifest(pkg.ReadText("manifest.json", MaxJsonBytes), r.errors, r.warnings);
                if (manifest == null || r.errors.Count > 0) return r;
                r.vehicleId = manifest.vehicleId;
                if (!pkg.Has(manifest.model)) r.errors.Add($"The model file '{manifest.model}' is missing.");
                else if (!manifest.model.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) r.errors.Add("The model must be a .glb file.");
                if (!pkg.Has(manifest.vehicleConfig)) r.errors.Add($"The vehicle config '{manifest.vehicleConfig}' is missing.");
                if (!string.IsNullOrEmpty(manifest.preview) && !pkg.Has(manifest.preview)) r.errors.Add($"The preview image '{manifest.preview}' is missing.");
                if (r.errors.Count > 0) return r;

                config = ModSchema.ParseVehicle(pkg.ReadText(manifest.vehicleConfig, MaxJsonBytes), r.errors, r.warnings);
                if (r.errors.Count > 0) return r;

                glb = GlbInspector.Inspect(pkg.Read(manifest.model, MaxGlbBytes));
                CheckNodes(config, glb, r);

                if (!string.IsNullOrEmpty(manifest.preview))
                {
                    var pb = pkg.Read(manifest.preview, MaxPreviewBytes);
                    var (w, h) = GlbInspector.ImageSize(pb, 0, pb.Length);
                    if (w > 1024 || h > 1024 || w <= 0 || h <= 0) r.errors.Add($"preview is {w}×{h}; the limit is 1024×1024.");
                }
            }
            catch (ModImportException e) { r.errors.Add(e.Message); }
            catch (Exception e) { r.errors.Add("Unexpected error while reading the package: " + e.GetType().Name); Debug.LogException(e); }
            r.ok = r.errors.Count == 0;
            return r;
        }

        /// <summary>Named nodes referenced by vehicle.json must exist in the model (lights are optional groups, wheels and doors are not).</summary>
        static void CheckNodes(VehicleConfig c, GlbInfo g, ImportResult r)
        {
            var names = new HashSet<string>(g.nodeNames);
            foreach (var kv in c.wheelNodes) if (!names.Contains(kv.Value)) r.errors.Add($"Wheel node '{kv.Value}' ({kv.Key}) is not in the model.");
            foreach (var d in c.doors) if (d.node != null && !names.Contains(d.node)) r.errors.Add($"Door node '{d.node}' is not in the model.");
            foreach (var kv in c.lightNodes)
            {
                kv.Value.RemoveAll(n => { bool miss = !names.Contains(n); if (miss) r.warnings.Add($"Light node '{n}' ({kv.Key}) is not in the model; that light is disabled."); return miss; });
            }
        }

        /// <summary>Validate and install. <paramref name="replace"/> allows re-importing an id that is already installed.</summary>
        public static ImportResult Import(string packagePath, bool replace = false)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = ImportInner(packagePath, replace);
            Debug.Log($"[ModPerf] import {(r.ok ? "ok" : "failed")} {r.vehicleId ?? "?"} {sw.ElapsedMilliseconds} ms ({new FileInfo(packagePath).Length / 1024} KB)" + (r.ok ? "" : " — " + string.Join(" | ", r.errors)));
            return r;
        }

        /// <summary>Vehicles shipped with the game as Resources/BuiltInVehicles/&lt;id&gt;.bytes (.vehiclemod packages), installed by <see cref="EnsureBuiltIns"/>.</summary>
        public static readonly string[] BuiltInProfiles = { "hill_midi", "hill_ordinary", "shimla_ordinary" };
        public static bool IsBuiltInProfile(string id) => Array.IndexOf(BuiltInProfiles, id) >= 0;
        static bool installingBuiltIn;

        /// <summary>Installs or refreshes the shipped vehicles through the normal validated import. Cheap when up to date
        /// (one hash per package). Returns a short report.</summary>
        public static string EnsureBuiltIns()
        {
            Load(); var report = new List<string>();
            foreach (var id in BuiltInProfiles)
            {
                var ta = Resources.Load<TextAsset>("BuiltInVehicles/" + id);
                if (!ta) { report.Add(id + " missing from the build"); continue; }
                try
                {
                    byte[] bytes = ta.bytes; string stamp = Hash128.Compute(bytes).ToString();
                    var have = Find(id);
                    if (have != null && have.builtIn && have.builtInStamp == stamp && Directory.Exists(ModFolder(id))) { report.Add(id + " ok"); continue; }
                    string tmp = Path.Combine(Application.temporaryCachePath, id + ".vehiclemod");
                    File.WriteAllBytes(tmp, bytes);
                    installingBuiltIn = true; ImportResult r;
                    try { r = Import(tmp, replace: true); } finally { installingBuiltIn = false; try { File.Delete(tmp); } catch { } }
                    if (r.ok) { var m = Find(id); m.builtIn = true; m.builtInStamp = stamp; Save(); report.Add(id + " installed"); }
                    else { report.Add(id + " FAILED " + string.Join(" | ", r.errors)); Debug.LogError("[Mods] built-in vehicle " + id + " did not install: " + string.Join(" | ", r.errors)); }
                }
                finally { Resources.UnloadAsset(ta); }
            }
            return string.Join(", ", report);
        }

        static ImportResult ImportInner(string packagePath, bool replace)
        {
            Load();
            var r = Validate(packagePath, out var man, out var cfg, out _);
            if (!r.ok) return r;
            if (IsBuiltInProfile(man.vehicleId) && !installingBuiltIn) { r.ok = false; r.errors.Add($"'{man.vehicleId}' is the id of a built-in vehicle; give the mod its own vehicleId."); return r; }
            if (Find(man.vehicleId) != null && !replace) { r.ok = false; r.errors.Add($"A vehicle with id '{man.vehicleId}' is already installed. Remove it first or choose Replace."); return r; }

            string final = ModFolder(man.vehicleId), staging = final + ".importing", old = final + ".old";
            try
            {
                SafeDelete(staging);
                using (var pkg = ModPackage.Open(packagePath))
                {
                    var names = new List<string> { man.model, man.vehicleConfig, "manifest.json" };
                    if (!string.IsNullOrEmpty(man.preview)) names.Add(man.preview);
                    if (pkg.Has("LICENSE.txt")) names.Add("LICENSE.txt");
                    pkg.ExtractTo(staging, names);
                }
                // swap in atomically-ish: old -> .old, staging -> final, delete .old
                SafeDelete(old);
                if (Directory.Exists(final)) Directory.Move(final, old);
                Directory.Move(staging, final);
                SafeDelete(old);

                cache.mods.RemoveAll(m => m.vehicleId == man.vehicleId);
                cache.mods.Add(new InstalledMod
                {
                    vehicleId = man.vehicleId, displayName = man.displayName, author = man.author ?? "", version = man.version ?? "", licence = man.licence ?? "",
                    folder = man.vehicleId, length = cfg.length, width = cfg.width, height = cfg.height, axles = cfg.axles.Count,
                    hasPreview = !string.IsNullOrEmpty(man.preview), importedUtcTicks = DateTime.UtcNow.Ticks, seats = cfg.seats, powertrain = cfg.powertrain != null && VehicleHost.I && VehicleHost.I.BuiltInPowertrain != null ? PowertrainConfig.Summary(cfg.powertrain.Over(VehicleHost.I.BuiltInPowertrain)) : "",
                });
                Save();
                r.message = $"Installed '{man.displayName}'.";
            }
            catch (Exception e)
            {
                r.ok = false; r.errors.Add("Install failed: " + (e is ModImportException ? e.Message : e.GetType().Name + " " + e.Message));
                SafeDelete(staging);
                if (!Directory.Exists(final) && Directory.Exists(old)) { try { Directory.Move(old, final); } catch { } }
            }
            return r;
        }

        /// <summary>Remove an imported vehicle (only its own folder). The built-in bus cannot be removed.</summary>
        public static bool Remove(string id, out string message)
        {
            Load();
            if (id == ModSchema.BuiltInId) { message = "The built-in bus cannot be removed."; return false; }
            var m = Find(id);
            if (m == null) { message = "That vehicle is not installed."; return false; }
            if (m.builtIn) { message = $"'{m.displayName}' comes with the game and cannot be removed."; return false; }
            string dir = Path.GetFullPath(ModFolder(id)), root = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!dir.StartsWith(root, StringComparison.Ordinal)) { message = "Refusing to delete outside the Mods folder."; return false; }
            try { SafeDelete(dir); } catch (Exception e) { message = "Could not delete files: " + e.Message; return false; }
            cache.mods.Remove(m); Save();
            message = $"Removed '{m.displayName}'.";
            return true;
        }

        /// <summary>Import every .vehiclemod found in Mods/ and Mods/Incoming (copied there by USB or the file picker). Successful files are moved aside.</summary>
        public static List<ImportResult> ScanIncoming()
        {
            var results = new List<ImportResult>();
            Directory.CreateDirectory(IncomingFolder);
            var files = new List<string>();
            foreach (var d in new[] { Root, IncomingFolder })
                foreach (var f in Directory.GetFiles(d))
                    if (f.EndsWith(".vehiclemod", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bussidmod", StringComparison.OrdinalIgnoreCase)) files.Add(f);   // .bussidmod: reported, never imported
            foreach (var f in files)
            {
                var r = Import(f, replace: false);
                results.Add(r);
                try
                {
                    string done = Path.Combine(IncomingFolder, r.ok ? "imported" : "failed");
                    Directory.CreateDirectory(done);
                    string target = Path.Combine(done, Path.GetFileName(f));
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(f, target);
                }
                catch (Exception e) { Debug.LogWarning("[Mods] could not move " + f + ": " + e.Message); }
            }
            return results;
        }

        public static string PreviewPath(InstalledMod m)
        {
            if (m == null || !m.hasPreview) return null;
            foreach (var ext in new[] { "preview.png", "preview.jpg", "preview.jpeg" })
            { var p = Path.Combine(ModFolder(m.vehicleId), ext); if (File.Exists(p)) return p; }
            return null;
        }

        static void SafeDelete(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
