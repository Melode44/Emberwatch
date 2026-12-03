using System.Collections.Generic;
using Emberwatch.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Emberwatch.Game
{
    /// <summary>
    /// Hauptobjekt: Menü und Lauf. Zeigt die Simulation in 3D (Modelle wie im Browser-Prototyp),
    /// liest die Steuerung und zeichnet Menü und Anzeige (vorerst mit OnGUI).
    /// Startet von selbst in jeder Szene, es muss nichts eingerichtet werden.
    /// </summary>
    public partial class GameView : MonoBehaviour
    {
        [Header("Kamera im Lauf (folgt dem Helden)")]
        public float cameraPitch = 1.0f;            // Neigung in Bogenmaß, wie im Prototyp
        public float cameraDistLandscape = 11f;
        public float cameraDistPortrait = 13f;
        public float cameraFov = 42f;

        enum Screen { Menu, Run, RunEnd }
        Screen screen = Screen.Menu;

        Profile profile;
        GameSim sim;
        Camera cam;
        WorldBuilder world;
        Transform runRoot, heroTf, stageHero, heroCrystal;
        string stageHeroId;
        Vector3 camFocus = new Vector3(0, 0, -3);
        readonly Dictionary<Enemy, EnemyView> enemyViews = new Dictionary<Enemy, EnemyView>();
        readonly Dictionary<object, Transform> fxViews = new Dictionary<object, Transform>();
        readonly Dictionary<Shot, Vector3> shotOrigin = new Dictionary<Shot, Vector3>();
        readonly Dictionary<Burn, Material> burnMats = new Dictionary<Burn, Material>();
        readonly List<PlotView> plotViews = new List<PlotView>();
        readonly List<Effect> effects = new List<Effect>();
        readonly List<(Vector3 pos, string text, Color col, float t)> popups = new List<(Vector3, string, Color, float)>();
        Transform wallView;
        Material wallMat;

        bool joyActive, joyOnUi;
        Vector2 joyOrigin, joyPos;
        string banner, bannerSub; float bannerT;
        Profile.RunResult lastResult;
        bool quitRun;

        class Effect { public Transform t; public float age, life; public System.Action<Effect, float> tick; public Material mat; }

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
            profile = SaveSystem.Load();
            cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            WorldBuilder.SetupRendering(cam);
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            if (Synth.I == null) new GameObject("Klang").AddComponent<Synth>();
            world = new WorldBuilder();
            world.Build();
            EnterMenu();
        }

        void OnApplicationPause(bool paused) { if (paused && profile != null) SaveSystem.Save(profile); }
        void OnApplicationQuit() { if (profile != null) SaveSystem.Save(profile); }

        // ---------- Menü ----------
        void EnterMenu()
        {
            screen = Screen.Menu;
            tab = Tab.None;
            paused = false;
            ClearRun();
            if (!profile.HeroUnlocked(profile.hero)) profile.hero = "waechterin";
            viewHero = profile.hero;
            cam.fieldOfView = 40f;
            ShowStageHero(viewHero);
        }

        void ShowStageHero(string id, bool force = false)
        {
            string key = id + "|" + profile.SkinOf(id);
            if (!force && stageHeroId == key && stageHero != null) return;
            if (stageHero != null) Destroy(stageHero.gameObject);
            stageHero = HeroModel.Build(id, null, true, profile.SkinOf(id));
            stageHero.position = WorldBuilder.StagePos;
            stageHeroId = key;
        }

        void MenuCamera(float t)
        {
            var s = WorldBuilder.StagePos;
            cam.transform.position = s + new Vector3(0, 1.05f, 3.2f);
            cam.transform.LookAt(s + new Vector3(0, .32f, 0));
            if (stageHero != null)
            {
                stageHero.gameObject.SetActive(true);
                stageHero.rotation = Quaternion.Euler(0, Mathf.Sin(t * .5f) * 26f, 0);
                var cr = stageHero.Find("Körper/crystal");
                if (cr) cr.localRotation = Quaternion.Euler(0, t * 115f, 0);
            }
        }

        // ---------- Lauf ----------
        void StartRun(RunMode mode = RunMode.Normal, int boss = 0, int tier = 0)
        {
            tab = Tab.None;
            quitRun = false; lastResult = null;
            SaveSystem.Save(profile);
            ClearRun();
            if (stageHero != null) stageHero.gameObject.SetActive(false);
            runRoot = new GameObject("Lauf").transform;
            sim = new GameSim(profile, Random.Range(1, int.MaxValue), mode, boss, tier);
            if (mode == RunMode.Storm) Banner("Ember-Sturm", "10 Minuten · so viele Wellen wie möglich");
            if (mode == RunMode.Hunt) Banner("Boss-Jagd · Stufe " + sim.tier, Content.Bosses[boss - 1] + " · Bauphase 60 s");
            heroTf = HeroModel.Build(profile.hero, runRoot, true, profile.SkinOf(profile.hero));
            heroCrystal = heroTf.Find("Körper/crystal");
            foreach (var pl in sim.plots) plotViews.Add(PlotView.Build(runRoot, ToWorld(pl.pos)));
            camFocus = ToWorld(sim.heroPos);
            cam.fieldOfView = cameraFov;
            screen = Screen.Run;
            paused = false;
        }

        void ClearRun()
        {
            if (runRoot != null) Destroy(runRoot.gameObject);
            foreach (var fx in effects) if (fx.t) Destroy(fx.t.gameObject);
            effects.Clear(); popups.Clear();
            runRoot = null; heroTf = null; wallView = null; heroCrystal = null;
            enemyViews.Clear(); fxViews.Clear(); plotViews.Clear(); shotOrigin.Clear(); burnMats.Clear();
            sim = null;
        }

        void EndRun()
        {
            if (sim.huntWon) lastResult = profile.ApplyHuntWin(sim, new System.Random(Random.Range(1, int.MaxValue)));
            else
            {
                lastResult = profile.ApplyRun(sim);
                if (sim.timeUp) Sfx.Win(); else Sfx.Lose();
            }
            SaveSystem.Save(profile);
            paused = false;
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
                if (k.eKey.wasPressedThisFrame) sim.UseSkill(1);
                if (k.qKey.wasPressedThisFrame) sim.UseSkill(2);
                var kinds = new List<string>(Content.Towers.Keys);
                var digits = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key };
                for (int i = 0; i < digits.Length && i < kinds.Count; i++) if (digits[i].wasPressedThisFrame) sim.BuildKind(kinds[i]);
                if (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) paused = !paused;
            }
            bool down = false; Vector2 pos = default;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) { down = true; pos = ts.primaryTouch.position.ReadValue(); }
            else if (Mouse.current != null && Mouse.current.leftButton.isPressed) { down = true; pos = Mouse.current.position.ReadValue(); }
            if (down)
            {
                if (!joyActive) { joyActive = true; joyOrigin = pos; joyOnUi = PointerOnUi(pos); }
                joyPos = pos;
                if (!joyOnUi)
                {
                    float radius = JoyRadius;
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

        float JoyRadius => 55f * Mathf.Max(1f, UnityEngine.Screen.dpi / 160f);

        void Update()
        {
            float t = Time.time;
            world?.Tick(t);
            TickEffects(Time.deltaTime);
            if (bannerT > 0) bannerT -= Time.deltaTime;
            if (Synth.I != null)
            {
                Synth.I.musicMode = screen != Screen.Run || sim == null ? 0 : sim.enemies.Exists(e => e.boss > 0 && e.hp > 0) ? 2 : 1;
                Synth.I.paused = paused && screen == Screen.Run;
            }
            if (screen == Screen.Menu)
            {
                var kb = Keyboard.current;
                if (kb != null && tab == Tab.None)
                {
                    if (kb.leftArrowKey.wasPressedThisFrame) StepHero(-1);
                    if (kb.rightArrowKey.wasPressedThisFrame) StepHero(1);
                }
                if (kb != null && tab != Tab.None && kb.escapeKey.wasPressedThisFrame) tab = Tab.None;
                MenuCamera(t);
                return;
            }
            if (sim == null) return;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            var move = screen == Screen.Run ? ReadMove() : new Vec2(0, 0);
            int steps = Balance.BaseSpeed * (profile.ff && sim.mode != RunMode.Storm ? 2 : 1);
            if (screen == Screen.Run && !paused)
                for (int i = 0; i < steps && !sim.over; i++)
                {
                    sim.Step(dt, move);
                    foreach (var ev in sim.events) OnSimEvent(ev);
                }
            Sync(move, t);
            FollowCamera();
            if (screen == Screen.Run && sim.over) EndRun();
        }

        void FollowCamera()
        {
            bool portrait = UnityEngine.Screen.height > UnityEngine.Screen.width;
            float dist = portrait ? cameraDistPortrait : cameraDistLandscape;
            var h = ToWorld(sim.heroPos);
            var target = new Vector3(Mathf.Clamp(h.x, -2.5f, 2.5f), 0, Mathf.Clamp(h.z, -6.5f, 6f));
            camFocus += (target - camFocus) * Mathf.Min(1f, 4.8f * Time.deltaTime);
            cam.transform.position = new Vector3(camFocus.x, Mathf.Sin(cameraPitch) * dist, camFocus.z - Mathf.Cos(cameraPitch) * dist);
            cam.transform.LookAt(new Vector3(camFocus.x, 0, camFocus.z + .5f));
        }

        void OnSimEvent(SimEvent ev)
        {
            var p = ToWorld(ev.pos);
            switch (ev.kind)
            {
                case SimEventKind.WaveStart: Sfx.WaveIn(); Banner("Welle " + ev.value); Ring(p, 0xff8a3d, .3f, 2.2f, .7f); break;
                case SimEventKind.BossAppears: Sfx.BossIn(); Banner(ev.text + " erscheint"); Ring(p, 0xd64f7a, .3f, 2.5f, .9f); break;
                case SimEventKind.BossDied: Sfx.BossDie(); Sfx.Win(); Banner("Sieg! " + ev.text + " ist besiegt"); Ring(p, 0xffd27a, .3f, 3.5f, 1.2f); break;
                case SimEventKind.BossTrick: if (ev.value == 6) Sfx.Freeze(); if (!string.IsNullOrEmpty(ev.text)) Banner(ev.text); Ring(p, 0xd64f7a, .3f, 1.8f, .7f); break;
                case SimEventKind.RunOver: Banner("Die Bastion ist gefallen"); break;
                case SimEventKind.HuntWon: Sfx.Win(); break;
                case SimEventKind.TimeUp: Banner("Zeit abgelaufen"); break;
                case SimEventKind.Boom: Ring(p, 0xff7a2a, .2f, 1.1f, .45f); break;
                case SimEventKind.TowerBuilt:
                case SimEventKind.TowerUpgraded: Sfx.Build(); Ring(p, 0xf2c14e, .4f, 1.2f, .5f); break;
                case SimEventKind.SkillCast: Sfx.Skill(ev.text); Ring(ToWorld(sim.heroPos), 0xffd27a, .3f, 1.8f, .55f); break;
                case SimEventKind.SkillPicked: Sfx.SkillPoint(); popups.Add((p + Vector3.up, "+1 Skillpunkt", Kit.C(0x6fe0d0), 0)); break;
                case SimEventKind.Leak: Sfx.Hit(); Hit(ToWorld(Content.Bastion)); break;
                case SimEventKind.HeroHit: Sfx.Hero(Content.Hero(profile.hero).type, ev.value == 1); Slash(ToWorld(sim.heroPos, .4f), ToWorld(ev.pos, .25f), ev.value == 1); break;
                case SimEventKind.EnemyDied: Sfx.Die(); break;
                case SimEventKind.TowerShot: Sfx.Shot(ev.text); break;
                case SimEventKind.CoinPicked: Sfx.Coin(); break;
            }
        }

        void Banner(string s, string sub = null) { banner = s; bannerSub = sub; bannerT = 2.2f; }

        // ---------- Effekte ----------
        void AddEffect(Transform t, float life, System.Action<Effect, float> tick, Material mat = null)
        {
            var fx = new Effect { t = t, life = life, tick = tick, mat = mat };
            effects.Add(fx);
            tick(fx, 0);
        }

        void TickEffects(float dt)
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var fx = effects[i];
                fx.age += dt;
                if (fx.age >= fx.life || !fx.t) { if (fx.t) Destroy(fx.t.gameObject); if (fx.mat) Destroy(fx.mat); effects.RemoveAt(i); continue; }
                fx.tick(fx, fx.age / fx.life);
            }
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var pp = popups[i];
                pp.t += dt;
                if (pp.t > 1.2f) popups.RemoveAt(i); else popups[i] = pp;
            }
        }

        void Ring(Vector3 p, int col, float r0, float r1, float life)
        {
            var mat = Kit.Own(Kit.Clear(col, .9f, false, 1.5f));
            var t = Kit.Part(runRoot, Kit.RingFlat(.85f, 1, 48), mat, new Vector3(p.x, .08f, p.z), r0, default, false, "Welle");
            var c = Kit.C(col) * 1.5f;
            AddEffect(t, life, (fx, k) =>
            {
                float s = Mathf.Lerp(r0, r1, Mathf.Sqrt(k));
                fx.t.localScale = new Vector3(s, 1, s);
                c.a = .9f * (1 - k);
                fx.mat.SetColor("_BaseColor", c);
            }, mat);
        }

        void Hit(Vector3 p)
        {
            var mat = Kit.Own(Kit.Clear(0xff5a5a, .5f));
            var t = Kit.Part(runRoot, Kit.Sphere(16, 12), mat, p + Vector3.up * .5f, .8f, default, false, "Treffer");
            var c = Kit.C(0xff5a5a);
            AddEffect(t, .6f, (fx, k) => { fx.t.localScale = Vector3.one * (.8f + k * .8f); c.a = .5f * (1 - k); fx.mat.SetColor("_BaseColor", c); }, mat);
        }

        void Slash(Vector3 a, Vector3 b, bool crit)
        {
            int col = sim != null && Content.Hero(profile.hero).type == AttackType.Frost ? 0x9fe4ff : crit ? 0xffd24a : 0xffdcaa;
            var d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            var t = Kit.Part(runRoot, Kit.Cyl(1, 1, 1, 4), Kit.Glow(col, 2.2f), (a + b) / 2, new Vector3(.02f, d.magnitude, .02f), Quaternion.FromToRotation(Vector3.up, d.normalized), false, "Hieb");
            float len = d.magnitude;
            AddEffect(t, .14f, (fx, k) => { float w = .025f * (1 - k); fx.t.localScale = new Vector3(w, len, w); });
        }

        void Burst(Vector3 p, Color col, bool big)
        {
            int n = big ? 22 : 9;
            var mats = new[] { Kit.Glow(col, 1.6f), Kit.Glow(0xffe2a8, 2f) };
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2, sp = (big ? 2.2f : 1.2f) * (.5f + Random.value);
                var vel = new Vector3(Mathf.Cos(a) * sp, 1.5f + Random.value * 2, Mathf.Sin(a) * sp);
                var spin = Random.insideUnitSphere * 600f;
                float size = (big ? .09f : .05f);
                var t = Kit.Part(runRoot, Kit.Octa(1), mats[i % 3 == 0 ? 1 : 0], p, size, default, false, "Funke");
                AddEffect(t, .7f, (fx, k) =>
                {
                    float tt = k * .7f;
                    fx.t.position = p + new Vector3(vel.x * tt, vel.y * tt - 4.5f * tt * tt, vel.z * tt);
                    fx.t.rotation = Quaternion.Euler(spin * tt);
                    fx.t.localScale = Vector3.one * size * (1 - k);
                });
            }
        }

        // ---------- Darstellung ----------
        void Sync(Vec2 move, float t)
        {
            var hp = ToWorld(sim.heroPos);
            if (move.Length > .05f) heroTf.localRotation = Quaternion.Slerp(heroTf.localRotation, Quaternion.LookRotation(new Vector3(move.x, 0, -move.y)), .35f);
            heroTf.localPosition = hp;
            if (heroCrystal) heroCrystal.localRotation = Quaternion.Euler(0, t * 115f, 0);

            // Gegner
            var camRot = cam.transform.rotation;
            foreach (var e in sim.enemies)
            {
                if (!enemyViews.TryGetValue(e, out var v)) { v = EnemyModel.Build(e, runRoot); enemyViews[e] = v; }
                bool show = e.d > 0 && !(e.invis > 0);
                v.root.gameObject.SetActive(show);
                if (show) EnemyModel.Animate(v, e, ToWorld(sim.PosOf(e)), t, camRot);
            }
            List<Enemy> gone = null;
            foreach (var kv in enemyViews) if (!sim.enemies.Contains(kv.Key)) (gone ??= new List<Enemy>()).Add(kv.Key);
            if (gone != null)
                foreach (var e in gone)
                {
                    var v = enemyViews[e];
                    if (e.hp <= 0 && v.placed) Burst(v.root.position + Vector3.up * (e.fly ? 0 : .25f), v.color, e.boss > 0);
                    Destroy(v.root.gameObject);
                    enemyViews.Remove(e);
                }

            var alive = new HashSet<object>();
            // Geschosse
            foreach (var s in sim.shots)
            {
                alive.Add(s);
                if (!fxViews.TryGetValue(s, out var tr)) { tr = MakeShot(s); fxViews[s] = tr; shotOrigin[s] = ToWorld(s.pos); }
                var p = ToWorld(s.pos, .9f);
                var tgt = s.target != null ? ToWorld(sim.PosOf(s.target), .3f) : p + Vector3.forward;
                if (s.kind == "cat" && shotOrigin.TryGetValue(s, out var o))
                {
                    float a = Vector2.Distance(new Vector2(o.x, o.z), new Vector2(p.x, p.z)), b = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(tgt.x, tgt.z));
                    p.y = .9f + Mathf.Sin(a / Mathf.Max(.001f, a + b) * Mathf.PI) * 1.2f;
                }
                tr.position = p;
                if ((tgt - p).sqrMagnitude > 1e-5f) tr.rotation = Quaternion.LookRotation(tgt - p);
            }
            // Münzen und Skillpunkte
            foreach (var c in sim.drops)
            {
                alive.Add(c);
                var tr = FxObj(c, () => Kit.Part(runRoot, Kit.Cyl(.06f, .06f, .015f, 12), Kit.Lit(Kit.C(0xf2c14e), .3f, .8f, Kit.C(0x3a2a05) * 2f), Vector3.zero, 1f, default, true, "Münze"));
                var w = ToWorld(c.pos);
                tr.position = new Vector3(w.x, .12f + Mathf.Abs(Mathf.Sin(t * 5 + w.x)) * .08f, w.z);
                tr.rotation = Kit.Rot(Mathf.PI / 2, 0, t * 4);
            }
            foreach (var sp in sim.spDrops)
            {
                alive.Add(sp);
                var tr = FxObj(sp, () => Kit.Part(runRoot, Kit.Octa(.1f), Kit.Glow(0x6fe0d0, 2.4f), Vector3.zero, 1f, default, false, "Skillpunkt"));
                tr.position = ToWorld(sp.pos, .3f + Mathf.Sin(t * 4) * .06f);
                tr.rotation = Quaternion.Euler(0, t * 115f, 0);
            }
            // Geschütze
            foreach (var tu in sim.turrets)
            {
                alive.Add(tu);
                var tr = FxObj(tu, () =>
                {
                    if (tu.spirit) return Kit.Part(runRoot, Kit.Sphere(10, 8), Kit.Glow(0xff9a4a, 2.4f), Vector3.zero, .16f, default, false, "Ember-Geist");
                    var g = Kit.Group(runRoot, "Geschütz");
                    Kit.Part(g, Kit.Cyl(.16f, .2f, .25f, 8), Kit.Lit(0x5a5f66, .4f, .6f), new Vector3(0, .12f, 0));
                    Kit.Part(g, Kit.Box(.08f, .08f, .35f), Kit.Lit(0x3a3f46, .3f, .7f), new Vector3(0, .3f, .1f));
                    return g;
                });
                tr.position = ToWorld(tu.pos, tu.spirit ? .45f + Mathf.Sin(t * 5 + tu.pos.x) * .08f : 0);
                tr.rotation = Quaternion.Euler(0, t * 86f, 0);
            }
            // Flächen (Feuer, Eis, Pfeilhagel, Wirbel)
            foreach (var b in sim.burns)
            {
                alive.Add(b);
                int col = b.kind == "storm" ? 0x9fd8ff : b.kind == "whirl" ? 0xb070ff : b.kind == "hail" ? 0xffe2a8 : 0xff6a2a;
                if (!burnMats.TryGetValue(b, out var bm)) burnMats[b] = bm = Kit.Own(Kit.Clear(col, .3f, false, 1.3f));
                var tr = FxObj(b, () => Kit.Part(runRoot, Kit.DiscFlat(), bm, Vector3.zero, 1f, default, false, "Fläche"));
                float R = b.R / 80f;
                tr.position = ToWorld(b.pos, .05f);
                tr.localScale = new Vector3(R, 1, R);
                var cc = Kit.C(col) * 1.3f; cc.a = .15f + .15f * Mathf.Abs(Mathf.Sin(t * 6));
                bm.SetColor("_BaseColor", cc);
            }
            List<object> goneFx = null;
            foreach (var kv in fxViews) if (!alive.Contains(kv.Key)) (goneFx ??= new List<object>()).Add(kv.Key);
            if (goneFx != null)
                foreach (var k in goneFx)
                {
                    Destroy(fxViews[k].gameObject);
                    fxViews.Remove(k);
                    if (k is Shot s) shotOrigin.Remove(s);
                    if (k is Burn bb && burnMats.TryGetValue(bb, out var m)) { Destroy(m); burnMats.Remove(bb); }
                }

            // Gletscherwand
            if (sim.wall != null)
            {
                if (wallView == null)
                {
                    wallMat ??= Kit.Own(Kit.ClearLit(Kit.C(0xbfe8ff), .6f, Kit.C(0x1a4a66), .1f));
                    wallView = Kit.Part(runRoot, Kit.Box(1.1f, .6f, .18f), wallMat, Vector3.zero, 1f, default, false, "Eiswand");
                }
                Vec2 a = sim.path.PosAt(sim.wall.d - 8), b2 = sim.path.PosAt(sim.wall.d + 8);
                wallView.position = ToWorld(sim.path.PosAt(sim.wall.d), .3f);
                var dir = ToWorld(b2) - ToWorld(a);
                if (dir.sqrMagnitude > 1e-6f) wallView.rotation = Quaternion.LookRotation(dir);
                var wc = Kit.C(0xbfe8ff); wc.a = .55f + .1f * Mathf.Sin(t * 4);
                wallMat.SetColor("_BaseColor", wc);
            }
            else if (wallView != null) { Destroy(wallView.gameObject); wallView = null; }

            // Türme
            for (int i = 0; i < sim.plots.Count; i++)
            {
                var pl = sim.plots[i];
                plotViews[i].SetTower(pl.level, pl.kind);
                plotViews[i].Tick(t, i, pl.frozen > 0, pl.hold);
            }
        }

        Transform MakeShot(Shot s)
        {
            switch (s.kind)
            {
                case "cat": return Kit.Part(runRoot, Kit.Dodeca(.09f), Kit.Lit(0x59606a), Vector3.zero, 1f, default, true, "Stein");
                case "frost": return Kit.Part(runRoot, Kit.Octa(.06f), Kit.Glow(0xaee0ff, 2.2f), Vector3.zero, 1f, default, false, "Eis");
                case "fire": return Kit.Part(runRoot, Kit.Sphere(8, 6), Kit.Glow(0xff7a2a, 2.6f), Vector3.zero, .07f, default, false, "Feuer");
                default:
                    var g = Kit.Group(runRoot, "Pfeil");
                    Kit.Part(g, Kit.Cyl(.015f, .015f, .3f, 4), Kit.Glow(0xffe2a8, 1.6f), Vector3.zero, 1f, Kit.Rot(Mathf.PI / 2, 0, 0), false);
                    return g;
            }
        }

        Transform FxObj(object key, System.Func<Transform> make)
        {
            if (!fxViews.TryGetValue(key, out var tr)) { tr = make(); fxViews[key] = tr; }
            return tr;
        }
    }
}
