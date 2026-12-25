using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RebirthClient.Common.Rendering;
using RebirthClient.Common.Visuals.Highway;
using UnityEngine;

namespace HighwayThemeEngine
{
    /// <summary>
    /// Light caught by the surface. The highlights stay in place, as real ones do, while the grain that breaks them up is the
    /// surface's own and moves with it. Strong at the edges, lane grooves and hit line; faint in the middle, where notes are read.
    /// </summary>
    internal sealed class Polish
    {
        const float Level = .085f, Range = 1.6f;      // linear light at strength 1; brightest value one corner color can hold
        readonly HighwayMaterial _source; readonly List<Material> _grain = new List<Material>(); readonly int _repeat;

        internal Polish(Rig r, Look k)
        {
            string name = k.Text("Board.Texture", "Original"); var png = Engine.Lib.Texture(name); if (png == null || !Engine.Module("Board")) return;
            _repeat = Math.Max(1, (int)Math.Round(k.Num("Board.TextureRepeat", 2)));
            float strength = k.Num("Reflections.Strength", 1) * Engine.Reflection, half = r.Half - .05f, wide = r.Lanes == 4 ? 2.06f : 2.57f;
            var c = Linear(k.Col("Reflections.Color", "#FFFFFF")); var shine = Atlas.Shine(png);
            bool lit = k.On("EdgeLights.Enabled", false); float tint = lit ? k.Num("Reflections.EdgeTint", .65f) : 0;
            var left = Linear(k.Col("EdgeLights.LeftColor", "#FFFFFF")); var right = k.Has("EdgeLights.RightColor") ? Linear(k.Col("EdgeLights.RightColor", "#FFFFFF")) : left;

            // 1. Broad, even light: brighter toward the far end and the sides, with one thin line where the edge is polished round
            var xs = new List<float>(); foreach (var a in new[] { 0, .15f, .30f, .40f, .50f, .58f, .66f, .73f, .79f, .84f, .87f, .882f, .893f, .905f, .917f, .928f, .945f, .97f, 1 }) { xs.Add(a * half); if (a > 0) xs.Add(-a * half); }
            xs.Sort(); var zs = new List<float>(); for (float z = -4.2f; z < 16; z += .4f) zs.Add(z); for (float z = 16; z <= 30; z += 2) zs.Add(z);
            float soft = Precision.Fine ? 1 : 0;
            var main = Grid(r, xs, zs, shine, wide, (x, z) =>
            {
                float a = Math.Abs(x) / half, far = S(-1, 15, z), s = (soft * .20f * Soft(a) + .20f * G(a - .905f, .014f)) * (.45f + .55f * far) * S(-4.2f, -2.6f, z);
                float m = tint * (float)Math.Exp(-(1 - a) / .16f); return (c * (1 - m) + (x < 0 ? left : right) * (1.6f * m)) * s;
            });
            main.SetColor("_BaseColor", new Color(1, 1, 1, Math.Min(1, Level * Range * Atlas.ShineRange * strength)));

            // 1b. Sheen by viewing angle: glass seen at a low angle reflects more, so it rises evenly toward the far end. No shape, no movement.
            float sheen = k.Num("Reflections.ViewSheen", 1) * Engine.ViewSheen;
            if (sheen > 0 && Precision.Fine)
            {
                Vector3 eye = new Vector3(0, 5.07f, -8.2f); var cam = r.H.Camera?.Camera; if (cam != null) { var e = r.H.transform.InverseTransformPoint(cam.transform.position); if (e.y > 1 && e.y < 20 && e.z < -1 && e.z > -40) eye = e; }
                float Low(float x, float z) { float dx = x - eye.x, dz = z - eye.z, up = eye.y / (float)Math.Sqrt(dx * dx + dz * dz + eye.y * eye.y); return (float)Math.Pow(1 - up, 3.5); }
                float far = Low(0, 15);
                var veil = Grid(r, xs, zs, Texture2D.whiteTexture, wide, (x, z) => c * ((.08f + .92f * Math.Min(1.2f, Low(x, z) / far)) * S(-4.2f, -1.5f, z)), (x, z) => new Vector2(.5f, .5f));
                veil.SetColor("_BaseColor", new Color(1, 1, 1, Math.Min(1, Level * .13f * Range * Math.Min(2, k.Num("Reflections.Strength", 1) * Engine.Reflection) * sheen)));
            }

            // 2. The lips of the lane grooves
            if (k.On("Lines.Dividers", false) && k.Is("Lines.DividerStyle", "Groove") && Engine.Module("Lines"))
            {
                float w = k.Num("Lines.DividerWidth", .06f) / 2 + .012f;
                for (int i = 1; i < r.Lanes; i++) for (int side = -1; side <= 1; side += 2)
                {
                    float x0 = i - r.Lanes / 2f + side * w; var cols = new List<float> { x0 - .016f, x0, x0 + .016f };
                    Grid(r, cols, zs, shine, wide, (x, z) => Math.Abs(x - x0) > .008f ? Vector3.zero : c * ((.25f + .75f * S(0, 10, z)) * S(-4.2f, -2.6f, z)))
                        .SetColor("_BaseColor", new Color(1, 1, 1, Math.Min(1, Level * .75f * Range * Atlas.ShineRange * strength)));
                }
            }

            // 3. The buttons, mirrored around the hit line
            float glow = k.Num("Reflections.HitLine", 1) * Engine.HitLine * Math.Min(1.5f, strength);
            if (glow > 0 && Precision.Fine) foreach (var (at, col) in Buttons(r))
            {
                var cols = new List<float>(); foreach (var d in new[] { -.46f, -.42f, -.38f, -.34f, -.30f, 0, .30f, .34f, .38f, .42f, .46f }) cols.Add(at + d);
                float lum = .2126f * col.x + .7152f * col.y + .0722f * col.z, even = Math.Min(1, .30f / Math.Max(.01f, lum));      // yellow and green would otherwise stand out
                foreach (int side in new[] { 1, -1 })
                {
                    var rows = new List<float>(); foreach (var d in new[] { .30f, .62f, .85f, 1.1f, 1.35f, 1.6f, 1.9f, 2.3f }) rows.Add(d * side); rows.Sort();
                    Grid(r, cols, rows, shine, wide, (x, z) => col * (even * S(0, 1, (.46f - Math.Abs(x - at)) / .16f) * (side > 0 ? 1 : .8f) * G(Math.Max(0, Math.Abs(z) - .62f), .38f)))
                        .SetColor("_BaseColor", new Color(1, 1, 1, Math.Min(1, Level * .13f * Range * Atlas.ShineRange * glow)));
                }
            }
            _source = r.Find<HighwayMaterial>(); if (_source == null) Plugin.L.LogWarning("Board movement was not found; the grain in the reflections stays still.");
            Tick();
        }

        /// <summary>Keeps the grain in the reflections on the same spot of the surface as the board moves.</summary>
        internal void Tick()
        {
            if (_source == null) return; double v = _source._materialProperties.GetFloat(HighwayMaterial._scroll) * _repeat; if (double.IsNaN(v) || double.IsInfinity(v)) return;
            var o = new Vector2(0, (float)(v - Math.Floor(v))); foreach (var m in _grain) m.SetTextureOffset("_BaseMap", o);
        }

        Material Grid(Rig r, List<float> xs, List<float> zs, Texture2D shine, float wide, Func<float, float, Vector3> light, Func<float, float, Vector2> map = null)
        {
            int w = xs.Count, h = zs.Count; var p = new Vector3[w * h]; var uv = new Vector2[w * h]; var c = new Color32[w * h]; var t = new int[(w - 1) * (h - 1) * 6]; int n = 0;
            for (int j = 0; j < h; j++)
            {
                // The same mapping the game's board mesh uses, so grain and highlight line up.
                float z = zs[j], zb = r.BoardAt == null ? z : r.BoardAt.InverseTransformPoint(r.H.transform.TransformPoint(new Vector3(0, 0, z))).z, v = (r.Lanes == 4 ? zb * .03356f + .0445f : zb * .02755f - .00834f) * _repeat;
                for (int i = 0; i < w; i++)
                {
                    int o = j * w + i; p[o] = new Vector3(xs[i], .013f, z); uv[o] = map != null ? map(xs[i], z) : new Vector2((xs[i] + wide) / (2 * wide), v);
                    var q = light(xs[i], z); float m = Math.Max(q.x, Math.Max(q.y, q.z)); if (m < 1e-5f) { c[o] = new Color32(0, 0, 0, 0); continue; }
                    c[o] = new Color32(B(q.x / m), B(q.y / m), B(q.z / m), B(m / Range));
                }
            }
            for (int j = 0; j < h - 1; j++) for (int i = 0; i < w - 1; i++) { int a = j * w + i; t[n++] = a; t[n++] = a + w; t[n++] = a + 1; t[n++] = a + 1; t[n++] = a + w; t[n++] = a + w + 1; }
            // Unlit corners take the color of a lit neighbor, so highlights do not darken as they fade.
            for (int pass = 0; pass < 3; pass++) for (int o = 0; o < c.Length; o++)
            {
                if (c[o].r + c[o].g + c[o].b > 0) continue; int x = o % w, y = o / w;
                foreach (int k in new[] { x > 0 ? o - 1 : o, x < w - 1 ? o + 1 : o, y > 0 ? o - w : o, y < h - 1 ? o + w : o }) if (c[k].r + c[k].g + c[k].b > 0) { c[o] = new Color32(c[k].r, c[k].g, c[k].b, 0); break; }
            }
            var mat = r.Sheet(p, uv, t, shine, 1, out _, c); if (map == null) _grain.Add(mat); return mat;
        }

        /// <summary>Position and color of each button, read from the game; the usual five colors if that fails.</summary>
        static List<(float, Vector3)> Buttons(Rig r)
        {
            var list = new List<(float, Vector3)>();
            try
            {
                var all = r.H.GetComponentsInChildren(Il2CppType.Of<Fret>(), false);
                for (int i = 0; i < all.Length; i++)
                {
                    var f = all[i].TryCast<Fret>(); if (f == null) continue; float x = r.H.transform.InverseTransformPoint(f.transform.position).x; if (Math.Abs(x) > r.Half) continue;
                    var c = f._mainColor; float m = Math.Max(c.r, Math.Max(c.g, c.b)); if (!(m > .15f) || float.IsInfinity(m)) continue; if (m < 1) m = 1;
                    list.Add((x, Linear(new Rgb { R = Math.Max(0, c.r / m), G = Math.Max(0, c.g / m), B = Math.Max(0, c.b / m) })));
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("Button colors not read: " + e.Message); list.Clear(); }
            if (list.Count == 0 && r.Lanes == 5)
            { var usual = new[] { "#12E05A", "#FF2E2E", "#FFD91A", "#1FA2FF", "#FF7A14" }; for (int i = 0; i < 5; i++) { Rgb.TryParse(usual[r.H.LeftyFlip ? 4 - i : i], out var c); list.Add((i - 2, Linear(c))); } }
            return list.Count > 8 ? new List<(float, Vector3)>() : list;
        }

        static float Soft(float a) => (float)Math.Pow(Math.Clamp((a - .30f) / .70f, 0, 1), 2.2);
        static Vector3 Linear(Rgb c) => new Vector3(Rig.Lin(c.R), Rig.Lin(c.G), Rig.Lin(c.B));
        static byte B(float v) => (byte)(Math.Clamp(v, 0, 1) * 255 + .5f);
        static float G(float x, float w) => (float)Math.Exp(-(x / w) * (x / w));
        internal static float S(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    }

    /// <summary>
    /// The game draws the highway into a picture with 8 bits per color, which holds only a handful of dark shades: soft light on a dark
    /// board breaks into visible steps. Its own component can use a finer format, so this asks it for 16 bits, as in the game's other highway views.
    /// </summary>
    internal static class Precision
    {
        /// <summary>False if the picture is still coarse; faint, wide light is then left out rather than shown in steps.</summary>
        internal static bool Fine { get; private set; }

        internal static void Raise(Highway h)
        {
            Fine = false;
            try
            {
                var cam = h.Camera?.Camera; if (cam == null) throw new InvalidOperationException("no highway camera"); var now = cam.targetTexture; var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<CameraTargetTexture>());
                for (int i = 0; i < all.Length; i++)
                {
                    var t = all[i].TryCast<CameraTargetTexture>(); if (t == null || t._renderTexture == null) continue; bool mine = now != null && t._renderTexture.Pointer == now.Pointer;
                    if (!mine) { var l = t._targetingCameras; for (int j = 0; l != null && j < l.Count && !mine; j++) mine = l[j] != null && l[j].Pointer == cam.Pointer; }
                    if (!mine) continue;
                    if (t._textureFormat == RenderTextureFormat.ARGBHalf) { Fine = true; return; }
                    if (!Engine.SmoothShading) return;
                    var old = t._textureFormat; const RenderTextureFormat want = RenderTextureFormat.ARGBHalf;      // what the game uses for its other highway views
                    Engine.Mark(true);
                    t._textureFormat = want;
                    try { t.RefreshTexture(); if (t._renderTexture == null || t._renderTexture.format != want) throw new InvalidOperationException("the new format was not taken"); }
                    catch { t._textureFormat = old; t.RefreshTexture(); throw; }
                    Fine = true; Plugin.L.LogInfo($"Smooth shading: highway picture {t._renderTexture.width}x{t._renderTexture.height} changed from {old} to {want}."); return;
                }
                throw new InvalidOperationException($"the highway picture was not found among {all.Length} (camera target {(now == null ? "none" : now.name + " " + now.format)})");
            }
            catch (Exception e) { Plugin.L.LogWarning("Smooth shading is off: " + e.Message); }
        }
    }

    /// <summary>
    /// Makes the game's own fade at the far end a little longer and softer. The game multiplies the opacity of the finished highway
    /// picture by a small image; this swaps in a gentler copy of it, so the fade is always in the right place and covers notes too.
    /// </summary>
    internal static class TopFade
    {
        const int W = 256, H = 512;
        internal static void Apply(Highway h, float amount, Action<Action> undo, Func<Texture2D, Texture2D> own)
        {
            var mat = h.Camera?._highwayMaskRenderPass?._material; if (mat == null || !mat.HasProperty("_MaskTexture")) throw new InvalidOperationException("the game's fade was not found");
            var old = mat.GetTexture("_MaskTexture"); if (old == null || old.name == "HTE_Fade") throw new InvalidOperationException("the fade image is already in use");
            var m = Read(old); bool up = Mean(m, H * 4 / 5, H) < Mean(m, 0, H / 5);      // which end is the far one
            float At(int i) => m[up ? i : H - 1 - i];
            int solid = -1, gone = -1; for (int i = 0; i < H && gone < 0; i++) { if (At(i) >= .98f) solid = i; if (At(i) <= .02f && solid >= 0) gone = i; }
            int width = gone - solid; if (solid < H / 10 || gone < 0 || width < 4 || width > H / 4) throw new InvalidOperationException($"unexpected fade image ({solid}, {gone})");
            float length = width * (1 + .6f * amount), wide = Screen.height > 0 && Screen.width > 0 ? 16f / 9 * Screen.height / Screen.width : 1;
            var px = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                int i = up ? y : H - 1 - y; float soft = Polish.S(0, 1, (gone - i) / length), was = m[y];
                for (int x = 0; x < W; x++)
                {
                    // Only as wide as the highway, so the score panel beside it stays solid.
                    float d = ((x + .5f) / W - .5f) / wide, inside = Polish.S(-.088f, -.076f, d) * Polish.S(.100f, .088f, d), v = Math.Min(was, 1 + (soft - 1) * inside); int o = (y * W + x) * 4;
                    px[o] = px[o + 1] = px[o + 2] = px[o + 3] = (byte)(Math.Clamp(v, 0, 1) * 255 + .5f);
                }
            }
            var a = new Il2CppStructArray<Color32>(W * H); System.Runtime.InteropServices.Marshal.Copy(px, 0, a.Pointer + 4 * IntPtr.Size, px.Length);
            var t = own(new Texture2D(W, H, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "HTE_Fade" }); t.SetPixels32(a); t.Apply(false, false);
            undo(() => { if (mat != null) mat.SetTexture("_MaskTexture", old); }); mat.SetTexture("_MaskTexture", t);
            Plugin.L.LogInfo(FormattableString.Invariant($"Top fade: the game's covers rows {solid} to {gone} of {H}; now {length / width:0.0} times as long."));
        }

        static float Mean(float[] m, int a, int b) { float s = 0; for (int i = a; i < b; i++) s += m[i]; return s / (b - a); }

        static float[] Read(Texture src)
        {
            var rt = RenderTexture.GetTemporary(4, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); var prev = RenderTexture.active; var t = new Texture2D(4, H, TextureFormat.RGBA32, false, true);
            try { Graphics.Blit(src, rt); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 4, H), 0, 0, false); } finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
            var p = t.GetPixels32(); var m = new float[H]; for (int y = 0; y < H; y++) m[y] = p[y * 4 + 1].r / 255f; UnityEngine.Object.Destroy(t); return m;
        }
    }
}
