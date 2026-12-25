using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HighwayThemeEngine;

// Checks the parts that need no game: theme files, the picture folder and picture preparation.
// Run from the repository folder: dotnet run --project tests
static class Tests
{
    static int _bad;
    static void Is(string name, bool ok) { if (!ok) _bad++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); }
    static KeyValuePair<string, string>[] Over(params string[] a) => a.Select(x => { var p = x.Split('='); return new KeyValuePair<string, string>(p[0], p[1]); }).ToArray();

    static int Main(string[] args)
    {
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");      // decimals must not depend on the system language
        string themes = Path.Combine(args.Length > 0 ? args[0] : ".", "assets", "Themes"), dir = Path.Combine(Path.GetTempPath(), "StageLanesTests"), mine = Path.Combine(dir, "mine"), pics = Path.Combine(dir, "pics");
        if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(Path.Combine(mine, "Textures")); Directory.CreateDirectory(pics);
        Themes(themes, mine); Pictures(themes, mine, pics); Preparation(); Neon(); Directory.Delete(dir, true);
        Console.WriteLine(_bad == 0 ? "ALL PASS" : _bad + " FAILED"); return _bad;
    }

    static void Themes(string themes, string mine)
    {
        var l = new Library(themes, mine); l.Scan();
        Is("four themes and Original", string.Join("|", l.Order) == "Original|Cinematic|Midnight Slate|Night Drive Soft|Sunset Drive Soft");
        foreach (var n in l.Order.Skip(1)) { var k = l.Resolve(n, Over()); Is(n + " is valid", k.Notes.Count == 0 && l.Texture(k.Text("Board.Texture")) != null); }
        File.WriteAllText(Path.Combine(mine, "a.cfg"), "\uFEFF[Theme]\nName = Mine\nBasedOn = cinematic\n# note\n[board]\ntint = #102030\nBrightness = 9\nGloss = 3\nbroken line\n[EdgeLights]\nIntensity =\nEnabled = maybe\n");
        File.WriteAllText(Path.Combine(mine, "b.cfg"), "[Theme]\nName=LoopA\nBasedOn=LoopB\n"); File.WriteAllText(Path.Combine(mine, "c.cfg"), "[Theme]\nName=LoopB\nBasedOn=LoopA\n"); l.Scan();
        var m = l.Resolve("mine", Over("Lines.Thickness=2", "Board.Tint=red", "Rails.Tint="));
        Is("parent is inherited", m.Text("Board.Texture") == "anodized.png"); Is("own value wins", m.Text("Board.Tint") == "#102030"); Is("override wins", m.Num("Lines.Thickness", 0) == 2);
        Is("blank keeps the parent's value", Math.Abs(m.Num("EdgeLights.Intensity", 0) - .5f) < 1e-4); Is("five mistakes reported", m.Notes.Count == 5); Is("loop is cut", l.Resolve("LoopA", Over()).Notes.Any(x => x.Contains("loop")));
        Is("missing theme leaves the game's look", l.Resolve("Nope", Over()) is var q && q.Values.Count == 0 && q.Notes.Count == 1); Is("images cannot leave their folder", l.Texture("../Themes/x.png") == null && l.Texture("/etc/a.png") == null);
        File.WriteAllText(Path.Combine(mine, "s.cfg"), Library.Write(m, "Saved")); l.Scan(); var s = l.Resolve("Saved", Over()); Is("saved theme reads back", s.Notes.Count == 0 && s.Values.Count == m.Values.Count && s.Values.All(v => m.Values[v.Key] == v.Value));
        var pick = l.Pick(" night drive soft, Nope,Cinematic ,cinematic", out var missing); Is("favorites keep their order", string.Join("|", pick) == "Night Drive Soft|Cinematic" && missing.Count == 1);
        Is("next and previous wrap around", Library.Step(pick, "Cinematic", 1) == "Night Drive Soft" && Library.Step(pick, "Night Drive Soft", -1) == "Cinematic");
    }

    static void Neon()
    {
        Rgb.TryParse("#123456", out var own); var notes = new List<string>(); string Read(string s) { notes.Clear(); return string.Join(" ", Palette.Read(s, own, notes).Select(Palette.Hex)); }
        Is("neon: name, any case", Read("cYaN") == "#00C8FF" && notes.Count == 0); Is("neon: hex", Read(" #a1B2c3 ") == "#A1B2C3"); Is("neon: names with and without spaces", Read("Hot Pink, hotpink, warm-white") == "#FF2896 #FF2896 #FFE3BF");
        Is("neon: list keeps its order", Read("Pink, #000000 ,Blue,") == "#FF4FA0 #000000 #1F5BFF" && notes.Count == 0); Is("neon: match", Read("Match") == "#123456"); Is("neon: rainbow", Read("Rainbow").Split(' ').Length == 8);
        Is("neon: typo is skipped and reported", Read("Bleu, Red") == "#FF1E2D" && notes.Count == 1); Is("neon: nothing usable gives cyan", Read("") == "#00C8FF" && Read("x") == "#00C8FF"); Is("neon: long lists are cut", Read("Rainbow, Rainbow").Split(' ').Length == 12 && notes.Count == 1);
        foreach (var n in Palette.Names.Split(", ")) if (Read(n) == "" || notes.Count > 0) Is("neon: " + n, false);
    }

    static void Pictures(string themes, string mine, string pics)
    {
        foreach (var f in new[] { "Galaxy.jpg", "Cinematic.PNG", "Original.png", "notes.txt" }) File.WriteAllText(Path.Combine(pics, f), "x");
        var l = new Library(themes) { Pictures = pics }; l.Scan(); Is("pictures come last, names stay unique", string.Join("|", l.Order.Skip(5)) == "Cinematic 2|Galaxy|Original 2");
        foreach (var n in l.PictureNames) { var k = l.Resolve(n, Over()); Is(n + " is a valid theme", k.Notes.Count == 0 && l.IsPicture(l.Texture(k.Text("Board.Texture"))) && k.Values.All(v => Registry.Find(v.Key)?.Problem(v.Value) == null)); }
        var pick = l.Pick("Midnight Slate", out _); Is("favorites include pictures", pick.Count == 4 && pick[0] == "Midnight Slate"); Is("pictures cannot leave their folder", l.Texture("picture:../x.png") == null && l.Texture("picture:/etc/a.png") == null);
        long stamp = l.Stamp(); File.WriteAllText(Path.Combine(pics, "New.png"), "x"); Is("a new picture is noticed", l.Stamp() != stamp); l = new Library(themes) { Pictures = Path.Combine(pics, "none") }; l.Scan(); Is("a missing folder is fine", l.Order.Count == 5);
    }

    static byte[] Paint(int w, int h, Func<int, int, (int, int, int)> f)
    { var p = new byte[w * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var (r, g, b) = f(x, y); int i = (y * w + x) * 4; p[i] = (byte)r; p[i + 1] = (byte)g; p[i + 2] = (byte)b; p[i + 3] = 255; } return p; }

    static byte[] Exif(int turn) => new byte[] { 0xFF, 0xD8, 0xFF, 0xE1, 0, 34, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, 0, 1, 1, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)turn, 0, 0, 0, 0, 0, 0, 0xFF, 0xDA, 0, 0 };

    static void Preparation()
    {
        foreach (int t in new[] { 1, 3, 6, 8 }) Is("photo turn " + t + " is read", Picture.Orientation(Exif(t)) == t); Is("broken photo is safe", Picture.Orientation(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1, 0 }) == 1);
        var p = Paint(3, 2, (x, y) => (x, y, 0)); int w = 3, h = 2; var q = p; foreach (int t in new[] { 6, 8, 3, 3 }) q = Picture.Turn(q, ref w, ref h, t); Is("turning there and back changes nothing", w == 3 && h == 2 && q.SequenceEqual(p));
        w = 3; h = 2; q = Picture.Turn(p, ref w, ref h, 6); Is("turning right moves the bottom right corner to the bottom left", w == 2 && h == 3 && q[0] == 2 && q[1] == 0);
        w = 64; h = 400; p = Paint(w, h, (x, y) => (y * 255 / 400, 40, 90)); q = Picture.Seamless(p, w, ref h); Is("the repeat is blended", h < 400 && Math.Abs(q[0] - q[(h - 1) * w * 4]) < 4);
        h = 400; Is("a seamless picture is left alone", ReferenceEquals(p = Paint(w, h, (x, y) => (120 + (int)(60 * Math.Sin(y * Math.PI / 100)), 40, 90)), Picture.Seamless(p, w, ref h)));
        Picture.Study(Paint(64, 64, (x, y) => (250, 250, 250)), 64, 64, out float bright, out _, out _); Picture.Study(Paint(64, 64, (x, y) => x < 32 ? (90, 10, 10) : (10, 10, 90)), 64, 64, out float dark, out var left, out var right);
        Is("bright pictures are darkened more", bright < .1f && dark > bright * 3); Is("edge lights follow each side", left.StartsWith("#FF") && right.EndsWith("FF")); Is("wide pictures repeat more", Picture.Repeat(1920, 1080) == 13 && Picture.Repeat(1080, 1920) == 4 && Picture.Repeat(100, 9000) == 1);
    }
}
