using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Emberwatch.Game
{
    /// <summary>
    /// Zeigt die Simulation in 3D mit Platzhalter-Formen (Würfel, Kapseln, Zylinder),
    /// liest die Steuerung und zeichnet eine einfache Anzeige.
    /// Startet von selbst in jeder Szene, es muss nichts eingerichtet werden.
    /// Echte Modelle, Animationen und Oberfläche ersetzen die Platzhalter in Phase 2 und 4.
    /// </summary>
    public class GameView : MonoBehaviour
    {
        [Header("Kamera")]
        public Vector3 cameraPos = new Vector3(0f, 21f, -13.5f);
        public Vector3 cameraLookAt = new Vector3(0f, 0f, -1.2f);
        public float cameraFov = 45f;

        [Header("Testwerte")]
        public int machtstufe = 2;
        public string heroId = "waechterin";

        GameSim sim;
        Camera cam;
        Material matLit;
        Transform world, heroTf;
        readonly Dictionary<Enemy, Transform> enemyViews = new Dictionary<Enemy, Transform>();
        readonly Dictionary<Shot, Transform> shotViews = new Dictionary<Shot, Transform>();
        readonly Dictionary<CoinDrop, Transform> coinViews = new Dictionary<CoinDrop, Transform>();
        readonly List<Transform> towerViews = new List<Transform>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        // virtueller Joystick (Touch oder Maus gedrückt halten und ziehen)
        bool joyActive;
        Vector2 joyOrigin, joyNow;
        string banner; float bannerT;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (FindAnyObjectByType<GameView>() == null) new GameObject("Emberwatch").AddComponent<GameView>();
        }

        /// <summary>Spielkoordinaten (720 × 1280) in Weltkoordinaten: 80 Punkte = 1 Meter, oben im Bild = weiter weg.</summary>
        public static Vector3 ToWorld(Vec2 p, float y = 0f) => new Vector3((p.x - 360f) / 80f, y, (640f - p.y) / 80f);

        void Start()
        {
            Application.targetFrameRate = 60;
            matLit = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            SetupCamera();
            BuildWorld();
            NewRun();
        }

        Material Mat(string hex)
        {
            if (mats.TryGetValue(hex, out var m)) return m;
            m = new Material(matLit);
            ColorUtility.TryParseHtmlString(hex, out var c);
            m.color = c;
            mats[hex] = m;
            return m;
        }

        Transform Prim(PrimitiveType t, string hex, Vector3 pos, Vector3 scale, Transform parent)
        {
            var go = GameObject.CreatePrimitive(t);
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            go.GetComponent<Renderer>().sharedMaterial = Mat(hex);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            return go.transform;
        }

        void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            cam.transform.position = cameraPos;
            cam.transform.LookAt(cameraLookAt);
            cam.fieldOfView = cameraFov;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.06f, .07f, .09f);
            if (FindAnyObjectByType<Light>() == null)
            {
                var l = new GameObject("Sonne").AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.2f;
                l.color = new Color(1f, .93f, .82f);
                l.shadows = LightShadows.Soft;
                l.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
        }

        void BuildWorld()
        {
            world = new GameObject("Welt").transform;
            Prim(PrimitiveType.Cube, "#3d4a34", new Vector3(0, -.06f, 0), new Vector3(9.4f, .1f, 16.6f), world);
            // Weg als flache Platten zwischen den Eckpunkten
            var pts = Content.Path;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = ToWorld(pts[i]), b = ToWorld(pts[i + 1]);
                var seg = Prim(PrimitiveType.Cube, "#8a7b62", (a + b) / 2f, Vector3.one, world);
                float len = Vector3.Distance(a, b) + .7f;
                seg.localScale = new Vector3(.7f, .02f, len);
                seg.rotation = Quaternion.LookRotation(b - a);
            }
            Prim(PrimitiveType.Cylinder, "#59606b", ToWorld(Content.Bastion, .5f), new Vector3(1f, .5f, 1f), world);
            Prim(PrimitiveType.Cylinder, "#c4511c", ToWorld(Content.Bastion, 1.15f), new Vector3(.35f, .15f, .35f), world);
            heroTf = Prim(PrimitiveType.Capsule, "#e9e2d4", Vector3.zero, new Vector3(.35f, .38f, .35f), world);
            Prim(PrimitiveType.Cube, "#c4511c", new Vector3(0, .2f, -.45f), new Vector3(.9f, .9f, .15f), heroTf); // Umhang
        }

        void NewRun()
        {
            foreach (var t in enemyViews.Values) Destroy(t.gameObject);
            foreach (var t in shotViews.Values) Destroy(t.gameObject);
            foreach (var t in coinViews.Values) Destroy(t.gameObject);
            foreach (var t in towerViews) Destroy(t.gameObject);
            enemyViews.Clear(); shotViews.Clear(); coinViews.Clear(); towerViews.Clear();

            sim = new GameSim(Levels.Spread(machtstufe), heroId, Random.Range(1, int.MaxValue));
            foreach (var pl in sim.plots)
            {
                var root = new GameObject("Bauplatz").transform;
                root.SetParent(world, false);
                root.localPosition = ToWorld(pl.pos);
                Prim(PrimitiveType.Cylinder, "#c9a24a", new Vector3(0, .01f, 0), new Vector3(.62f, .01f, .62f), root);
                towerViews.Add(root);
            }
        }

        Vec2 ReadMove()
        {
            float mx = 0, my = 0;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) mx -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) mx += 1;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) my -= 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) my += 1;
            }
            bool down = false; Vector2 pos = default;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) { down = true; pos = ts.primaryTouch.position.ReadValue(); }
            else if (Mouse.current != null && Mouse.current.leftButton.isPressed) { down = true; pos = Mouse.current.position.ReadValue(); }
            if (down && !sim.over)
            {
                if (!joyActive) { joyActive = true; joyOrigin = pos; }
                joyNow = pos;
                float radius = 55f * Mathf.Max(1f, Screen.dpi / 160f);
                Vector2 d = joyNow - joyOrigin;
                if (d.magnitude > 6f)
                {
                    float kk = Mathf.Min(1f, d.magnitude / radius);
                    Vector2 n = d.normalized;
                    mx += n.x * kk; my -= n.y * kk; // Bildschirm-y zeigt nach oben, Spiel-y nach unten
                }
            }
            else joyActive = false;
            return new Vec2(mx, my);
        }

        void Update()
        {
            if (sim == null) return;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            var move = ReadMove();
            for (int i = 0; i < Balance.BaseSpeed && !sim.over; i++)
            {
                sim.Step(dt, move);
                foreach (var ev in sim.events) OnSimEvent(ev);
            }
            if (bannerT > 0) bannerT -= Time.deltaTime;
            Sync();
        }

        void OnSimEvent(SimEvent ev)
        {
            switch (ev.kind)
            {
                case SimEventKind.WaveStart: Banner("Welle " + ev.value); break;
                case SimEventKind.BossAppears: Banner(ev.text + " erscheint"); break;
                case SimEventKind.BossDied: Banner("Sieg! " + ev.text + " ist besiegt"); break;
                case SimEventKind.RunOver: Banner("Die Bastion ist gefallen"); break;
            }
            // Hier docken später Sound und Partikel an (siehe Docs/Plan.md).
        }

        void Banner(string s) { banner = s; bannerT = 2.2f; }

        void Sync()
        {
            heroTf.localPosition = ToWorld(sim.heroPos, .38f);

            // Gegner
            foreach (var e in sim.enemies)
            {
                if (!enemyViews.TryGetValue(e, out var t))
                {
                    float s = e.r / 80f * 2f;
                    string col = e.boss > 0 ? "#d64f7a" : e.type.color;
                    t = Prim(e.boss > 0 ? PrimitiveType.Cube : PrimitiveType.Capsule, col, Vector3.zero, new Vector3(s, s * (e.boss > 0 ? 1.2f : .8f), s), world);
                    enemyViews[e] = t;
                }
                float h = e.fly ? 1.4f : t.localScale.y * (e.boss > 0 ? .5f : 1f);
                t.localPosition = ToWorld(sim.PosOf(e), h);
                t.gameObject.SetActive(e.d > 0 && !(e.invis > 0));
            }
            Prune(enemyViews, e => !sim.enemies.Contains(e));

            // Geschosse
            foreach (var s in sim.shots)
            {
                if (!shotViews.TryGetValue(s, out var t)) { t = Prim(PrimitiveType.Sphere, "#ffe2a8", Vector3.zero, Vector3.one * .12f, world); shotViews[s] = t; }
                t.localPosition = ToWorld(s.pos, .9f);
            }
            Prune(shotViews, s => !sim.shots.Contains(s));

            // Münzen
            foreach (var c in sim.drops)
            {
                if (!coinViews.TryGetValue(c, out var t)) { t = Prim(PrimitiveType.Cylinder, "#ffc94a", Vector3.zero, new Vector3(.18f, .02f, .18f), world); coinViews[c] = t; }
                t.localPosition = ToWorld(c.pos, .1f);
            }
            Prune(coinViews, c => !sim.drops.Contains(c));

            // Türme: Höhe zeigt die Stufe
            for (int i = 0; i < sim.plots.Count; i++)
            {
                var pl = sim.plots[i]; var root = towerViews[i];
                var tower = root.Find("Turm");
                if (pl.level > 0)
                {
                    if (tower == null)
                    {
                        string col = pl.kind == "frost" ? "#9fd8ff" : pl.kind == "fire" ? "#ff8a3d" : pl.kind == "cat" ? "#8a6a4a" : "#9aa3ad";
                        tower = Prim(PrimitiveType.Cylinder, col, Vector3.zero, Vector3.one, root);
                        tower.name = "Turm";
                    }
                    float hgt = .35f + .12f * pl.level;
                    tower.localScale = new Vector3(.45f, hgt, .45f);
                    tower.localPosition = new Vector3(0, hgt, 0);
                }
            }
        }

        static void Prune<T>(Dictionary<T, Transform> map, System.Func<T, bool> gone)
        {
            List<T> rm = null;
            foreach (var kv in map) if (gone(kv.Key)) (rm ??= new List<T>()).Add(kv.Key);
            if (rm == null) return;
            foreach (var k in rm) { Destroy(map[k].gameObject); map.Remove(k); }
        }

        // ---------- Anzeige (Platzhalter mit OnGUI, wird in Phase 2 durch echte Oberfläche ersetzt) ----------
        GUIStyle big, small;
        void OnGUI()
        {
            if (sim == null) return;
            float u = Mathf.Max(1f, Screen.height / 900f);
            big ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            small ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            big.fontSize = Mathf.RoundToInt(26 * u); small.fontSize = Mathf.RoundToInt(15 * u);

            GUI.Label(new Rect(12 * u, 8 * u, 600 * u, 28 * u),
                $"Welle {sim.wave}   Bastion {sim.lives}   Münzen {sim.coins}   Machtstufe {machtstufe}", small);

            // Preise über den Bauplätzen
            foreach (var pl in sim.plots)
            {
                if (pl.level >= Balance.TowerMaxLevel) continue;
                Vector3 sp = cam.WorldToScreenPoint(ToWorld(pl.pos, .9f + .12f * pl.level));
                if (sp.z < 0) continue;
                string txt = (pl.level == 0 ? "" : "↑") + pl.Cost;
                GUI.Label(new Rect(sp.x - 40 * u, Screen.height - sp.y - 12 * u, 80 * u, 24 * u), txt, small);
                if (pl.hold > 0)
                    GUI.Box(new Rect(sp.x - 20 * u, Screen.height - sp.y + 12 * u, 40 * u * pl.hold, 5 * u), GUIContent.none);
            }

            // Boss-Lebensbalken
            foreach (var e in sim.enemies)
            {
                if (e.boss == 0) continue;
                float w = Screen.width - 40 * u;
                GUI.Box(new Rect(20 * u, Screen.height - 60 * u, w, 18 * u), GUIContent.none);
                GUI.Box(new Rect(20 * u, Screen.height - 60 * u, w * Mathf.Clamp01(e.hp / e.max), 18 * u), e.name);
                break;
            }

            // Turmauswahl, wenn mehrere Arten freigeschaltet sind
            if (sim.onPlot != null && sim.onPlot.level == 0 && sim.UnlockedTowerCount() > 1)
            {
                float x = 20 * u;
                foreach (var t in Content.Towers.Values)
                {
                    if (sim.bossesBeaten < t.unlockBoss) continue;
                    if (GUI.Button(new Rect(x, Screen.height - 110 * u, 120 * u, 40 * u), t.name)) sim.BuildKind(t.id);
                    x += 128 * u;
                }
            }

            if (bannerT > 0 && !string.IsNullOrEmpty(banner))
                GUI.Label(new Rect(0, Screen.height * .28f, Screen.width, 50 * u), banner, big);

            if (sim.over)
            {
                int em = Balance.EmbersFor(sim.cleared, sim.bossKills);
                GUI.Label(new Rect(0, Screen.height * .4f, Screen.width, 40 * u), $"{sim.cleared} Wellen geschafft · +{em} Embers", small);
                if (GUI.Button(new Rect(Screen.width / 2f - 100 * u, Screen.height * .48f, 200 * u, 50 * u), "Neuer Lauf")) NewRun();
            }
        }
    }
}
