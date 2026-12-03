using System;
using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Kleine 2D-Figuren der Helden und Skins sowie die Symbole der Ausrüstungsplätze, gezeichnet wie die SVGs im Prototyp.</summary>
    public static class Figure
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        const int SS = 6; // Pixel pro SVG-Einheit

        delegate float Sd(float x, float y); // Abstand in SVG-Einheiten, negativ = innen

        static float Seg(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l = dx * dx + dy * dy;
            float t = l > 0 ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l) : 0;
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        static float Poly(float x, float y, float[] p) // geschlossenes Polygon (gerade/ungerade)
        {
            bool inside = false; float d = 1e9f; int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = p[i * 2], yi = p[i * 2 + 1], xj = p[j * 2], yj = p[j * 2 + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
                d = Mathf.Min(d, Seg(x, y, xi, yi, xj, yj));
            }
            return inside ? -d : d;
        }

        static float Lines(float x, float y, float[] p, float w) // offene Linie mit Strichbreite w
        {
            float d = 1e9f;
            for (int i = 0; i + 3 < p.Length; i += 2) d = Mathf.Min(d, Seg(x, y, p[i], p[i + 1], p[i + 2], p[i + 3]));
            return d - w / 2;
        }

        static float[] Quad(float x0, float y0, float cx, float cy, float x1, float y1, int n = 12)
        {
            var a = new float[(n + 1) * 2];
            for (int i = 0; i <= n; i++) { float t = i / (float)n, m = 1 - t; a[i * 2] = m * m * x0 + 2 * m * t * cx + t * t * x1; a[i * 2 + 1] = m * m * y0 + 2 * m * t * cy + t * t * y1; }
            return a;
        }

        static float[] Cat(params float[][] parts) { var l = new List<float>(); foreach (var p in parts) l.AddRange(p); return l.ToArray(); }

        static Color C(int rgb) => Ui.Hex(rgb);

        static Texture2D Render(int vw, int vh, List<(Sd sd, Color c)> shapes)
        {
            int w = vw * SS, h = vh * SS;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sx = (x + .5f) / SS, sy = (h - y - .5f) / SS;
                    var col = new Color(0, 0, 0, 0);
                    foreach (var (sd, c) in shapes)
                    {
                        float cov = Mathf.Clamp01(.5f - sd(sx, sy) * SS);
                        if (cov <= 0) continue;
                        float a = c.a * cov, na = a + col.a * (1 - a);
                        if (na > 0) { var mix = (c * a + col * col.a * (1 - a)) / na; mix.a = na; col = mix; }
                    }
                    px[y * w + x] = col;
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        /// <summary>Held oder Skin als kleine Figur (40 × 50 Einheiten wie im Prototyp).</summary>
        public static Texture2D Hero(string heroId, string skinId)
        {
            string key = heroId + "|" + skinId;
            if (cache.TryGetValue(key, out var t)) return t;
            var L = HeroModel.For(heroId, skinId);
            bool f = L.female;
            float w = f ? 0 : 2;
            var shapes = new List<(Sd, Color)>();
            var cape = new[] { 8 - w, 50, 14 - w, 21, 26 + w, 21, 32 + w, 50 };
            shapes.Add(((x, y) => Poly(x, y, cape), C(L.cape)));
            float bx = 14 - w, bwid = 12 + 2 * w;
            shapes.Add(((x, y) => RoundRect(x, y, bx, 19, bwid, 31, 5), C(L.body)));
            if (f)
            {
                var hairBack = Cat(Quad(12, 13, 20, -1, 28, 13), new float[] { 28, 24, 12, 24 });
                shapes.Add(((x, y) => Poly(x, y, hairBack), C(L.hair)));
            }
            shapes.Add(((x, y) => Mathf.Sqrt((x - 20) * (x - 20) + (y - 12) * (y - 12)) - 6.5f, C(0xe2bf9f)));
            if (!f) { var cap = Quad(13.5f, 11, 20, 2, 26.5f, 11); shapes.Add(((x, y) => Poly(x, y, cap), C(L.hair))); }
            else { var cap = Cat(Quad(13.5f, 11, 20, 3, 26.5f, 11), Quad(26.5f, 11, 20, 8, 13.5f, 11)); shapes.Add(((x, y) => Poly(x, y, cap), C(L.hair))); }
            var steel = C(0xd8dde3); var wood = C(0x8a5a32);
            switch (L.weapon)
            {
                case "sword": shapes.Add(((x, y) => Lines(x, y, new float[] { 31, 36, 35, 14 }, 2), steel)); break;
                case "bow": { var b = Quad(7, 14, 1, 30, 7, 46); shapes.Add(((x, y) => Lines(x, y, b, 2), wood)); break; }
                case "staff":
                    shapes.Add(((x, y) => Lines(x, y, new float[] { 33, 48, 33, 8 }, 2), wood));
                    shapes.Add(((x, y) => Mathf.Sqrt((x - 33) * (x - 33) + (y - 7) * (y - 7)) - 3, C(0x9fe4ff)));
                    break;
                case "hammer":
                    shapes.Add(((x, y) => Lines(x, y, new float[] { 33, 46, 33, 18 }, 2), wood));
                    shapes.Add(((x, y) => RoundRect(x, y, 28, 13, 10, 6, 1), C(0x6a7078)));
                    break;
                case "daggers":
                    shapes.Add(((x, y) => Lines(x, y, new float[] { 6, 38, 9, 30 }, 2), steel));
                    shapes.Add(((x, y) => Lines(x, y, new float[] { 34, 38, 31, 30 }, 2), steel));
                    break;
            }
            t = Render(40, 50, shapes);
            cache[key] = t;
            return t;
        }

        static float RoundRect(float x, float y, float rx, float ry, float w, float h, float r)
        {
            float cx = rx + w / 2, cy = ry + h / 2;
            float qx = Mathf.Abs(x - cx) - (w / 2 - r), qy = Mathf.Abs(y - cy) - (h / 2 - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        /// <summary>Symbol eines Ausrüstungsplatzes (24 × 24, nur Striche), weiß zum Einfärben.</summary>
        public static Texture2D Icon(string slot)
        {
            string key = "icon|" + slot;
            if (cache.TryGetValue(key, out var t)) return t;
            const float sw = 1.6f;
            var lines = new List<float[]>();
            var circles = new List<(float x, float y, float r)>();
            switch (slot)
            {
                case "waffe": lines.Add(new float[] { 5, 19, 19, 5 }); lines.Add(new float[] { 15, 5, 19, 5, 19, 9 }); lines.Add(new float[] { 7, 14, 10, 17 }); break;
                case "ruestung":
                    lines.Add(Cat(new float[] { 6, 5, 12, 3, 18, 5, 18, 11 }, Quad(18, 11, 18, 17, 12, 21, 8), Quad(12, 21, 6, 17, 6, 11, 8), new float[] { 6, 5 }));
                    break;
                case "helm":
                {
                    var arc = new List<float>();
                    for (int i = 0; i <= 16; i++) { float a = Mathf.PI + Mathf.PI * i / 16f; arc.Add(12 + Mathf.Cos(a) * 8); arc.Add(16 + Mathf.Sin(a) * 8); }
                    arc.AddRange(new float[] { 20, 19, 4, 19, 4, 16 });
                    lines.Add(arc.ToArray()); lines.Add(new float[] { 12, 8, 12, 16 });
                    break;
                }
                case "laterne": lines.Add(new float[] { 9, 4, 15, 4 }); lines.Add(new float[] { 8, 7, 16, 7, 15, 18, 9, 18, 8, 7 }); lines.Add(new float[] { 12, 11, 12, 14 }); break;
                default: lines.Add(new float[] { 7, 3, 12, 11, 17, 3 }); circles.Add((12, 15, 4)); break;
            }
            var shapes = new List<(Sd, Color)>();
            var white = new Color(1, 1, 1, 1);
            foreach (var l in lines) { var ll = l; shapes.Add(((x, y) => Lines(x, y, ll, sw), white)); }
            foreach (var c in circles) { var cc = c; shapes.Add(((x, y) => Mathf.Abs(Mathf.Sqrt((x - cc.x) * (x - cc.x) + (y - cc.y) * (y - cc.y)) - cc.r) - sw / 2, white)); }
            t = Render(24, 24, shapes);
            cache[key] = t;
            return t;
        }
    }
}
