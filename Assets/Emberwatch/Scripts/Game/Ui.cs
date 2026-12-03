using System;
using System.Collections.Generic;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>
    /// Zeichenhilfen für das Menü im Stil des Browser-Prototyps: Schriften (Grenze Gotisch und Inter),
    /// abgerundete Flächen mit Rand, Verläufe, Kugeln, Klicks mit Wisch-Erkennung. Maße in CSS-Pixeln des Prototyps, mal Ui.u.
    /// </summary>
    public static class Ui
    {
        public static float u = 1;
        public static Font Display, Bold, Semi, Sym;

        // Farben aus dem Prototyp (CSS-Variablen)
        public static readonly Color Night = Hex(0x12161a), Panel = Hex(0x1b2027), Line = Hex(0x323b45), EmberC = Hex(0xff8a3d), EmberDeep = Hex(0xc4511c),
            Gold = Hex(0xf2c14e), Mint = Hex(0x6fe0d0), Ink = Hex(0xece6dc), Muted = Hex(0x9aa3ad), Danger = Hex(0xff5a5a), Violet = Hex(0xc9a7ff),
            Dark = Hex(0x1a0f08), Inset = Hex(0x151a20), Clear = new Color(0, 0, 0, 0);

        public static Color Hex(int rgb, float a = 1) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
        public static Color Hex(string s, float a = 1) { ColorUtility.TryParseHtmlString(s, out var c); c.a = a; return c; }
        public static Color A(Color c, float a) { c.a = a; return c; }

        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, GUIStyle> boxCache = new Dictionary<string, GUIStyle>();
        static GUIStyle textStyle;

        public static float S(float px) => px * u;

        public static void Init()
        {
            if (textStyle != null) return;
            Display = Resources.Load<Font>("Fonts/GrenzeGotisch-ExtraBold");
            Bold = Resources.Load<Font>("Fonts/Inter-Bold");
            Semi = Resources.Load<Font>("Fonts/Inter-SemiBold");
            try { Sym = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Segoe UI", "Arial Unicode MS", "Arial" }, 16); } catch { }
            Display ??= SafeOs(new[] { "Georgia", "Times New Roman" });
            Bold ??= SafeOs(new[] { "Segoe UI", "Arial" });
            Semi ??= Bold;
            Sym ??= Bold;
            textStyle = new GUIStyle { richText = true, clipping = TextClipping.Overflow };
        }

        static Font SafeOs(string[] names) { try { return Font.CreateDynamicFontFromOSFont(names, 16); } catch { return null; } }

        // ---------- Text ----------
        static GUIStyle T(Font f, float size, Color c, TextAnchor a, bool wrap, FontStyle st = FontStyle.Normal)
        {
            textStyle.font = f; textStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * u)); textStyle.normal.textColor = c;
            textStyle.alignment = a; textStyle.wordWrap = wrap; textStyle.fontStyle = st;
            return textStyle;
        }

        public static void Text(Rect r, string s, Font f, float size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false, float shadow = 0)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            if (shadow > 0)
            {
                var sc = new Color(0, 0, 0, shadow * GUI.color.a);
                var st0 = T(f, size, sc, a, wrap);
                GUI.Label(new Rect(r.x, r.y + S(1.5f), r.width, r.height), StripColor(s), st0);
            }
            GUI.Label(r, s, T(f, size, c, a, wrap));
        }

        static string StripColor(string s) => s.Contains("<color") ? System.Text.RegularExpressions.Regex.Replace(s, "</?color[^>]*>", "") : s;

        public static float TextH(string s, Font f, float size, float w) => T(f, size, Color.white, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(s), w);
        public static float TextW(string s, Font f, float size) => T(f, size, Color.white, TextAnchor.UpperLeft, false).CalcSize(new GUIContent(s)).x;

        // ---------- Flächen ----------
        static Texture2D Make(int w, int h, Func<float, float, Color> px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var a = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) a[y * w + x] = px(x + .5f, h - y - .5f); // y nach unten wie im Browser
            t.SetPixels(a); t.Apply();
            return t;
        }

        /// <summary>Abstand zum Rand eines abgerundeten Rechtecks (negativ = innen).</summary>
        static float SdRound(float x, float y, float w, float h, float rTop, float rBottom)
        {
            float r = y < h / 2 ? rTop : rBottom;
            float qx = Mathf.Abs(x - w / 2) - (w / 2 - r), qy = Mathf.Abs(y - h / 2) - (h / 2 - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1 - over.a);
            if (a <= 0) return Clear;
            var c = (over * over.a + under * under.a * (1 - over.a)) / a; c.a = a; return c;
        }

        static Color Shape(float d, Color fill, Color border, float bw)
        {
            var c = fill;
            if (bw > 0 && border.a > 0) { float k = Mathf.Clamp01(d + bw + .5f); c = Over(fill, A(border, border.a * k)); }
            c.a *= Mathf.Clamp01(.5f - d);
            return c;
        }

        /// <summary>Einfarbige abgerundete Fläche mit Rand (9-Slice, beliebig groß).</summary>
        public static void Box(Rect r, Color fill, Color border, float radiusPx, float bw = 1)
        {
            if (Event.current.type != EventType.Repaint) return;
            int rad = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(radiusPx * u, r.width / 2, r.height / 2)));
            float b = Mathf.Max(1, bw * u);
            string key = ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + rad + "_" + b;
            if (!boxCache.TryGetValue(key, out var st))
            {
                int size = rad * 2 + 3;
                var tex = Make(size, size, (x, y) => Shape(SdRound(x, y, size, size, rad, rad), fill, border, border.a > 0 ? b : 0));
                st = new GUIStyle { border = new RectOffset(rad + 1, rad + 1, rad + 1, rad + 1) };
                st.normal.background = tex;
                boxCache[key] = st;
            }
            st.Draw(r, false, false, false, false);
        }

        /// <summary>Fläche mit Verlauf (Winkel wie in CSS: 180 = von oben nach unten, 135 = schräg). Textur in genauer Größe.</summary>
        public static void BoxGrad(Rect r, Color a, Color b, Color border, float radiusPx, float bw = 1, float angle = 180, float stopB = 1, float rBottomPx = -1)
        {
            if (Event.current.type != EventType.Repaint) return;
            int w = Mathf.Max(2, Mathf.RoundToInt(r.width)), h = Mathf.Max(2, Mathf.RoundToInt(r.height));
            float rt = Mathf.Min(radiusPx * u, w / 2f, h / 2f), rb = rBottomPx < 0 ? rt : Mathf.Min(rBottomPx * u, w / 2f, h / 2f), bwp = Mathf.Max(1, bw * u);
            string key = "g" + w + "x" + h + ColorUtility.ToHtmlStringRGBA(a) + ColorUtility.ToHtmlStringRGBA(b) + ColorUtility.ToHtmlStringRGBA(border) + rt + rb + bwp + angle + stopB;
            if (!texCache.TryGetValue(key, out var tex))
            {
                float rad = angle * Mathf.Deg2Rad; float dx = Mathf.Sin(rad), dy = -Mathf.Cos(rad);
                float len = Mathf.Abs(w * dx) + Mathf.Abs(h * dy);
                tex = Make(w, h, (x, y) =>
                {
                    float t = ((x - w / 2f) * dx + (y - h / 2f) * dy) / len + .5f;
                    var fill = Color.Lerp(a, b, Mathf.Clamp01(t / stopB));
                    return Shape(SdRound(x, y, w, h, rt, rb), fill, border, border.a > 0 ? bwp : 0);
                });
                Keep(key, tex);
            }
            GUI.DrawTexture(r, tex);
        }

        static void Keep(string key, Texture2D t)
        {
            if (texCache.Count > 400) { foreach (var v in texCache.Values) UnityEngine.Object.Destroy(v); texCache.Clear(); }
            texCache[key] = t;
        }

        /// <summary>Kugel mit radialem Verlauf (Mittelpunkt cx, cy in 0..1), Rand und optionalem Leuchten außen.</summary>
        public static void Orb(Rect r, (float at, Color c)[] stops, Color border, float bwPx, float cx = .35f, float cy = .3f, Color glow = default, float glowPx = 0, float insetHi = 0)
        {
            if (Event.current.type != EventType.Repaint) return;
            float g = glowPx * u;
            var full = new Rect(r.x - g, r.y - g, r.width + 2 * g, r.height + 2 * g);
            int n = Mathf.Max(2, Mathf.RoundToInt(full.width));
            string key = "o" + n + "_" + r.width + bwPx + cx + cy + glowPx + insetHi + ColorUtility.ToHtmlStringRGBA(border) + ColorUtility.ToHtmlStringRGBA(glow);
            foreach (var s in stops) key += ColorUtility.ToHtmlStringRGBA(s.c) + s.at;
            if (!texCache.TryGetValue(key, out var tex))
            {
                float R = r.width / 2, C = n / 2f, bw = bwPx * u;
                float fx = C - R + cx * 2 * R, fy = C - R + cy * 2 * R;
                // Abstand vom Brennpunkt bis zum Rand (wie "circle at x y" = farthest-corner, hier vereinfacht)
                float far = R * 2 * Mathf.Sqrt(Mathf.Pow(Mathf.Max(cx, 1 - cx), 2) + Mathf.Pow(Mathf.Max(cy, 1 - cy), 2));
                tex = Make(n, n, (x, y) =>
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(C, C)) - R;
                    float t = Vector2.Distance(new Vector2(x, y), new Vector2(fx, fy)) / far;
                    var fill = Grad(stops, t);
                    if (insetHi > 0) { float top = Mathf.Clamp01(1 - (y - (C - R)) / (8 * u)); fill = Color.Lerp(fill, Hex(0xffdcaa), top * insetHi * Mathf.Clamp01(-d / (3 * u))); }
                    var c = Shape(d, fill, border, bw);
                    if (g > 0 && d > -1) { float k = Mathf.Clamp01(1 - Mathf.Max(0, d) / g); var gc = A(glow, glow.a * k * k); c = Over(gc, c); }
                    return c;
                });
                Keep(key, tex);
            }
            GUI.DrawTexture(full, tex);
        }

        public static Color Grad((float at, Color c)[] stops, float t)
        {
            if (t <= stops[0].at) return stops[0].c;
            for (int i = 1; i < stops.Length; i++)
                if (t <= stops[i].at) return Color.Lerp(stops[i - 1].c, stops[i].c, (t - stops[i - 1].at) / Mathf.Max(1e-4f, stops[i].at - stops[i - 1].at));
            return stops[stops.Length - 1].c;
        }

        /// <summary>Vollflächiger Kreis (für Punkte, Abklingzeit-Schatten).</summary>
        public static Texture2D Disc(Color c)
        {
            string key = "d" + ColorUtility.ToHtmlStringRGBA(c);
            if (!texCache.TryGetValue(key, out var t)) { t = Make(64, 64, (x, y) => A(c, c.a * Mathf.Clamp01(.5f - (Vector2.Distance(new Vector2(x, y), new Vector2(32, 32)) - 31)))); texCache[key] = t; }
            return t;
        }

        /// <summary>Dunkler Rand ums Bild wie im Menü des Prototyps (radialer Verlauf).</summary>
        public static Texture2D Vignette()
        {
            if (!texCache.TryGetValue("vig", out var t))
            {
                t = Make(128, 128, (x, y) =>
                {
                    float dx = (x / 128f - .5f) / .7f, dy = (y / 128f - .42f) / .55f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 1.0f;
                    float a = d < .55f ? Mathf.Lerp(0, .15f, d / .55f) : Mathf.Lerp(.15f, .85f, Mathf.Clamp01((d - .55f) / .45f));
                    return new Color(8 / 255f, 10 / 255f, 12 / 255f, a);
                });
                texCache["vig"] = t;
            }
            return t;
        }

        public static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color; GUI.color = new Color(c.r * old.r, c.g * old.g, c.b * old.b, c.a * old.a);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Gedrehtes Quadrat (Rauten an der Namenstafel).</summary>
        public static void Diamond(Vector2 c, float size, Color col)
        {
            if (Event.current.type != EventType.Repaint) return;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45, c);
            Fill(new Rect(c.x - size / 2, c.y - size / 2, size, size), col);
            GUI.matrix = m;
        }

        // ---------- Klicks (mit Wisch-Erkennung für Listen) ----------
        static Vector2 downPos; static bool dragged;
        public static Rect clip = new Rect(-1e6f, -1e6f, 2e6f, 2e6f);
        public static Vector2 mouseTop;

        public static void BeginFrame()
        {
            var e = Event.current;
            mouseTop = e.mousePosition;
            if (e.type == EventType.MouseDown) { downPos = e.mousePosition; dragged = false; }
            if (e.type == EventType.MouseDrag && (e.mousePosition - downPos).magnitude > 10 * u) dragged = true;
        }

        public static bool Hover(Rect r) => r.Contains(Event.current.mousePosition) && clip.Contains(mouseTop);

        /// <summary>Klick auf eine Fläche: zählt beim Loslassen, nicht beim Wischen.</summary>
        public static bool Click(Rect r, bool enabled = true)
        {
            var e = Event.current;
            if (!enabled || e.type != EventType.MouseUp || dragged || e.button != 0) return false;
            if (!r.Contains(e.mousePosition) || !clip.Contains(mouseTop)) return false;
            e.Use();
            Sfx.Ui();
            return true;
        }

        public static bool Dragging => dragged;
    }
}
