using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Darstellung eines Gegners mit allen beweglichen Teilen (Beine, Flügel, Kiefer …).</summary>
    public class EnemyView
    {
        public Transform root, model, hpBar, hpFill, bossRing, shield, rootRing, mark;
        public float r, h, w;
        public bool floats;
        public Color color;
        public readonly List<(Transform t, float side, bool axisY)> legs = new List<(Transform, float, bool)>();
        public readonly List<(Transform t, float side)> arms = new List<(Transform, float)>();
        public readonly List<(Transform t, float side)> wings = new List<(Transform, float)>();
        public readonly List<Transform> spins = new List<Transform>(), jaws = new List<Transform>(), orbs = new List<Transform>(), heads = new List<Transform>();
        public Vector3 lastPos;
        public bool placed;
    }

    /// <summary>Baut Gegner und Nebelfürsten wie im Browser-Prototyp.</summary>
    public static class EnemyModel
    {
        const float S3 = 1f / 80f;
        static Mesh Sph => Kit.Sphere(16, 12);
        static Mesh BoxU => Kit.Box();
        static Mesh CylU => Kit.Cyl(1, 1, 1, 10);
        static Mesh ConeU => Kit.Cone(1, 1, 8);
        static Mesh Dod => Kit.Dodeca();
        static Mesh Oct => Kit.Octa();

        public static EnemyView Build(Enemy e, Transform parent)
        {
            var v = new EnemyView();
            v.root = Kit.Group(parent, e.boss > 0 ? "Boss " + e.name : "Gegner " + e.type.id);
            v.model = Kit.Group(v.root, "Modell");
            float r = e.r * S3 * 1.1f;
            if (e.boss > 0) Boss(e, r, v); else Minion(e, r, v);

            if (e.elite && e.boss == 0)
                Kit.Part(v.model, Kit.Torus(1, .12f, 6, 20), Kit.Glow(0xf2c14e, 1.6f), new Vector3(0, v.h + .08f, 0), v.r * .5f, Kit.Rot(Mathf.PI / 2, 0, 0), false, "Krone");

            // Lebensbalken (dreht sich zur Kamera)
            v.hpBar = Kit.Group(v.root, "Leben", new Vector3(0, v.h + (e.boss > 0 ? .25f : .14f), 0));
            v.w = e.boss > 0 ? .9f : .36f;
            Kit.Part(v.hpBar, Kit.Quad(), Kit.Clear(0x0b0d10, .7f), Vector3.zero, new Vector3(v.w + .03f, .07f, 1), default, false, "Hintergrund");
            v.hpFill = Kit.Part(v.hpBar, Kit.Quad(1, 1, true), Kit.Glow(e.boss > 0 ? 0xd64f7a : 0xff6a4a, 1.1f), new Vector3(-v.w / 2, 0, -.002f), new Vector3(v.w, .045f, 1), default, false, "Füllung");
            v.hpBar.gameObject.SetActive(false);
            return v;
        }

        static void Eyes(EnemyView v, float y, float z, float sp, float sz, int col)
        {
            for (int sd = -1; sd <= 1; sd += 2) Kit.Part(v.model, Kit.Sphere(6, 6), Kit.Glow(col, 2.4f), new Vector3(sd * sp, y, z), sz, default, false, "Auge");
        }

        static void LegPair(EnemyView v, float x, float y, float len, float rad, Material mat, float z = 0, float n = 1)
        {
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var p = Kit.Group(v.model, "Bein", new Vector3(sd * x, y, z));
                Kit.Part(p, Kit.CylDown(1, .8f, 1, 6), mat, Vector3.zero, new Vector3(rad, len, rad));
                v.legs.Add((p, sd * n, false));
            }
        }

        static Transform Add(EnemyView v, Mesh m, Material mat, float x, float y, float z, float sx, float sy = -1, float sz = -1, Quaternion rot = default) =>
            Kit.Part(v.model, m, mat, new Vector3(x, y, z), new Vector3(sx, sy < 0 ? sx : sy, sz < 0 ? sx : sz), rot);

        // ---------- normale Gegner ----------
        static void Minion(Enemy e, float r, EnemyView v)
        {
            var C = Kit.Hex(e.type.color);
            var body = Kit.Lit(C, .6f);
            var dark = Kit.Lit(new Color(C.r * .6f, C.g * .6f, C.b * .6f, 1), .8f);
            v.color = C; v.r = r; v.h = r * 2;
            switch (e.type.id)
            {
                case "flitzer":
                    Add(v, Kit.Sphere(10, 8), body, 0, r * 1.1f, 0, r * .7f, r * .6f, r * 1.3f);
                    Add(v, Kit.Cone(1, 2, 6), body, 0, r * 1.3f, r * 1.4f, r * .45f, r * .6f, r * .45f, Kit.Rot(Mathf.PI / 2, 0, 0));
                    for (int sd = -1; sd <= 1; sd += 2) Add(v, Kit.Cone(1, 2, 4), dark, sd * r * .25f, r * 1.75f, r * 1.05f, r * .15f);
                    Add(v, Kit.Cone(1, 3, 5), dark, 0, r * 1.3f, -r * 1.4f, r * .15f, -1, -1, Kit.Rot(-Mathf.PI / 2.5f, 0, 0));
                    LegPair(v, r * .35f, r * .8f, r * .8f, r * .1f, dark, r * .6f);
                    LegPair(v, r * .35f, r * .8f, r * .8f, r * .1f, dark, -r * .6f, -1);
                    Eyes(v, r * 1.4f, r * 1.7f, r * .16f, r * .08f, 0xc9b6ff);
                    v.h = r * 1.9f;
                    break;
                case "brocken":
                    Add(v, Dod, body, 0, r * 1.2f, 0, r * 1.1f, r, r);
                    foreach (var (x, y, z, s2) in new[] { (.9f, 1.6f, 0f, .45f), (-.9f, 1.6f, 0f, .45f), (0f, 2.1f, .2f, .4f) })
                        Add(v, Dod, dark, x * r, y * r, z * r, r * s2);
                    Add(v, BoxU, Kit.Glow(0x9fe06a, 2f), r * .2f, r * 1.2f, r * .95f, r * .08f, r * .9f, r * .05f, Kit.Rot(0, 0, .4f));
                    LegPair(v, r * .5f, r * .5f, r * .5f, r * .25f, dark);
                    Eyes(v, r * 1.55f, r * .92f, r * .3f, r * .11f, 0xb8ff7a);
                    v.h = r * 2.5f;
                    break;
                case "flieger":
                    Add(v, Kit.Sphere(10, 8), body, 0, 0, 0, r * .7f, r * .6f, r * 1.2f);
                    Add(v, Kit.Cone(1, 2.5f, 5), Kit.Lit(0xe0a03a, .6f), 0, 0, r * 1.35f, r * .2f, -1, -1, Kit.Rot(Mathf.PI / 2, 0, 0));
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        var wg = Kit.Group(v.model, "Flügel", new Vector3(sd * r * .4f, r * .1f, 0));
                        Kit.Part(wg, Kit.Shifted(Kit.Box(2.4f, .06f, 1.1f), new Vector3(1.2f, 0, 0)), dark, Vector3.zero, new Vector3(r * sd, r, r));
                        v.wings.Add((wg, sd));
                    }
                    Add(v, Kit.Box(1, .1f, 1.2f), dark, 0, 0, -r * 1.3f, r * .7f);
                    Eyes(v, r * .25f, r * .95f, r * .25f, r * .09f, 0xff9a3a);
                    v.h = r * 1.2f;
                    break;
                case "geist":
                    {
                        var gm = Kit.ClearLit(C, .7f, Kit.C(0x3a4a7a));
                        Add(v, Kit.ConeUp(1, 2.6f, 10, true), gm, 0, r * 2.6f, 0, r, -1, -1, Kit.Rot(Mathf.PI, 0, 0));
                        Add(v, Kit.Sphere(12, 10), Kit.ClearLit(C, .8f, Kit.C(0x3a4a7a)), 0, r * 2.4f, 0, r * .75f);
                        Eyes(v, r * 2.45f, r * .6f, r * .25f, r * .12f, 0x9fe4ff);
                        v.h = r * 3.1f; v.floats = true;
                    }
                    break;
                case "heiler":
                    Add(v, Kit.ConeUp(1, 2.2f, 8), body, 0, 0, 0, r * .9f, r, r * .9f);
                    Add(v, Kit.Sphere(10, 8), dark, 0, r * 2.3f, 0, r * .45f);
                    v.spins.Add(Add(v, Oct, Kit.Lit(Kit.C(0xb8ffc0), .5f, 0, Kit.C(0x2a8a3a) * 1.5f), 0, r * 3.1f, 0, r * .3f));
                    Kit.Part(v.model, Kit.RingFlat(75 * S3 - .03f, 75 * S3, 40), Kit.Clear(0x7fd08a, .3f), new Vector3(0, .03f, 0), 1f, default, false, "Heilkreis");
                    Eyes(v, r * 2.3f, r * .4f, r * .16f, r * .07f, 0xb8ffc0);
                    v.h = r * 3.3f;
                    break;
                case "spalter":
                    foreach (var (x, s2) in new[] { (-.35f, .75f), (.35f, .7f) }) Add(v, Kit.Sphere(12, 10), body, x * r, r * .95f, 0, r * s2);
                    Add(v, BoxU, Kit.Glow(0xff8a5a, 2f), 0, r * .95f, 0, r * .05f, r * 1.2f, r * 1.2f);
                    LegPair(v, r * .45f, r * .4f, r * .4f, r * .12f, dark);
                    Eyes(v, r * 1.25f, r * .68f, r * .35f, r * .1f, 0xffd0a0);
                    v.h = r * 1.9f;
                    break;
                default: // schlurfer, schild
                    Add(v, Kit.CylUp(.75f, .9f, 1.6f, 8), body, 0, r * .6f, 0, r, -1, -1, Kit.Rot(.25f, 0, 0));
                    Add(v, Kit.Sphere(10, 8), body, 0, r * 2.1f, r * .45f, r * .55f);
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        var a = Add(v, Kit.CylDown(.18f, .12f, 1.3f, 5), dark, sd * r * .85f, r * 1.9f, r * .2f, r, -1, -1, Kit.Rot(-.5f, 0, 0));
                        v.arms.Add((a, sd));
                    }
                    LegPair(v, r * .35f, r * .65f, r * .65f, r * .16f, dark);
                    Eyes(v, r * 2.15f, r * .95f, r * .2f, r * .09f, 0xffe08a);
                    v.h = r * 2.7f;
                    if (e.type.id == "schild")
                    {
                        Add(v, Kit.Cyl(1, 1, .08f, 8), Kit.Lit(0xcfe0f5, .3f, .7f), 0, r * 1.3f, r * 1.05f, r * .85f, 1, r * 1.05f, Kit.Rot(Mathf.PI / 2, 0, 0));
                        Add(v, Kit.Sphere(10, 8, 0, Mathf.PI * 2, 0, Mathf.PI / 2), Kit.Lit(0x9fb0c4, .3f, .7f), 0, r * 2.15f, r * .45f, r * .62f);
                    }
                    break;
            }
        }

        // ---------- Nebelfürsten ----------
        static Material S(int c, float rough = .5f, float metal = 0, int em = 0) => Kit.Lit(c, rough, metal, em);

        static void Boss(Enemy e, float r, EnemyView v)
        {
            int k = (e.boss - 1) % 10 + 1;
            float h = r * 3; r *= 1.15f;
            int light = 0xd64f7a;
            switch (k)
            {
                case 1:
                    {
                        Material robe = S(0x6b6f78), dark = S(0x3a3d44);
                        Add(v, ConeU, robe, 0, r * 1.2f, 0, r * 1.1f, r * 2.4f, r * 1.1f);
                        Add(v, Sph, S(0xbfb6a6), 0, r * 2.65f, r * .1f, r * .42f);
                        for (int sd = -1; sd <= 1; sd += 2) Add(v, Kit.Torus(1, .18f, 6, 12, Mathf.PI * 1.1f), dark, sd * r * .35f, r * 2.95f, 0, r * .3f, -1, -1, Kit.Rot(0, Mathf.PI / 2, sd * .6f));
                        Add(v, CylU, S(0x5a3a22), r * .9f, r * 1.6f, r * .2f, r * .05f, r * 3.2f, r * .05f);
                        Add(v, Kit.Torus(1, .12f, 6, 12, Mathf.PI), S(0x5a3a22), r * .72f, r * 3.2f, r * .2f, r * .2f, -1, -1, Kit.Rot(0, 0, Mathf.PI / 2));
                        Eyes(v, r * 2.7f, r * .5f, r * .15f, r * .07f, 0xff5a5a);
                        h = r * 3.4f; light = 0xff6a6a;
                    }
                    break;
                case 2:
                    {
                        var st = S(0x4a4440, .9f); var em = Kit.Glow(0xff7a2a, 2.2f);
                        Add(v, BoxU, st, 0, r * 1.5f, 0, r * 2, r * 1.6f, r * 1.3f);
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            Add(v, Dod, st, sd * r * 1.25f, r * 2.2f, 0, r * .65f);
                            Add(v, CylU, st, sd * r * 1.3f, r * 1.1f, 0, r * .3f, r * 1.4f, r * .3f);
                            Add(v, CylU, st, sd * r * .55f, r * .4f, 0, r * .35f, r * .8f, r * .35f);
                        }
                        Add(v, BoxU, st, 0, r * 2.6f, r * .2f, r * .7f, r * .55f, r * .6f);
                        foreach (var (x, y) in new[] { (-.4f, 1.6f), (.3f, 1.2f), (.5f, 1.9f) }) Add(v, BoxU, em, x * r, y * r, r * .66f, r * .08f, r * .5f, r * .02f, Kit.Rot(0, 0, x));
                        Eyes(v, r * 2.65f, r * .52f, r * .18f, r * .08f, 0xffa040);
                        h = r * 3; light = 0xff7a2a;
                    }
                    break;
                case 3:
                    {
                        Material ch = S(0x5a4a6a), pale = S(0xd8d0e8);
                        Add(v, Sph, ch, 0, r * 1.1f, -r * .7f, r, r * .85f, r * 1.2f);
                        Add(v, Sph, ch, 0, r * 1.0f, r * .5f, r * .6f);
                        for (int i = 0; i < 4; i++)
                            for (int sd = -1; sd <= 1; sd += 2)
                            {
                                var lg = Kit.Group(v.model, "Bein", new Vector3(sd * r * .35f, r * 1.05f, r * (.55f - i * .4f)));
                                float spr = (i - 1.5f) * .35f;
                                var knee = new Vector3(sd * r * .9f, r * .55f, spr * r);
                                Limb(lg, Vector3.zero, knee, r * .07f, pale);
                                Limb(lg, knee, new Vector3(sd * r * 1.5f, -r, spr * r * 1.6f), r * .055f, pale);
                                v.legs.Add((lg, (i % 2 == 1 ? 1 : -1) * sd, true));
                            }
                        for (int i = 0; i < 6; i++) Add(v, Sph, Kit.Glow(0xc9a7ff, 2.4f), (i % 3 - 1) * r * .16f, r * (1.15f + (i / 3) * .14f), r * 1.05f, r * .06f);
                        h = r * 2.1f; light = 0xb070ff;
                    }
                    break;
                case 4:
                    {
                        Material hide = S(0x2a3448), arm = S(0x8a9ab0, .3f, .6f);
                        Add(v, Sph, hide, 0, r * 1.3f, 0, r * .75f, r * .65f, r * 1.4f);
                        Add(v, Sph, hide, 0, r * 1.6f, r * 1.3f, r * .4f, r * .4f, r * .55f);
                        foreach (var z in new[] { .8f, -.8f }) LegPair(v, r * .45f, r, r, r * .12f, hide, z * r, z > 0 ? 1 : -1);
                        Add(v, CylU, arm, 0, r * 2.3f, 0, r * .3f, r * .9f, r * .3f);
                        Add(v, Sph, arm, 0, r * 2.95f, 0, r * .28f);
                        Add(v, CylU, S(0xf2d24a, .5f, 0, 0x8a6a00), r * .45f, r * 2.5f, r * .9f, r * .04f, r * 2.4f, r * .04f, Kit.Rot(Mathf.PI / 2.3f, 0, 0));
                        for (int i = 0; i < 3; i++) Add(v, ConeU, Kit.Glow(0xfff27a, 2f), 0, r * 1.9f, -r * (.6f + i * .3f), r * .08f, r * .4f, r * .08f, Kit.Rot(-1.2f, 0, 0));
                        Eyes(v, r * 1.7f, r * 1.8f, r * .15f, r * .07f, 0xfff27a);
                        h = r * 3.3f; light = 0xfff27a;
                    }
                    break;
                case 5:
                    {
                        Material bone = S(0xe6dfcc), robe = S(0x24301f), gold = S(0xc9a04a, .3f, .8f);
                        Add(v, ConeU, robe, 0, r * 1.1f, 0, r, r * 2.2f, r);
                        Add(v, CylU, bone, 0, r * 2.2f, 0, r * .25f, r * .5f, r * .25f);
                        Add(v, Sph, bone, 0, r * 2.75f, 0, r * .45f);
                        Add(v, CylU, gold, 0, r * 3.15f, 0, r * .4f, r * .18f, r * .4f);
                        for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI * 2; Add(v, ConeU, gold, Mathf.Cos(a) * r * .36f, r * 3.35f, Mathf.Sin(a) * r * .36f, r * .07f, r * .28f, r * .07f); }
                        for (int sd = -1; sd <= 1; sd += 2) Add(v, CylU, bone, sd * r * .75f, r * 1.8f, 0, r * .07f, r * 1.2f, r * .07f, Kit.Rot(0, 0, sd * .5f));
                        Eyes(v, r * 2.8f, r * .38f, r * .16f, r * .09f, 0x7aff6a);
                        h = r * 3.6f; light = 0x7aff6a;
                    }
                    break;
                case 6:
                    {
                        Material ice = S(0xbfe6ff, .2f, .2f, 0x1a3a5a), fur = S(0x8fb0c8);
                        Add(v, Sph, fur, 0, r * 1.2f, 0, r * 1.1f, r * .85f, r * 1.4f);
                        v.jaws.Add(Add(v, BoxU, S(0x5a7a90), 0, r * .95f, r * 1.4f, r * .9f, r * .25f, r * .7f));
                        Add(v, BoxU, fur, 0, r * 1.45f, r * 1.35f, r * .95f, r * .45f, r * .75f);
                        for (int i = 0; i < 5; i++) Add(v, ConeU, ice, (i % 2 == 1 ? .3f : -.3f) * r, r * 2f, r * (.6f - i * .35f), r * .2f, r * .7f, r * .2f);
                        foreach (var z in new[] { .7f, -.7f }) LegPair(v, r * .6f, r * .7f, r * .7f, r * .22f, fur, z * r, z > 0 ? 1 : -1);
                        for (int i = 0; i < 4; i++) Add(v, ConeU, S(0xffffff), (i - 1.5f) * r * .2f, r * 1.15f, r * 1.75f, r * .06f, r * .2f, r * .06f, Kit.Rot(Mathf.PI, 0, 0));
                        Eyes(v, r * 1.6f, r * 1.9f, r * .3f, r * .09f, 0x9fe4ff);
                        h = r * 2.6f; light = 0x9fe4ff;
                    }
                    break;
                case 7:
                    {
                        var sk = S(0x8a5a3a);
                        Add(v, Sph, sk, 0, r * 1.3f, 0, r * 1.25f, r * 1.15f, r * 1.2f);
                        Add(v, Sph, Kit.Glow(0xff7a2a, 2f), 0, r * 1.15f, r * .9f, r * .75f, r * .45f, r * .4f);
                        v.jaws.Add(Add(v, Sph, sk, 0, r * 1.6f, r * .6f, r * .95f, r * .45f, r * .7f));
                        for (int i = 0; i < 6; i++) Add(v, ConeU, S(0xf2e6c8), (i - 2.5f) * r * .22f, r * 1.45f, r * 1.15f, r * .06f, r * .2f, r * .06f, Kit.Rot(Mathf.PI, 0, 0));
                        LegPair(v, r * .6f, r * .4f, r * .4f, r * .2f, sk);
                        Eyes(v, r * 2.2f, r * .9f, r * .35f, r * .13f, 0xffd040);
                        h = r * 2.6f; light = 0xff9a3a;
                    }
                    break;
                case 8:
                    {
                        Material mir = S(0xcfe0f2, .15f, .35f, 0x2a3a5a), trim = S(0x6a7aa0, .3f, .8f);
                        Add(v, Oct, mir, 0, r * 1.8f, 0, r * .85f, r * 1.2f, r * .6f);
                        Add(v, Oct, mir, 0, r * 3f, 0, r * .38f, r * .45f, r * .38f);
                        Add(v, BoxU, Kit.Glow(0x9fe4ff, 2.2f), 0, r * 3f, r * .3f, r * .4f, r * .06f, r * .05f);
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            Add(v, BoxU, mir, sd * r * 1.05f, r * 1.8f, r * .3f, r * .1f, r * 1.2f, r * .9f, Kit.Rot(0, sd * .4f, 0));
                            Add(v, Oct, trim, sd * r * .8f, r * 2.5f, 0, r * .3f);
                        }
                        LegPair(v, r * .3f, r * .9f, r * .9f, r * .14f, trim);
                        h = r * 3.4f; light = 0x9fe4ff;
                    }
                    break;
                case 9:
                    {
                        Material sc = S(0x3a6a5a, .4f), bel = S(0x8ab07a);
                        Add(v, Sph, sc, 0, r * 1.1f, -r * .2f, r * 1.15f, r * .9f, r * 1.3f);
                        Add(v, Sph, bel, 0, r * .9f, r * .5f, r * .8f, r * .6f, r * .6f);
                        for (int i = 0; i < 3; i++)
                        {
                            var nk = Kit.Group(v.model, "Kopf" + i, new Vector3((i - 1) * r * .55f, r * 1.5f, r * .6f));
                            nk.localRotation = Kit.Rot(0, 0, (i - 1) * -.35f);
                            Kit.Part(nk, CylU, sc, new Vector3(0, r * .6f, 0), new Vector3(r * .18f, r * 1.3f, r * .18f));
                            Kit.Part(nk, Sph, sc, new Vector3(0, r * 1.3f, r * .2f), new Vector3(r * .3f, r * .26f, r * .45f));
                            for (int sd = -1; sd <= 1; sd += 2) Kit.Part(nk, Kit.Sphere(6, 6), Kit.Glow(0xff4a4a, 2.4f), new Vector3(sd * r * .15f, r * 1.38f, r * .5f), .05f, default, false);
                            v.heads.Add(nk);
                        }
                        foreach (var z in new[] { .6f, -.7f }) LegPair(v, r * .7f, r * .6f, r * .6f, r * .22f, sc, z * r, z > 0 ? 1 : -1);
                        Add(v, ConeU, sc, 0, r * .8f, -r * 1.6f, r * .3f, r * 1.2f, r * .3f, Kit.Rot(-Mathf.PI / 2, 0, 0));
                        h = r * 3f; light = 0x7aff9a;
                    }
                    break;
                default:
                    {
                        Material robe = S(0x1a1424), horn = S(0x2a2030);
                        Add(v, ConeU, robe, 0, r * 1.6f, 0, r * 1.2f, r * 3.2f, r * 1.2f);
                        Add(v, Sph, S(0xd8cfe8), 0, r * 3.4f, 0, r * .42f);
                        for (int i = 0; i < 5; i++) { float a = (i - 2) * .35f; Add(v, ConeU, horn, Mathf.Sin(a) * r * .4f, r * 3.95f, 0, r * .07f, r * .6f, r * .07f, Kit.Rot(0, 0, -a * 1.3f)); }
                        var wm = Kit.ClearLit(Kit.C(0x6a5a8a), .55f, Kit.C(0x2a1a4a));
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            var wg = Kit.Group(v.model, "Flügel", new Vector3(sd * r * .3f, r * 2.6f, -r * .3f));
                            Kit.Part(wg, Kit.Quad(1, 1, true), wm, Vector3.zero, new Vector3(r * 2.4f * sd, r * 1.8f, 1), default, false);
                            v.wings.Add((wg, sd));
                        }
                        for (int i = 0; i < 3; i++) v.orbs.Add(Add(v, Sph, Kit.Glow(0xc9a7ff, 2.6f), 0, r * 2.4f, 0, r * .16f));
                        Eyes(v, r * 3.45f, r * .36f, r * .15f, r * .08f, 0xff4a8a);
                        h = r * 4.3f; light = 0xc070ff;
                    }
                    break;
            }
            v.r = r; v.h = h; v.color = Kit.C(light);
            Kit.PointLight(v.model, Kit.C(light), 2.2f, 3.5f, new Vector3(0, h * .6f, 0));
            v.bossRing = Kit.Part(v.model, Kit.RingFlat(.9f, 1, 40), Kit.Clear(light, .45f, false, 1.4f), new Vector3(0, .04f, 0), r * 1.6f, default, false, "Bossring");
            if (e.tricks.Contains(2)) v.shield = Kit.Part(v.model, Sph, Kit.Clear(0x9fc6ff, .22f), new Vector3(0, h * .5f, 0), h * .6f, default, false, "Schild");
        }

        static void Limb(Transform par, Vector3 a, Vector3 b, float rad, Material mat)
        {
            var d = b - a;
            Kit.Part(par, CylU, mat, (a + b) * .5f, new Vector3(rad, d.magnitude, rad), Quaternion.FromToRotation(Vector3.up, d.normalized));
        }

        // ---------- Bewegung ----------
        public static void Animate(EnemyView v, Enemy e, Vector3 pos, float t, Quaternion camRot)
        {
            float ph = t * 9 + e.d * .05f;
            float y = e.fly ? .9f + Mathf.Sin(ph * .6f) * .06f : v.floats ? .08f + Mathf.Sin(ph * .4f) * .06f : Mathf.Abs(Mathf.Sin(ph)) * .035f;
            var p = new Vector3(pos.x, y, pos.z);
            var flat = new Vector3(p.x - v.lastPos.x, 0, p.z - v.lastPos.z);
            if (v.placed && flat.sqrMagnitude > 1e-7f) v.root.rotation = Quaternion.Slerp(v.root.rotation, Quaternion.LookRotation(flat), .25f);
            v.root.position = p;
            v.lastPos = p; v.placed = true;

            float mv = e.root > 0 ? 0 : 1;
            foreach (var (lt, side, axisY) in v.legs)
            {
                float a = Mathf.Sin(ph) * .6f * side * mv;
                lt.localRotation = axisY ? Quaternion.Euler(0, a * .5f * Mathf.Rad2Deg, 0) : Quaternion.Euler(a * Mathf.Rad2Deg, 0, 0);
            }
            foreach (var (at, side) in v.arms) at.localRotation = Quaternion.Euler((-.5f + Mathf.Sin(ph + side) * .3f * mv) * Mathf.Rad2Deg, 0, 0);
            foreach (var (wt, side) in v.wings) wt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 14 + e.d) * .6f * side * Mathf.Rad2Deg);
            foreach (var s in v.spins) s.localRotation = Quaternion.Euler(0, t * 2 * Mathf.Rad2Deg, 0);
            foreach (var j in v.jaws) j.localRotation = Quaternion.Euler(Mathf.Sin(t * 5) * .15f * Mathf.Rad2Deg, 0, 0);
            if (v.bossRing) { float s = v.r * 1.6f * (1 + .08f * Mathf.Sin(t * 4)); v.bossRing.localScale = new Vector3(s, 1, s); }
            for (int i = 0; i < v.orbs.Count; i++)
                v.orbs[i].localPosition = new Vector3(Mathf.Cos(t * 1.5f + i * 2.1f) * v.r * 1.3f, v.h * .55f + Mathf.Sin(t * 2 + i) * .1f, Mathf.Sin(t * 1.5f + i * 2.1f) * v.r * 1.3f);
            if (e.tricks.Contains(9)) for (int i = 0; i < v.heads.Count; i++) v.heads[i].gameObject.SetActive(i < e.heads);
            if (v.shield) v.shield.gameObject.SetActive(e.hp > e.max * .8f);
            v.root.localScale = Vector3.one * (e.twin ? .8f : 1f);

            bool dmg = e.hp < e.max - .5f;
            v.hpBar.gameObject.SetActive(dmg);
            if (dmg)
            {
                v.hpBar.rotation = camRot;
                v.hpFill.localScale = new Vector3(v.w * Mathf.Clamp01(e.hp / e.max), .045f, 1);
            }

            if (e.root > 0 && v.rootRing == null)
                v.rootRing = Kit.Part(v.root, Kit.Torus(1, .025f, 6, 24), Kit.Glow(0xa77bff, 1.8f), new Vector3(0, .08f, 0), v.r * 1.3f, Kit.Rot(Mathf.PI / 2, 0, 0), false, "Wurzeln");
            if (v.rootRing) v.rootRing.gameObject.SetActive(e.root > 0);
            if (e.marked > 0 && v.mark == null)
                v.mark = Kit.Part(v.root, Kit.Cone(.08f, .16f, 4), Kit.Glow(0xff4a6a, 2f), new Vector3(0, v.h + .35f, 0), 1f, Kit.Rot(Mathf.PI, 0, 0), false, "Todesmal");
            if (v.mark) { v.mark.gameObject.SetActive(e.marked > 0); v.mark.localRotation = Quaternion.Euler(180, t * 170, 0); }
        }
    }
}
