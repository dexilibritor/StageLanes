using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using RebirthClient.Common.Visuals.Highway;
using UnityEngine;

namespace HighwayThemeEngine
{
    [BepInPlugin(Id, "Highway Theme Engine", "0.8.2")]
    public class Plugin : BasePlugin
    {
        public const string Id = "local.stagetour.highwaythemes";
        internal static ManualLogSource L;
        public override void Load()
        {
            L = Log;
            Engine.Start(Config, Path.GetDirectoryName(typeof(Plugin).Assembly.Location));
            new Harmony(Id).PatchAll(typeof(Patches));
        }
    }

    // Unity lifecycle methods only. Nothing about timing, input, scoring or notes is hooked.
    internal static class Patches
    {
        [HarmonyPatch(typeof(Highway), nameof(Highway.LateUpdate)), HarmonyPostfix, HarmonyAfter("local.stagetour.visuals")]
        static void LateUpdate(Highway __instance) => Engine.Tick(__instance);

        [HarmonyPatch(typeof(Highway), nameof(Highway.OnDestroy)), HarmonyPrefix]
        static void OnDestroy(Highway __instance) => Engine.Closed(__instance);
    }

    internal static class Engine
    {
        static ConfigFile _file; static Library _lib; static string _userDir;
        static ConfigEntry<bool> _on, _reduce, _hideVisuals, _live; static ConfigEntry<string> _theme, _saveAs, _favorites, _nextKey, _previousKey, _reloadKey; static ConfigEntry<bool> _showName;
        static readonly Dictionary<string, ConfigEntry<bool>> Modules = new Dictionary<string, ConfigEntry<bool>>();
        static ConfigEntry<float> _glow, _motion, _reflection, _hitLine, _detail, _topFade; static ConfigEntry<bool> _smooth; static ConfigEntry<float> _viewSheen, _pictureLight; static ConfigEntry<string> _sheenKey; static float _sheenWas = 1; static ConfigEntry<bool> _photos; static float _photoAt = -1;
        static ConfigEntry<bool> _neonOn; static ConfigEntry<string> _neonLeft, _neonRight, _neonMove, _neonKey; static ConfigEntry<float> _neonLight, _neonSize, _neonSpeed;
        static readonly List<ConfigEntry<string>> Overrides = new List<ConfigEntry<string>>(); static readonly List<string> OverrideIds = new List<string>();
        static readonly Dictionary<IntPtr, Rig> Rigs = new Dictionary<IntPtr, Rig>();
        static Look _look; static int _version; static float _nextPoll; static long _stamp; static int _frame = -1; static Keys _keys;

        /// <summary>Null = off.</summary>
        internal static NeonLook Neon { get; private set; }
        internal static Look Look => _look;
        internal static Library Lib => _lib;
        internal static bool Enabled => _on.Value;
        internal static float Glow => Mathf.Clamp(_glow.Value, 0, 2);
        internal static float Reflection => Mathf.Clamp(_reflection.Value, 0, 3);
        internal static float HitLine => Mathf.Clamp(_hitLine.Value, 0, 3);
        internal static float Detail => Mathf.Clamp(_detail.Value, 0, 2);
        internal static float TopFade => Mathf.Clamp(_topFade.Value, 0, 2);
        internal static bool SmoothShading => _smooth.Value;

        // A note on disk while the highway picture is being changed. If the game closes before it is removed, the change stays off next time.
        static string _mark; static float _unmarkAt = -1;
        internal static void Mark(bool on)
        {
            try { if (on) { File.WriteAllText(_mark, "The highway picture is being changed. If this file is still here at the next launch, SmoothShading is turned off."); _unmarkAt = Time.unscaledTime + 5; } else { _unmarkAt = -1; File.Delete(_mark); } }
            catch (Exception e) { Plugin.L.LogWarning("Safety note: " + e.Message); }
        }
        internal static float ViewSheen => Mathf.Clamp(_viewSheen.Value, 0, 3);
        /// <summary>Shown on the highway instead of the theme name, after a key other than the theme keys.</summary>
        internal static string Caption { get; private set; }
        internal static float PictureBrightness => Mathf.Clamp(_pictureLight.Value, .2f, 4);
        internal static int Highways => Rigs.Count;
        internal static float Motion => _reduce.Value ? 0 : Mathf.Clamp(_motion.Value, 0, 2);
        internal static bool HideVisualsEdges => _hideVisuals.Value;
        /// <summary>Set while the theme was just switched with a key; new highways do not announce it.</summary>
        internal static bool Announce { get; private set; }
        internal static bool Module(string m) => Modules[m].Value;

        /// <summary>"Custom Highways" in the game folder. Made with its short guide on the first launch.</summary>
        static string Pictures()
        {
            var d = Path.Combine(Paths.GameRootPath, "Custom Highways");
            try
            {
                if (Directory.Exists(d)) return d; Directory.CreateDirectory(d);
                using (var s = typeof(Engine).Assembly.GetManifestResourceStream("howto.txt")) using (var f = File.Create(Path.Combine(d, "HOW TO ADD YOUR OWN.txt"))) s.CopyTo(f);
            }
            catch (Exception e) { Plugin.L.LogWarning("Custom Highways folder: " + e.Message); }
            return d;
        }

        internal static void Start(ConfigFile f, string pluginDir)
        {
            _file = f; _userDir = Path.Combine(Paths.ConfigPath, "HighwayThemes");
            Directory.CreateDirectory(Path.Combine(_userDir, "Textures"));
            Retire(pluginDir); _lib = new Library(Path.Combine(pluginDir, "Themes"), _userDir) { Pictures = Pictures() }; _lib.Scan();
            _on = f.Bind("General", "Enabled", true, "Master switch. false = the highway looks as if this mod were not installed.");
            _theme = f.Bind("General", "Theme", "Midnight Slate", "The theme to use. It stays until you change it. Available: " + string.Join(", ", _lib.Order));
            _favorites = f.Bind("General", "Favorites", "", "Themes the keys switch between, separated by commas, in your order. Blank = all themes. Your pictures in Custom Highways are always added at the end.");
            _nextKey = f.Bind("General", "NextThemeKey", "F6", "Switches to the next theme during a song. Blank = off.");
            _previousKey = f.Bind("General", "PreviousThemeKey", "F4", "Switches to the previous theme during a song. Blank = off.");
            _showName = f.Bind("General", "ShowThemeName", true, "Shows the theme's name on the highway for a moment after you switch with a key.");
            _reloadKey = f.Bind("General", "ReloadKey", "F5", "Reads the settings and theme files again. Blank = off.");
            _live = f.Bind("General", "LiveReload", true, "Saved changes to this file or a theme file appear during a song within about a second.");
            _saveAs = f.Bind("General", "SaveLookAs", "", "Type a name and save this file while a song is running: the current look, overrides included, is saved as your own theme.");
            foreach (var m in new[] { "Board", "Rails", "Lines", "EdgeLights", "Sheen", "Reflections", "Animation" }) Modules[m] = f.Bind("Modules", m, true, "false = themes never change this part.");
            _pictureLight = f.Bind("Custom Highways", "PictureBrightness", 1f, "Brightness of your own pictures. 1 = darkened just enough to read notes easily, 2 = twice as bright. From 0.2 to 4.");
            _reflection = f.Bind("Surface", "ReflectionIntensity", 1f, "How shiny the highway is, in every theme. 0 = matte, 1 = as designed, 2 = double. Up to 3.");
            _viewSheen = f.Bind("Surface", "ViewSheen", 0f, "Needs SmoothShading. Soft, even sheen that grows toward the far end of the highway. 0 = off: only the edge lights, held notes and buttons light the surface. 1 = on. Up to 3.");
            _sheenKey = f.Bind("Surface", "ViewSheenKey", "F7", "Switches ViewSheen off and on during a song, to compare. Blank = off.");
            _hitLine = f.Bind("Surface", "HitLineGlow", 1f, "Needs SmoothShading. Glow of the buttons in the surface around the hit line. 0 = off, 1 = as designed. Up to 3.");
            _detail = f.Bind("Surface", "SurfaceDetail", 1f, "Visibility of the faint tone changes in the surface. 0 = plain, 1 = as designed. Up to 2.");
            _smooth = f.Bind("Surface", "SmoothShading", false, "true = finer dark shades, plus the sheen (ViewSheen) and the glow of the buttons in the surface (HitLineGlow). It can make bright effects, such as the blue Stage Power glow, much too strong. false = the game's own format. Changing it takes effect from the next song.");
            // Up to 0.8.1 this was on by default, and a saved setting outlives a new default. Turned off once; whoever turns it on again keeps it.
            var made = f.Bind("General", "SettingsVersion", 0, "Used by the mod when it is updated. Leave it as it is.");
            if (made.Value < 1) { if (_smooth.Value) { _smooth.Value = false; Plugin.L.LogInfo("SmoothShading is now off by default, because it made bright effects too strong. You can turn it on again in the settings."); } made.Value = 1; }
            _mark = Path.Combine(_userDir, "smooth shading test.tmp");
            if (File.Exists(_mark)) { _smooth.Value = false; Mark(false); Plugin.L.LogWarning("The game closed while the highway picture was being changed, so SmoothShading was turned off."); }
            _topFade = f.Bind("Surface", "TopFade", 1f, "Softness of the fade at the far end. 0 = the game's own short fade, 1 = slightly longer, 2 = longer still. Higher means notes become clear a little later.");
            _glow = f.Bind("Strength", "Glow", 1f, "Strength of edge lights in every theme. 0 = off, 1 = as designed, 2 = double.");
            _motion = f.Bind("Strength", "Animation", 1f, "Strength of movement in every theme. 0 = still, 1 = as designed.");
            _reduce = f.Bind("Safety", "ReduceMotion", false, "true = no movement or pulsing in any theme.");
            _hideVisuals = f.Bind("Compatibility", "ReplaceVisualsEdgeLights", true, "When a theme has edge lights, hide the ones from Stage Tour Visuals so they do not overlap.");
            _photos = f.Bind("Diagnostics", "Photos", false, "Saves one screenshot per theme to BepInEx/HighwayThemePhotos about 2 seconds after it appears. For testing themes.");
            const string neon = "Neon Tubes", how = " A name, #RRGGBB, or several separated by commas, for example Pink, Purple, Blue. Names: ";
            _neonOn = f.Bind(neon, "Enabled", false, "true = a bright neon tube along the left and right rail, on every highway. false = off.");
            _neonKey = f.Bind(neon, "ToggleKey", "F8", "Switches the tubes on and off during a song. Blank = no key.");
            _neonLeft = f.Bind(neon, "LeftColor", "Cyan", "Color of the left tube." + how + Palette.Names + ". Rainbow = all colors. Match = the highway's own edge color. Blank = same as the right tube.");
            _neonRight = f.Bind(neon, "RightColor", "Cyan", "Color of the right tube. Written the same way as LeftColor. Blank = same as the left tube.");
            _neonLight = f.Bind(neon, "Brightness", 1f, "1 = as designed. From 0 to 2.");
            _neonSize = f.Bind(neon, "Thickness", 1f, "1 = as designed, 0.5 = slim, 2 = thick. From 0.3 to 3.");
            _neonMove = f.Bind(neon, "Movement", "None", "None = steady. Flow = light runs toward you. Pulse = brighter on the beat. ColorShift = changes slowly from color to color; with one color per side, the two sides trade colors.");
            _neonSpeed = f.Bind(neon, "Speed", 1f, "Speed of Flow and ColorShift. 1 = as designed. From 0.1 to 4.");
            foreach (var s in Registry.All)
            {
                string kind = s.Kind == Kind.Color ? " #RRGGBB." : s.Kind == Kind.Switch ? " true or false." : s.Kind == Kind.Choice ? " " + string.Join(", ", s.Choices) + "." : s.Kind == Kind.Number ? FormattableString.Invariant($" {s.Min} to {s.Max}.") : "";
                Overrides.Add(f.Bind("Override." + s.Section, s.Key, "", s.Help + kind + " Blank = use the theme's value.")); OverrideIds.Add(s.Id);
            }
            Load(false);
            Plugin.L.LogInfo($"Ready. {_lib.Order.Count} themes; using '{_look.Name}'. Highway visuals only.");
        }

        /// <summary>Moves built-in themes and images from earlier versions into one folder that can be deleted. Only these exact files; never your own.</summary>
        static void Retire(string dir)
        {
            var old = new List<string>();
            foreach (var n in new[] { "Dark", "High Contrast", "Maple Wood", "Maple Wood Soft", "Minimal", "Minimal Soft", "Modern", "Modern Soft", "Natural Wood", "Natural Wood Soft", "Neon", "Night Drive", "Open Road", "Open Road Soft", "Rainy", "Rainy Soft", "Sunset Drive" }) old.Add(Path.Combine("Themes", n + ".cfg"));
            foreach (var n in new[] { "asphalt", "carbon", "flat", "maple", "rosewood", "satin", "wet", "dark_asphalt", "wet_asphalt", "brushed_metal", "stained_wood", "black_oak" }) old.Add(Path.Combine("Textures", n + ".png"));
            int moved = 0;
            foreach (var f in old)
                try
                {
                    var from = Path.Combine(dir, f); if (!File.Exists(from)) continue; var to = Path.Combine(dir, "_to_delete", f);
                    Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Move(from, to, true); moved++;
                }
                catch (Exception e) { Plugin.L.LogWarning($"{f} could not be moved: {e.Message}"); }
            if (moved > 0) Plugin.L.LogInfo($"{moved} files from discarded themes were moved to {Path.Combine(dir, "_to_delete")}; you can delete that folder.");
        }

        static IEnumerable<KeyValuePair<string, string>> Mine() { for (int i = 0; i < Overrides.Count; i++) yield return new KeyValuePair<string, string>(OverrideIds[i], Overrides[i].Value); }

        static void Load(bool file)
        {
            try
            {
                if (file) _file.Reload();
                _lib.Scan(); _look = _lib.Resolve(_theme.Value, Mine());
                foreach (var n in _lib.Notes) Plugin.L.LogWarning(n); foreach (var n in _look.Notes) Plugin.L.LogWarning(n);
                Save(); Neon = _neonOn.Value ? Tubes() : null;
            }
            catch (Exception e) { Plugin.L.LogError("Settings could not be read; keeping the last ones. " + e.Message); _look ??= new Look(); }
            _version++; Announce = false; Caption = null; _photoAt = Time.unscaledTime + 1.5f; _stamp = Stamp(); _keys = new Keys(_nextKey.Value, _previousKey.Value, _reloadKey.Value, _sheenKey.Value, _neonKey.Value);
        }

        static void Save()
        {
            string name = _saveAs.Value.Trim(); if (name.Length == 0) return;
            _saveAs.Value = "";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name == "." || name == "..") { Plugin.L.LogWarning($"'{name}' cannot be used as a theme name."); return; }
            string p = Path.Combine(_userDir, name + ".cfg");
            if (File.Exists(p)) { Plugin.L.LogWarning($"'{name}' already exists; choose another name or delete it first."); return; }
            File.WriteAllText(p, Library.Write(_look, name)); _lib.Scan(); Plugin.L.LogInfo($"Saved the current look as '{name}'.");
        }

        static long Stamp() { try { return _lib.Stamp() * 31 + (File.Exists(_file.ConfigFilePath) ? File.GetLastWriteTimeUtc(_file.ConfigFilePath).Ticks : 0); } catch (IOException) { return _stamp; } }

        static void Switch(int step)
        {
            var list = _lib.Pick(_favorites.Value, out var missing);
            foreach (var m in missing) Plugin.L.LogWarning($"Favorite '{m}' was not found; skipped.");
            _theme.Value = Library.Step(list, _look.Name, step); Load(false); Announce = _showName.Value; Plugin.L.LogInfo("Theme: " + _look.Name);
        }

        static void ToggleSheen()
        {
            if (_viewSheen.Value <= 0 && !SmoothShading) { Load(false); Announce = _showName.Value; Caption = "Sheen needs SmoothShading"; Plugin.L.LogInfo("The sheen needs SmoothShading = true in the settings, from the next song on."); return; }
            if (_viewSheen.Value > 0) { _sheenWas = _viewSheen.Value; _viewSheen.Value = 0; } else _viewSheen.Value = _sheenWas;
            Load(false); Announce = _showName.Value; Caption = _viewSheen.Value > 0 ? "Sheen on" : "Sheen off"; Plugin.L.LogInfo(Caption);
        }

        static NeonLook Tubes()
        {
            var move = _neonMove.Value.Trim().Replace(" ", ""); if (move.Length == 0) move = "None";
            if (!Array.Exists(NeonLook.Movements, m => m.Equals(move, StringComparison.OrdinalIgnoreCase))) { Plugin.L.LogWarning($"Neon movement '{move}' is not known; using None. Choose from: {string.Join(", ", NeonLook.Movements)}."); move = "None"; }
            return new NeonLook { Left = _neonLeft.Value, Right = _neonRight.Value, Brightness = _neonLight.Value, Thickness = _neonSize.Value, Speed = _neonSpeed.Value, Movement = move };
        }

        static void ToggleNeon()
        {
            _neonOn.Value = !_neonOn.Value; Load(false); Announce = _showName.Value; Caption = _neonOn.Value ? "Neon on" : "Neon off"; Plugin.L.LogInfo(Caption);
        }

        static void Photo()
        {
            _photoAt = -1;
            try
            {
                var d = Path.Combine(Paths.BepInExRootPath, "HighwayThemePhotos"); Directory.CreateDirectory(d);
                var n = _on.Value ? _look.Name : "Off"; foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
                Native.Screenshot(Path.Combine(d, n + ".png"));
            }
            catch (Exception e) { Plugin.L.LogWarning("Photo skipped: " + e.Message); }
        }

        static void Shared()
        {
            if (Time.frameCount == _frame) return; _frame = Time.frameCount;
            if (_keys != null) { if (_keys.Next()) Switch(1); else if (_keys.Previous()) Switch(-1); else if (_keys.Sheen()) ToggleSheen(); else if (_keys.Neon()) ToggleNeon(); else if (_keys.Reload()) { Load(true); Plugin.L.LogInfo("Reloaded; theme: " + _look.Name); } }
            if (_unmarkAt > 0 && Time.unscaledTime >= _unmarkAt) Mark(false);
            if (_photos.Value && _photoAt > 0 && Time.unscaledTime >= _photoAt) Photo();
            float now = Time.unscaledTime; if (!_live.Value || now < _nextPoll) return; _nextPoll = now + 1f;
            if (Stamp() != _stamp)
            {
                var had = new HashSet<string>(_lib.PictureNames); Load(true); var added = _lib.PictureNames.FindAll(p => !had.Contains(p));
                if (added.Count > 0) { Announce = _showName.Value; Caption = added.Count == 1 ? "Added " + added[0] : $"Added {added.Count} pictures"; Plugin.L.LogInfo(string.Join(", ", added) + " added from Custom Highways."); }
                Plugin.L.LogInfo("Changes found; theme: " + _look.Name); }
        }

        internal static void Tick(Highway h)
        {
            try
            {
                if (!Rigs.TryGetValue(h.Pointer, out var r))
                {
                    if (!h._initialized || !Rig.Supported(h)) return;
                    if (Rigs.Count == 0 && Stamp() != _stamp) Load(true);
                    Rigs[h.Pointer] = r = new Rig(h); _photoAt = Time.unscaledTime + 12; Announce = false;
                }
                Shared(); r.Tick(_version);
            }
            catch (Exception e) { if (Rigs.TryGetValue(h.Pointer, out var r)) r.Stop(e); else Plugin.L.LogError(e); }
        }

        internal static void Closed(Highway h)
        {
            if (!Rigs.Remove(h.Pointer, out var r)) return;
            try { r.Clear(); } catch (Exception e) { Plugin.L.LogWarning(e.Message); }
            if (Rigs.Count == 0) { Atlas.Trim(); if (_unmarkAt > 0) Mark(false); }
        }
    }

    internal sealed class Keys
    {
        readonly UnityEngine.InputSystem.Key _next, _previous, _reload, _sheen, _neon; bool _ok = true;
        internal Keys(string next, string previous, string reload, string sheen, string neon) { _neon = Parse(neon); _sheen = Parse(sheen); _next = Parse(next); _previous = Parse(previous); _reload = Parse(reload); }
        static UnityEngine.InputSystem.Key Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return UnityEngine.InputSystem.Key.None;
            if (Enum.TryParse<UnityEngine.InputSystem.Key>(s.Trim(), true, out var k) && Enum.IsDefined(typeof(UnityEngine.InputSystem.Key), k)) return k;
            Plugin.L.LogWarning($"Key '{s}' is not known; that shortcut is off."); return UnityEngine.InputSystem.Key.None;
        }
        bool Down(UnityEngine.InputSystem.Key k)
        {
            if (!_ok || k == UnityEngine.InputSystem.Key.None) return false;
            try { var kb = UnityEngine.InputSystem.Keyboard.current; return kb != null && kb[k].wasPressedThisFrame; }
            catch (Exception e) { _ok = false; Plugin.L.LogWarning("Shortcut keys are off: " + e.Message); return false; }
        }
        internal bool Next() => Down(_next);
        internal bool Previous() => Down(_previous);
        internal bool Sheen() => Down(_sheen);
        internal bool Neon() => Down(_neon);
        internal bool Reload() => Down(_reload);
    }
}
