using System;
using System.Collections.Generic;

namespace HighwayThemeEngine
{
    /// <summary>Prepares any picture as a board. Plain C#, no game calls. Pixels are RGBA, bottom row first, as the engine stores them.</summary>
    public static class Picture
    {
        /// <summary>Phone photos are often stored sideways with a note saying how to turn them. 1 = as is, 3 = upside down, 6 = turn right, 8 = turn left.</summary>
        public static int Orientation(byte[] f)
        {
            try
            {
                if (f.Length < 4 || f[0] != 0xFF || f[1] != 0xD8) return 1;
                for (int i = 2; i + 4 < f.Length && f[i] == 0xFF && f[i + 1] != 0xDA;)
                {
                    int size = f[i + 2] << 8 | f[i + 3];
                    if (f[i + 1] == 0xE1 && f[i + 4] == 'E' && f[i + 5] == 'x' && f[i + 6] == 'i' && f[i + 7] == 'f')
                    {
                        int t = i + 10; bool le = f[t] == 'I'; int U16(int p) => le ? f[p] | f[p + 1] << 8 : f[p] << 8 | f[p + 1]; int U32(int p) => le ? U16(p) | U16(p + 2) << 16 : U16(p) << 16 | U16(p + 2);
                        int d = t + U32(t + 4), n = U16(d); for (int k = 0; k < n; k++) if (U16(d + 2 + k * 12) == 0x112) { int o = U16(d + 10 + k * 12); return o == 3 || o == 6 || o == 8 ? o : 1; }
                        return 1;
                    }
                    i += 2 + size;
                }
            }
            catch (IndexOutOfRangeException) { }
            return 1;
        }

        public static byte[] Turn(byte[] s, ref int w, ref int h, int orientation)
        {
            if (orientation != 3 && orientation != 6 && orientation != 8) return s;
            int nw = orientation == 3 ? w : h, nh = orientation == 3 ? h : w; var r = new byte[s.Length];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++)
            {
                // (x, y) counts from the bottom left, in the turned picture
                int sx = orientation == 3 ? w - 1 - x : orientation == 6 ? w - 1 - y : y, sy = orientation == 3 ? h - 1 - y : orientation == 6 ? x : h - 1 - x;
                int a = (sy * w + sx) * 4, b = (y * nw + x) * 4; r[b] = s[a]; r[b + 1] = s[a + 1]; r[b + 2] = s[a + 2]; r[b + 3] = s[a + 3];
            }
            w = nw; h = nh; return r;
        }

        /// <summary>Transparent parts become black, and every spot catches light evenly.</summary>
        public static void Flatten(byte[] p) { for (int i = 0; i < p.Length; i += 4) { int a = p[i + 3]; if (a < 255) for (int q = 0; q < 3; q++) p[i + q] = (byte)(p[i + q] * a / 255); p[i + 3] = 170; } }

        /// <summary>Blends the top into the bottom so no line shows where the picture repeats. A picture that already repeats is left alone.</summary>
        public static byte[] Seamless(byte[] s, int w, ref int h)
        {
            if (h < 32) return s;
            double Gap(int a, int b) { long d = 0; for (int x = 0; x < w * 4; x++) if (x % 4 != 3) d += Math.Abs(s[a * w * 4 + x] - s[b * w * 4 + x]); return d / (3.0 * w); }
            double usual = 0; for (int i = 1; i <= 16; i++) usual += Gap(i * (h - 2) / 17, i * (h - 2) / 17 + 1) / 16; if (Gap(0, h - 1) <= usual * 2 + 1.5) return s;
            int o = Math.Max(8, h / 9), n = h - o; var r = new byte[w * n * 4]; Buffer.BlockCopy(s, 0, r, 0, r.Length);
            for (int y = 0; y < o; y++) { float t = (y + .5f) / o; t = t * t * (3 - 2 * t); for (int x = 0; x < w * 4; x++) { int i = y * w * 4 + x; r[i] = (byte)(s[(n + y) * w * 4 + x] * (1 - t) + s[i] * t + .5f); } }
            h = n; return r;
        }

        /// <summary>How often the picture repeats along the board without looking stretched. The board is about 7.06 times as long as it is wide.</summary>
        public static int Repeat(int w, int h) => Math.Clamp((int)Math.Round(7.06 * w / h), 1, 32);

        /// <summary>A brightness that keeps notes readable, and the strongest color of each half for the edge lights.</summary>
        public static void Study(byte[] p, int w, int h, out float brightness, out string left, out string right)
        {
            var light = new int[256]; double sum = 0; int n = 0; var hue = new[] { new double[24], new double[24] }; var total = new double[2]; int step = Math.Max(1, (int)Math.Sqrt(w * (double)h / 60000));
            for (int y = step / 2; y < h; y += step) for (int x = step / 2; x < w; x += step)
            {
                int i = (y * w + x) * 4; float r = p[i] / 255f, g = p[i + 1] / 255f, b = p[i + 2] / 255f; double l = .2126 * Math.Pow(r, 2.2) + .7152 * Math.Pow(g, 2.2) + .0722 * Math.Pow(b, 2.2);
                sum += l; n++; light[(int)(Math.Pow(l, 1 / 2.2) * 255)]++;
                float hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), c = hi - lo; int side = x * 2 < w ? 0 : 1; total[side]++; if (c < .08f) continue;
                float a = hi == r ? ((g - b) / c + 6) % 6 : hi == g ? (b - r) / c + 2 : (r - g) / c + 4; hue[side][(int)(a * 4) % 24] += c * c / hi;
            }
            int seen = 0, top = 255; while (top > 0 && (seen += light[top]) < n / 25) top--;        // brightness of the lightest few percent
            double mean = Math.Max(1e-4, sum / Math.Max(1, n)), bright = Math.Max(1e-4, Math.Pow(top / 255.0, 2.2));
            brightness = (float)Math.Clamp(Math.Min(.032 / mean, .15 / bright), .03, 1.5); left = Accent(hue[0], total[0]); right = Accent(hue[1], total[1]);
        }

        static string Accent(double[] hue, double total)
        {
            int best = 0; double top = 0; for (int i = 0; i < 24; i++) { double v = hue[i] + .6 * (hue[(i + 1) % 24] + hue[(i + 23) % 24]); if (v > top) { top = v; best = i; } }
            if (total <= 0 || top / total < .008) return "#B4C2CE";                                          // nearly gray picture: cool steel
            double a = (best + .5) / 4, f = a - Math.Floor(a), lo = .30; double[] c = ((int)a) switch { 0 => new[] { 1, f, 0 }, 1 => new[] { 1 - f, 1, 0 }, 2 => new[] { 0, 1, f }, 3 => new[] { 0, 1 - f, 1 }, 4 => new[] { f, 0, 1.0 }, _ => new[] { 1, 0, 1 - f } };
            string H(double v) => ((int)((lo + (1 - lo) * v) * 255)).ToString("X2"); return "#" + H(c[0]) + H(c[1]) + H(c[2]);
        }

        /// <summary>Everything about a picture highway that does not depend on the picture itself.</summary>
        public static readonly Dictionary<string, string> Frame = new Dictionary<string, string>
        {
            ["Rails.Tint"] = "#B0BAC4", ["Rails.Brightness"] = "0.5", ["Rails.Trim"] = "#B0BAC4", ["Lines.Dividers"] = "true", ["Lines.DividerStyle"] = "Metal", ["Lines.DividerColor"] = "#C4CED8", ["Lines.DividerWidth"] = "0.022", ["Lines.DividerOpacity"] = "0.22",
            ["Lines.MeasureColor"] = "#4A525A", ["Lines.BeatColor"] = "#363D44", ["Lines.HalfBeatColor"] = "#262B30", ["Lines.Brightness"] = "1", ["EdgeLights.Enabled"] = "true", ["EdgeLights.PowerColor"] = "#FFFFFF", ["EdgeLights.Intensity"] = "0.7",
            ["Reflections.Strength"] = "0.7", ["Reflections.Color"] = "#DCE6EE", ["Reflections.EdgeTint"] = "0.65", ["Reflections.HitLine"] = "1", ["Animation.Edges"] = "None", ["Animation.ReactToStreak"] = "0.4", ["Animation.ReactToHits"] = "0.2",
        };
    }
}
