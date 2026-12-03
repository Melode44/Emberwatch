using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Emberwatch.Game
{
    /// <summary>
    /// Werkzeugkasten für die Grafik: Materialien (URP Lit, Leuchten, durchsichtig) und einfache
    /// Formen (Kugel, Zylinder, Kegel, Ring, Torus, Oktaeder, Dodekaeder …) wie im Browser-Prototyp.
    /// Alle Formen werden einmal gebaut und dann geteilt.
    /// </summary>
    public static class Kit
    {
        // ================= Farben =================
        public static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);
        public static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }

        /// <summary>Farbe aus Farbton, Sättigung, Helligkeit (0..1), wie setHSL im Prototyp.</summary>
        public static Color Hsl(float h, float s, float l)
        {
            h = Mathf.Repeat(h, 1f);
            float q = l < .5f ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            float F(float t)
            {
                t = Mathf.Repeat(t, 1f);
                if (t < 1f / 6) return p + (q - p) * 6 * t;
                if (t < .5f) return q;
                if (t < 2f / 3) return p + (q - p) * (2f / 3 - t) * 6;
                return p;
            }
            return new Color(F(h + 1f / 3), F(h), F(h - 1f / 3));
        }

        // ================= Materialien =================
        static Shader litShader, unlitShader;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Shader LitShader => litShader ??= Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        static Shader UnlitShader => unlitShader ??= Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        static string K(Color c) => ColorUtility.ToHtmlStringRGBA(c);

        /// <summary>Beleuchtetes Material. rough wie im Prototyp (0 glatt, 1 matt).</summary>
        public static Material Lit(Color c, float rough = .9f, float metal = 0f, Color emissive = default, bool doubleSided = false)
        {
            string key = $"L{K(c)}{rough:0.00}{metal:0.00}{K(emissive)}{doubleSided}";
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(LitShader) { name = key };
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough) * .9f);
            m.SetFloat("_Metallic", metal);
            if (emissive.maxColorComponent > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissive);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (doubleSided) m.SetFloat("_Cull", 0f);
            mats[key] = m;
            return m;
        }
        public static Material Lit(int hex, float rough = .9f, float metal = 0f, int emissive = 0, bool doubleSided = false) =>
            Lit(C(hex), rough, metal, emissive == 0 ? default : C(emissive), doubleSided);

        /// <summary>Selbstleuchtend, ohne Licht (Augen, Flammen, Kristalle). boost &gt; 1 lässt es im Bloom strahlen.</summary>
        public static Material Glow(Color c, float boost = 1.8f)
        {
            string key = $"G{K(c)}{boost:0.00}";
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(UnlitShader) { name = key };
            float b = 1f + (boost - 1f) * .45f; // sanfter, damit nichts blendet
            var hdr = new Color(c.r * b, c.g * b, c.b * b, 1f);
            m.SetColor("_BaseColor", hdr);
            m.color = hdr;
            mats[key] = m;
            return m;
        }
        public static Material Glow(int hex, float boost = 1.8f) => Glow(C(hex), boost);

        /// <summary>Durchsichtiges Material ohne Licht. additive = Lichtschein (addiert sich).</summary>
        public static Material Clear(Color c, float alpha, bool additive = false, float boost = 1f)
        {
            string key = $"T{K(c)}{alpha:0.000}{additive}{boost:0.00}";
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(UnlitShader) { name = key };
            MakeTransparent(m, additive);
            var col = new Color(c.r * boost, c.g * boost, c.b * boost, alpha);
            m.SetColor("_BaseColor", col);
            m.color = col;
            mats[key] = m;
            return m;
        }
        public static Material Clear(int hex, float alpha, bool additive = false, float boost = 1f) => Clear(C(hex), alpha, additive, boost);

        /// <summary>Durchsichtig und beleuchtet (Eiswand, Geister).</summary>
        public static Material ClearLit(Color c, float alpha, Color emissive = default, float rough = .3f)
        {
            string key = $"TL{K(c)}{alpha:0.000}{K(emissive)}{rough:0.00}";
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(LitShader) { name = key };
            MakeTransparent(m, false);
            var col = new Color(c.r, c.g, c.b, alpha);
            m.SetColor("_BaseColor", col);
            m.color = col;
            m.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough) * .9f);
            if (emissive.maxColorComponent > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissive);
            }
            mats[key] = m;
            return m;
        }

        static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
        }

        /// <summary>Eigenes (nicht geteiltes) Material, z. B. zum Ausblenden einzelner Effekte.</summary>
        public static Material Own(Material m) => new Material(m);

        // ================= Objekte =================
        /// <summary>Drehung wie im Prototyp (Euler-Winkel in Bogenmaß, Reihenfolge X, Y, Z).</summary>
        public static Quaternion Rot(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);

        public static Transform Group(Transform parent, string name, Vector3 pos = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        public static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion rot = default, bool shadow = true, string name = null)
        {
            var go = new GameObject(name ?? mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot.w == 0 && rot.x == 0 && rot.y == 0 && rot.z == 0 ? Quaternion.identity : rot;
            t.localScale = scale;
            return t;
        }
        public static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, float scale = 1f, Quaternion rot = default, bool shadow = true, string name = null) =>
            Part(parent, mesh, mat, pos, Vector3.one * scale, rot, shadow, name);

        public static Light PointLight(Transform parent, Color c, float intensity, float range, Vector3 pos)
        {
            var go = new GameObject("Licht");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ================= Formen =================
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, Func<MeshBuilder> make)
        {
            if (meshes.TryGetValue(key, out var m)) return m;
            m = make().Build(key);
            meshes[key] = m;
            return m;
        }

        /// <summary>Kugel mit Radius 1 (Teilkugel über phi/theta wie SphereGeometry).</summary>
        public static Mesh Sphere(int ws = 14, int hs = 10, float phiStart = 0, float phiLen = Mathf.PI * 2, float thStart = 0, float thLen = Mathf.PI) =>
            Cached($"sph{ws},{hs},{phiStart:0.###},{phiLen:0.###},{thStart:0.###},{thLen:0.###}", () =>
            {
                var b = new MeshBuilder();
                int row = ws + 1;
                for (int iy = 0; iy <= hs; iy++)
                {
                    float th = thStart + (float)iy / hs * thLen;
                    for (int ix = 0; ix <= ws; ix++)
                    {
                        float ph = phiStart + (float)ix / ws * phiLen;
                        var p = new Vector3(-Mathf.Cos(ph) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(ph) * Mathf.Sin(th));
                        b.V(p, p.sqrMagnitude > 0 ? p.normalized : Vector3.up);
                    }
                }
                for (int iy = 0; iy < hs; iy++)
                    for (int ix = 0; ix < ws; ix++)
                    {
                        int a = iy * row + ix, bb = a + 1, c = a + row, d = c + 1;
                        b.T(a, c, bb); b.T(bb, c, d);
                    }
                if (thLen < Mathf.PI - .01f || phiLen < Mathf.PI * 2 - .01f) b.doubleSided = true;
                return b;
            });

        /// <summary>Zylinder oder Kegelstumpf wie CylinderGeometry (Mitte im Ursprung).</summary>
        public static Mesh Cyl(float rt, float rb, float h, int seg = 10, bool open = false, float th0 = 0, float thLen = Mathf.PI * 2) =>
            Cached($"cyl{rt:0.####},{rb:0.####},{h:0.####},{seg},{open},{th0:0.###},{thLen:0.###}", () =>
            {
                var b = new MeshBuilder();
                float slope = (rb - rt) / h;
                for (int iy = 0; iy <= 1; iy++)
                {
                    float r = iy * (rb - rt) + rt, y = -iy * h + h / 2;
                    for (int ix = 0; ix <= seg; ix++)
                    {
                        float th = th0 + (float)ix / seg * thLen, s = Mathf.Sin(th), c = Mathf.Cos(th);
                        b.V(new Vector3(r * s, y, r * c), new Vector3(s, slope, c).normalized);
                    }
                }
                int row = seg + 1;
                for (int ix = 0; ix < seg; ix++) { int a = ix, bb = ix + 1, c = ix + row, d = c + 1; b.T(a, c, bb); b.T(bb, c, d); }
                if (!open)
                {
                    foreach (var (r, y, n) in new[] { (rt, h / 2, Vector3.up), (rb, -h / 2, Vector3.down) })
                    {
                        if (r <= 0) continue;
                        int center = b.V(new Vector3(0, y, 0), n), first = center + 1;
                        for (int ix = 0; ix <= seg; ix++) { float th = th0 + (float)ix / seg * thLen; b.V(new Vector3(r * Mathf.Sin(th), y, r * Mathf.Cos(th)), n); }
                        for (int ix = 0; ix < seg; ix++) b.T(center, first + ix, first + ix + 1);
                    }
                }
                if (open) b.doubleSided = true;
                return b;
            });

        /// <summary>Kegel wie ConeGeometry (Spitze oben, Mitte im Ursprung).</summary>
        public static Mesh Cone(float r, float h, int seg = 8, bool open = false) => Cyl(0, r, h, seg, open);

        /// <summary>Kegel, dessen Boden auf y = 0 steht (für Körper, die vom Boden wachsen).</summary>
        public static Mesh ConeUp(float r, float h, int seg = 8, bool open = false) => Shifted(Cone(r, h, seg, open), new Vector3(0, h / 2, 0));
        public static Mesh CylUp(float rt, float rb, float h, int seg = 8) => Shifted(Cyl(rt, rb, h, seg), new Vector3(0, h / 2, 0));
        /// <summary>Zylinder, der vom Ursprung nach unten hängt (Beine, Arme).</summary>
        public static Mesh CylDown(float rt, float rb, float h, int seg = 6) => Shifted(Cyl(rt, rb, h, seg), new Vector3(0, -h / 2, 0));

        /// <summary>Torus wie TorusGeometry, liegt in der XY-Ebene; arc &lt; 2π ergibt einen Bogen.</summary>
        public static Mesh Torus(float R, float tube, int radSeg = 8, int tubSeg = 24, float arc = Mathf.PI * 2) =>
            Cached($"tor{R:0.####},{tube:0.####},{radSeg},{tubSeg},{arc:0.###}", () =>
            {
                var b = new MeshBuilder();
                int row = tubSeg + 1;
                for (int j = 0; j <= radSeg; j++)
                    for (int i = 0; i <= tubSeg; i++)
                    {
                        float u = (float)i / tubSeg * arc, v = (float)j / radSeg * Mathf.PI * 2;
                        var p = new Vector3((R + tube * Mathf.Cos(v)) * Mathf.Cos(u), (R + tube * Mathf.Cos(v)) * Mathf.Sin(u), tube * Mathf.Sin(v));
                        var c = new Vector3(R * Mathf.Cos(u), R * Mathf.Sin(u), 0);
                        b.V(p, (p - c).normalized);
                    }
                for (int j = 0; j < radSeg; j++)
                    for (int i = 0; i < tubSeg; i++)
                    {
                        int a = j * row + i, bb = a + 1, c = a + row, d = c + 1;
                        b.T(a, c, bb); b.T(bb, c, d);
                    }
                return b;
            });

        public static Mesh Box(float w = 1, float h = 1, float d = 1) =>
            Cached($"box{w:0.####},{h:0.####},{d:0.####}", () =>
            {
                var b = new MeshBuilder();
                var e = new Vector3(w / 2, h / 2, d / 2);
                foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    Vector3 t1 = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.up, t2 = Vector3.Cross(n, t1);
                    Vector3 P(float s1, float s2) => Vector3.Scale(n + t1 * s1 + t2 * s2, e);
                    b.Flat(P(-1, -1), P(1, -1), P(1, 1), n);
                    b.Flat(P(-1, -1), P(1, 1), P(-1, 1), n);
                }
                return b;
            });

        public static Mesh Octa(float r = 1) =>
            Cached($"oct{r:0.####}", () =>
            {
                var b = new MeshBuilder();
                var v = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                int[] f = { 0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2, 1, 2, 5, 1, 5, 3, 1, 3, 4, 1, 4, 2 };
                for (int i = 0; i < f.Length; i += 3) b.FlatOut(v[f[i]] * r, v[f[i + 1]] * r, v[f[i + 2]] * r);
                return b;
            });

        public static Mesh Dodeca(float r = 1) =>
            Cached($"dod{r:0.####}", () =>
            {
                float t = (1 + Mathf.Sqrt(5)) / 2, q = 1 / t;
                float[] vs =
                {
                    -1, -1, -1, -1, -1, 1, -1, 1, -1, -1, 1, 1, 1, -1, -1, 1, -1, 1, 1, 1, -1, 1, 1, 1,
                    0, -q, -t, 0, -q, t, 0, q, -t, 0, q, t, -q, -t, 0, -q, t, 0, q, -t, 0, q, t, 0,
                    -t, 0, -q, t, 0, -q, -t, 0, q, t, 0, q,
                };
                int[] f =
                {
                    3, 11, 7, 3, 7, 15, 3, 15, 13, 7, 19, 17, 7, 17, 6, 7, 6, 15, 17, 4, 8, 17, 8, 10, 17, 10, 6, 8, 0, 16, 8, 16, 2, 8, 2, 10,
                    0, 12, 1, 0, 1, 18, 0, 18, 16, 6, 10, 2, 6, 2, 13, 6, 13, 15, 2, 16, 18, 2, 18, 3, 2, 3, 13, 18, 1, 9, 18, 9, 11, 18, 11, 3,
                    4, 14, 12, 4, 12, 0, 4, 0, 8, 11, 9, 5, 11, 5, 19, 11, 19, 7, 19, 5, 14, 19, 14, 4, 19, 4, 17, 1, 12, 14, 1, 14, 5, 1, 5, 9,
                };
                Vector3 P(int i) => new Vector3(vs[i * 3], vs[i * 3 + 1], vs[i * 3 + 2]).normalized * r;
                var b = new MeshBuilder();
                for (int i = 0; i < f.Length; i += 3) b.FlatOut(P(f[i]), P(f[i + 1]), P(f[i + 2]));
                return b;
            });

        /// <summary>Flacher Ring auf dem Boden (XZ-Ebene), beidseitig sichtbar.</summary>
        public static Mesh RingFlat(float inner, float outer, int seg = 40, float th0 = 0, float thLen = Mathf.PI * 2) =>
            Cached($"ring{inner:0.####},{outer:0.####},{seg},{th0:0.###},{thLen:0.###}", () =>
            {
                var b = new MeshBuilder { doubleSided = true };
                for (int i = 0; i <= seg; i++)
                {
                    float a = th0 + (float)i / seg * thLen, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    b.V(new Vector3(c * inner, 0, s * inner), Vector3.up);
                    b.V(new Vector3(c * outer, 0, s * outer), Vector3.up);
                }
                for (int i = 0; i < seg; i++) { int a = i * 2; b.T(a, a + 1, a + 2); b.T(a + 1, a + 3, a + 2); }
                return b;
            });

        /// <summary>Flache Scheibe auf dem Boden (XZ-Ebene), Radius 1.</summary>
        public static Mesh DiscFlat(int seg = 40) => RingFlat(0, 1, seg);

        /// <summary>Senkrechte Scheibe (XY-Ebene), z. B. das halbe Portal.</summary>
        public static Mesh DiscUpright(float r, int seg, float th0, float thLen) =>
            Cached($"discu{r:0.###},{seg},{th0:0.###},{thLen:0.###}", () =>
            {
                var b = new MeshBuilder { doubleSided = true };
                int c0 = b.V(Vector3.zero, Vector3.back);
                for (int i = 0; i <= seg; i++) { float a = th0 + (float)i / seg * thLen; b.V(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0), Vector3.back); }
                for (int i = 0; i < seg; i++) b.T(c0, c0 + 1 + i, c0 + 2 + i);
                return b;
            });

        /// <summary>Senkrechtes Rechteck (XY-Ebene), beidseitig. leftPivot: Drehpunkt am linken Rand.</summary>
        public static Mesh Quad(float w = 1, float h = 1, bool leftPivot = false) =>
            Cached($"quad{w:0.###},{h:0.###},{leftPivot}", () =>
            {
                var b = new MeshBuilder { doubleSided = true };
                float x0 = leftPivot ? 0 : -w / 2, x1 = x0 + w;
                b.Flat(new Vector3(x0, -h / 2, 0), new Vector3(x1, -h / 2, 0), new Vector3(x1, h / 2, 0), Vector3.back);
                b.Flat(new Vector3(x0, -h / 2, 0), new Vector3(x1, h / 2, 0), new Vector3(x0, h / 2, 0), Vector3.back);
                return b;
            });

        /// <summary>Kopie einer Form, verschoben (z. B. damit sie unten statt in der Mitte ansetzt).</summary>
        public static Mesh Shifted(Mesh src, Vector3 off)
        {
            string key = src.name + "@" + off.ToString("F4");
            if (meshes.TryGetValue(key, out var m)) return m;
            m = UnityEngine.Object.Instantiate(src);
            m.name = key;
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] += off;
            m.vertices = v;
            m.RecalculateBounds();
            meshes[key] = m;
            return m;
        }

        // ================= Zusammenfassen =================
        /// <summary>Sammelt viele kleine Teile (Gras, Pflastersteine) und baut daraus je Material ein einziges Objekt.</summary>
        public class Batch
        {
            readonly Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>();

            public void Add(Mesh mesh, Material mat, Matrix4x4 m)
            {
                if (!parts.TryGetValue(mat, out var list)) parts[mat] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, transform = m });
            }

            public void Build(Transform parent, string name, bool castShadows)
            {
                foreach (var kv in parts)
                {
                    var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                    var go = new GameObject(name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = kv.Key;
                    mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
                parts.Clear();
            }
        }

        // ================= Mesh-Bau =================
        class MeshBuilder
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<int> t = new List<int>();
            public bool doubleSided;

            public int V(Vector3 p, Vector3 normal) { v.Add(p); n.Add(normal); return v.Count - 1; }

            /// <summary>Dreieck mit weichen Normalen; die Reihenfolge wird so gedreht, dass die Vorderseite außen liegt.</summary>
            public void T(int a, int b, int c)
            {
                var cr = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(cr, n[a] + n[b] + n[c]) < 0) { t.Add(a); t.Add(c); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(c); }
            }

            /// <summary>Flaches Dreieck mit vorgegebener Außenseite.</summary>
            public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                var nn = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(nn, outward) < 0) { nn = -nn; (b, c) = (c, b); }
                int i = V(a, nn); V(b, nn); V(c, nn);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            /// <summary>Flaches Dreieck eines Körpers um den Ursprung (Außenseite = weg von der Mitte).</summary>
            public void FlatOut(Vector3 a, Vector3 b, Vector3 c) => Flat(a, b, c, (a + b + c) / 3f);

            public Mesh Build(string name)
            {
                var verts = new List<Vector3>(v); var norms = new List<Vector3>(n); var tris = new List<int>(t);
                if (doubleSided)
                {
                    int off = verts.Count;
                    verts.AddRange(v);
                    foreach (var nn in n) norms.Add(-nn);
                    for (int i = 0; i < t.Count; i += 3) { tris.Add(t[i] + off); tris.Add(t[i + 2] + off); tris.Add(t[i + 1] + off); }
                }
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
