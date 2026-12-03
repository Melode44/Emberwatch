using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Emberwatch.Game
{
    /// <summary>
    /// Baut die Nachtszene wie im Browser-Prototyp: Mondlicht, Nebel, Leuchten (Bloom), Wiese mit Gras,
    /// Steinweg, Bäume, Felsen, Glühwürmchen, Portal und Bastion. Tick() bewegt die lebendigen Teile.
    /// </summary>
    public class WorldBuilder
    {
        public Transform root;
        readonly List<(Transform t, float o)> trees = new List<(Transform, float)>();
        readonly List<(Transform t, Vector3 b, float o)> flies = new List<(Transform, Vector3, float)>();
        readonly List<(Transform t, float o)> puffs = new List<(Transform, float)>();
        readonly List<Transform> braziers = new List<Transform>();
        Material portalMat;
        Transform flag, bFire;
        Light bLight;
        uint seed = 7;

        // Menübühne: oben auf der Karte beim Portal (wie im Prototyp)
        public static readonly Vector3 StagePos = GameView.ToWorld(new Vec2(380, 120));

        float Rnd() { seed = (uint)((seed * 16807UL) % 2147483647UL); return seed / 2147483647f; }
        static float Nz(float x, float z) => Mathf.Sin(x * 1.3f + Mathf.Cos(z * .7f)) * .5f + Mathf.Sin(z * 1.1f + x * .4f) * .5f;
        static Vector3 W(Vec2 p, float y = 0) => GameView.ToWorld(p, y);

        public static void SetupRendering(Camera cam)
        {
            var night = Kit.C(0x10151a);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = night;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 80f;
            cam.allowHDR = true;
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = night;
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 30f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Kit.C(0x8fa6c0) * .5f;
            RenderSettings.ambientEquatorColor = Kit.C(0x56606a) * .45f;
            RenderSettings.ambientGroundColor = Kit.C(0x1b2218) * .6f;
            RenderSettings.skybox = null;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 30f;
                urp.msaaSampleCount = 4;
            }

            // Mondlicht: vorhandenes Richtungslicht der Szene benutzen oder eins anlegen
            Light moon = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { moon = l; break; }
            if (moon == null) moon = new GameObject("Mond").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = Kit.C(0xb9c8ff);
            moon.intensity = .85f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = .85f;
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(6, -12, -4).normalized);

            // Nachbearbeitung: Filmlook (ACES), Leuchten, dunkle Ränder
            var vol = new GameObject("Nachbearbeitung").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 50;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(1.4f);
            bloom.intensity.Override(.4f);
            bloom.scatter.Override(.55f);
            var vig = prof.Add<Vignette>(true);
            vig.intensity.Override(.3f);
            vig.smoothness.Override(.45f);
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(-.15f);
            ca.contrast.Override(10f);
            ca.saturation.Override(8f);
            vol.sharedProfile = prof;
        }

        public void Build()
        {
            root = new GameObject("Welt").transform;
            BuildGround();
            BuildPath();
            BuildGrass();
            BuildTreesAndRocks();
            BuildFlies();
            BuildGate();
            BuildBastion();
        }

        // ---------- Boden ----------
        void BuildGround()
        {
            const int TW = 256, TH = 384;
            var tex = new Texture2D(TW, TH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Wiese" };
            Color ca = Kit.C(0x2c3f24), cb = Kit.C(0x3b5230), cc = Kit.C(0x4a4a2e);
            var px = new Color[TW * TH];
            for (int j = 0; j < TH; j++)
                for (int i = 0; i < TW; i++)
                {
                    float x = (i / (TW - 1f) - .5f) * 16f, z = (j / (TH - 1f) - .5f) * 24f;
                    var c = Color.Lerp(ca, cb, (Nz(x, z) + 1) / 2);
                    if (Nz(x * 2.3f, z * 2.1f) > .7f) c = Color.Lerp(c, cc, .5f);
                    float g = (Rnd() - .5f) * .03f;
                    px[j * TW + i] = new Color(c.r + g, c.g + g, c.b + g, 1);
                }
            tex.SetPixels(px);
            tex.Apply(true);

            const int NX = 64, NZ = 96;
            var verts = new Vector3[(NX + 1) * (NZ + 1)];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= NZ; j++)
                for (int i = 0; i <= NX; i++)
                {
                    float x = (i / (float)NX - .5f) * 16f, z = (j / (float)NZ - .5f) * 24f;
                    verts[j * (NX + 1) + i] = new Vector3(x, (Mathf.Sin(x * 1.7f) + Mathf.Cos(z * 1.3f)) * .04f - .06f, z);
                    uvs[j * (NX + 1) + i] = new Vector2(i / (float)NX, j / (float)NZ);
                }
            var tris = new int[NX * NZ * 6];
            int k = 0;
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    int a = j * (NX + 1) + i, b = a + 1, c = a + NX + 1, d = c + 1;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            var mesh = new Mesh { name = "Boden", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            var mat = new Material(Kit.Lit(Color.white, .95f)) { name = "Wiese" };
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            var t = Kit.Part(root, mesh, mat, Vector3.zero, 1f, default, false, "Boden");
            t.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        // ---------- Weg mit Pflastersteinen ----------
        void BuildPath()
        {
            var pm = Kit.Lit(0x4a3c2c, .9f);
            var P = Content.Path;
            var batch = new Kit.Batch();
            var stone = Kit.Box(.09f, .03f, .08f);
            var stoneMats = new Material[6];
            for (int i = 0; i < stoneMats.Length; i++) stoneMats[i] = Kit.Lit(Kit.Hsl(.07f, .1f + i % 3 * .04f, .17f + i / 3 * .06f + i % 2 * .02f), .85f);
            for (int i = 0; i < P.Length - 1; i++)
            {
                Vector3 a = W(P[i]), b = W(P[i + 1]);
                float l = Vector3.Distance(a, b);
                batch.Add(Kit.Box(.62f, .04f, l + .62f), pm, Matrix4x4.TRS((a + b) / 2 + Vector3.up * .0f, Quaternion.LookRotation(b - a), Vector3.one));
                Vector3 u = (b - a) / l, side = new Vector3(-u.z, 0, u.x);
                int n = Mathf.FloorToInt(l * 60);
                for (int s = 0; s < n; s++)
                {
                    float along = Rnd() * l, off = (Rnd() - .5f) * .5f, sc = .7f + Rnd() * .6f;
                    var pos = a + u * along + side * off + Vector3.up * .035f;
                    batch.Add(stone, stoneMats[(int)(Rnd() * stoneMats.Length) % stoneMats.Length], Matrix4x4.TRS(pos, Quaternion.Euler(0, Rnd() * 180, 0), new Vector3(sc, 1, sc)));
                }
            }
            batch.Build(root, "Weg", false);
        }

        bool NearStuff(float x, float z, float pad = .8f)
        {
            var P = Content.Path;
            var q = new Vector2(x, z);
            for (int i = 0; i < P.Length - 1; i++)
            {
                Vector3 A = W(P[i]), B = W(P[i + 1]);
                Vector2 a = new Vector2(A.x, A.z), d = new Vector2(B.x - A.x, B.z - A.z);
                float t = Mathf.Clamp01(Vector2.Dot(q - a, d) / d.sqrMagnitude);
                if ((q - a - d * t).magnitude < pad) return true;
            }
            foreach (var (pos, _) in Content.Plots) { var w = W(pos); if (new Vector2(x - w.x, z - w.z).magnitude < .7f * pad / .8f) return true; }
            var bw = W(Content.Bastion);
            return new Vector2(x - bw.x, z - bw.z).magnitude < 1.4f;
        }

        static bool InStageView(float x, float z, float near, float far, float half) =>
            Mathf.Abs(x - StagePos.x) < half && z > StagePos.z - near && z < StagePos.z + far;

        // ---------- Gras ----------
        void BuildGrass()
        {
            var batch = new Kit.Batch();
            var tuft = Kit.Cone(.025f, .14f, 3);
            var gm = new Material[8];
            for (int i = 0; i < gm.Length; i++) gm[i] = Kit.Lit(Kit.Hsl(.24f + (i % 4) * .02f, .35f, .22f + (i / 4) * .08f + (i % 2) * .02f), .9f);
            int k = 0;
            for (int i = 0; i < 2700 && k < 900; i++)
            {
                float x = (Rnd() - .5f) * 14f, z = (Rnd() - .5f) * 21f;
                if (NearStuff(x, z, .45f) || InStageView(x, z, 1f, 4f, 1.6f)) continue;
                int n = 2 + (int)(Rnd() * 3);
                for (int j = 0; j < n && k < 900; j++, k++)
                {
                    var pos = new Vector3(x + (Rnd() - .5f) * .1f, .0f, z + (Rnd() - .5f) * .1f);
                    var rot = Kit.Rot((Rnd() - .5f) * .5f, 0, (Rnd() - .5f) * .5f);
                    batch.Add(tuft, gm[(int)(Rnd() * gm.Length) % gm.Length], Matrix4x4.TRS(pos, rot, Vector3.one * (.7f + Rnd() * .8f)));
                }
            }
            batch.Build(root, "Gras", false);
        }

        // ---------- Bäume und Felsen ----------
        void BuildTreesAndRocks()
        {
            var trunk = Kit.Lit(0x4a3524);
            for (int i = 0; i < 90; i++)
            {
                float x = (Rnd() - .5f) * 13f, z = (Rnd() - .5f) * 20f;
                if (NearStuff(x, z) || InStageView(x, z, .9f, 3.6f, 1.4f)) continue;
                if (Rnd() < .65f)
                {
                    float h = .6f + Rnd() * .7f;
                    float hue = .32f + Mathf.Round(Rnd() * 3) * .02f, lig = .2f + Mathf.Round(Rnd() * 4) * .02f;
                    var tg = Kit.Group(root, "Baum", new Vector3(x, 0, z));
                    Kit.Part(tg, Kit.Cyl(.04f, .06f, .25f, 6), trunk, new Vector3(0, .12f, 0));
                    for (int j = 0; j < 3; j++)
                        Kit.Part(tg, Kit.Cone(.3f - j * .07f, h * .55f, 7), Kit.Lit(Kit.Hsl(hue, .32f, lig + j * .03f)), new Vector3(0, .22f + h * .28f + j * h * .24f, 0));
                    trees.Add((tg, Rnd() * 6));
                }
                else
                {
                    var rm = Kit.Lit(Kit.Hsl(.6f, .06f, .3f + Mathf.Round(Rnd() * 4) * .025f));
                    Kit.Part(root, Kit.Dodeca(), rm, new Vector3(x, .08f, z), .08f + Rnd() * .12f, Quaternion.Euler(Rnd() * 180, Rnd() * 180, 0), true, "Fels");
                }
            }
        }

        // ---------- Glühwürmchen ----------
        void BuildFlies()
        {
            var m = Kit.Glow(0xffd27a, 2.5f);
            var mesh = Kit.Sphere(6, 4);
            for (int i = 0; i < 70; i++)
            {
                var b = new Vector3((Rnd() - .5f) * 13f, .3f + Rnd() * .9f, (Rnd() - .5f) * 20f);
                var t = Kit.Part(root, mesh, m, b, .022f, default, false, "Glühwürmchen");
                flies.Add((t, b, Rnd() * 6));
            }
        }

        // ---------- Portal, aus dem die Gegner kommen ----------
        void BuildGate()
        {
            var g = Kit.Group(root, "Portal", W(new Vec2(80, -10)));
            Kit.Part(g, Kit.Torus(.5f, .1f, 8, 24, Mathf.PI), Kit.Lit(0x3b4049), Vector3.zero);
            for (int sd = -1; sd <= 1; sd += 2) Kit.Part(g, Kit.Box(.18f, .25f, .22f), Kit.Lit(0x353a42), new Vector3(sd * .5f, .12f, 0));
            portalMat = Kit.Own(Kit.Clear(0x8a6bd6, .35f, true, 1.6f));
            Kit.Part(g, Kit.DiscUpright(.42f, 32, 0, Mathf.PI), portalMat, Vector3.zero, 1f, default, false, "Schimmer");
            Kit.PointLight(g, Kit.C(0x9b6bff), 1f, 3.2f, new Vector3(0, .5f, -.3f));
            var fogM = Kit.ClearLit(Kit.C(0xaab4c6), .12f);
            for (int i = 0; i < 14; i++)
            {
                var t = Kit.Part(root, Kit.Sphere(10, 8), fogM, W(new Vec2(80, 0)) + new Vector3((Rnd() - .5f) * 2.4f, .4f, (Rnd() - .5f) * 1.6f), .35f + Rnd() * .4f, default, false, "Nebel");
                puffs.Add((t, Rnd() * 6));
            }
        }

        // ---------- Bastion ----------
        void BuildBastion()
        {
            var b = Kit.Group(root, "Bastion", W(Content.Bastion));
            Kit.Part(b, Kit.Cyl(.55f, .65f, .5f, 6), Kit.Lit(0x50555f), new Vector3(0, .25f, 0));
            Kit.Part(b, Kit.Cyl(.3f, .35f, .85f, 6), Kit.Lit(0x5b616c), new Vector3(0, .9f, 0));
            Kit.Part(b, Kit.Cone(.42f, .45f, 6), Kit.Lit(0x2c3e66), new Vector3(0, 1.55f, 0));
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2;
                Kit.Part(b, Kit.Box(.16f, .14f, .12f), Kit.Lit(0x5b616c), new Vector3(Mathf.Cos(a) * .5f, .57f, Mathf.Sin(a) * .5f), 1f, Kit.Rot(0, -a, 0));
            }
            Kit.Part(b, Kit.Cyl(.015f, .015f, .7f, 6), Kit.Lit(0x3a2a1c), new Vector3(0, 2f, 0));
            flag = Kit.Group(b, "Fahne", new Vector3(0, 2.2f, 0));
            Kit.Part(flag, Kit.Quad(.32f, .2f, true), Kit.Lit(0xff8a3d, .8f, 0, 0x5a2008, true), Vector3.zero, 1f, default, true, "Tuch");
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var bz = new Vector3(sd * .75f, 0, -.45f); // vorne, zur Kamera
                Kit.Part(b, Kit.Cyl(.08f, .05f, .12f, 8), Kit.Lit(0x2a2a2e, .5f, .5f), bz + new Vector3(0, .35f, 0));
                Kit.Part(b, Kit.Cyl(.02f, .02f, .3f, 6), Kit.Lit(0x2a2a2e), bz + new Vector3(0, .15f, 0));
                braziers.Add(Kit.Part(b, Kit.Cone(.06f, .16f, 6), Kit.Glow(0xffa04a, 2.5f), bz + new Vector3(0, .48f, 0), 1f, default, false, "Glut"));
                Kit.PointLight(b, Kit.C(0xffa04a), .35f, 1.5f, bz + new Vector3(0, .6f, 0));
            }
            bFire = Kit.Part(b, Kit.Sphere(12, 10), Kit.Glow(0xffb36b, 3f), new Vector3(0, 1.1f, 0), .14f, default, false, "Feuer");
            bLight = Kit.PointLight(b, Kit.C(0xff8a3d), 1.4f, 4f, new Vector3(0, 1.2f, 0));
        }

        public void Tick(float t)
        {
            bFire.localScale = Vector3.one * .14f * (1 + Mathf.Sin(t * 6) * .12f);
            bLight.intensity = 1.4f + Mathf.Sin(t * 7) * .25f;
            foreach (var (tr, o) in puffs) { var p = tr.localPosition; p.y = .4f + Mathf.Sin(t * .8f + o) * .15f; tr.localPosition = p; }
            foreach (var (tr, o) in trees) tr.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.2f + o) * 1.4f);
            foreach (var (tr, b, o) in flies)
            {
                tr.localPosition = b + new Vector3(Mathf.Sin(t * .5f + o) * .3f, Mathf.Sin(t * 1.3f + o * 2) * .15f, Mathf.Cos(t * .4f + o) * .3f);
                tr.localScale = Vector3.one * (.016f + .01f * (.5f + .5f * Mathf.Sin(t * 3 + o * 4)));
            }
            var pc = Kit.C(0x8a6bd6) * 1.6f;
            pc.a = .25f + .15f * Mathf.Sin(t * 2.5f);
            portalMat.SetColor("_BaseColor", pc);
            flag.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 3f) * 12f, Mathf.Sin(t * 5f) * 3f);
            for (int i = 0; i < braziers.Count; i++) braziers[i].localScale = new Vector3(1, 1 + Mathf.Sin(t * 11 + i * 5) * .2f, 1);
        }
    }
}
