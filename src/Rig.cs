using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RebirthClient.Common.Visuals.Highway;
using UnityEngine;
using UnityEngine.Rendering;

namespace HighwayThemeEngine
{
    /// <summary>Applies the current look to one highway and puts everything back afterwards.</summary>
    internal sealed class Rig
    {
        readonly Highway _h; readonly List<Action> _undo = new List<Action>(); readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>();
        readonly MeshRenderer _board; readonly List<MeshRenderer> _rails = new List<MeshRenderer>(); readonly Material _pristine; readonly float _half; readonly int _lanes;
        int _version = -1, _wait = 2; bool _stopped; double _last; Beats _beats;
        Look _k; Material _boardMat, _left, _right, _sweep; float _boardGain, _streak, _kick, _pulse, _power, _nextHud; int _hits = -1;
        static Material _light; Polish _polish; Neon _neon; internal Highway H => _h; internal int Lanes => _lanes; internal float Half => _half; internal Transform BoardAt => _board != null ? _board.transform : null;

        internal static bool Supported(Highway h)
        { string n = h.gameObject.name; return n.StartsWith("Highway2_", StringComparison.Ordinal) && !n.Contains("Calibration") && h.transform.Find("Physical/Highway") != null; }

        internal Rig(Highway h)
        {
            _h = h; _board = Rend("Physical/Highway"); float half = 2.5f;
            foreach (var p in new[] { "Physical/Left Side/Sidebar", "Physical/Right Side/Sidebar" })
            { var r = Rend(p); if (r == null) continue; _rails.Add(r); half = Math.Abs(h.transform.InverseTransformPoint(r.transform.position).x); }
            _half = half; _lanes = (int)Math.Round(half * 2);
            // The rails still carry the game's untouched material, even when another mod has already restyled the board.
            _pristine = _rails.Count > 0 ? _rails[0].sharedMaterial : _board?.sharedMaterial;
        }

        MeshRenderer Rend(string path) { var t = _h.transform.Find(path); return t == null ? null : t.GetComponent(Il2CppType.Of<MeshRenderer>())?.TryCast<MeshRenderer>(); }

        internal void Tick(int version)
        {
            if (_stopped) return;
            if (_wait > 0) { _wait--; return; }                      // lets other highway mods finish their setup first
            if (version != _version) { _version = version; Clear(); if (Engine.Enabled) Apply(Engine.Look); }
            if (_k != null) Animate();
        }

        internal void Stop(Exception e) { _stopped = true; Plugin.L.LogError("Theme stopped for this song: " + e); try { Clear(); } catch (Exception x) { Plugin.L.LogWarning(x.Message); } }

        internal void Clear()
        {
            for (int i = _undo.Count - 1; i >= 0; i--) { try { _undo[i](); } catch (Exception e) { Plugin.L.LogWarning("Undo step skipped: " + e.Message); } }
            _undo.Clear(); foreach (var o in _own) if (o != null) UnityEngine.Object.Destroy(o); _own.Clear();
            _polish = null; _neon = null; _label = null; _k = null; _boardMat = _left = _right = _sweep = null;
        }

        void Part(string name, bool used, Action a)
        {
            if (!used || !Engine.Module(name)) return;
            try { a(); } catch (Exception e) { Plugin.L.LogError($"{name} is off for this song: {e.GetType().Name}: {e.Message}"); }
        }

        static readonly Dictionary<string, (int, int, float, string, string)> Studied = new Dictionary<string, (int, int, float, string, string)>();

        void Apply(Look k)
        {
            _k = k; _pulse = _kick = 0; _beats = Engine.Motion > 0 ? new Beats(this) : null;
            string trouble = null; var picture = Engine.Lib.Texture(k.Text("Board.Texture")); 
            if (Engine.Lib.IsPicture(picture))
                try
                {
                    string key = picture + System.IO.File.GetLastWriteTimeUtc(picture).Ticks;
                    if (!Studied.TryGetValue(key, out var v0)) { var px = Atlas.Image(picture, out int w0, out int h0); Picture.Study(px, w0, h0, out float l0, out var a0, out var b0); Studied[key] = v0 = (w0, h0, l0, a0, b0); }
                    var (pw, ph, light, left, right) = v0; int repeat = Picture.Repeat(pw, ph);
                    void Set(string id, string v) { if (!k.Has(id)) k.Values[id] = v; }
                    Set("Board.TextureRepeat", repeat.ToString()); Set("Board.Brightness", FormattableString.Invariant($"{light * Engine.PictureBrightness:0.####}")); Set("EdgeLights.LeftColor", left); Set("EdgeLights.RightColor", right);
                    Plugin.L.LogInfo(FormattableString.Invariant($"Picture '{k.Name}': {pw}x{ph}, repeats {repeat}, brightness {light:0.###}, edges {left} {right}."));
                }
                catch (Exception e) { trouble = "Picture not readable"; k.Values.Remove("Board.Texture"); Plugin.L.LogWarning($"'{k.Name}' could not be used: {e.Message}"); }
            Neon neon = null;
            if (Engine.Neon != null)
            {
                neon = new Neon(Engine.Neon, k);
                // The board next to a tube is lit in the tube's color.
                if (k.On("EdgeLights.Enabled", false)) { k.Values["EdgeLights.LeftColor"] = Palette.Hex(neon.LeftColor); k.Values["EdgeLights.RightColor"] = Palette.Hex(neon.RightColor); }
            }
            if (k.Values.Count > 0) Precision.Raise(_h);
            Part("Board", k.HasAny("Board") || (Painted(k) && k.On("Lines.Dividers", false)), Board);
            Part("Rails", k.HasAny("Rails"), Rails);
            Part("Lines", k.HasAny("Lines"), Lines);
            Part("EdgeLights", k.On("EdgeLights.Enabled", false), Edges);
            Part("Sheen", k.Num("Sheen.Strength", 0) > 0, Sheen);
            Part("Reflections", k.Num("Reflections.Strength", 0) > 0 && Engine.Reflection > 0, () => _polish = new Polish(this, k));
            if (neon != null) try { neon.Build(this, RailTop() + .008f); _neon = neon; } catch (Exception e) { Plugin.L.LogError($"Neon tubes are off for this song: {e.GetType().Name}: {e.Message}"); }
            if (k.Values.Count > 0 && Engine.TopFade > 0 && Engine.Highways <= 1) try { TopFade.Apply(_h, Engine.TopFade, _undo.Add, Own); } catch (Exception e) { Plugin.L.LogWarning("Using the game's own top fade: " + e.Message); }
            Atlas.Release();
            if (Engine.Announce || trouble != null) try { Label(trouble ?? Engine.Caption ?? k.Name); } catch (Exception e) { Plugin.L.LogWarning("Theme name not shown: " + e.Message); }
            Plugin.L.LogInfo($"Theme '{k.Name}' on {_h.gameObject.name}, {_lanes} lanes.");
        }

        // ---- parts ----

        static bool Painted(Look k) => k.Is("Lines.DividerStyle", "Dashed") || k.Is("Lines.DividerStyle", "Groove") || k.Is("Lines.DividerStyle", "Metal");

        void Board()
        {
            if (_board == null || _pristine == null || !_pristine.HasProperty("_HighwayWoodTint")) throw new InvalidOperationException("board material not recognised in this game version");
            var m = Own(new Material(_pristine)); string png = null, name = _k.Text("Board.Texture", "Original");
            if (!name.Equals("Original", StringComparison.OrdinalIgnoreCase)) { png = Engine.Lib.Texture(name); if (png == null) Plugin.L.LogWarning($"Texture '{name}' was not found in a Textures folder; using the game's board."); }
            bool dash = Engine.Module("Lines") && _k.On("Lines.Dividers", false) && Painted(_k), metal = dash && _k.Is("Lines.DividerStyle", "Metal"), groove = metal || (dash && _k.Is("Lines.DividerStyle", "Groove"));
            _boardGain = 1;
            if (png != null || dash)
            {
                // Dashes and grooves are painted into the board image, so they travel with it at any speed.
                var c = _k.Col("Lines.DividerColor", "#FFFFFF");
                m.SetTexture("_Diffuse", Atlas.Get(_pristine.GetTexture("_Diffuse"), png, (int)Math.Round(_k.Num("Board.TextureRepeat", 2)), dash, _lanes, new Color(c.R, c.G, c.B, 1), _k.Num("Lines.DividerOpacity", .5f), metal ? .052f : _k.Num("Lines.DividerWidth", .05f), groove, metal ? 0 : 1, Engine.Detail));
                if (png != null) _boardGain = Atlas.Gain;
            }
            var old = _board.sharedMaterial; _undo.Add(() => { if (_board != null) _board.sharedMaterial = old; });
            _boardMat = m; Tint(_k.Col("Board.Tint", "#FFFFFF"), 1); _board.sharedMaterial = m;
        }

        void Tint(Rgb c, float extra) => _boardMat.SetColor("_HighwayWoodTint", Encoded(c, _boardGain * _k.Num("Board.Brightness", 1) * extra));

        void Rails()
        {
            var c = Encoded(_k.Col("Rails.Tint", "#FFFFFF"), _k.Num("Rails.Brightness", 1));
            foreach (var r in _rails)
            {
                var old = r.sharedMaterial; var m = Own(new Material(_pristine)); m.SetColor("_HighwayMetalTint", c); m.SetColor("_HighwayWoodTint", c);
                _undo.Add(() => { if (r != null) r.sharedMaterial = old; }); r.sharedMaterial = m;
            }
            if (!_k.Has("Rails.Trim")) return; var e = _k.Col("Rails.Trim", "#AEBBC6"); var line = new Color(e.R, e.G, e.B, .26f);
            float top = RailTop() + .006f;
            Strip(-_half - .050f, -_half - .024f, top, line); Strip(_half + .024f, _half + .050f, top, line);
        }

        float RailTop() { float top = .1f; if (_rails.Count > 0) top = _h.transform.InverseTransformPoint(_rails[0].bounds.max).y; return Mathf.Clamp(top, .02f, .3f); }

        void Lines()
        {
            if (_k.On("Lines.Dividers", false) && !Painted(_k))
            {
                float w = _k.Num("Lines.DividerWidth", .03f), a = _k.Num("Lines.DividerOpacity", .3f); var c = _k.Col("Lines.DividerColor", "#FFFFFF");
                for (int i = 1; i < _lanes; i++) { float x = i - _lanes / 2f; Card(x - w / 2, x + w / 2, -8.5f, 31, .016f, Art.Line, 1).SetColor("_BaseColor", new Color(c.R, c.G, c.B, a)); }
            }
            if (_k.On("Lines.Dividers", false) && _k.Is("Lines.DividerStyle", "Metal"))
            {
                float w = _k.Num("Lines.DividerWidth", .022f); var c = _k.Col("Lines.DividerColor", "#AEBBC6");
                for (int i = 1; i < _lanes; i++) { float x = i - _lanes / 2f; Strip(x - w / 2, x + w / 2, .015f, new Color(c.R, c.G, c.B, _k.Num("Lines.DividerOpacity", .17f))); }
            }
            var b = Find<BeatlineRenderer>(); if (b == null) return;
            Color m = b._measureColor, s = b._strongBeatColor, h = b._weakBeatColor; float mt = b._measureThickness, st = b._strongBeatThickness, ht = b._weakBeatThickness;
            _undo.Add(() => { b._measureColor = m; b._strongBeatColor = s; b._weakBeatColor = h; b._measureThickness = mt; b._strongBeatThickness = st; b._weakBeatThickness = ht; });
            // These lines multiply a dark metal image: white at 1 shows as .12 in linear light. The game converts the color from sRGB itself.
            float g = LineGain * _k.Num("Lines.Brightness", 1), t = _k.Num("Lines.Thickness", 1);
            if (_k.Has("Lines.MeasureColor")) b._measureColor = Encoded(_k.Col("Lines.MeasureColor", "#FFFFFF"), g);
            if (_k.Has("Lines.BeatColor")) b._strongBeatColor = Encoded(_k.Col("Lines.BeatColor", "#FFFFFF"), g);
            if (_k.Has("Lines.HalfBeatColor")) b._weakBeatColor = Encoded(_k.Col("Lines.HalfBeatColor", "#FFFFFF"), g);
            b._measureThickness = mt * t; b._strongBeatThickness = st * t; b._weakBeatThickness = ht * t;
        }

        /// <summary>A thin metal line: brighter toward the far end, where metal seen at a low angle reflects more.</summary>
        void Strip(float x0, float x1, float y, Color c)
        {
            const int n = 24; var p = new Vector3[(n + 1) * 2]; var uv = new Vector2[p.Length]; var col = new Color32[p.Length]; var t = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float z = -8.5f + 39.5f * i / n; p[i * 2] = new Vector3(x0, y, z); p[i * 2 + 1] = new Vector3(x1, y, z); uv[i * 2] = new Vector2(0, .5f); uv[i * 2 + 1] = new Vector2(1, .5f);
                col[i * 2] = col[i * 2 + 1] = new Color32(255, 255, 255, (byte)((.30f + .70f * Polish.S(-1, 15, z)) * 255));
                if (i < n) { int a = i * 2, o = i * 6; t[o] = a; t[o + 1] = a + 2; t[o + 2] = a + 1; t[o + 3] = a + 1; t[o + 4] = a + 2; t[o + 5] = a + 3; }
            }
            Sheet(p, uv, t, Art.Line, 1, out _, col).SetColor("_BaseColor", c);
        }

        const float LineGain = 1 / .12f;

        const float LabelTime = 2.2f; Material _label; float _labelStart;

        /// <summary>Writes the name flat on the board, so it leans with the highway and notes pass over it.</summary>
        void Label(string name)
        {
            var tex = Own(Art.Label(name, out float aspect));
            // Stretched away from the player to undo the flattening of the camera angle.
            float w = Math.Min(_half * 1.7f, .62f * aspect), d = w / aspect * 3.1f;
            _label = Card(-w / 2, w / 2, 5, 5 + d, .02f, tex, 1); _labelStart = Time.unscaledTime; FadeLabel();
        }

        void FadeLabel()
        {
            float t = Time.unscaledTime - _labelStart, a = Mathf.Clamp01(Math.Min(t / .12f, (LabelTime - t) / .5f));
            _label.SetColor("_BaseColor", new Color(1, 1, 1, a * .9f)); if (t > LabelTime) _label = null;
        }

        void Edges()
        {
            float w = .36f * _k.Num("EdgeLights.Width", 1); bool flow = _k.Is("Animation.Edges", "Flow") && Engine.Module("Animation") && Engine.Motion > 0; var tex = flow ? Art.Flow : Art.Edge;
            _left = Card(-_half - .03f, -_half - .03f + w, -8.5f, 31, .018f, tex, flow ? 3 : 1); _right = Card(_half + .03f, _half + .03f - w, -8.5f, 31, .018f, tex, flow ? 3 : 1);
            if (!Engine.HideVisualsEdges) return;
            foreach (var n in new[] { "STV_EdgeL", "STV_EdgeR" })
            { var r = Rend(n); if (r == null || !r.enabled) continue; r.enabled = false; _undo.Add(() => { if (r != null) r.enabled = true; }); }
        }

        void Sheen()
        {
            var c = _k.Col("Sheen.Color", "#FFFFFF"); float a = Math.Min(1, _k.Num("Sheen.Strength", 0) * Engine.Glow);
            if (_k.Is("Animation.Sheen", "Sweep") && Engine.Module("Animation") && Engine.Motion > 0) { _sweep = Card(-_half, _half, -8.5f, 31, .013f, Art.Sweep, 1); _sweep.SetColor("_BaseColor", new Color(c.R, c.G, c.B, a)); }
            else Card(-_half, _half, -4, 30, .013f, Art.Sheen, 1).SetColor("_BaseColor", new Color(c.R, c.G, c.B, a));
        }

        // ---- animation: follows song time, so pausing the game pauses it ----

        void Animate()
        {
            double now = _h.VisualTime.Value / 1e6; float dt = Mathf.Clamp((float)(now - _last), 0, .1f); _last = now;
            bool on = Engine.Module("Animation"); float motion = on ? Engine.Motion : 0;
            if (Time.unscaledTime >= _nextHud)
            {
                _nextHud = Time.unscaledTime + .05f; var hud = _h.Hud; int max = hud.MaxBaseMultiplier, hits = hud.NotesHit;
                float want = max > 1 ? Mathf.Clamp01((hud.BaseMultiplier - 1f) / (max - 1f)) : 0; _streak += (want - _streak) * .25f;
                if (_hits >= 0 && hits > _hits) _kick = 1; _hits = hits;
            }
            _kick *= (float)Math.Exp(-dt / .12f); _power += ((_h.PowerActive ? 1 : 0) - _power) * (1 - (float)Math.Exp(-dt / .15f));
            _pulse = motion > 0 && _beats != null ? _beats.Pulse(now) : 0;

            if (_boardMat != null && motion > 0 && !_k.Is("Animation.Board", "None") && _k.Has("Animation.Board"))
            {
                var a = _k.Col("Board.Tint", "#FFFFFF"); var b = _k.Col("Animation.BoardColor", "#FFFFFF");
                float q = _k.Is("Animation.Board", "Pulse") ? .7f * _pulse : Wave(now * _k.Num("Animation.BoardSpeed", 1) / 8);
                Tint(Mix(a, b, Mathf.Clamp01(q * Math.Min(1, motion))), 1);
            }
            if (_sweep != null) _sweep.SetTextureOffset("_BaseMap", new Vector2(0, Frac(now * .3 * _k.Num("Animation.SheenSpeed", 1))));
            if (_label != null) FadeLabel();
            if (_polish != null) try { _polish.Tick(); } catch (Exception e) { _polish = null; Plugin.L.LogWarning("Reflections stay still for this song: " + e.Message); }
            if (_neon != null) try { _neon.Tick(now, _pulse); } catch (Exception e) { _neon = null; Plugin.L.LogWarning("Neon tubes stay still for this song: " + e.Message); }
            if (_left == null) return;

            var l = _k.Col("EdgeLights.LeftColor", "#FFFFFF"); var r = _k.Has("EdgeLights.RightColor") ? _k.Col("EdgeLights.RightColor", "#FFFFFF") : l;
            if (_neon != null) { l = _neon.LeftNow; r = _neon.RightNow; }
            float level = _k.Num("EdgeLights.Intensity", .8f), speed = _k.Num("Animation.EdgeSpeed", 1), rs = on ? _k.Num("Animation.ReactToStreak", .3f) : 0, rh = on ? _k.Num("Animation.ReactToHits", .2f) * Math.Min(1, motion) : 0;
            level *= 1 - .45f * rs + .75f * rs * _streak;
            if (motion > 0)
            {
                if (_k.Is("Animation.Edges", "Flow")) { var o = new Vector2(0, Frac(now * .9 * speed)); _left.SetTextureOffset("_BaseMap", o); _right.SetTextureOffset("_BaseMap", o); }
                else if (_k.Is("Animation.Edges", "Pulse")) level *= 1 + Math.Min(1, motion) * (-.4f + .8f * _pulse);
                else if (_k.Is("Animation.Edges", "ColorShift")) { float q = Wave(now * speed / 8) * Math.Min(1, motion); var l2 = Mix(l, r, q); r = Mix(r, l, q); l = l2; }
            }
            if (_k.Has("EdgeLights.PowerColor")) { var p = _k.Col("EdgeLights.PowerColor", "#FFFFFF"); l = Mix(l, p, _power); r = Mix(r, p, _power); }
            level = (level * (1 + .35f * _power) + .5f * rh * _kick) * Engine.Glow;
            _left.SetColor("_BaseColor", Lit(l, level)); _right.SetColor("_BaseColor", Lit(r, level));
        }

        static float Frac(double x) => (float)(x - Math.Floor(x));
        static float Wave(double x) => .5f - .5f * (float)Math.Cos(x * 2 * Math.PI);
        internal static Rgb Mix(Rgb a, Rgb b, float t) => new Rgb { R = a.R + (b.R - a.R) * t, G = a.G + (b.G - a.G) * t, B = a.B + (b.B - a.B) * t };
        /// <summary>Strength goes in alpha (plus color above 1), because the shader mixes venue fog into the color.</summary>
        static Color Lit(Rgb c, float k) { k = Math.Max(0, k); float over = k > 1 ? (float)Math.Pow(k, 1 / 2.2) : 1; return new Color(c.R * over, c.G * over, c.B * over, Math.Min(1, k)); }
        internal static float Lin(float v) => v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055) / 1.055, 2.4);
        static float Enc(float v) => v <= .0031308f ? v * 12.92f : v <= 1 ? (float)(1.055 * Math.Pow(v, 1 / 2.4) - .055) : (float)Math.Pow(v, 1 / 2.2);
        /// <summary>A color scaled in linear light, written the way material colors expect it.</summary>
        static Color Encoded(Rgb c, float k) => new Color(Enc(Lin(c.R) * k), Enc(Lin(c.G) * k), Enc(Lin(c.B) * k), 1);

        // ---- helpers ----

        internal T Own<T>(T o) where T : UnityEngine.Object { _own.Add(o); return o; }

        internal T Find<T>() where T : Il2CppSystem.Object
        { var l = _h._visualComponents; for (int i = 0; l != null && i < l.Count; i++) { var x = l[i].TryCast<T>(); if (x != null) return x; } return null; }

        /// <summary>A flat light on the board. Notes always draw over it.</summary>
        internal Material Card(float x0, float x1, float z0, float z1, float y, Texture2D tex, float repeat) => Sheet(
            new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1) },
            new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }, new[] { 0, 2, 1, 1, 2, 3 }, tex, repeat, out _);

        internal Material Sheet(Vector3[] at, Vector2[] uv, int[] tris, Texture2D tex, float repeat, out Mesh mesh, Color32[] colors = null, Transform parent = null)
        {
            if (_light == null)
            {
                var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<Material>());
                for (int i = 0; i < all.Length && _light == null; i++) { var q = all[i].TryCast<Material>(); if (q != null && q.name == "ParticlesUnlit" && q.shader.name == "Universal Render Pipeline/Particles/Unlit") _light = q; }
                if (_light == null) throw new InvalidOperationException("the game's light material was not found");
            }
            var m = Own(new Material(_light)); m.name = "HTE_Light"; m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(1, repeat)); m.SetTextureOffset("_BaseMap", new Vector2(0, 0));
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 1); m.SetFloat("_SrcBlendAlpha", 0); m.SetFloat("_DstBlendAlpha", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); m.renderQueue = 2988;
            mesh = Own(new Mesh()); mesh.name = "HTE_Card";
            mesh.vertices = new Il2CppStructArray<Vector3>(at);
            mesh.uv = new Il2CppStructArray<Vector2>(uv);
            mesh.triangles = new Il2CppStructArray<int>(tris);
            if (colors == null) { colors = new Color32[at.Length]; Array.Fill(colors, new Color32(255, 255, 255, 255)); } mesh.colors32 = new Il2CppStructArray<Color32>(colors); mesh.RecalculateBounds();
            var go = Own(new GameObject("HTE_Card")); go.layer = _h.gameObject.layer; go.transform.SetParent(parent != null ? parent : _h.transform, false);
            go.AddComponent(Il2CppType.Of<MeshFilter>()).TryCast<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent(Il2CppType.Of<MeshRenderer>()).TryCast<MeshRenderer>(); r.sharedMaterial = m; r.receiveShadows = false; r.shadowCastingMode = ShadowCastingMode.Off;
            return m;
        }
    }

    /// <summary>Reads (never writes) the beat lines the game is already drawing, so pulses land on the music. Falls back to a steady pulse.</summary>
    internal sealed unsafe class Beats
    {
        readonly BeatlineRenderer _r; readonly Il2CppSystem.Object _list; bool _ok; int _buffer, _count; double _seen = double.MinValue;
        internal Beats(Rig rig)
        {
            try
            {
                _r = rig.Find<BeatlineRenderer>(); if (_r == null) return;
                _list = _r._activeBeatlines; IntPtr list = _list.Pointer, cls = IL2CPP.il2cpp_object_get_class(list);
                IntPtr b = IL2CPP.il2cpp_class_get_field_from_name(cls, "_buffer"), c = IL2CPP.il2cpp_class_get_field_from_name(cls, "<Count>k__BackingField");
                if (b == IntPtr.Zero || c == IntPtr.Zero) throw new InvalidOperationException("list layout changed");
                _buffer = (int)IL2CPP.il2cpp_field_get_offset(b); _count = (int)IL2CPP.il2cpp_field_get_offset(c);
                IntPtr a = *(IntPtr*)(list + _buffer);
                if (a != IntPtr.Zero && IL2CPP.il2cpp_array_element_size(IL2CPP.il2cpp_object_get_class(a)) != 16) throw new InvalidOperationException("beat layout changed");
                _ok = true;
            }
            catch (Exception e) { Plugin.L.LogWarning("Beat sync is off, using a steady pulse: " + e.Message); }
        }

        internal float Pulse(double now)
        {
            if (!_ok) return Decay(now * 2 - Math.Floor(now * 2)) * .8f;
            IntPtr list = _list.Pointer, a = *(IntPtr*)(list + _buffer); int n = *(int*)(list + _count);
            if (a != IntPtr.Zero && n > 0 && n <= (int)IL2CPP.il2cpp_array_length(a) && n < 100000)
            {
                // Each entry: time in microseconds, then the line type (0 measure, 1 beat, 2 between beats).
                byte* p = (byte*)a + 4 * IntPtr.Size;
                for (int i = 0; i < n; i++) { double t = *(long*)(p + i * 16) / 1e6; int kind = *(int*)(p + i * 16 + 8); if (kind < 2 && t <= now && t > _seen) _seen = t; }
            }
            if (_seen > now + .01) _seen = double.MinValue;          // practice mode jumped back
            return _seen == double.MinValue ? 0 : Decay(now - _seen);
        }
        static float Decay(double since) => since < 0 || since > 2 ? 0 : (float)Math.Exp(-since / .16);
    }
}
