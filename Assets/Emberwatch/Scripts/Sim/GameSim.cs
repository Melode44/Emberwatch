using System;
using System.Collections.Generic;

namespace Emberwatch.Sim
{
    /// <summary>
    /// Ein Lauf als reine Simulation ohne Grafik: Wellen, Gegner, Held, Skills, Türme, Münzen, Skillpunkte.
    /// Portiert aus dem Browser-Prototyp (Version 9). Läuft auch im Test ohne Unity-Szene,
    /// damit der Balancing-Bot viele Läufe schnell durchrechnen kann.
    /// Mit Ausrüstung und Mythics sowie den Modi Ember-Sturm und Boss-Jagd.
    /// </summary>
    public partial class GameSim
    {
        public readonly HeroDef hero;
        public readonly RunMults m;
        public readonly Profile profile;
        public readonly PathTrack path = new PathTrack(Content.Path);
        readonly Random rng;

        public int wave, lives, coins, cleared, bossKills, kills;
        public int spRun, spPity;
        public Phase phase = Phase.Pause;
        public float timer = 2.5f, time;
        public bool over;
        public int bossesBeaten;

        // Modus
        public readonly RunMode mode;
        public int tier, huntBoss;      // Boss-Jagd: Stufe und Nebelfürst
        public float timeLeft;          // Ember-Sturm: Restzeit in echten Sekunden
        public bool build;              // Boss-Jagd: Bauphase vor dem Kampf
        public bool huntWon, timeUp;
        public int towersBuilt;
        int frostHits; float trailT;

        public Vec2 heroPos = Content.HeroStart;
        public float heroAtk;
        public bool heroMoving;
        public Plot onPlot;
        /// <summary>Letzter Angriff des Helden (für Animation): Ziel und ob kritisch.</summary>
        public Vec2 lastHitPos; public bool lastHitCrit; public int hitCounter;

        public readonly List<Enemy> enemies = new List<Enemy>();
        public readonly List<Shot> shots = new List<Shot>();
        public readonly List<CoinDrop> drops = new List<CoinDrop>();
        public readonly List<SpDrop> spDrops = new List<SpDrop>();
        public readonly List<Plot> plots = new List<Plot>();
        readonly Queue<string> queue = new Queue<string>(); // "boss:k" oder Gegnertyp
        float spawnT;

        public readonly List<SimEvent> events = new List<SimEvent>();
        readonly float flyLen = Vec2.Dist(Content.FlyStart, Content.FlyEnd);

        /// <summary>Lauf mit Spielstand (normales Spiel).</summary>
        public GameSim(Profile p, int seed = 1, RunMode mode = RunMode.Normal, int boss = 0, int huntTier = 0)
        {
            profile = p ?? new Profile();
            hero = Content.Hero(profile.hero);
            m = RunMults.From(profile.levels, hero, profile);
            rng = new Random(seed);
            lives = m.lives;
            coins = m.start;
            bossesBeaten = profile.bossesBeaten;
            spPity = profile.spPity;
            foreach (var (pos, cost) in Content.Plots) plots.Add(new Plot { pos = pos, baseCost = cost });
            for (int k = 1; k <= 10; k++) myths[k] = profile.HasMyth(k);
            InitSkills();
            this.mode = mode;
            if (mode == RunMode.Storm) { timeLeft = 600; timer = 2; }
            if (mode == RunMode.Hunt)
            {
                tier = Math.Max(1, huntTier); huntBoss = boss; wave = boss * 10 - 1;
                coins = Gear.HuntCoins(boss, m); timer = 60; build = true;
            }
        }

        /// <summary>Hat der Spieler einen mythischen Gegenstand von Nebelfürst k angelegt?</summary>
        public bool Myth(int k) => k > 0 && k < myths.Length && myths[k];
        readonly bool[] myths = new bool[11];

        /// <summary>Boss-Jagd: Bauphase sofort beenden ("Los").</summary>
        public void EndBuild() { if (build) { timer = 0; build = false; } }

        /// <summary>Lauf nur mit Upgrade-Stufen (für Tests und den Balancing-Bot).</summary>
        public GameSim(Levels levels, string heroId = "waechterin", int seed = 1, int bossesBeaten = 0)
            : this(new Profile { levels = levels ?? new Levels(), hero = heroId, bossesBeaten = bossesBeaten }, seed) { }

        // ---------- Hilfen ----------
        public Vec2 PosOf(Enemy e)
        {
            if (e.fly)
            {
                float t = Math.Min(1f, e.d / flyLen);
                return Content.FlyStart + (Content.FlyEnd - Content.FlyStart) * t;
            }
            return path.PosAt(e.d);
        }

        public static bool Targetable(Enemy e) => e.hp > 0 && !(e.invis > 0) && e.d > 0;
        void Emit(SimEventKind k, Vec2 p, int v = 0, string text = null) => events.Add(new SimEvent { kind = k, pos = p, value = v, text = text });
        float Rand() => (float)rng.NextDouble();

        /// <summary>Skillpunkt-Chance: wird mit jedem Punkt seltener (2 % × 0,868^Punkte).</summary>
        public float SpChance() => .02f * (float)Math.Pow(.868, profile.sp + spRun);

        // ---------- Wellen ----------
        void BuildWave(int n)
        {
            queue.Clear();
            if (n % 10 == 0)
            {
                queue.Enqueue("boss:" + (n / 10));
                for (int i = 0; i < Balance.CountN(n) / 3; i++) queue.Enqueue("schlurfer");
                return;
            }
            var special = new List<string>();
            foreach (var (w, t) in Content.Unlocks) if (n >= w) special.Add(t);
            int c = Balance.CountN(n);
            for (int i = 0; i < c; i++)
            {
                string t = "schlurfer";
                if (i % 2 == 1 && special.Count > 0) t = special[((i - 1) / 2 + n) % special.Count];
                queue.Enqueue(t);
            }
        }

        public Enemy Spawn(string item, float d = 0, float hpMul = 1, float r = 0, bool child = false)
        {
            int n = wave;
            if (item.StartsWith("boss:"))
            {
                int k = int.Parse(item.Substring(5));
                int b = (k - 1) % 10 + 1;
                float hp = Balance.BossHp(k, n, mode == RunMode.Hunt ? tier : 0);
                var e = new Enemy { boss = k, name = Content.Bosses[(k - 1) % Content.Bosses.Length], hp = hp, max = hp, speed = 26, d = 0, r = 26, coins = 20 * Balance.CoinN(n), elite = true };
                if (b == 10)
                {
                    var pool = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
                    while (e.tricks.Count < 3) { int i = rng.Next(pool.Count); e.tricks.Add(pool[i]); pool.RemoveAt(i); }
                }
                else e.tricks.Add(b);
                if (k > 10) foreach (int x in new[] { 4, 2, 6 }) if (!e.tricks.Contains(x)) { e.tricks.Add(x); break; }
                e.heads = e.tricks.Contains(9) ? 3 : 0;
                enemies.Add(e);
                Emit(SimEventKind.BossAppears, PosOf(e), k, e.name);
                return e;
            }
            var t = Content.Enemies[item];
            float h = Balance.HpN(n) * t.hp * hpMul;
            var en = new Enemy
            {
                type = t, hp = h, max = h, speed = t.speed, d = d, r = r > 0 ? r : t.r, coins = Balance.CoinN(n) * t.coins,
                elite = t.elite, armor = t.armor, heal = t.heal, fly = t.fly, split = t.split && !child, phase = t.phase, child = child,
                trickT = Rand() * 4,
            };
            enemies.Add(en);
            return en;
        }

        // ---------- Schaden ----------
        public void Damage(Enemy e, float a, bool fromTower = false)
        {
            if (e.hp <= 0) return;
            if (e.root > 0 && (Act("ban", 3) || (e.frozen && Act("nova", 3)))) a *= 1.4f;
            if (e.marked > 0) a *= Act("mark", 2) ? 1.75f : 1.5f;
            bool kk = fromTower && Myth(2); // Kolosskern
            if (e.armor && fromTower) a *= kk ? .8f : .4f;
            if (e.tricks.Contains(2) && e.hp > e.max * .8f) a *= kk ? 1 : .5f; // Aschenkoloss: Schild
            if (e.tricks.Contains(8) && fromTower) // Spiegelwächter: Turmschaden kommt auf die Bastion zurück
            {
                e.reflect += a; float step = e.max * .1f;
                while (e.reflect >= step) { e.reflect -= step; lives -= 1; Emit(SimEventKind.Leak, Content.Bastion, 1); }
            }
            e.hp -= a;
            if (e.tricks.Contains(5) && !e.splitDone && e.hp > 0 && e.hp <= e.max * .5f) // Grabfürst teilt sich
            {
                e.splitDone = true; e.max /= 2;
                var tw = e.Clone();
                tw.tricks = new List<int>(e.tricks); tw.d = Math.Max(1, e.d - 30); tw.twin = true;
                enemies.Add(tw);
                Emit(SimEventKind.BossTrick, PosOf(e), 5, e.name + " teilt sich in zwei Hälften");
            }
            if (e.heads > 0 && e.hp > 0) // Nebelhydra: jedes Drittel ist ein Kopf, der nachwächst
            {
                float per = e.max / 3; int left = (int)Math.Ceiling(e.hp / per - 1e-6);
                if (left < e.heads) { e.heads = left; e.headT = 10; e.headFloor = left * per; }
            }
            if (e.hp <= 0) Kill(e);
        }

        void Kill(Enemy e)
        {
            var p = PosOf(e);
            if (!e.twin) kills++;
            if (e.marked > 0 && Act("mark", 3))
            {
                Enemy t = null;
                foreach (var o in enemies) if (o != e && Targetable(o) && (t == null || o.hp > t.hp)) t = o;
                if (t != null) t.marked = e.marked;
            }
            if (e.split)
                for (int i = 0; i < 2; i++) Spawn("flitzer", Math.Max(1, e.d - 6 - i * 10), .8f, 9, true);
            if (e.boss == 0 && Myth(5)) // Grabsiegel: Explosion mit 10 % des Lebens
            {
                float dm = e.max * .1f;
                Emit(SimEventKind.Boom, p);
                foreach (var o in enemies.ToArray())
                    if (o != e && o.hp > 0 && o.d > 0 && Vec2.Dist(PosOf(o), p) <= 60 + o.r) Damage(o, dm);
            }
            int v = Math.Max(1, (int)Math.Round(e.coins * m.coin));
            int pieces = Math.Min(6, v);
            for (int i = 0; i < pieces; i++)
            {
                int val = v / pieces + (i < v % pieces ? 1 : 0);
                drops.Add(new CoinDrop { pos = new Vec2(p.x + (Rand() - .5f) * 28, p.y + (Rand() - .5f) * 28), value = val });
            }
            if (e.boss > 0 && e.twin) { Emit(SimEventKind.EnemyDied, p); return; }
            if (e.boss > 0)
            {
                bossKills++;
                if (e.boss > bossesBeaten)
                {
                    bossesBeaten = e.boss;
                    for (int i = 0; i < 3; i++) spDrops.Add(new SpDrop { pos = new Vec2(p.x + (i - 1) * 24, p.y - 10) });
                }
                else if (Rand() < SpChance() * 4) spDrops.Add(new SpDrop { pos = p });
                Emit(SimEventKind.BossDied, p, e.boss, e.name);
            }
            else
            {
                float ch = SpChance() * (e.elite ? 4 : 1);
                spPity++;
                float pity = 3 / SpChance();
                if (Rand() < ch || spPity >= pity) { spDrops.Add(new SpDrop { pos = p }); spPity = 0; }
                Emit(SimEventKind.EnemyDied, p);
            }
        }

        // ---------- Bosstricks ----------
        void BossTricks(Enemy e, float dt)
        {
            var T = e.tricks;
            e.trickT += dt; e.t2 += dt;
            if (e.invis > 0) e.invis -= dt;
            if (e.sprint > 0) e.sprint -= dt;
            if (T.Contains(1) && e.trickT >= 10) // Grauhirte ruft seine Herde
            {
                e.trickT = 0;
                for (int i = 0; i < 5; i++) Spawn("schlurfer", Math.Max(1, e.d - 8 - i * 14));
            }
            if (T.Contains(3) && e.t2 % 15 < dt) e.invis = 3;  // Nebelweberin verschwindet
            if (T.Contains(4) && e.t2 % 12 < dt) e.sprint = 3; // Sturmreiter sprintet
            if (T.Contains(6) && e.t2 % 8 < dt)                // Frostmaul friert den nächsten Turm ein
            {
                var p = PosOf(e); Plot best = null; float bd = 1e9f;
                foreach (var pl in plots) { if (pl.level == 0) continue; float d = Vec2.Dist(pl.pos, p); if (d < bd) { bd = d; best = pl; } }
                if (best != null) { best.frozen = 4; Emit(SimEventKind.BossTrick, best.pos, 6); }
            }
            if (T.Contains(7)) // Funkenfresser frisst Münzen und heilt sich
            {
                var p = PosOf(e);
                foreach (var c in drops) if (!c.got && Vec2.Dist(c.pos, p) < 80) { c.got = true; e.hp = Math.Min(e.max, e.hp + e.max * .02f); }
                drops.RemoveAll(c => c.got);
            }
            if (e.heads > 0 && e.headT > 0)
            {
                e.headT -= dt;
                if (e.headT <= 0 && e.heads < 3) { e.heads++; e.hp = Math.Min(e.max, e.headFloor + e.max / 3); Emit(SimEventKind.BossTrick, PosOf(e), 9); }
            }
        }

        // ---------- Hauptschritt ----------
        /// <summary>Ein Simulationsschritt. move = Laufrichtung des Helden, Länge 0..1.</summary>
        public void Step(float dt, Vec2 move)
        {
            if (over) return;
            events.Clear();
            time += dt;

            // Held bewegen
            float ml = move.Length;
            heroMoving = ml > .05f;
            if (heroMoving)
            {
                if (ml > 1) move = move * (1 / ml);
                heroPos += move * (m.heroSpeed * dt);
                heroPos.x = Math.Max(16, Math.Min(Balance.FieldW - 16, heroPos.x));
                heroPos.y = Math.Max(40, Math.Min(Balance.FieldH - 16, heroPos.y));
            }

            // Wellen
            if (phase == Phase.Pause)
            {
                timer -= dt;
                if (timer <= 0)
                {
                    wave++; BuildWave(wave); phase = Phase.Spawn; spawnT = 0;
                    if (wave % 10 != 0) Emit(SimEventKind.WaveStart, Content.Bastion, wave);
                }
            }
            if (phase == Phase.Spawn)
            {
                spawnT -= dt;
                if (spawnT <= 0 && queue.Count > 0)
                {
                    Spawn(queue.Dequeue());
                    spawnT = queue.Count > 0 && queue.Peek().StartsWith("boss:") ? 0 : .55f;
                }
                if (queue.Count == 0) phase = Phase.Fight;
            }
            if (phase == Phase.Fight && enemies.Count == 0)
            {
                cleared = wave; phase = Phase.Pause; timer = mode == RunMode.Storm ? 1.5f : 5;
                if (mode == RunMode.Hunt) { over = true; huntWon = true; Emit(SimEventKind.HuntWon, Content.Bastion, huntBoss); return; }
            }
            if (phase == Phase.Pause && build && timer <= 0) build = false;
            if (mode == RunMode.Storm)
            {
                timeLeft -= dt / Balance.BaseSpeed;
                if (timeLeft <= 0) { timeLeft = 0; over = true; timeUp = true; Emit(SimEventKind.TimeUp, Content.Bastion, cleared); return; }
            }
            SkillsPreStep(dt);

            // Gegner
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e.hp <= 0) continue;
                if (e.slow > 0) e.slow -= dt;
                if (e.marked > 0) e.marked -= dt;
                if (e.poison > 0) { e.poison -= dt; Damage(e, e.poisonDps * dt); if (e.hp <= 0) continue; }
                float sp = e.speed * (e.slow > 0 ? .6f : 1) * (e.sprint > 0 ? 2 : 1) * (e.poison > 0 && Act("poison", 3) ? .75f : 1);
                if (e.root > 0) { e.root -= dt; if (e.root <= 0) e.frozen = false; }
                else
                {
                    var w = wall;
                    if (w != null && w.t > 0 && !e.fly && (e.boss == 0 || w.stopsBosses) && e.d <= w.d && e.d + sp * dt >= w.d - 12)
                    { e.d = Math.Max(e.d, w.d - 12); if (w.dps > 0) Damage(e, w.dps * dt); }
                    else e.d += sp * dt;
                }
                if (e.boss > 0) BossTricks(e, dt);
                if (e.heal)
                {
                    var a = PosOf(e);
                    foreach (var o in enemies)
                        if (o != e && o.hp > 0 && o.boss == 0 && o.d > 0 && Vec2.Dist(a, PosOf(o)) < 75)
                            o.hp = Math.Min(o.max, o.hp + o.max * .04f * dt);
                }
                if (e.phase) { e.trickT += dt; if (e.invis > 0) e.invis -= dt; if (e.trickT >= 4) { e.trickT = 0; e.invis = 1.2f; } }
                if (e.d >= (e.fly ? flyLen : path.Length))
                {
                    e.hp = 0; e.leaked = true; lives -= e.boss > 0 ? 10 : 1;
                    Emit(SimEventKind.Leak, Content.Bastion, e.boss > 0 ? 10 : 1);
                }
            }
            enemies.RemoveAll(e => e.hp <= 0);
            if (wall != null) { wall.t -= dt; if (wall.t <= 0) wall = null; }
            if (lives <= 0) { over = true; Emit(SimEventKind.RunOver, Content.Bastion, cleared); return; }

            HeroAttack(dt);
            Plots(dt);
            Turrets(dt);
            Shots(dt);
            Collect(dt);
            SkillsPostStep(dt);
        }

        void HeroAttack(float dt)
        {
            heroAtk -= dt;
            if (heroAtk > 0) return;
            float rng2 = hero.range * (Buff("eagle") ? 1.5f : 1);
            Enemy best = null; float bd = 1e9f;
            foreach (var e in enemies)
            {
                if (!Targetable(e)) continue;
                float dd = Vec2.Dist(PosOf(e), heroPos) - e.r;
                if (dd < rng2 && dd < bd) { bd = dd; best = e; }
            }
            if (best == null) return;
            var p = PosOf(best);
            float d = hero.dmg * m.hero * (Buff("overload") && Act("overload", 3) ? 1.5f : 1);
            bool crit = hero.crit > 0 && Rand() < (Buff("eagle") ? 1 : hero.crit);
            if (crit) d *= 2;
            void Hit(Enemy e, float dd)
            {
                Damage(e, dd * (e.boss > 0 ? hero.bossMul : 1));
                if (hero.slow > 0) e.slow = hero.slow;
                if (Buff("poison")) { e.poison = 4; e.poisonDps = 15 * m.hero * (Act("poison", 1) ? 1.5f : 1); }
            }
            Hit(best, d);
            if (hero.splash > 0)
                foreach (var e in enemies.ToArray())
                    if (e != best && Targetable(e) && !e.fly && Vec2.Dist(PosOf(e), p) <= hero.splash + e.r) Hit(e, d * .6f);
            int chain = hero.chain + (Buff("soul") && Act("soul", 3) ? 2 : 0);
            if (chain > 0)
            {
                var from = best; var done = new List<Enemy> { best };
                for (int i = 0; i < chain; i++)
                {
                    Enemy nx = null; float nd = 130;
                    var fp = PosOf(from);
                    foreach (var e in enemies)
                    {
                        if (done.Contains(e) || !Targetable(e)) continue;
                        float dd = Vec2.Dist(PosOf(e), fp);
                        if (dd < nd) { nd = dd; nx = e; }
                    }
                    if (nx == null) break;
                    Hit(nx, d * .7f); done.Add(nx); from = nx;
                }
            }
            lastHitPos = p; lastHitCrit = crit; hitCounter++;
            Emit(SimEventKind.HeroHit, p, crit ? 1 : 0);
            float r = hero.rate;
            if (Buff("horn") && Act("horn", 2)) r *= .5f;
            if (Buff("eagle") && Act("eagle", 3)) r *= .5f;
            if (Buff("haste")) r *= .5f;
            heroAtk = r;
        }

        public int UnlockedTowerCount()
        {
            int n = 0;
            foreach (var t in Content.Towers.Values) if (bossesBeaten >= t.unlockBoss) n++;
            return n;
        }

        /// <summary>Baut auf dem Platz, auf dem der Held steht, eine bestimmte Turmart (wenn mehrere freigeschaltet sind).</summary>
        public bool BuildKind(string kind)
        {
            var pl = onPlot;
            if (over || pl == null || pl.level != 0 || !Content.Towers.ContainsKey(kind)) return false;
            if (bossesBeaten < Content.Towers[kind].unlockBoss || coins < pl.Cost) return false;
            coins -= pl.Cost; pl.kind = kind; pl.level = 1; towersBuilt++;
            Emit(SimEventKind.TowerBuilt, pl.pos, 1, kind);
            return true;
        }

        public float TowerBuff()
        {
            float b = 1;
            if (Buff("horn") && Act("horn", 3)) b *= 1.5f;
            if (Buff("eagle") && Act("eagle", 2)) b *= 1.25f;
            if (Buff("soul") && Act("soul", 2)) b *= 1.25f;
            if (Buff("overload")) b *= 2;
            return b;
        }

        public float TowerRate()
        {
            float r = 1;
            if (Buff("horn")) r *= .5f;
            if (Buff("soul")) r *= .8f;
            if (Buff("overload") && Act("overload", 2)) r *= .7f;
            return r;
        }

        void Plots(float dt)
        {
            onPlot = null;
            bool pick = UnlockedTowerCount() > 1;
            foreach (var pl in plots)
            {
                pl.cd -= dt;
                bool on = Vec2.Dist(heroPos, pl.pos) < 30;
                if (on) onPlot = pl;
                if (pl.frozen > 0) { pl.frozen -= dt; pl.cd = Math.Max(pl.cd, .1f); }
                bool needsChoice = pl.level == 0 && pick;
                if (on && !heroMoving && pl.level < Balance.TowerMaxLevel && coins >= pl.Cost && !needsChoice)
                {
                    if (pl.kind == null) pl.kind = "bow";
                    pl.hold += dt;
                    if (pl.hold >= 1)
                    {
                        coins -= pl.Cost; pl.level++; pl.hold = 0; towersBuilt++;
                        Emit(pl.level == 1 ? SimEventKind.TowerBuilt : SimEventKind.TowerUpgraded, pl.pos, pl.level, pl.kind);
                    }
                }
                else pl.hold = Math.Max(0, pl.hold - dt * 2);

                if (pl.level > 0 && pl.cd <= 0)
                {
                    var T = Content.Towers[pl.kind];
                    Enemy best = null; float bd = -1;
                    foreach (var e in enemies)
                    {
                        if (!Targetable(e) || (T.groundOnly && e.fly)) continue;
                        if (Vec2.Dist(PosOf(e), pl.pos) <= T.range + e.r && e.d > bd) { bd = e.d; best = e; }
                    }
                    if (best != null)
                    {
                        float mul = Balance.TowerLevelMul(pl.level) * m.tower * TowerBuff();
                        shots.Add(new Shot { pos = new Vec2(pl.pos.x, pl.pos.y - 18), target = best, kind = pl.kind, dmg = T.dmg * mul, bossDmg = T.bossDmg * mul });
                        if (pl.kind == "bow" && Myth(9)) // Hydrazahn: zwei weitere Pfeile
                        {
                            int extra = 0;
                            foreach (var e in enemies)
                            {
                                if (extra >= 2) break;
                                if (e == best || !Targetable(e)) continue;
                                if (Vec2.Dist(PosOf(e), pl.pos) <= T.range + e.r) { shots.Add(new Shot { pos = new Vec2(pl.pos.x, pl.pos.y - 18), target = e, kind = "bow", dmg = T.dmg * mul }); extra++; }
                            }
                        }
                        Emit(SimEventKind.TowerShot, pl.pos, 0, pl.kind);
                        pl.cd = T.rate * TowerRate();
                    }
                }
            }
        }

        void Shots(float dt)
        {
            foreach (var s in shots)
            {
                if (s.target.hp <= 0) { s.dead = true; continue; }
                var p = PosOf(s.target);
                var delta = p - s.pos; float l = delta.Length, st = 650 * dt;
                if (l <= st + s.target.r * .5f)
                {
                    var T = Content.Towers[s.kind];
                    if (T.splash > 0)
                    {
                        foreach (var e in enemies.ToArray())
                            if (e.hp > 0 && e.d > 0 && !e.fly && Vec2.Dist(PosOf(e), p) <= T.splash + e.r) Damage(e, s.dmg, true);
                    }
                    else
                    {
                        Damage(s.target, s.target.boss > 0 && s.bossDmg > 0 ? s.bossDmg : s.dmg, true);
                        if (T.slow > 0 || Buff("soul")) s.target.slow = T.slow > 0 ? T.slow : 1.5f;
                        if (s.kind == "frost" && Myth(6) && ++frostHits % 5 == 0) s.target.root = Math.Max(s.target.root, 1); // Frostzahn
                    }
                    s.dead = true;
                }
                else s.pos += delta * (st / l);
            }
            shots.RemoveAll(s => s.dead);
        }

        void Collect(float dt)
        {
            bool mag = Buff("magnet");
            foreach (var c in drops)
            {
                var delta = heroPos - c.pos; float l = delta.Length;
                if (l < 16)
                {
                    c.got = true;
                    int v = mag && Act("magnet", 2) ? (int)Math.Ceiling(c.value * 1.25f) : c.value;
                    if (Buff("vein")) v = (int)Math.Ceiling(v * 1.5f);
                    coins += v;
                    Emit(SimEventKind.CoinPicked, c.pos, v);
                    if (Myth(7)) foreach (var k in new List<string>(cds.Keys)) cds[k] = Math.Max(0, cds[k] - .2f); // Fressring
                }
                else if (l < (mag ? 5000 : m.magnet)) { float st = Math.Min((mag ? 900 : 520) * dt, l); c.pos += delta * (st / l); }
            }
            drops.RemoveAll(c => c.got);

            bool spMag = mag && Act("magnet", 3);
            foreach (var s in spDrops)
            {
                var delta = heroPos - s.pos; float l = delta.Length;
                if (l < 16) { s.got = true; spRun++; Emit(SimEventKind.SkillPicked, s.pos, 1); }
                else if (l < (spMag ? 5000 : m.magnet)) { float st = Math.Min((spMag ? 900 : 520) * dt, l); s.pos += delta * (st / l); }
            }
            spDrops.RemoveAll(s => s.got);
        }
    }
}
