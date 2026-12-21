using System;
using System.Text;
using UnityEngine;

namespace BharatBus
{
    /// <summary>A keyboard action the player can rebind (P6-05, design/gdd/accessibility.md).</summary>
    public enum GameKey
    {
        SteerLeft, SteerRight, Accelerate, Brake, Handbrake, Door, Horn, Camera, Lights, Weather,
        IndicatorLeft, IndicatorRight, Hazard, Engine, Pause, Wipers, Garage, Shifts, Settings, TimeOfDay,
        SelectorUp, SelectorDown,  // brief 4: push-button selector toward D / toward R (appended: saved bindings are by name)
        HighBeam, FogLights, AirHorn
    }

    /// <summary>
    /// Keyboard bindings, per device (PlayerPrefs <see cref="Pref"/>, not SaveData). One key per action; binding a key that
    /// another action uses swaps the two, so no action is ever left without a key. Arrow keys (steer / pedals), Escape
    /// (pause) and the F-key debug overlays are fixed and always work as well. Lookups index an array (no allocation).
    /// Usage: <c>if (KeyBindings.Down(GameKey.Door)) Door();</c>  <c>KeyBindings.Set(GameKey.Door, KeyCode.K);</c>
    /// </summary>
    public static class KeyBindings
    {
        public const string Pref = "bharatbus_keys_v1";
        public static readonly int Count = Enum.GetValues(typeof(GameKey)).Length;

        static readonly KeyCode[] Defaults =
        {
            KeyCode.A, KeyCode.D, KeyCode.W, KeyCode.S, KeyCode.Space, KeyCode.E, KeyCode.H, KeyCode.C, KeyCode.L, KeyCode.R,
            KeyCode.Q, KeyCode.Z, KeyCode.X, KeyCode.I, KeyCode.P, KeyCode.V, KeyCode.G, KeyCode.J, KeyCode.O, KeyCode.N,
            KeyCode.F, KeyCode.B, KeyCode.K, KeyCode.U, KeyCode.T
        };
        static readonly string[] Labels =
        {
            "Steer left", "Steer right", "Accelerate", "Brake / reverse", "Handbrake", "Doors", "Horn", "Camera", "Lights", "Weather",
            "Indicator left", "Indicator right", "Hazard lights", "Engine on / off", "Pause", "Wipers", "Garage", "Shifts", "Settings", "Time of day",
            "Gear selector toward D", "Gear selector toward R", "High beam", "Fog lamps", "Air horn"
        };
        static KeyCode[] keys;

        static KeyCode[] Keys { get { if (keys == null) Load(); return keys; } }

        public static KeyCode Get(GameKey k) => Keys[(int)k];
        public static KeyCode Default(GameKey k) => Defaults[(int)k];
        public static string Label(GameKey k) => Labels[(int)k];
        public static bool Down(GameKey k) => Input.GetKeyDown(Keys[(int)k]);
        public static bool Held(GameKey k) => Input.GetKey(Keys[(int)k]);
        public static bool Up(GameKey k) => Input.GetKeyUp(Keys[(int)k]);

        /// <summary>Keys that cannot be bound: the fixed ones, mouse and gamepad buttons.</summary>
        public static bool Bindable(KeyCode c) =>
            c != KeyCode.None && c < KeyCode.Mouse0 && c != KeyCode.Escape && c != KeyCode.F2 && c != KeyCode.F3
            && c != KeyCode.LeftArrow && c != KeyCode.RightArrow && c != KeyCode.UpArrow && c != KeyCode.DownArrow;

        /// <summary>Binds <paramref name="c"/> to <paramref name="k"/>; an action that had it gets k's old key. Saved.</summary>
        public static bool Set(GameKey k, KeyCode c)
        {
            if (!Bindable(c)) return false;
            var ks = Keys; int i = (int)k; var old = ks[i];
            for (int j = 0; j < ks.Length; j++) if (j != i && ks[j] == c) ks[j] = old;
            ks[i] = c; Save(); return true;
        }

        public static void ResetDefaults() { keys = (KeyCode[])Defaults.Clone(); PlayerPrefs.DeleteKey(Pref); PlayerPrefs.Save(); }

        /// <summary>Short name for hints: "A", "Space", "Left Shift", "5".</summary>
        public static string Name(KeyCode c)
        {
            if (c >= KeyCode.Alpha0 && c <= KeyCode.Alpha9) return ((int)(c - KeyCode.Alpha0)).ToString();
            if (c >= KeyCode.Keypad0 && c <= KeyCode.Keypad9) return "Num " + (int)(c - KeyCode.Keypad0);
            var s = c.ToString(); var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' '); sb.Append(s[i]); }
            return sb.ToString();
        }
        public static string Name(GameKey k) => Name(Get(k));

        static void Load()
        {
            keys = (KeyCode[])Defaults.Clone();
            var s = PlayerPrefs.GetString(Pref, "");
            if (string.IsNullOrEmpty(s)) return;
            foreach (var part in s.Split(';'))
            {
                var kv = part.Split('=');
                if (kv.Length != 2 || !Enum.TryParse(kv[0], out GameKey k) || !Enum.TryParse(kv[1], out KeyCode c) || !Bindable(c)) continue;
                keys[(int)k] = c;
            }
            // a corrupt file could give two actions one key: fall back to defaults for the later ones
            for (int i = 0; i < keys.Length; i++) for (int j = 0; j < i; j++) if (keys[i] == keys[j]) keys[i] = Defaults[i];
        }

        static void Save()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < keys.Length; i++) { if (i > 0) sb.Append(';'); sb.Append((GameKey)i).Append('=').Append(keys[i]); }
            PlayerPrefs.SetString(Pref, sb.ToString()); PlayerPrefs.Save();
        }

        /// <summary>Tests: forget the cached bindings so they are read again from PlayerPrefs.</summary>
        public static void Reload() { keys = null; }
    }
}
