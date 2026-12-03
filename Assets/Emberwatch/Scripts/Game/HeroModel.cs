using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Helden aus einfachen Formen, Maße und Farben wie im Browser-Prototyp. Höhe etwa 0,85 m, Füße auf y = 0, Blick nach +Z.</summary>
    public static class HeroModel
    {
        public struct Look { public int body, cape, hair; public string weapon; public bool female; }

        /// <summary>Aussehen eines Helden, mit Skin-Farben, wenn einer angelegt ist.</summary>
        public static Look For(string id, string skin)
        {
            var L = For(id);
            var k = Sim.Cosmetics.Skin(skin);
            if (k != null && k.hero == id) { L.body = k.body; L.cape = k.cape; L.hair = k.hair; }
            return L;
        }

        public static Look For(string id) => id switch
        {
            "waldlaeufer" => new Look { body = 0x4b5d3a, cape = 0x2f3d26, hair = 0x2b1d14, weapon = "bow" },
            "frostweberin" => new Look { body = 0xcfe3f0, cape = 0x5aa9e6, hair = 0xf2f6fa, weapon = "staff", female = true },
            "brann" => new Look { body = 0x6b4a36, cape = 0x8a8f96, hair = 0x8a3b1c, weapon = "hammer" },
            "schattentaenzerin" => new Look { body = 0x2c2533, cape = 0x6b2a4a, hair = 0x16121a, weapon = "daggers", female = true },
            _ => new Look { body = 0xe9e2d4, cape = 0xc4511c, hair = 0x5a3a22, weapon = "sword", female = true },
        };

        /// <summary>Baut den Helden. withLantern: Laterne und warmes Licht (im Lauf und im Menü).</summary>
        public static Transform Build(string id, Transform parent, bool withLantern = true, string skinId = null)
        {
            var L = For(id, skinId);
            var root = Kit.Group(parent, "Held " + id);
            var body = Kit.Group(root, "Körper");
            Transform Add(Mesh m, Material mat, float x, float y, float z, Vector3? scale = null, Quaternion rot = default) =>
                Kit.Part(body, m, mat, new Vector3(x, y, z), scale ?? Vector3.one, rot);

            var skin = Kit.Lit(0xe2bf9f, .6f);
            var outfit = Kit.Lit(L.body, .55f);
            var cape = Kit.Lit(L.cape, .7f, 0, 0, true);
            var hair = Kit.Lit(L.hair, .8f, 0, 0, true);
            var boot = Kit.Lit(0x2a2420, .8f);
            var metal = Kit.Lit(0xc0c6ce, .3f, .75f);
            var wood = Kit.Lit(0x6b4a2e, .8f);
            float W = L.female ? 1f : 1.2f, big = id == "brann" ? 1.15f : 1f;

            Add(Kit.Cyl(.045f * big, .04f, .3f, 8), boot, -.055f * W, .15f, 0);
            Add(Kit.Cyl(.045f * big, .04f, .3f, 8), boot, .055f * W, .15f, 0);
            Add(Kit.Cyl(.085f * W * big, L.female ? .1f : .08f * W * big, .14f, 10), outfit, 0, .36f, 0);
            Add(Kit.Cyl(.115f * W * big, .085f * W * big, .2f, 10), outfit, 0, .53f, 0);
            if (L.female) Add(Kit.Sphere(8, 6), outfit, 0, .56f, .06f, new Vector3(.08f, .04f, .035f));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Add(Kit.Cyl(.03f * big, .026f, .27f, 6), outfit, sd * .135f * W * big, .49f, 0, null, Kit.Rot(0, 0, sd * .18f));
                Add(Kit.Sphere(8, 6), skin, sd * .16f * W * big, .35f, 0, Vector3.one * .032f);
            }
            Add(Kit.Cyl(.035f, .04f, .05f, 8), skin, 0, .655f, 0);
            Add(Kit.Sphere(14, 12), skin, 0, .73f, 0, new Vector3(.082f, .0886f, .082f));
            for (int sd = -1; sd <= 1; sd += 2) Add(Kit.Sphere(6, 6), Kit.Lit(0x1a1410, .5f), sd * .03f, .745f, .074f, Vector3.one * .012f);
            Add(Kit.Box(.04f, .008f, .01f), Kit.Lit(0xa05a4a, .6f), 0, .7f, .078f);
            if (L.female)
            {
                Add(Kit.Sphere(14, 10, 0, Mathf.PI * 2, 0, Mathf.PI * .42f), hair, 0, .75f, -.012f, Vector3.one * .09f);
                Add(Kit.Cyl(.075f, .05f, .26f, 10, true), hair, 0, .6f, -.045f);
            }
            else Add(Kit.Sphere(14, 10, 0, Mathf.PI * 2, 0, Mathf.PI * .38f), hair, 0, .755f, -.014f, Vector3.one * .088f);
            Add(Kit.Cyl(.12f * W * big, .2f * W * big, .5f, 10, true, Mathf.PI * .6f, Mathf.PI * .8f), cape, 0, .37f, -.02f);

            float hx = .16f * W * big, hy = .35f;
            switch (L.weapon)
            {
                case "sword":
                    Add(Kit.Box(.022f, .4f, .008f), metal, hx + .02f, hy + .17f, .06f, null, Kit.Rot(.25f, 0, 0));
                    Add(Kit.Box(.09f, .015f, .025f), Kit.Lit(0xc8a050, .4f, .6f), hx + .02f, hy, .02f);
                    break;
                case "bow":
                    Add(Kit.Torus(.24f, .012f, 6, 24, Mathf.PI), wood, -hx - .02f, hy + .12f, .04f, null, Kit.Rot(0, Mathf.PI / 2, -Mathf.PI / 2));
                    Add(Kit.Cyl(.003f, .003f, .48f, 4), Kit.Lit(0xe9e2d4), -hx - .02f, hy + .12f, .04f);
                    Add(Kit.Cyl(.045f, .04f, .22f, 8), Kit.Lit(0x4a3020), .05f, .55f, -.1f, null, Kit.Rot(0, 0, .4f));
                    break;
                case "staff":
                    Add(Kit.Cyl(.014f, .016f, .95f, 6), wood, hx + .02f, .45f, .04f);
                    Add(Kit.Octa(.06f), Kit.Glow(0x9fe4ff, 2.5f), hx + .02f, .96f, .04f).name = "crystal";
                    break;
                case "hammer":
                    Add(Kit.Cyl(.016f, .016f, .5f, 6), wood, hx + .02f, hy + .12f, .05f, null, Kit.Rot(.3f, 0, 0));
                    Add(Kit.Box(.16f, .09f, .09f), Kit.Lit(0x5a5f66, .35f, .7f), hx + .02f, hy + .35f, .12f, null, Kit.Rot(.3f, 0, 0));
                    break;
                case "daggers":
                    for (int sd = -1; sd <= 1; sd += 2) Add(Kit.Box(.018f, .17f, .006f), metal, sd * (hx + .01f), hy - .02f, .07f, null, Kit.Rot(-.9f, 0, 0));
                    break;
            }

            if (withLantern)
            {
                Kit.Part(root, Kit.Sphere(8, 8), Kit.Glow(0xffb36b, 3f), new Vector3(-.17f, .3f, .02f), .05f, default, false, "Laterne");
                Kit.PointLight(root, Kit.C(0xff9a4d), .7f, 2.5f, new Vector3(.2f, .6f, .1f));
            }
            return root;
        }
    }
}
