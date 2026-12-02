using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>Platzhalter-Held aus einfachen Formen in den Farben des Prototyps. Wird später durch echte Modelle ersetzt.</summary>
    public static class HeroModel
    {
        public struct Look { public string body, cape, hair, weapon; public float size; }

        public static Look For(string id) => id switch
        {
            "waldlaeufer" => new Look { body = "#4b5d3a", cape = "#2f3d26", hair = "#2b1d14", weapon = "bow", size = 1f },
            "frostweberin" => new Look { body = "#cfe3f0", cape = "#5aa9e6", hair = "#f2f6fa", weapon = "staff", size = 1f },
            "brann" => new Look { body = "#6b4a36", cape = "#8a8f96", hair = "#8a3b1c", weapon = "hammer", size = 1.15f },
            "schattentaenzerin" => new Look { body = "#2c2533", cape = "#6b2a4a", hair = "#16121a", weapon = "daggers", size = .95f },
            _ => new Look { body = "#e9e2d4", cape = "#c4511c", hair = "#5a3a22", weapon = "sword", size = 1f },
        };

        /// <summary>Baut den Helden. Höhe etwa 0,8 m bei size 1, Füße auf y = 0, Blick nach +Z.</summary>
        public static Transform Build(string id, Transform parent, System.Func<string, Material> mat)
        {
            var L = For(id);
            var root = new GameObject("Held " + id).transform;
            root.SetParent(parent, false);
            Transform P(PrimitiveType t, string col, Vector3 pos, Vector3 scale, Vector3 rot = default)
            {
                var go = GameObject.CreatePrimitive(t);
                var c = go.GetComponent<Collider>(); if (c) Object.Destroy(c);
                go.GetComponent<Renderer>().sharedMaterial = mat(col);
                go.transform.SetParent(root, false);
                go.transform.localPosition = pos * L.size;
                go.transform.localScale = scale * L.size;
                go.transform.localRotation = Quaternion.Euler(rot);
                return go.transform;
            }
            P(PrimitiveType.Capsule, L.body, new Vector3(0, .36f, 0), new Vector3(.3f, .26f, .24f));          // Körper
            P(PrimitiveType.Sphere, "#e8c4a0", new Vector3(0, .7f, 0), new Vector3(.2f, .2f, .2f));            // Kopf
            P(PrimitiveType.Sphere, L.hair, new Vector3(0, .75f, -.02f), new Vector3(.22f, .14f, .22f));        // Haare
            P(PrimitiveType.Cube, L.cape, new Vector3(0, .38f, -.13f), new Vector3(.3f, .5f, .03f), new Vector3(8, 0, 0)); // Umhang
            P(PrimitiveType.Sphere, "#1a1a1a", new Vector3(-.045f, .71f, .095f), Vector3.one * .03f);           // Augen
            P(PrimitiveType.Sphere, "#1a1a1a", new Vector3(.045f, .71f, .095f), Vector3.one * .03f);
            switch (L.weapon)
            {
                case "bow": P(PrimitiveType.Cylinder, "#7a5230", new Vector3(.2f, .42f, .04f), new Vector3(.03f, .26f, .03f)); break;
                case "staff": P(PrimitiveType.Cylinder, "#c9d6e0", new Vector3(.2f, .45f, .04f), new Vector3(.03f, .34f, .03f)); P(PrimitiveType.Sphere, "#9fd8ff", new Vector3(.2f, .82f, .04f), Vector3.one * .08f); break;
                case "hammer": P(PrimitiveType.Cylinder, "#5a3a22", new Vector3(.22f, .38f, .04f), new Vector3(.03f, .22f, .03f)); P(PrimitiveType.Cube, "#8a8f96", new Vector3(.22f, .62f, .04f), new Vector3(.16f, .1f, .1f)); break;
                case "daggers": P(PrimitiveType.Cube, "#cfd6e0", new Vector3(.19f, .32f, .08f), new Vector3(.02f, .16f, .04f)); P(PrimitiveType.Cube, "#cfd6e0", new Vector3(-.19f, .32f, .08f), new Vector3(.02f, .16f, .04f)); break;
                default: P(PrimitiveType.Cube, "#cfd6e0", new Vector3(.2f, .4f, .08f), new Vector3(.03f, .34f, .05f), new Vector3(20, 0, 0)); break;
            }
            return root;
        }
    }
}
