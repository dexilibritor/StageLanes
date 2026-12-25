using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace HighwayThemeEngine
{
    /// <summary>
    /// The game keeps board and rails in one image: the board is the left part. Its alpha channel is a mask the shader needs,
    /// so a new board is painted into a copy and the original alpha is kept.
    /// </summary>
    internal static class Atlas
    {
        const int W = 2048, H = 8192;
        // On screen, the untinted original board measures about this bright (linear light).
        const float OriginalShown = .0194f;
        static byte[] _orig; static float _mean; static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>Scale that makes a painted color appear on screen as drawn.</summary>
        internal static float Gain => _mean <= 0 ? 1 : Mathf.Clamp(_mean / OriginalShown, .25f, 8f);

        internal static Texture2D Get(Texture original, string png, int repeat, bool dashed, int lanes, Color dash, float opacity, float width, bool groove, float lips, float detail)
        {
            string key = string.Join("|", png, png == null ? 0 : File.GetLastWriteTimeUtc(png).Ticks, repeat, dashed ? $"{lanes},{dash},{opacity},{width},{groove},{lips}" : "", detail);
            if (Cache.TryGetValue(key, out var hit) && hit != null) return hit;
            Trim();
            if (_orig == null) ReadOriginal(original);
            var px = (byte[])_orig.Clone();
            // Board edges in the image, from the game's own 5-lane and 4-lane meshes.
            float u0 = .30051f, k = lanes == 4 ? .12781f : .10497f, half = lanes == 4 ? 2.06f : 2.57f; if (lanes == 4) u0 = .30536f;
            int x0 = Math.Max(0, (int)((u0 - half * k) * W) - 6), x1 = Math.Min(W - 1, (int)((u0 + half * k) * W) + 4);
            if (png != null)
            {
                var src = Contrast(Image(png, out int sw, out int sh), detail);
                Rows(y =>
                {
                    float fy = (float)y * repeat / H % 1f * sh - .5f; int ya = (int)Math.Floor(fy); float ty = fy - ya; int yb = Mod(ya + 1, sh); ya = Mod(ya, sh);
                    for (int x = x0; x <= x1; x++)
                    {
                        float fx = Math.Clamp((x + .5f - x0) / (x1 - x0 + 1) * sw - .5f, 0, sw - 1); int xa = (int)fx, xb = Math.Min(sw - 1, xa + 1); float tx = fx - xa;
                        int a = (ya * sw + xa) * 4, b = (ya * sw + xb) * 4, c = (yb * sw + xa) * 4, d = (yb * sw + xb) * 4, o = (y * W + x) * 4;
                        for (int q = 0; q < 3; q++) px[o + q] = (byte)((src[a + q] * (1 - tx) + src[b + q] * tx) * (1 - ty) + (src[c + q] * (1 - tx) + src[d + q] * tx) * ty + .5f);
                    }
                });
            }
            if (dashed)
            {
                float hw = Math.Max(1f, width * k * W / 2);
                if (groove)
                {
                    // A cut channel: dark floor, with both lips catching a little light.
                    for (int i = 1; i < lanes; i++)
                    {
                        float cx = (u0 + (i - lanes / 2f) * k) * W; int a = (int)(cx - hw - 8), b = (int)(cx + hw + 8);
                        for (int x = a; x <= b; x++)
                        {
                            float d = Math.Abs(x + .5f - cx), floor = Mathf.Clamp01(hw + .5f - d), lip = (d - hw - 2f) / 2f, cut = lips > 0 ? opacity : .65f, f = (1 - .46f * cut * floor) * (1 + .36f * lips * opacity * (float)Math.Exp(-lip * lip) * (1 - floor));
                            for (int y = 0; y < H; y++) { int o = (y * W + x) * 4; for (int q = 0; q < 3; q++) px[o + q] = (byte)Math.Min(255, px[o + q] * f + .5f); }
                        }
                    }
                }
                else
                { byte[] dc = { (byte)(dash.r * 255), (byte)(dash.g * 255), (byte)(dash.b * 255) };
                for (int i = 1; i < lanes; i++)
                {
                    float cx = (u0 + (i - lanes / 2f) * k) * W;
                    for (int y = 0; y < H; y++)
                    {
                        if (y * 12 / (float)H % 1f > .5f) continue;
                        for (int x = (int)(cx - hw - 1); x <= (int)(cx + hw + 1); x++)
                        {
                            float a = Mathf.Clamp01(hw + .5f - Math.Abs(x + .5f - cx)) * opacity; int o = (y * W + x) * 4;
                            for (int q = 0; q < 3; q++) px[o + q] = (byte)(px[o + q] * (1 - a) + dc[q] * a);
                        }
                    }
                }
                }
            }
            var t = Upload(px, W, H, TextureWrapMode.Repeat); t.name = "HTE_Board"; Cache[key] = t; return t;
        }

        /// <summary>Paints rows on several threads, so a theme switch during a song stays quick. Plain memory only; no game calls inside.</summary>
        static void Rows(Action<int> row)
        {
            int n = Math.Clamp(Environment.ProcessorCount - 2, 1, 8); var jobs = new System.Threading.Tasks.Task[n];
            for (int i = 0; i < n; i++) { int a = H * i / n, b = H * (i + 1) / n; jobs[i] = System.Threading.Tasks.Task.Run(() => { for (int y = a; y < b; y++) row(y); }); }
            foreach (var j in jobs) j.Wait();
        }

        static string _name; static byte[] _image; static int _iw, _ih;
        /// <summary>Board and reflections come from the same file, so the last one is kept until both are painted.</summary>
        internal static byte[] Image(string png, out int w, out int h)
        { if (_name != png || _image == null) { _image = Decode(png, out _iw, out _ih); _name = png; } w = _iw; h = _ih; return _image; }
        internal static void Release() { _image = null; _name = null; }

        static byte[] Contrast(byte[] a, float k)
        {
            if (Math.Abs(k - 1) < .01f) return a; double sum = 0; int n = 0; for (int i = 0; i < a.Length; i += 404) { sum += a[i + 1]; n++; }
            float mean = (float)(sum / n); var lut = new byte[256]; for (int i = 0; i < 256; i++) lut[i] = (byte)Math.Clamp(mean + (i - mean) * k + .5f, 0, 255);
            var b = (byte[])a.Clone(); for (int i = 0; i < b.Length; i += 4) { b[i] = lut[b[i]]; b[i + 1] = lut[b[i + 1]]; b[i + 2] = lut[b[i + 2]]; } return b;
        }

        static string _shineKey; static Texture2D _shine;
        /// <summary>How strongly each spot of the surface catches light: the image's alpha channel, or its light and dark parts if it has none.</summary>
        internal static Texture2D Shine(string png)
        {
            string key = png + File.GetLastWriteTimeUtc(png).Ticks; if (_shine != null && _shineKey == key) return _shine;
            var src = Image(png, out int w, out int h); int step = h > 2048 ? 2 : 1, hh = h / step; bool plain = true; double sum = 0; int n = 0;
            for (int i = 0; i < src.Length; i += 404) { plain &= src[i + 3] == 255; sum += src[i + 1]; n++; }
            float mean = Math.Max(1, (float)(sum / n)); var lut = new byte[256];
            for (int i = 0; i < 256; i++) { float g = plain ? Math.Clamp(.35f + (i - mean) / mean * .8f, 0, 1) : i / 255f; lut[i] = (byte)(Math.Min(1, (.10f + 1.5f * (float)Math.Pow(g, 1.35)) / ShineRange) * 255 + .5f); }
            var b = new byte[w * hh * 4]; int c = plain ? 1 : 3;
            for (int y = 0; y < hh; y++) for (int x = 0; x < w; x++)
            { int o = (y * w + x) * 4, p = (y * step * w + x) * 4; b[o] = b[o + 1] = b[o + 2] = 255; b[o + 3] = (byte)((lut[src[p + c]] + lut[src[p + (step - 1) * w * 4 + c]] + 1) / 2); }
            if (_shine != null) UnityEngine.Object.Destroy(_shine);
            _shine = Upload(b, w, hh, TextureWrapMode.Repeat); _shine.name = "HTE_Shine"; _shineKey = key; return _shine;
        }
        internal const float ShineRange = 1.6f;

        static int Mod(int a, int n) => (a % n + n) % n;

        static void ReadOriginal(Texture src)
        {
            var rt = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
            try { Graphics.Blit(src, rt); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, W, H), 0, 0, false); }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
            _orig = Bytes(t.GetPixels32()); UnityEngine.Object.Destroy(t);
            double sum = 0, alpha = 0; int n = 0;
            for (int y = 8; y < H; y += 32) for (int x = 60; x < 1150; x += 10) { int o = (y * W + x) * 4; for (int q = 0; q < 3; q++) sum += Math.Pow(_orig[o + q] / 255.0, 2.2) / 3; alpha += _orig[o + 3]; n++; }
            _mean = (float)(sum / n); Plugin.L.LogInfo($"Original board image {src.width}x{src.height}: mean light {_mean:0.0000}, mask {alpha / n:0.0}, gain {Gain:0.00}");
        }

        /// <summary>Any picture, brought to the board's width and prepared to repeat.</summary>
        static byte[] DecodePicture(string file, out int w, out int h)
        {
            var raw = File.ReadAllBytes(file); var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, false) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; byte[] px;
            try
            {
                if (!Native.LoadPng(t, raw) || t.width < 16 || t.height < 16) throw new InvalidDataException(Path.GetFileName(file) + " is not a readable PNG or JPG picture");
                int turn = Picture.Orientation(raw); bool side = turn == 6 || turn == 8; float k = Math.Min(1, Math.Min(1104f / (side ? t.height : t.width), 8192f / (side ? t.width : t.height)));
                w = Math.Max(8, (int)(t.width * k + .5f)); h = Math.Max(8, (int)(t.height * k + .5f));
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active; var small = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                try { Graphics.Blit(t, rt); RenderTexture.active = rt; small.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); px = Bytes(small.GetPixels32()); }
                finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(small); }
                px = Picture.Turn(px, ref w, ref h, turn);
            }
            finally { UnityEngine.Object.Destroy(t); }
            Picture.Flatten(px); return Picture.Seamless(px, w, ref h);
        }

        internal static byte[] Decode(string png, out int w, out int h)
        {
            if (Engine.Lib.IsPicture(png)) return DecodePicture(png, out w, out h);
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            try
            {
                if (!Native.LoadPng(t, File.ReadAllBytes(png))) throw new InvalidDataException(Path.GetFileName(png) + " is not a readable PNG");
                w = t.width; h = t.height; if (w > 4096 || h > 8192) throw new InvalidDataException($"{Path.GetFileName(png)} is {w}x{h}; the limit is 4096x8192");
                return Bytes(t.GetPixels32());
            }
            finally { UnityEngine.Object.Destroy(t); }
        }

        /// <summary>Copies the pixels in one block; reading them one by one is slow across the IL2CPP boundary.</summary>
        static byte[] Bytes(Il2CppStructArray<Color32> a) { var b = new byte[a.Length * 4]; Marshal.Copy(a.Pointer + 4 * IntPtr.Size, b, 0, b.Length); return b; }

        internal static Texture2D Upload(byte[] rgba, int w, int h, TextureWrapMode wrap)
        {
            var a = new Il2CppStructArray<Color32>(w * h); Marshal.Copy(rgba, 0, a.Pointer + 4 * IntPtr.Size, rgba.Length);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 16, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(a); t.Apply(true, false); return t;
        }

        /// <summary>Keeps at most two painted boards, so switching back and forth is instant without piling up memory.</summary>
        internal static void Trim()
        {
            var drop = new List<string>(); foreach (var k in Cache.Keys) drop.Add(k);
            for (int i = 0; i < drop.Count - 1; i++) { if (Cache[drop[i]] != null) UnityEngine.Object.Destroy(Cache[drop[i]]); Cache.Remove(drop[i]); }
        }
    }

    internal static class Art
    {
        static Texture2D _line, _edge, _flow, _sheen, _sweep;
        static Texture2D Make(int w, int h, TextureWrapMode wrap, Func<float, float, float> alpha)
        {
            var b = new byte[w * h * 4];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            { int o = (y * w + x) * 4; b[o] = b[o + 1] = b[o + 2] = 255; b[o + 3] = (byte)(Mathf.Clamp01(alpha((x + .5f) / w, (y + .5f) / h)) * 255 + .5f); }
            return Atlas.Upload(b, w, h, wrap);
        }
        const int CellW = 72, CellH = 84; static byte[] _font;
        /// <summary>Draws a line of text from the built-in letters (space to ~); anything else becomes ?.</summary>
        internal static Texture2D Label(string text, out float aspect)
        {
            if (_font == null) using (var s = typeof(Art).Assembly.GetManifestResourceStream("font.bin")) { _font = new byte[s.Length]; int n = 0, r; while (n < _font.Length && (r = s.Read(_font, n, _font.Length - n)) > 0) n += r; }
            if (text.Length > 28) text = text.Substring(0, 27) + "~"; int width = 16; foreach (var ch in text) width += _font[Glyph(ch)];
            var px = new byte[width * CellH * 4]; for (int i = 0; i < px.Length; i += 4) px[i] = px[i + 1] = px[i + 2] = 255;
            int x = 8;
            foreach (var ch in text)
            {
                int g = Glyph(ch), w = _font[g], at = 95 + g * CellW * CellH;
                // Letters are stored top row first; textures start at the bottom.
                for (int r = 0; r < CellH; r++) for (int c = 0; c < w; c++) px[((CellH - 1 - r) * width + x + c) * 4 + 3] = _font[at + r * CellW + c];
                x += w;
            }
            aspect = width / (float)CellH; return Atlas.Upload(px, width, CellH, TextureWrapMode.Clamp);
        }
        static int Glyph(char c) => c >= 32 && c < 127 ? c - 32 : '?' - 32;

        static float E(double x) => (float)Math.Exp(x);
        // Bright core near the rail with a soft spill onto the board. u = 0 at the rail.
        static float Strip(float u) => (E(-Math.Pow((u - .13f) / .032f, 2)) + .14f * E(-Math.Abs(u - .13f) / .15f)) * Math.Min(1, (1 - u) * 5) * Math.Min(1, u * 14);

        internal static Texture2D Line => _line != null ? _line : _line = Make(64, 4, TextureWrapMode.Clamp, (u, v) => Mathf.Clamp01((.5f - Math.Abs(u - .5f)) * 6));
        internal static Texture2D Edge => _edge != null ? _edge : _edge = Make(128, 4, TextureWrapMode.Repeat, (u, v) => Strip(u));
        // Comet: bright head toward the player, long tail behind it.
        internal static Texture2D Flow => _flow != null ? _flow : _flow = Make(128, 512, TextureWrapMode.Repeat, (u, v) =>
        { float head = Math.Min(1, v / .05f), tail = E(-v * 4.2f) * Math.Min(1, (1 - v) * 6); return Strip(u) * (.28f + .72f * head * tail); });
        /// <summary>Neon tube seen from above: white-hot middle, colored glass, soft glow. Colors follow each other along the tube and wrap around.</summary>
        internal static Texture2D Tube(List<Rgb> colors, float radius, bool comet)
        {
            int w = 192, n = colors.Count, h = comet ? 256 : n == 1 ? 4 : 256; var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + .5f) / h, at = v * n - .5f; int i = (int)Math.Floor(at); float q = at - i; q = q * q * (3 - 2 * q); var a = colors[(i + n) % n]; var b = colors[(i + 1) % n];
                float r = Rig.Lin(a.R) + (Rig.Lin(b.R) - Rig.Lin(a.R)) * q, g = Rig.Lin(a.G) + (Rig.Lin(b.G) - Rig.Lin(a.G)) * q, bl = Rig.Lin(a.B) + (Rig.Lin(b.B) - Rig.Lin(a.B)) * q;
                float level = comet ? .5f + .5f * Math.Min(1, v / .05f) * E(-v * 2.4f) * Math.Min(1, (1 - v) * 6) : 1;
                for (int x = 0; x < w; x++)
                {
                    float d = Math.Abs((x + .5f) / w - .5f) * 2, o = d / radius, core = .85f * Mathf.Clamp01((.42f - o) / .3f + .5f), body = Mathf.Clamp01((1 - o) / .18f + .5f);
                    float glow = (.5f * E(-Math.Pow(o / 1.9f, 2)) + .12f * E(-o / 3.2f)) * Math.Min(1, (1 - d) * 3), alpha = glow + (1 - glow) * body;
                    px[y * w + x] = new Color(r + (.8f + .2f * r - r) * core, g + (.8f + .2f * g - g) * core, bl + (.8f + .2f * bl - bl) * core, alpha * level);
                }
            }
            var t = new Texture2D(w, h, TextureFormat.RGBAHalf, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(new Il2CppStructArray<Color>(px)); t.Apply(true, false); return t;
        }

        static float Cos2(float x) { float c = (float)Math.Cos(Mathf.Clamp(x, -1, 1) * Math.PI / 2); return c * c; }
        // One broad pool of light: fades to nothing on every side, so it never shows an outline.
        internal static Texture2D Sheen => _sheen != null ? _sheen : _sheen = Fine(64, 128, TextureWrapMode.Clamp, (u, v) => Cos2((u - .5f) * 2) * Cos2((v - .5f) * 2));
        // A wide, slow swell across the full board width; it reaches zero before it repeats.
        internal static Texture2D Sweep => _sweep != null ? _sweep : _sweep = Fine(64, 256, TextureWrapMode.Repeat, (u, v) => { float c = Cos2((v - .5f) * 2); return c * c * (.35f + .65f * Cos2((u - .5f) * 2)); });

        static Texture2D Fine(int w, int h, TextureWrapMode wrap, Func<float, float, float> alpha)
        {
            var c = new Color[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = new Color(1, 1, 1, alpha((x + .5f) / w, (y + .5f) / h));
            var t = new Texture2D(w, h, TextureFormat.RGBAHalf, true, true) { wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(new Il2CppStructArray<Color>(c)); t.Apply(true, false); return t;
        }
    }

    /// <summary>Calls engine functions directly: their generated wrappers need ReadOnlySpan.GetPinnableReference, which is missing from this game's interop files.</summary>
    internal static unsafe class Native
    {
        internal static void Screenshot(string path)
        {
            fixed (char* p = path) { var w = new UnityEngine.Bindings.ManagedSpanWrapper(p, path.Length); ScreenCapture.CaptureScreenshot_Injected(ref w, 1, ScreenCapture.StereoScreenCaptureMode.LeftEye); }
        }

        internal static bool LoadPng(Texture2D t, byte[] data)
        {
            fixed (byte* p = data) { var w = new UnityEngine.Bindings.ManagedSpanWrapper(p, data.Length); return ImageConversion.LoadImage_Injected(t.GetCachedPtr(), ref w, false); }
        }
    }
}
