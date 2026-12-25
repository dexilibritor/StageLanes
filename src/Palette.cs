using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HighwayThemeEngine
{
    /// <summary>Colors as people write them: a name, #RRGGBB, several separated by commas, Rainbow, or Match.</summary>
    public static class Palette
    {
        static readonly (string Name, string Hex)[] Named =
        {
            ("Red", "#FF1E2D"), ("Orange", "#FF7A14"), ("Amber", "#FFA51F"), ("Gold", "#FFC93C"), ("Yellow", "#FFE81A"), ("Lime", "#A6FF1A"),
            ("Green", "#19FF5A"), ("Mint", "#5CFFB8"), ("Teal", "#12D6C0"), ("Cyan", "#00C8FF"), ("Ice", "#A8E8FF"), ("Blue", "#1F5BFF"),
            ("Indigo", "#4B2DFF"), ("Purple", "#8A2BFF"), ("Violet", "#B77BFF"), ("Magenta", "#FF1FE0"), ("Pink", "#FF4FA0"), ("Hot Pink", "#FF2896"),
            ("Warm White", "#FFE3BF"), ("White", "#FFFFFF")
        };
        const string Rainbow = "Red,Orange,Yellow,Green,Cyan,Blue,Purple,Magenta"; const int Most = 12;
        public static string Names => string.Join(", ", Named.Select(n => n.Name));

        static string Plain(string s) => s.Replace(" ", "").Replace("-", "").Replace("_", "");

        /// <summary>Never empty. "match" is what Match stands for: the theme's own edge color.</summary>
        public static List<Rgb> Read(string text, Rgb match, List<string> notes)
        {
            var found = new List<Rgb>(); Collect(text ?? "", match, found, notes);
            if (found.Count > Most) { notes.Add($"Only the first {Most} neon colors are used."); found.RemoveRange(Most, found.Count - Most); }
            if (found.Count == 0) { Rgb.TryParse("#00C8FF", out var c); found.Add(c); }
            return found;
        }

        static void Collect(string text, Rgb match, List<Rgb> found, List<string> notes)
        {
            foreach (var raw in text.Split(new[] { ',', ';' }))
            {
                var s = Plain(raw.Trim()); if (s.Length == 0) continue; bool Is(string x) => s.Equals(Plain(x), StringComparison.OrdinalIgnoreCase);
                if (Is("Rainbow")) { Collect(Rainbow, match, found, notes); continue; }
                if (Is("Match")) { found.Add(match); continue; }
                var hex = Named.FirstOrDefault(n => Is(n.Name)).Hex ?? s;
                if (Rgb.TryParse(hex, out var c)) found.Add(c); else notes.Add($"Neon color '{raw.Trim()}' is not known; skipped. Use #RRGGBB or one of: {Names}, Rainbow, Match.");
            }
        }

        public static string Hex(Rgb c) => string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", Byte(c.R), Byte(c.G), Byte(c.B));
        static int Byte(float v) => (int)Math.Round(Math.Max(0, Math.Min(1, v)) * 255);
    }
}
