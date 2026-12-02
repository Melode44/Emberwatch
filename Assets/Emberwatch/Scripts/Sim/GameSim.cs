using System;
using System.Collections.Generic;

namespace Emberwatch.Sim
{
    /// <summary>
    /// Ein Lauf als reine Simulation ohne Grafik: Wellen, Gegner, Held, Türme, Münzen.
    /// Portiert aus dem Browser-Prototyp. Läuft auch im Test ohne Unity-Szene,
    /// damit der Balancing-Bot tausende Läufe schnell durchrechnen kann.
    /// Fehlt noch: Skills, Bosstricks 5–10, Gear, Ember-Sturm und Boss-Jagd.
    /// </summary>
    public class GameSim
    {
        public readonly HeroDef hero;
        public readonly RunMults m;
        public readonly PathTrack path = new PathTrack(Content.Path);
        readonly Random rng;

        public int wave, lives, coins, cleared, bossKills, kills;
        public Phase phase = Phase.Pause;
        public float timer = 2.5f, time;
        public bool over;
        public int bossesBeaten; // für Turm-Freischaltungen

        public Vec2 heroPos = Content.HeroStart;
        public float heroAtk;
        public bool heroMoving;
        public Plot onPlot;

        public readonly List<Enemy> enemies = new List<Enemy>();
        public readonly List<Shot> shots = new List<Shot>();
        public readonly List<CoinDrop> drops = new List<CoinDrop>();
        public readonly List<Plot> plots = new List<Plot>();
        readonly Queue<string> queue = new Queue<string>(); // "boss:k" oder Gegnertyp
        float spawnT;

        public readonly List<SimEvent> events = new List<SimEvent>();
        readonly float flyLen = Vec2.Dist(Content.FlyStart, Content.FlyEnd);

        public GameSim(Levels levels, string heroId = "waechterin", int seed = 1, int bossesBeaten = 0)
        {
            hero = Content.Hero(heroId);
            m = RunMults.From(levels ?? new Levels(), hero);
            rng = new Random(seed);
            lives = m.lives;
            coins = m.start;
            this.bossesBeaten = bossesBeaten;
            foreach (var (pos, cost) in Content.Plots) plots.Add(new Plot { pos = pos, baseCost = cost });
        }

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

        static bool Targetable(Enemy e) => e.hp > 0 && !(e.invis > 0) && e.d > 0;
        void Emit(SimEventKind k, Vec2 p, int v = 0, string text = null) => events.Add(new SimEvent { kind = k, pos = p, value = v, text = text });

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
                float hp = Balance.BossHp(k, n);
                var e = new Enemy { boss = k, name = Content.Bosses[(k - 1) % Content.Bosses.Length], hp = hp, max = hp, speed = 26, d = 0, r = 26, coins = 20 * Balance.CoinN(n), elite = true };
                e.tricks.Add(b);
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
                trickT = (float)rng.NextDouble() * 4,
            };
            enemies.Add(en);
            return en;
        }

        // ---------- Schaden ----------
        public void Damage(Enemy e, float a, bool fromTower = false)
        {
            if (e.hp <= 0) return;
            if (e.armor && fromTower) a *= .4f;
            if (e.tricks.Contains(2) && e.hp > e.max * .8f) a *= .5f; // Aschenkoloss: Schild
            e.hp -= a;
            if (e.hp <= 0) Kill(e);
        }

        void Kill(Enemy e)
        {
            var p = PosOf(e);
            kills++;
            if (e.split)
                for (int i = 0; i < 2; i++) Spawn("flitzer", Math.Max(1, e.d - 6 - i * 10), .8f, 9, true);
            int v = Math.Max(1, (int)Math.Round(e.coins * m.coin));
            int pieces = Math.Min(6, v);
            for (int i = 0; i < pieces; i++)
            {
                int val = v / pieces + (i < v % pieces ? 1 : 0);
                drops.Add(new CoinDrop { pos = new Vec2(p.x + ((float)rng.NextDouble() - .5f) * 28, p.y + ((float)rng.NextDouble() - .5f) * 28), value = val });
            }
            if (e.boss > 0)
            {
                bossKills++;
                if (e.boss > bossesBeaten) bossesBeaten = e.boss;
                Emit(SimEventKind.BossDied, p, e.boss, e.name);
            }
            else Emit(SimEventKind.EnemyDied, p);
        }

        // ---------- Bosstricks (1–4 portiert, 5–10 folgen) ----------
        void BossTricks(Enemy e, float dt)
        {
            e.trickT += dt; e.t2 += dt;
            if (e.invis > 0) e.invis -= dt;
            if (e.sprint > 0) e.sprint -= dt;
            if (e.tricks.Contains(1) && e.trickT >= 10) // Grauhirte ruft seine Herde
            {
                e.trickT = 0;
                for (int i = 0; i < 5; i++) Spawn("schlurfer", Math.Max(1, e.d - 8 - i * 14));
            }
            if (e.tricks.Contains(3) && e.t2 % 15 < dt) e.invis = 3; // Nebelweberin verschwindet
            if (e.tricks.Contains(4) && e.t2 % 12 < dt) e.sprint = 3; // Sturmreiter sprintet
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
                cleared = wave; phase = Phase.Pause; timer = 5;
            }

            // Gegner
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e.hp <= 0) continue;
                if (e.slow > 0) e.slow -= dt;
                float sp = e.speed * (e.slow > 0 ? .6f : 1) * (e.sprint > 0 ? 2 : 1);
                e.d += sp * dt;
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
            if (lives <= 0) { over = true; Emit(SimEventKind.RunOver, Content.Bastion, cleared); return; }

            HeroAttack(dt);
            Plots(dt);
            Shots(dt);
            CollectCoins(dt);
        }

        void HeroAttack(float dt)
        {
            heroAtk -= dt;
            if (heroAtk > 0) return;
            Enemy best = null; float bd = 1e9f;
            foreach (var e in enemies)
            {
                if (!Targetable(e)) continue;
                float dd = Vec2.Dist(PosOf(e), heroPos) - e.r;
                if (dd < hero.range && dd < bd) { bd = dd; best = e; }
            }
            if (best == null) return;
            var p = PosOf(best);
            float d = hero.dmg * m.hero;
            bool crit = hero.crit > 0 && rng.NextDouble() < hero.crit;
            if (crit) d *= 2;
            void Hit(Enemy e, float dd)
            {
                Damage(e, dd * (e.boss > 0 ? hero.bossMul : 1));
                if (hero.slow > 0) e.slow = hero.slow;
            }
            Hit(best, d);
            if (hero.splash > 0)
                foreach (var e in enemies.ToArray())
                    if (e != best && Targetable(e) && !e.fly && Vec2.Dist(PosOf(e), p) <= hero.splash + e.r) Hit(e, d * .6f);
            if (hero.chain > 0)
            {
                var from = best; var done = new List<Enemy> { best };
                for (int i = 0; i < hero.chain; i++)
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
            Emit(SimEventKind.HeroHit, p, crit ? 1 : 0);
            heroAtk = hero.rate;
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
            coins -= pl.Cost; pl.kind = kind; pl.level = 1;
            Emit(SimEventKind.TowerBuilt, pl.pos, 1, kind);
            return true;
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
                bool needsChoice = pl.level == 0 && pick;
                if (on && !heroMoving && pl.level < Balance.TowerMaxLevel && coins >= pl.Cost && !needsChoice)
                {
                    if (pl.kind == null) pl.kind = "bow";
                    pl.hold += dt;
                    if (pl.hold >= 1)
                    {
                        coins -= pl.Cost; pl.level++; pl.hold = 0;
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
                        float mul = Balance.TowerLevelMul(pl.level) * m.tower;
                        shots.Add(new Shot { pos = new Vec2(pl.pos.x, pl.pos.y - 18), target = best, kind = pl.kind, dmg = T.dmg * mul, bossDmg = T.bossDmg * mul });
                        Emit(SimEventKind.TowerShot, pl.pos, 0, pl.kind);
                        pl.cd = T.rate;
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
                        if (T.slow > 0) s.target.slow = T.slow;
                    }
                    s.dead = true;
                }
                else s.pos += delta * (st / l);
            }
            shots.RemoveAll(s => s.dead);
        }

        void CollectCoins(float dt)
        {
            foreach (var c in drops)
            {
                var delta = heroPos - c.pos; float l = delta.Length;
                if (l < 16) { c.got = true; coins += c.value; Emit(SimEventKind.CoinPicked, c.pos, c.value); }
                else if (l < m.magnet) { float st = Math.Min(520 * dt, l); c.pos += delta * (st / l); }
            }
            drops.RemoveAll(c => c.got);
        }
    }
}
