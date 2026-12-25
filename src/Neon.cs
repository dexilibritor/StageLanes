using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace HighwayThemeEngine
{
    /// <summary>What [Neon Tubes] in the settings says.</summary>
    internal sealed class NeonLook
    {
        internal string Left, Right; internal float Brightness, Thickness, Speed; internal string Movement;
        internal bool Moves(string m) => Movement.Equals(m, StringComparison.OrdinalIgnoreCase);
        internal static readonly string[] Movements = { "None", "Flow", "Pulse", "ColorShift" };
    }

    /// <summary>A bright glass tube on each side rail. Works on every highway, the game's own included.</summary>
    internal sealed class Neon
    {
        // Tube radius, and how far its glow reaches, in lane widths.
        const float Radius = .04f, Reach = .34f, Near = -8.5f, Far = 31;
        readonly NeonLook _n; readonly Side _left, _right;
        internal Rgb LeftColor => _left.Colors[0]; internal Rgb RightColor => _right.Colors[0];

        sealed class Side { internal List<Rgb> Colors; internal Material M; internal Mesh Shape; internal float[] V; internal Il2CppStructArray<Vector2> Uv; internal float Hit, At;

            /// <summary>Slides the colors along the tube. The game's light shader ignores a material's tiling and offset, so the mesh itself carries the position.</summary>
            internal void Slide(float at)
            {
                At = at; for (int i = 0; i < V.Length; i++) { Uv[i * 2] = new Vector2(0, V[i] + at); Uv[i * 2 + 1] = new Vector2(1, V[i] + at); }
                Shape.uv = Uv;
            }
        }

        internal Neon(NeonLook n, Look k)
        {
            _n = n; Rgb.TryParse("#00C8FF", out var plain); var notes = new List<string>();
            var ml = k.Has("EdgeLights.LeftColor") ? k.Col("EdgeLights.LeftColor", "#FFFFFF") : plain; var mr = k.Has("EdgeLights.RightColor") ? k.Col("EdgeLights.RightColor", "#FFFFFF") : ml;
            // One side left blank takes the other side's colors.
            string l = string.IsNullOrWhiteSpace(n.Left) ? n.Right : n.Left, r = string.IsNullOrWhiteSpace(n.Right) ? n.Left : n.Right;
            _left = new Side { Colors = Palette.Read(l, ml, notes) }; _right = new Side { Colors = Palette.Read(r, mr, new List<string>()) }; if (r != l) Palette.Read(r, mr, notes);
            foreach (var x in notes) Plugin.L.LogWarning(x);
        }

        internal void Build(Rig rig, float top)
        {
            bool moving = Engine.Motion > 0, flow = moving && _n.Moves("Flow"), shift = moving && _n.Moves("ColorShift");
            var a = _left.Colors; var b = _right.Colors;
            // Two single colors shift into each other.
            if (shift && a.Count == 1 && b.Count == 1) { _left.Colors = new List<Rgb> { a[0], b[0] }; _right.Colors = new List<Rgb> { b[0], a[0] }; }
            foreach (var s in new[] { _left, _right })
            {
                float t = Mathf.Clamp(_n.Thickness, .3f, 3), x = (s == _left ? -1 : 1) * (rig.Half + .03f + Radius * Math.Min(t, 1.5f)), w = Reach * t; int n = s.Colors.Count; bool comet = flow && n == 1;
                const int cuts = 40; var p = new Vector3[(cuts + 1) * 2]; var uv = new Vector2[p.Length]; float scale = comet ? 3 : flow ? 2 : shift ? 0 : (n - 1f) / n; float Along(float z) => (flow ? (z - Near) / (Far - Near) : Up(z)) * scale;
                s.V = new float[cuts + 1]; s.Hit = Along(0); var tri = new int[cuts * 6];
                for (int i = 0; i <= cuts; i++)
                {
                    // Short pieces near the player, where the picture changes fastest.
                    float q = i / (float)cuts, z = Near + (Far - Near) * q * (.4f + .6f * q);
                    p[i * 2] = new Vector3(x - w, top, z); p[i * 2 + 1] = new Vector3(x + w, top, z); s.V[i] = Along(z);
                    if (i < cuts) { int o = i * 6, c = i * 2; tri[o] = c; tri[o + 1] = c + 2; tri[o + 2] = c + 1; tri[o + 3] = c + 1; tri[o + 4] = c + 2; tri[o + 5] = c + 3; }
                }
                var m = s.M = rig.Sheet(p, uv, tri, rig.Own(Art.Tube(s.Colors, Radius / Reach, comet)), 1, out s.Shape);
                // Unlike light lying on the board, the tube is also visible where nothing is behind it.
                m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10); m.renderQueue = 2989;
                s.Uv = new Il2CppStructArray<Vector2>(p.Length); s.Slide(.5f / n);
            }
            Light(1);
        }

        /// <summary>0 at the bottom of the screen, 1 where the highway fades out, evenly spaced as the player sees it.</summary>
        static float Up(float z)
        { float D(float at) => 1.186f + (at + 8.2f) * .971f; float a = 1 / D(-1.2f), b = 1 / D(17); return Mathf.Clamp01((a - 1 / D(Math.Max(z, -7))) / (a - b)); }

        internal void Tick(double now, float pulse)
        {
            float motion = Math.Min(1, Engine.Motion); if (motion <= 0) return; double t = now * Mathf.Clamp(_n.Speed, .1f, 4);
            if (_n.Moves("Pulse")) { Light(1 + motion * (-.5f + .8f * pulse)); return; }
            bool flow = _n.Moves("Flow"); if (!flow && !_n.Moves("ColorShift")) return;
            foreach (var s in new[] { _left, _right })
            { int n = s.Colors.Count; double at = flow ? t * (n == 1 ? .9 : .25) : t / (4.0 * n); s.Slide((float)(at - Math.Floor(at)) + .5f / n); }
        }

        /// <summary>The colors at the buttons right now, for the glow on the board beside each tube.</summary>
        internal Rgb LeftNow => Now(_left); internal Rgb RightNow => Now(_right);
        static Rgb Now(Side s)
        {
            int n = s.Colors.Count; if (n == 1) return s.Colors[0];
            float x = (s.Hit + s.At) * n - .5f; int i = (int)Math.Floor(x); float q = x - i; q = q * q * (3 - 2 * q); return Rig.Mix(s.Colors[(i % n + n) % n], s.Colors[((i + 1) % n + n) % n], q);
        }

        void Light(float k)
        {
            k *= Mathf.Clamp(_n.Brightness, 0, 2); float over = k > 1 ? (float)Math.Pow(k, 1 / 2.2) : 1; var c = new Color(over, over, over, Math.Min(1, k));
            _left.M.SetColor("_BaseColor", c); _right.M.SetColor("_BaseColor", c);
        }
    }
}
