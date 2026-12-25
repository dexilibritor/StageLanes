using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace HighwayThemeEngine
{
    public enum Kind { Text, Color, Number, Switch, Choice }

    /// <summary>One setting a theme may contain. Everything else (checking, overrides, saving) is driven by this list.</summary>
    public sealed class Setting
    {
        public string Section, Key, Help; public Kind Kind; public float Min, Max; public string[] Choices;
        public string Id => Section + "." + Key;

        public string Problem(string v)
        {
            switch (Kind)
            {
                case Kind.Color: return Rgb.TryParse(v, out _) ? null : "expected a color like #1A2B3C";
                case Kind.Switch: return bool.TryParse(v, out _) ? null : "expected true or false";
                case Kind.Number: return Num(v, out float f) && f >= Min && f <= Max ? null : FormattableString.Invariant($"expected a number from {Min} to {Max}");
                case Kind.Choice: return Choices.Contains(v, StringComparer.OrdinalIgnoreCase) ? null : "expected one of: " + string.Join(", ", Choices);
                default: return null;
            }
        }
        public static bool Num(string v, out float f) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f) && !float.IsInfinity(f);
    }

    public struct Rgb
    {
        public float R, G, B;
        public static bool TryParse(string s, out Rgb c)
        {
            c = default; s = (s ?? "").Trim().TrimStart('#');
            if (s.Length != 6 || !int.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int v)) return false;
            c = new Rgb { R = (v >> 16 & 255) / 255f, G = (v >> 8 & 255) / 255f, B = (v & 255) / 255f }; return true;
        }
    }

    public static class Registry
    {
        public static readonly List<Setting> All = new List<Setting>();
        public static readonly string[] Info = { "Format", "Name", "Author", "Description", "BasedOn" };
        static readonly Dictionary<string, Setting> ById = new Dictionary<string, Setting>(StringComparer.OrdinalIgnoreCase);

        static void Add(string s, string k, Kind kind, string help, float min = 0, float max = 0, params string[] choices)
        { var x = new Setting { Section = s, Key = k, Kind = kind, Help = help, Min = min, Max = max, Choices = choices }; All.Add(x); ById[x.Id] = x; }

        static Registry()
        {
            Add("Board", "Texture", Kind.Text, "PNG file name from a Textures folder, or Original for the game's own board.");
            Add("Board", "TextureRepeat", Kind.Number, "How many times the image repeats along the board's 36-unit loop. Whole numbers.", 1, 32);
            Add("Board", "Tint", Kind.Color, "Board color. Multiplies the texture.");
            Add("Board", "Brightness", Kind.Number, "1 = as drawn.", 0, 4);
            Add("Rails", "Tint", Kind.Color, "Side rail color.");
            Add("Rails", "Brightness", Kind.Number, "1 = as drawn.", 0, 4);
            Add("Rails", "Trim", Kind.Color, "Thin metal line along the inner edge of both rails.");
            Add("Lines", "Dividers", Kind.Switch, "Lines between the lanes.");
            Add("Lines", "DividerColor", Kind.Color, "Lane divider color; for Metal, the metal.");
            Add("Lines", "DividerOpacity", Kind.Number, "0 = invisible, 1 = solid.", 0, 1);
            Add("Lines", "DividerWidth", Kind.Number, "Width in lane widths.", .005f, .2f);
            Add("Lines", "DividerStyle", Kind.Choice, "Solid, Dashed like a road, Groove: a channel cut into the surface, or Metal: a thin inlaid metal line.", 0, 0, "Solid", "Dashed", "Groove", "Metal");
            Add("Lines", "MeasureColor", Kind.Color, "Line at the start of each measure.");
            Add("Lines", "BeatColor", Kind.Color, "Line on each main beat.");
            Add("Lines", "HalfBeatColor", Kind.Color, "Line between beats.");
            Add("Lines", "Brightness", Kind.Number, "Brightness of measure and beat lines. 1 = the color as written.", 0, 8);
            Add("Lines", "Thickness", Kind.Number, "Thickness of measure and beat lines. 1 = the game's own.", .2f, 4);
            Add("EdgeLights", "Enabled", Kind.Switch, "Glowing strips along both edges.");
            Add("EdgeLights", "LeftColor", Kind.Color, "Left strip.");
            Add("EdgeLights", "RightColor", Kind.Color, "Right strip.");
            Add("EdgeLights", "PowerColor", Kind.Color, "Both strips while Stage Power is active.");
            Add("EdgeLights", "Intensity", Kind.Number, "Glow strength.", 0, 2);
            Add("EdgeLights", "Width", Kind.Number, "Glow width. 1 = standard.", .3f, 3);
            Add("Sheen", "Color", Kind.Color, "Soft light lying on the board.");
            Add("Sheen", "Strength", Kind.Number, "0 = off.", 0, 1);
            Add("Reflections", "Strength", Kind.Number, "How polished the surface is: light on its edges, lane grooves and grain. 0 = matte, 1 = standard.", 0, 2);
            Add("Reflections", "Color", Kind.Color, "Color of the light the surface catches.");
            Add("Reflections", "ViewSheen", Kind.Number, "Even sheen that grows toward the far end, where glass is seen at a low angle. 0 = off.", 0, 3);
            Add("Reflections", "EdgeTint", Kind.Number, "How much the edge lights color the surface next to them.", 0, 1);
            Add("Reflections", "HitLine", Kind.Number, "Glow of the buttons in the surface around the hit line. 0 = off.", 0, 2);
            Add("Animation", "Edges", Kind.Choice, "Movement of the edge lights.", 0, 0, "None", "Flow", "Pulse", "ColorShift");
            Add("Animation", "EdgeSpeed", Kind.Number, "1 = standard.", .1f, 4);
            Add("Animation", "Board", Kind.Choice, "Movement of the board color.", 0, 0, "None", "Pulse", "ColorShift");
            Add("Animation", "BoardColor", Kind.Color, "Second board color for ColorShift, peak color for Pulse.");
            Add("Animation", "BoardSpeed", Kind.Number, "1 = standard.", .1f, 4);
            Add("Animation", "Sheen", Kind.Choice, "Sweep sends the sheen down the board.", 0, 0, "None", "Sweep");
            Add("Animation", "SheenSpeed", Kind.Number, "1 = standard.", .1f, 4);
            Add("Animation", "ReactToStreak", Kind.Number, "How much edge lights build with your multiplier.", 0, 1);
            Add("Animation", "ReactToHits", Kind.Number, "How much edge lights flash when you hit notes.", 0, 1);
        }
        public static Setting Find(string id) => ById.TryGetValue(id, out var s) ? s : null;
    }

    /// <summary>The final settings for one theme. A setting that is absent leaves the game's own look alone.</summary>
    public sealed class Look
    {
        public string Name = "Original"; public string Folder = "";
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> TextureFolder = new Dictionary<string, string>();
        public readonly List<string> Files = new List<string>(), Notes = new List<string>();
        public bool Has(string id) => Values.ContainsKey(id);
        public bool HasAny(string section) => Values.Keys.Any(k => k.StartsWith(section + ".", StringComparison.OrdinalIgnoreCase));
        public string Text(string id, string d = "") => Values.TryGetValue(id, out var v) ? v : d;
        public float Num(string id, float d) => Values.TryGetValue(id, out var v) && Setting.Num(v, out float f) ? f : d;
        public bool On(string id, bool d) => Values.TryGetValue(id, out var v) && bool.TryParse(v, out bool b) ? b : d;
        public bool Is(string id, string choice) => string.Equals(Text(id), choice, StringComparison.OrdinalIgnoreCase);
        public Rgb Col(string id, string d) { if (Values.TryGetValue(id, out var v) && Rgb.TryParse(v, out var c)) return c; Rgb.TryParse(d, out c); return c; }
    }

    public sealed class ThemeFile
    {
        public string Path, Name, BasedOn = ""; public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<string> Notes = new List<string>();

        public static ThemeFile Read(string path)
        {
            var t = new ThemeFile { Path = path, Name = System.IO.Path.GetFileNameWithoutExtension(path) };
            string section = "", file = System.IO.Path.GetFileName(path); int n = 0;
            foreach (var raw in File.ReadAllLines(path))
            {
                n++; var line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                if (line[0] == '[') { if (line[^1] == ']') section = line[1..^1].Trim(); else t.Notes.Add($"{file} line {n}: section is missing ]"); continue; }
                int eq = line.IndexOf('=');
                if (eq < 1) { t.Notes.Add($"{file} line {n}: expected Setting = value"); continue; }
                string key = line[..eq].Trim(), val = line[(eq + 1)..].Trim();
                if (val.Length == 0) continue;                       // blank = leave the layer below unchanged
                if (section.Equals("Theme", StringComparison.OrdinalIgnoreCase))
                {
                    if (key.Equals("Name", StringComparison.OrdinalIgnoreCase)) t.Name = val;
                    else if (key.Equals("BasedOn", StringComparison.OrdinalIgnoreCase)) t.BasedOn = val;
                    else if (key.Equals("Format", StringComparison.OrdinalIgnoreCase)) { if (val != "1") t.Notes.Add($"{file}: made for a newer version (Format {val}); unknown settings are skipped"); }
                    else if (!Registry.Info.Contains(key, StringComparer.OrdinalIgnoreCase)) t.Notes.Add($"{file} line {n}: unknown setting [Theme] {key}");
                    continue;
                }
                var s = Registry.Find(section + "." + key);
                if (s == null) { t.Notes.Add($"{file} line {n}: unknown setting [{section}] {key}"); continue; }
                var bad = s.Problem(val);
                if (bad != null) { t.Notes.Add($"{file} line {n}: [{section}] {key} = {val} ignored; {bad}"); continue; }
                t.Values[s.Id] = val;
            }
            return t;
        }
    }

    public sealed class Library
    {
        readonly string[] _folders;      // later folders win, so your own theme replaces a built-in one with the same name
        public readonly Dictionary<string, ThemeFile> Themes = new Dictionary<string, ThemeFile>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Order = new List<string>(), Notes = new List<string>();
        public Library(params string[] folders) { _folders = folders; }
        /// <summary>Every picture in this folder is a highway of its own, named after the file.</summary>
        public string Pictures; public readonly List<string> PictureNames = new List<string>();
        const string Mark = "picture:"; static readonly string[] Kinds = { ".png", ".jpg", ".jpeg" };
        static bool IsKind(string f) => Kinds.Contains(System.IO.Path.GetExtension(f), StringComparer.OrdinalIgnoreCase) && !System.IO.Path.GetFileName(f).StartsWith(".");
        IEnumerable<string> PictureFiles() => Pictures != null && Directory.Exists(Pictures) ? Directory.GetFiles(Pictures).Where(IsKind).OrderBy(x => x, StringComparer.OrdinalIgnoreCase) : Enumerable.Empty<string>();
        public bool IsPicture(string path) => Pictures != null && path != null && string.Equals(System.IO.Path.GetDirectoryName(path), System.IO.Path.GetFullPath(Pictures).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase);

        public void Scan()
        {
            Themes.Clear(); Order.Clear(); Notes.Clear();
            foreach (var dir in _folders)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.cfg").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    try { var t = ThemeFile.Read(f); Themes[t.Name] = t; } catch (Exception e) { Notes.Add($"{System.IO.Path.GetFileName(f)} could not be read: {e.Message}"); }
            }
            PictureNames.Clear(); var own = new List<KeyValuePair<string, ThemeFile>>();
            foreach (var f in PictureFiles())
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(f).Trim(), plain = name; if (name.Length == 0) continue;
                for (int i = 2; name.Equals("Original", StringComparison.OrdinalIgnoreCase) || Themes.ContainsKey(name) || own.Any(o => o.Key.Equals(name, StringComparison.OrdinalIgnoreCase)); i++) name = plain + " " + i;
                var t = new ThemeFile { Path = f, Name = name }; foreach (var kv in Picture.Frame) t.Values[kv.Key] = kv.Value; t.Values["Board.Texture"] = Mark + System.IO.Path.GetFileName(f); own.Add(new KeyValuePair<string, ThemeFile>(name, t));
            }
            Order.Add("Original"); Order.AddRange(Themes.Keys.Where(k => !k.Equals("Original", StringComparison.OrdinalIgnoreCase)).OrderBy(k => k, StringComparer.OrdinalIgnoreCase));
            foreach (var kv in own) { Themes[kv.Key] = kv.Value; Order.Add(kv.Key); PictureNames.Add(kv.Key); }
        }

        /// <summary>The themes the keys switch between: your favorites in your order, or everything.</summary>
        public List<string> Pick(string favorites, out List<string> missing)
        {
            var list = new List<string>(); missing = new List<string>();
            foreach (var raw in (favorites ?? "").Split(','))
            {
                var n = raw.Trim(); if (n.Length == 0) continue; var hit = Order.FirstOrDefault(o => o.Equals(n, StringComparison.OrdinalIgnoreCase));
                if (hit == null) missing.Add(n); else if (!list.Contains(hit)) list.Add(hit);
            }
            if (list.Count == 0) return Order;
            foreach (var p in PictureNames) if (!list.Contains(p)) list.Add(p);      // your own pictures are always in the round
            return list;
        }

        /// <summary>From a theme outside the list, the next key goes to its first entry and the previous key to its last.</summary>
        public static string Step(List<string> list, string current, int step)
        {
            int i = list.FindIndex(n => n.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return step > 0 ? list[0] : list[list.Count - 1];
            return list[((i + step) % list.Count + list.Count) % list.Count];
        }

        /// <summary>Changes whenever a theme file is added, removed or saved.</summary>
        public long Stamp()
        {
            long h = 17;
            foreach (var d in _folders) if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, "*.cfg")) h = h * 31 + File.GetLastWriteTimeUtc(f).Ticks + f.Length;
            foreach (var f in PictureFiles()) { var i = new FileInfo(f); h = h * 31 + i.LastWriteTimeUtc.Ticks + i.Length; foreach (char c in i.Name) h = h * 31 + c; }
            return h;
        }

        public Look Resolve(string name, IEnumerable<KeyValuePair<string, string>> overrides)
        {
            var look = new Look(); var chain = new List<ThemeFile>(); string at = (name ?? "").Trim();
            while (at.Length > 0)
            {
                if (!Themes.TryGetValue(at, out var t)) { if (!at.Equals("Original", StringComparison.OrdinalIgnoreCase)) look.Notes.Add($"Theme '{at}' was not found. Available: {string.Join(", ", Order)}"); break; }
                if (chain.Contains(t)) { look.Notes.Add($"Theme '{at}' is based on itself; the loop was cut"); break; }
                chain.Add(t); at = t.BasedOn;
            }
            if (chain.Count > 0) look.Name = chain[0].Name;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                look.Notes.AddRange(chain[i].Notes); look.Files.Add(chain[i].Path);
                foreach (var kv in chain[i].Values) look.Values[kv.Key] = kv.Value;
            }
            foreach (var kv in overrides)
            {
                if (string.IsNullOrWhiteSpace(kv.Value)) continue;
                var s = Registry.Find(kv.Key); if (s == null) continue; var v = kv.Value.Trim(); var bad = s.Problem(v);
                if (bad != null) look.Notes.Add($"Override {kv.Key} = {v} ignored; {bad}"); else look.Values[s.Id] = v;
            }
            return look;
        }

        /// <summary>Finds an image next to your themes first, then among the built-in ones. Only plain file names are accepted.</summary>
        public string Texture(string file)
        {
            if (file != null && file.StartsWith(Mark, StringComparison.OrdinalIgnoreCase))
            { var n = file.Substring(Mark.Length); if (Pictures == null || n.Length == 0 || n != System.IO.Path.GetFileName(n) || !IsKind(n)) return null; var p = System.IO.Path.GetFullPath(System.IO.Path.Combine(Pictures, n)); return File.Exists(p) ? p : null; }
            if (string.IsNullOrWhiteSpace(file) || file != System.IO.Path.GetFileName(file) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;
            for (int i = _folders.Length - 1; i >= 0; i--)
            {
                foreach (var d in new[] { System.IO.Path.Combine(_folders[i], "Textures"), System.IO.Path.Combine(_folders[i], "..", "Textures") })
                { var p = System.IO.Path.GetFullPath(System.IO.Path.Combine(d, file)); if (File.Exists(p)) return p; }
            }
            return null;
        }

        public static string Write(Look look, string name)
        {
            var o = new List<string> { "# Saved from the game by Highway Theme Engine.", "[Theme]", "Format = 1", "Name = " + name };
            foreach (var g in Registry.All.Where(s => look.Has(s.Id)).GroupBy(s => s.Section)) { o.Add(""); o.Add("[" + g.Key + "]"); foreach (var s in g) o.Add(s.Key + " = " + look.Text(s.Id)); }
            return string.Join("\r\n", o) + "\r\n";
        }
    }
}
