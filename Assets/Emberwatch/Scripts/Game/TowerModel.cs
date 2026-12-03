using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Bauplatz und Türme wie im Browser-Prototyp.</summary>
    public class PlotView
    {
        public Transform root, pad, tower, ice, spin, flame, ring;
        public int level = -1;
        public string kind;
        int ringStep = -1;

        public static PlotView Build(Transform parent, Vector3 pos)
        {
            var v = new PlotView { root = Kit.Group(parent, "Bauplatz", pos) };
            v.pad = Kit.Part(v.root, Kit.Box(.66f, .03f, .66f), Kit.Clear(0xf2c14e, .3f), new Vector3(0, .02f, 0), 1f, default, false, "Platz");
            return v;
        }

        public void SetTower(int lv, string k)
        {
            if (lv == level && k == kind) return;
            level = lv; kind = k;
            if (tower) Object.Destroy(tower.gameObject);
            tower = null; ice = spin = flame = null;
            pad.gameObject.SetActive(lv == 0);
            if (lv <= 0) return;
            k ??= "bow";
            tower = Kit.Group(root, "Turm");
            float h = .6f + lv * .15f;
            int roof = k switch { "cat" => 0x6b4a2b, "frost" => 0x7fc4ff, "fire" => 0xd8512a, _ => 0x2c3e66 };
            Kit.Part(tower, Kit.Cyl(.2f, .26f, h, 8), Kit.Lit(0x6a6f78), new Vector3(0, h / 2, 0));
            Kit.Part(tower, Kit.Box(.5f, .12f, .5f), Kit.Lit(0x4b3a2a), new Vector3(0, h + .06f, 0));
            switch (k)
            {
                case "bow":
                    Kit.Part(tower, Kit.Torus(.18f, .025f, 6, 16, Mathf.PI), Kit.Lit(roof, .6f), new Vector3(0, h + .22f, 0));
                    break;
                case "cat":
                    Kit.Part(tower, Kit.Box(.06f, .06f, .5f), Kit.Lit(0x6b4a2b), new Vector3(0, h + .25f, 0), 1f, Kit.Rot(.6f, 0, 0));
                    Kit.Part(tower, Kit.Sphere(8, 6), Kit.Lit(0x59606a), new Vector3(0, h + .4f, .2f), .08f);
                    break;
                case "frost":
                    spin = Kit.Part(tower, Kit.Octa(.17f), Kit.Lit(Kit.C(0xaee0ff), .2f, .3f, Kit.C(0x2a6a9a) * 1.6f), new Vector3(0, h + .32f, 0), 1f, default, true, "Kristall");
                    break;
                case "fire":
                    flame = Kit.Part(tower, Kit.Cone(.12f, .3f, 8), Kit.Glow(0xff7a2a, 2.6f), new Vector3(0, h + .3f, 0), 1f, default, false, "Flamme");
                    Kit.PointLight(tower, Kit.C(0xff7a2a), 1.4f, 2f, new Vector3(0, h + .35f, 0));
                    break;
            }
            ice = Kit.Part(tower, Kit.Box(.6f, h + .3f, .6f), Kit.Clear(0x9fd8ff, .35f), new Vector3(0, (h + .3f) / 2, 0), 1f, default, false, "Eis");
            ice.gameObject.SetActive(false);
            for (int i = 0; i < lv; i++)
                Kit.Part(tower, Kit.Box(.06f, .06f, .06f), Kit.Glow(0xffb36b, 2f), new Vector3(-.18f + i * .06f, h * .5f, -.27f), 1f, default, false, "Stufe");
        }

        public void Tick(float t, int index, bool frozen, float hold)
        {
            if (ice) ice.gameObject.SetActive(frozen);
            if (spin) spin.localRotation = Quaternion.Euler(0, t * 86f, 0);
            if (flame) flame.localScale = new Vector3(1, 1 + Mathf.Sin(t * 9 + index) * .2f, 1);
            int step = hold > 0 ? Mathf.Clamp(Mathf.CeilToInt(hold * 24), 1, 24) : 0;
            if (step != ringStep)
            {
                ringStep = step;
                if (ring) Object.Destroy(ring.gameObject);
                ring = step > 0 ? Kit.Part(root, Kit.RingFlat(.4f, .47f, 40, 0, Mathf.PI * 2 * step / 24f), Kit.Glow(0xf2c14e, 1.4f), new Vector3(0, .05f, 0), 1f, default, false, "Fortschritt") : null;
            }
        }
    }
}
