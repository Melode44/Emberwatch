using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Emberwatch.Game
{
    /// <summary>
    /// Hauptobjekt: Menü und Lauf. Zeigt die Simulation in 3D mit Platzhalter-Formen,
    /// liest die Steuerung und zeichnet Menü und Anzeige (vorerst mit OnGUI).
    /// Startet von selbst in jeder Szene, es muss nichts eingerichtet werden.
    /// </summary>
    public partial class GameView : MonoBehaviour
    {
        [Header("Kamera im Lauf")]
        public Vector3 cameraPos = new Vector3(0f, 21f, -13.5f);
        public Vector3 cameraLookAt = new Vector3(0f, 0f, -1.2f);
        public float cameraFov = 45f;

        enum Screen { Menu, Run, RunEnd }
        Screen screen = Screen.Menu;

        Profile profile;
        GameSim sim;
        Camera cam;
        Material matLit;
        Transform world, runRoot, heroTf, stage, stageHero;
        string stageHeroId;
        readonly Dictionary<Enemy, Transform> enemyViews = new Dictionary<Enemy, Transform>();
        readonly Dictionary<object, Transform> fxViews = new Dictionary<object, Transform>();
        readonly List<Transform> towerViews = new List<Transform>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        Transform wallView;

        bool joyActive, joyOnUi;
        Vector2 joyOrigin;
        string banner; float bannerT;
        int lastEarned;

        // Bühne fürs Menü: südlich der Karte, damit nichts im Bild steht
        static readonly Vector3 StagePos = new Vector3(0f, 0f, -13f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (FindAnyObjectByType<GameView>() == null) new GameObject("Emberwatch").AddComponent<GameView>();
        }

        /// <summary>Spielkoordinaten (720 × 1280) in Weltkoordinaten: 80 Punkte = 1 Meter, oben im Bild = weiter weg.</summary>
        public static Vector3 ToWorld(Vec2 p, float y = 0f) => new Vector3((p.x - 360f) / 80f, y, (640f - p.y) / 80f);
        static Vec2 FromWorldDir(Vector3 d) => new Vec2(d.x, -d.z);

        void Start()
        {
            Application.targetFrameRate = 60;
            profile = SaveSystem.Load();
            matLit = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            SetupCamera();
            BuildWorld();
            EnterMenu();
        }

        void OnApplicationPause(bool paused) { if (paused && profile != null) SaveSystem.Save(profile); }
        void OnApplicationQuit() { if (profile != null) SaveSystem.Save(profile); }

        // ---------- Bausteine ----------
        public Material Mat(string hex)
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
            var pts = Content.Path;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = ToWorld(pts[i]), b = ToWorld(pts[i + 1]);
                var seg = Prim(PrimitiveType.Cube, "#8a7b62", (a + b) / 2f, Vector3.one, world);
                seg.localScale = new Vector3(.7f, .02f, Vector3.Distance(a, b) + .7f);
                seg.rotation = Quaternion.LookRotation(b - a);
            }
            Prim(PrimitiveType.Cylinder, "#59606b", ToWorld(Content.Bastion, .5f), new Vector3(1f, .5f, 1f), world);
            Prim(PrimitiveType.Cylinder, "#c4511c", ToWorld(Content.Bastion, 1.15f), new Vector3(.35f, .15f, .35f), world);

            stage = new GameObject("Bühne").transform;
            stage.position = StagePos;
            Prim(PrimitiveType.Cylinder, "#2a2f36", new Vector3(0, -.02f, 0), new Vector3(2.4f, .02f, 2.4f), stage);
            Prim(PrimitiveType.Cylinder, "#c4511c", new Vector3(0, -.005f, 0), new Vector3(1.3f, .01f, 1.3f), stage);
        }

        // ---------- Menü ----------
        void EnterMenu()
        {
            screen = Screen.Menu;
            ClearRun();
            if (!profile.HeroUnlocked(profile.hero)) profile.hero = "waechterin";
            viewHero = profile.hero;
            cam.transform.position = StagePos + new Vector3(0, 1.0f, -2.6f);
            cam.transform.LookAt(StagePos + new Vector3(0, .5f, 0));
            cam.fieldOfView = 40f;
            ShowStageHero(viewHero);
        }

        void ShowStageHero(string id)
        {
            if (stageHeroId == id && stageHero != null) return;
            if (stageHero != null) Destroy(stageHero.gameObject);
            stageHero = HeroModel.Build(id, stage, Mat);
            stageHero.localScale = Vector3.one * 1.6f;
            stageHero.localRotation = Quaternion.Euler(0, 180f, 0); // zur Kamera schauen
            stageHeroId = id;
        }

        // ---------- Lauf ----------
        void StartRun()
        {
            SaveSystem.Save(profile);
            ClearRun();
            runRoot = new GameObject("Lauf").transform;
            sim = new GameSim(profile, Random.Range(1, int.MaxValue));
            heroTf = HeroModel.Build(profile.hero, runRoot, Mat);
            foreach (var pl in sim.plots)
            {
                var root = new GameObject("Bauplatz").transform;
                root.SetParent(runRoot, false);
                root.localPosition = ToWorld(pl.pos);
                Prim(PrimitiveType.Cylinder, "#c9a24a", new Vector3(0, .01f, 0), new Vector3(.62f, .01f, .62f), root);
                towerViews.Add(root);
            }
            cam.transform.position = cameraPos;
            cam.transform.LookAt(cameraLookAt);
            cam.fieldOfView = cameraFov;
            screen = Screen.Run;
            paused = false;
        }

        void ClearRun()
        {
            if (runRoot != null) Destroy(runRoot.gameObject);
            runRoot = null; heroTf = null; wallView = null;
            enemyViews.Clear(); fxViews.Clear(); towerViews.Clear();
            sim = null;
        }

        void EndRun()
        {
            lastEarned = profile.ApplyRun(sim);
            SaveSystem.Save(profile);
            screen = Screen.RunEnd;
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
                if (k.spaceKey.wasPressedThisFrame) sim.UseSkill(0);
                if (k.eKey.wasPressedThisFrame || k.qKey.wasPressedThisFrame) sim.UseSkill(1);
                if (k.escapeKey.wasPressedThisFrame) paused = !paused;
            }
            bool down = false; Vector2 pos = default;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) { down = true; pos = ts.primaryTouch.position.ReadValue(); }
            else if (Mouse.current != null && Mouse.current.leftButton.isPressed) { down = true; pos = Mouse.current.position.ReadValue(); }
            if (down)
            {
                if (!joyActive) { joyActive = true; joyOrigin = pos; joyOnUi = PointerOnUi(pos); }
                if (!joyOnUi)
                {
                    float radius = 55f * Mathf.Max(1f, UnityEngine.Screen.dpi / 160f);
                    Vector2 d = pos - joyOrigin;
                    if (d.magnitude > 6f)
                    {
                        float kk = Mathf.Min(1f, d.magnitude / radius);
                        Vector2 n = d.normalized;
                        mx += n.x * kk; my -= n.y * kk; // Bildschirm-y zeigt nach oben, Spiel-y nach unten
                    }
                }
            }
            else joyActive = false;
            return new Vec2(mx, my);
        }

        void Update()
        {
            if (screen == Screen.Menu && stageHero != null) stageHero.Rotate(0, 12f * Time.deltaTime, 0, Space.World);
            if (screen != Screen.Run || sim == null) return;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            var move = ReadMove();
            if (!paused)
                for (int i = 0; i < Balance.BaseSpeed && !sim.over; i++)
                {
                    sim.Step(dt, move);
                    foreach (var ev in sim.events) OnSimEvent(ev);
                }
            if (bannerT > 0) bannerT -= Time.deltaTime;
            Sync(move);
            if (sim.over) EndRun();
        }

        void OnSimEvent(SimEvent ev)
        {
            switch (ev.kind)
            {
                case SimEventKind.WaveStart: Banner("Welle " + ev.value); break;
                case SimEventKind.BossAppears: Banner(ev.text + " erscheint"); break;
                case SimEventKind.BossDied: Banner("Sieg! " + ev.text + " ist besiegt"); break;
                case SimEventKind.BossTrick: if (!string.IsNullOrEmpty(ev.text)) Banner(ev.text); break;
                case SimEventKind.RunOver: Banner("Die Bastion ist gefallen"); break;
            }
            // Hier docken später Sound und Partikel an.
        }

        void Banner(string s) { banner = s; bannerT = 2.2f; }

        // ---------- Darstellung ----------
        void Sync(Vec2 move)
        {
            heroTf.localPosition = ToWorld(sim.heroPos);
            if (move.Length > .05f) heroTf.localRotation = Quaternion.LookRotation(new Vector3(move.x, 0, -move.y));

            foreach (var e in sim.enemies)
            {
                if (!enemyViews.TryGetValue(e, out var t))
                {
                    float s = e.r / 80f * 2f;
                    string col = e.boss > 0 ? "#d64f7a" : e.type.color;
                    t = Prim(e.boss > 0 ? PrimitiveType.Cube : PrimitiveType.Capsule, col, Vector3.zero, new Vector3(s, s * (e.boss > 0 ? 1.2f : .8f), s), runRoot);
                    enemyViews[e] = t;
                }
                float h = e.fly ? 1.4f : t.localScale.y * (e.boss > 0 ? .5f : 1f);
                t.localPosition = ToWorld(sim.PosOf(e), h);
                t.gameObject.SetActive(e.d > 0 && !(e.invis > 0));
            }
            Prune(enemyViews, e => !sim.enemies.Contains(e));

            var alive = new HashSet<object>();
            foreach (var s in sim.shots) { alive.Add(s); Fx(s, PrimitiveType.Sphere, "#ffe2a8", Vector3.one * .12f).localPosition = ToWorld(s.pos, .9f); }
            foreach (var c in sim.drops) { alive.Add(c); Fx(c, PrimitiveType.Cylinder, "#ffc94a", new Vector3(.18f, .02f, .18f)).localPosition = ToWorld(c.pos, .1f); }
            foreach (var p in sim.spDrops) { alive.Add(p); Fx(p, PrimitiveType.Sphere, "#6fe0d0", Vector3.one * .2f).localPosition = ToWorld(p.pos, .3f + .08f * Mathf.Sin(Time.time * 4)); }
            foreach (var tu in sim.turrets) { alive.Add(tu); Fx(tu, PrimitiveType.Cylinder, "#8a8f96", new Vector3(.3f, .25f, .3f)).localPosition = ToWorld(tu.pos, .25f); }
            foreach (var b in sim.burns)
            {
                alive.Add(b);
                string col = b.kind == "storm" ? "#9fd8ff" : b.kind == "whirl" ? "#b070ff" : b.kind == "hail" ? "#ffe2a8" : "#ff8a3d";
                float d = b.R / 80f * 2f;
                var t = Fx(b, PrimitiveType.Cylinder, col, new Vector3(d, .01f, d));
                t.localPosition = ToWorld(b.pos, .03f);
            }
            List<object> gone = null;
            foreach (var kv in fxViews) if (!alive.Contains(kv.Key)) (gone ??= new List<object>()).Add(kv.Key);
            if (gone != null) foreach (var k in gone) { Destroy(fxViews[k].gameObject); fxViews.Remove(k); }

            if (sim.wall != null)
            {
                if (wallView == null) wallView = Prim(PrimitiveType.Cube, "#cfeeff", Vector3.zero, new Vector3(.9f, .6f, .2f), runRoot);
                Vec2 a = sim.path.PosAt(sim.wall.d), b2 = sim.path.PosAt(sim.wall.d + 8);
                wallView.localPosition = ToWorld(a, .3f);
                wallView.localRotation = Quaternion.LookRotation(ToWorld(b2) - ToWorld(a));
            }
            else if (wallView != null) { Destroy(wallView.gameObject); wallView = null; }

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
                    tower.GetComponent<Renderer>().sharedMaterial = pl.frozen > 0 ? Mat("#cfeeff") : Mat(pl.kind == "frost" ? "#9fd8ff" : pl.kind == "fire" ? "#ff8a3d" : pl.kind == "cat" ? "#8a6a4a" : "#9aa3ad");
                }
            }
        }

        Transform Fx(object key, PrimitiveType t, string col, Vector3 scale)
        {
            if (!fxViews.TryGetValue(key, out var tr)) { tr = Prim(t, col, Vector3.zero, scale, runRoot); fxViews[key] = tr; }
            return tr;
        }

        static void Prune<T>(Dictionary<T, Transform> map, System.Func<T, bool> gone)
        {
            List<T> rm = null;
            foreach (var kv in map) if (gone(kv.Key)) (rm ??= new List<T>()).Add(kv.Key);
            if (rm == null) return;
            foreach (var k in rm) { Destroy(map[k].gameObject); map.Remove(k); }
        }
    }
}
