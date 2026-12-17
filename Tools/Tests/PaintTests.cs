// Bus paint (PLAY MODE), P5-01.
//   unity command script run --file Tools/Tests/PaintTests.cs --entry PaintTests.Run --timeout 300
// 01–04 built-in paints on every body renderer, one shared instance, factory restores the original material;
// 05–06 the recolour rule and the baked textures; 07–10 player paint files (good, wrong size, not an image, missing index);
// 11 the painting template; 12–13 the garage PAINT row; 14 the saved paint is applied after a reload.
// Test files are written to the paint folder and removed; the Editor's real save is snapshotted and restored. Editor only.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class PaintTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";
    const string GoodFile = "zz_paint_test_good.png", SmallFile = "zz_paint_test_small.png", JunkFile = "zz_paint_test_junk.png";

    static Material[] BodyMats(LiveryLoader p) =>
        p.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m && m.name.StartsWith(p.bodyMaterialName)).ToArray();

    static void WritePng(string name, int w, int h, Color c)
    {
        var t = new Texture2D(w, h, TextureFormat.RGB24, false); var px = Enumerable.Repeat((Color32)c, w * h).ToArray(); t.SetPixels32(px); t.Apply();
        File.WriteAllBytes(Path.Combine(LiveryLoader.Folder, name), t.EncodeToPNG()); Object.Destroy(t);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save();
        string realMain = PlayerPrefs.GetString(Key, ""), realBackup = PlayerPrefs.GetString(BackupKey, "");
        Directory.CreateDirectory(LiveryLoader.Folder);
        bool hadTemplate = File.Exists(Path.Combine(LiveryLoader.Folder, LiveryLoader.TemplateName));
        try
        {
            var garage = Object.FindFirstObjectByType<GarageMenu>(); var paint = garage ? garage.Paint : null;
            if (!paint) { Check("01 garage puts the paint on the bus", false, "no LiveryLoader"); return Summary(); }
            int nb = PaintSchemes.BuiltIn.Length;
            paint.Reload(); int users0 = paint.Count - 1 - nb;

            // ---- built-in paints
            paint.Apply(0); await Frames(2);
            var mats0 = BodyMats(paint); var factory = mats0.FirstOrDefault();
            Check("01 body renderers found; factory paint is the original material and atlas", paint.SlotCount >= 4 && mats0.All(m => m == factory) && factory.name == "HRTC_Body"
                  && paint.CurrentTexture && paint.CurrentTexture.name == "HRTC_Body_Albedo" && paint.CurrentName == PaintSchemes.FactoryName,
                  $"{paint.SlotCount} slots, material {factory?.name}, texture {paint.CurrentTexture?.name}, '{paint.CurrentName}'");
            bool allOk = true; string det = "";
            for (int i = 1; i <= nb; i++)
            {
                bool ok = paint.Apply(i); await Frames(1); var ms = BodyMats(paint); var sc = PaintSchemes.BuiltIn[i - 1];
                bool one = ms.Length == paint.SlotCount && ms.All(m => m == ms[0]) && ms[0] != factory;
                bool good = ok && one && paint.CurrentTexture && paint.CurrentTexture.name == "HRTC_Body_" + sc.id && SaveData.Current.selectedLivery == i && paint.CurrentName == sc.name;
                allOk &= good; det += $" {i}:{paint.CurrentTexture?.name}/{(one ? "shared" : "NOT shared")}/{SaveData.Current.selectedLivery}";
            }
            Check("02 each built-in paint: its baked atlas on every body slot, one shared material, index saved", allOk, det.Trim());
            var inst = BodyMats(paint)[0];
            paint.Apply(0); await Frames(2);
            Check("03 back to factory: original material on every slot, paint material destroyed", BodyMats(paint).All(m => m == factory) && inst == null && paint.CurrentTexture.name == "HRTC_Body_Albedo",
                  $"materials {string.Join(",", BodyMats(paint).Select(m => m.name).Distinct())}, instance destroyed {inst == null}");
            paint.Apply(nb); paint.Previous(); int afterPrev = paint.Current; paint.Apply(0); paint.Previous(); int wrapBack = paint.Current; paint.Next(); int wrapFwd = paint.Current;
            Check("04 next / previous step and wrap", afterPrev == nb - 1 && wrapBack == paint.Count - 1 && wrapFwd == 0, $"prev from {nb} → {afterPrev}; prev from 0 → {wrapBack} of {paint.Count}; next → {wrapFwd}");
            paint.Apply(0);

            // ---- the recolour rule and the baked textures
            var blue = PaintSchemes.BuiltIn[0];
            Color32 teal = new Color32(38, 150, 128, 255), white = new Color32(235, 236, 238, 255), red = new Color32(200, 30, 30, 255), yellow = new Color32(220, 170, 40, 255), grey = new Color32(90, 92, 91, 255);
            Color.RGBToHSV(PaintSchemes.Recolour(teal, blue), out float hb, out float sb, out float vb); Color.RGBToHSV((Color)teal, out _, out float st, out float vt);
            bool keep = new[] { white, red, yellow, grey }.All(c => PaintSchemes.Recolour(c, blue).Equals(c));
            Check("05 recolour: teal paint takes the scheme hue at the same saturation and value; white, red, yellow and grey unchanged",
                  Mathf.Abs(hb * 360f - blue.hue) < 2f && Mathf.Abs(sb - st) < 0.02f && Mathf.Abs(vb - vt) < 0.02f && keep, $"teal → hue {hb * 360f:0}° (target {blue.hue}), s {st:0.00}→{sb:0.00}, v {vt:0.00}→{vb:0.00}; others kept {keep}");
            var baked = PaintSchemes.BuiltIn.Select(s => Resources.Load<Texture2D>(PaintSchemes.ResourcePath(s))).ToArray();
            Check("06 baked paints in the build resources at the atlas size, with mipmaps", baked.All(t => t && t.width == 2048 && t.height == 2048 && t.mipmapCount > 1),
                  string.Join(", ", baked.Select(t => t ? $"{t.name} {t.width}² {t.format} mips {t.mipmapCount}" : "missing")));
            foreach (var t in baked) if (t) Resources.UnloadAsset(t);

            // ---- player paints
            WritePng(GoodFile, 2048, 2048, new Color(0.8f, 0.4f, 0.1f)); WritePng(SmallFile, 300, 200, Color.red);
            File.WriteAllBytes(Path.Combine(LiveryLoader.Folder, JunkFile), System.Text.Encoding.ASCII.GetBytes("not an image"));
            paint.Reload(); int users = paint.Count - 1 - nb;
            int iGood = Enumerable.Range(0, paint.Count).First(i => paint.NameOf(i) == Path.GetFileNameWithoutExtension(GoodFile));
            int iSmall = Enumerable.Range(0, paint.Count).First(i => paint.NameOf(i) == Path.GetFileNameWithoutExtension(SmallFile));
            int iJunk = Enumerable.Range(0, paint.Count).First(i => paint.NameOf(i) == Path.GetFileNameWithoutExtension(JunkFile));
            bool okGood = paint.Apply(iGood); await Frames(2); var gt = paint.CurrentTexture as Texture2D;
            Check("07 a 2048² player PNG: listed after the built-in paints, applied GPU-compressed with no CPU copy", users == users0 + 3 && iGood > nb && paint.IsPlayerPaint(iGood) && okGood && gt
                  && gt.name == Path.GetFileNameWithoutExtension(GoodFile) && gt.format != TextureFormat.RGBA32 && !gt.isReadable && gt.mipmapCount > 1,
                  $"files {users0}→{users}, index {iGood}, applied {okGood}, {gt?.name} {gt?.format} readable {gt?.isReadable} mips {gt?.mipmapCount}");
            bool okSmall = paint.Apply(iSmall); string eSmall = paint.LastError;
            Check("08 wrong size refused: factory paint on, reason given", !okSmall && paint.Current == 0 && paint.CurrentTexture.name == "HRTC_Body_Albedo" && eSmall != null && eSmall.Contains("300×200"), eSmall);
            bool okJunk = paint.Apply(iJunk); string eJunk = paint.LastError;
            Check("09 not an image refused", !okJunk && paint.Current == 0 && eJunk != null && eJunk.Contains("not a readable"), eJunk);
            paint.Apply(999);
            Check("10 a saved index that no longer exists falls back to factory", paint.Current == 0 && SaveData.Current.selectedLivery == 0, $"current {paint.Current}");

            // ---- template
            string tp = paint.ExportTemplate(); var tt = new Texture2D(2, 2); var src = new Texture2D(2, 2);
            bool read = tp != null && tt.LoadImage(File.ReadAllBytes(tp)) && src.LoadImage(File.ReadAllBytes("Assets/BharatBus/Art/Bus/Textures/HRTC_Body_Albedo.png"));
            float err = 1f;
            if (read && tt.width == src.width)
            {
                var a = tt.GetPixels32(); var b = src.GetPixels32(); double sum = 0; int n = 0;
                for (int i = 0; i < a.Length; i += 997) { sum += (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b)) / 3.0; n++; }
                err = (float)(sum / n / 255.0);
            }
            paint.Reload(); bool listed = Enumerable.Range(0, paint.Count).Any(i => paint.NameOf(i) == Path.GetFileNameWithoutExtension(LiveryLoader.TemplateName));
            Check("11 template: the body atlas written to the paint folder, matching the source (compression only), not listed as a paint", read && tt.width == 2048 && err < 0.03f && !listed,
                  $"{tp}: {tt.width}×{tt.height}, mean difference {err * 255f:0.0}/255");
            Object.Destroy(tt); Object.Destroy(src);

            // ---- garage row
            garage.Open(); await Frames(2);
            int before = paint.Current;
            garage.GetComponentsInChildren<Button>(true).First(b => b.name == "PaintNext").onClick.Invoke(); await Frames(2);
            Check("12 garage: PAINT row on the built-in bus; > steps to the next paint and says so", garage.PaintRowShown && paint.Current == before + 1
                  && garage.PaintLabel.StartsWith(paint.CurrentName) && garage.PaintLabel.Contains($"({paint.Current + 1}/{paint.Count})") && garage.StatusText == "Paint: " + paint.CurrentName,
                  $"row {garage.PaintRowShown}, '{garage.PaintLabel}', status '{garage.StatusText}'");
            paint.Apply(iGood); garage.StepPaint(iJunk - iGood); await Frames(1);   // from a good player paint onto the broken file
            Check("13 garage: a player file that cannot be used is reported and the factory paint is on", garage.StatusText.Contains("not used") && garage.StatusText.Contains("not a readable") && paint.Current == 0,
                  garage.StatusText);
            garage.Close(); await Frames(1);

            // ---- saved paint after a reload
            paint.Apply(2);
            bool loaded = false; void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
            SceneManager.sceneLoaded += OnLoaded; SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            while (!loaded) await Task.Yield(); SceneManager.sceneLoaded -= OnLoaded; await Seconds(6f);
            var p2 = Object.FindFirstObjectByType<GarageMenu>()?.Paint;
            Check("14 the saved paint is on the bus after the scene reloads", p2 && p2.Current == 2 && p2.CurrentTexture && p2.CurrentTexture.name == "HRTC_Body_" + PaintSchemes.BuiltIn[1].id,
                  $"current {p2?.Current}, texture {p2?.CurrentTexture?.name}");
            p2?.Apply(0);
        }
        finally
        {
            foreach (var f in new[] { GoodFile, SmallFile, JunkFile }) { var p = Path.Combine(LiveryLoader.Folder, f); if (File.Exists(p)) File.Delete(p); }
            if (!hadTemplate) { var p = Path.Combine(LiveryLoader.Folder, LiveryLoader.TemplateName); if (File.Exists(p)) File.Delete(p); }
            PlayerPrefs.SetString(Key, realMain);
            if (string.IsNullOrEmpty(realBackup)) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, realBackup);
            PlayerPrefs.Save(); SaveData.Load();
        }
        return Summary();
    }

    static string Summary() => $"Paint tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
