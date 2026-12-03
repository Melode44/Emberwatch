using System;
using System.Collections.Generic;

namespace Emberwatch.Sim
{
    /// <summary>Skills, Abklingzeiten, Buffs, Flächen, Geschütze und Eiswand.</summary>
    public partial class GameSim
    {
        public string[] slots = new string[3];
        string echoId; float echoT;
        public readonly Dictionary<string, float> cds = new Dictionary<string, float>();
        public readonly Dictionary<string, float> buffs = new Dictionary<string, float>();
        public readonly List<Burn> burns = new List<Burn>();
        public readonly List<Turret> turrets = new List<Turret>();
        public IceWall wall;
        public int skillsUsed;

        void InitSkills()
        {
            var s = profile.Slots(hero.id);
            int n = profile.SkillSlots;
            for (int i = 0; i < 3; i++) slots[i] = i < n && s[i] != null && profile.SkillUnlocked(s[i]) && SkillBook.Get(s[i])?.hero == hero.id ? s[i] : null;
        }

        /// <summary>Hat der Skill den Knoten k (0..3) im Baum?</summary>
        public bool Has(string skill, int k) => profile.Has(skill, k);
        /// <summary>Wie Has, gilt aber nur, wenn der Skill zum gespielten Helden gehört.</summary>
        public bool Act(string skill, int k) { var s = SkillBook.Get(skill); return s != null && s.hero == hero.id && Has(skill, k); }
        public bool Buff(string k) => buffs.TryGetValue(k, out var v) && v > 0;
        void SetBuff(string k, float t) => buffs[k] = t;

        public float CdOf(string id)
        {
            var s = SkillBook.Get(id);
            return s.cd * (Has(id, s.cdNode) ? s.cdFactor : 1) * (1 - profile.GearStat("helm") / 100f);
        }

        public float CdLeft(string id) => id != null && cds.TryGetValue(id, out var v) ? v : 0;

        /// <summary>Skill im Platz 0 oder 1 auslösen. Gibt false zurück, wenn er noch abklingt.</summary>
        public bool UseSkill(int slot)
        {
            if (over || slot < 0 || slot >= slots.Length) return false;
            var id = slots[slot];
            if (id == null || CdLeft(id) > 0) return false;
            cds[id] = CdOf(id);
            skillsUsed++;
            CastSkill(id);
            if (Myth(8)) { echoId = id; echoT = .5f; } // Spiegelsplitter
            Emit(SimEventKind.SkillCast, heroPos, slot, id);
            return true;
        }

        List<Enemy> Live() { var l = new List<Enemy>(); foreach (var e in enemies) if (Targetable(e)) l.Add(e); return l; }
        List<Enemy> Near(Vec2 c, float R) { var l = new List<Enemy>(); foreach (var e in enemies) if (Targetable(e) && Vec2.Dist(PosOf(e), c) <= R + e.r) l.Add(e); return l; }
        Enemy Nearest(float R)
        {
            Enemy b = null; float bd = 1e9f;
            foreach (var e in Live()) { float d = Vec2.Dist(PosOf(e), heroPos); if (d < bd && d < R) { bd = d; b = e; } }
            return b;
        }
        static bool Active(Enemy e) => e.hp > 0 && e.d > 0;

        public void CastSkill(string id, float mul = 1)
        {
            var h = heroPos; float mh = m.hero * mul;
            switch (id)
            {
                case "fire":
                {
                    float R = 135 * (Has(id, 1) ? 1.25f : 1), dmg = 150 * mh * (Has(id, 0) ? 1.3f : 1);
                    foreach (var e in enemies.ToArray()) if (Active(e) && Vec2.Dist(PosOf(e), h) <= R + e.r) Damage(e, dmg);
                    if (Has(id, 3)) burns.Add(new Burn { pos = h, R = R, t = 4, dps = 40 * mh, kind = "fire" });
                    if (Myth(4)) SetBuff("trail", 4); // Sturmsporen
                    break;
                }
                case "horn":
                    SetBuff("horn", 6 + (Has(id, 0) ? 2 : 0));
                    if (Myth(1)) for (int i = 0; i < 3; i++) // Hirtenhorn: drei Ember-Geister
                        turrets.Add(new Turret { pos = new Vec2(h.x + (float)Math.Cos(i * 2.1) * 40, h.y + (float)Math.Sin(i * 2.1) * 40), t = 6, dmg = 15 * m.hero, spirit = true });
                    break;
                case "magnet": SetBuff("magnet", 4 + (Has(id, 0) ? 2 : 0)); break;
                case "ban":
                {
                    float R = 120 * (Has(id, 1) ? 1.3f : 1), dur = 3 + (Has(id, 0) ? 1 : 0);
                    foreach (var e in enemies) if (Active(e) && Vec2.Dist(PosOf(e), h) <= R + e.r) e.root = dur;
                    if (Myth(3)) foreach (var e in enemies) // Weberschleier: zurückziehen
                        if (Active(e) && !e.fly && Vec2.Dist(PosOf(e), h) <= R + e.r) e.d = Math.Max(1, e.d - 45);
                    break;
                }
                case "hail":
                {
                    var t = Nearest(320); var p = t != null ? PosOf(t) : h;
                    burns.Add(new Burn { pos = p, R = 110, t = 3 + (Has(id, 1) ? 1 : 0), dps = 60 * mh * (Has(id, 0) ? 1.3f : 1), slow = Has(id, 3), kind = "hail" });
                    break;
                }
                case "net":
                {
                    int n = 6 + (Has(id, 1) ? 3 : 0); float dur = 3 + (Has(id, 0) ? 1 : 0);
                    var l = Live(); l.Sort((a, b) => b.d.CompareTo(a.d));
                    for (int i = 0; i < Math.Min(n, l.Count); i++) l[i].root = l[i].boss > 0 && !Has(id, 3) ? 1 : dur;
                    break;
                }
                case "eagle": SetBuff("eagle", 8 + (Has(id, 0) ? 2 : 0)); break;
                case "pierce":
                {
                    var t = Nearest(600); float dx = 0, dy = -1;
                    if (t != null) { var p = PosOf(t); float l = Math.Max(1e-3f, Vec2.Dist(p, h)); dx = (p.x - h.x) / l; dy = (p.y - h.y) / l; }
                    float w = 30 * (Has(id, 2) ? 1.5f : 1), L = 700, dmg = 250 * mh * (Has(id, 0) ? 1.3f : 1);
                    foreach (var e in Live())
                    {
                        var p = PosOf(e); float rx = p.x - h.x, ry = p.y - h.y, tt = rx * dx + ry * dy;
                        if (tt < 0 || tt > L) continue;
                        if (Math.Abs(rx * dy - ry * dx) <= w + e.r) Damage(e, dmg * (e.boss > 0 && Has(id, 3) ? 2 : 1));
                    }
                    break;
                }
                case "storm":
                {
                    float R = 140 * (Has(id, 1) ? 1.25f : 1);
                    burns.Add(new Burn { pos = h, R = R, t = 4 + (Has(id, 3) ? 2 : 0), dps = 30 * mh * (Has(id, 0) ? 1.3f : 1), slow = true, kind = "storm" });
                    break;
                }
                case "nova":
                {
                    float R = 160 * (Has(id, 1) ? 1.3f : 1);
                    foreach (var e in Near(h, R)) { Damage(e, 80 * mh); e.root = 2.5f + (Has(id, 0) ? 1 : 0); e.frozen = true; }
                    break;
                }
                case "wall":
                {
                    float bd = 1e9f, bestD = path.Length * .5f;
                    for (float d = 0; d < path.Length - 40; d += 8) { float dd = Vec2.Dist(path.PosAt(d), h); if (dd < bd) { bd = dd; bestD = d; } }
                    wall = new IceWall { d = bestD, t = 5 + (Has(id, 0) ? 2 : 0), dps = Has(id, 2) ? 25 * mh : 0, stopsBosses = Has(id, 3) };
                    break;
                }
                case "soul": SetBuff("soul", 8 + (Has(id, 0) ? 2 : 0)); break;
                case "overload": SetBuff("overload", 6 + (Has(id, 0) ? 2 : 0)); break;
                case "turret":
                {
                    int n = Has(id, 3) ? 2 : 1;
                    for (int i = 0; i < n; i++)
                        turrets.Add(new Turret { pos = new Vec2(h.x + (n > 1 ? (i == 1 ? 32 : -32) : 0), h.y), t = 12 + (Has(id, 0) ? 4 : 0), dmg = 22 * mh * (Has(id, 1) ? 1.4f : 1) });
                    break;
                }
                case "quake":
                {
                    float R = 110 * (Has(id, 3) ? 1.3f : 1);
                    foreach (var e in Near(h, R)) { Damage(e, 120 * mh * (Has(id, 0) ? 1.3f : 1)); e.root = 1.5f + (Has(id, 1) ? 1 : 0); }
                    break;
                }
                case "vein":
                    coins += (int)Math.Round((10 + 2 * wave) * (Has(id, 0) ? 1.5f : 1));
                    SetBuff("vein", 8 + (Has(id, 2) ? 4 : 0));
                    if (Has(id, 3)) lives++;
                    break;
                case "step":
                {
                    Enemy t = null; foreach (var e in Live()) if (t == null || e.d > t.d) t = e;
                    if (t == null) break;
                    var p = PosOf(t);
                    heroPos = new Vec2(Math.Max(16, Math.Min(Balance.FieldW - 16, p.x + 18)), Math.Max(40, Math.Min(Balance.FieldH - 16, p.y + 18)));
                    float dmg = 200 * mh * (Has(id, 0) ? 1.3f : 1);
                    if (Has(id, 2)) foreach (var e in Near(p, 60)) Damage(e, dmg); else Damage(t, dmg);
                    if (Has(id, 3)) SetBuff("haste", 3);
                    break;
                }
                case "poison": SetBuff("poison", 8 + (Has(id, 0) ? 2 : 0)); break;
                case "whirl":
                {
                    float R = 90 * (Has(id, 1) ? 1.3f : 1);
                    burns.Add(new Burn { pos = h, R = R, t = 3 + (Has(id, 0) ? 1 : 0), dps = 80 * mh * (Has(id, 3) ? 1.3f : 1), follow = true, kind = "whirl" });
                    break;
                }
                case "mark":
                {
                    Enemy t = null; foreach (var e in Live()) if (t == null || e.hp > t.hp) t = e;
                    if (t != null) t.marked = 10 + (Has(id, 0) ? 3 : 0);
                    break;
                }
            }
        }

        void SkillsPreStep(float dt)
        {
            if (echoId != null) { echoT -= dt; if (echoT <= 0) { var id = echoId; echoId = null; CastSkill(id, .5f); } }
            if (Buff("trail"))
            {
                trailT -= dt;
                if (trailT <= 0) { trailT = .25f; burns.Add(new Burn { pos = heroPos, R = 35, t = 2, dps = 30 * m.hero, kind = "fire" }); }
            }
        }

        void Turrets(float dt)
        {
            foreach (var tu in turrets)
            {
                tu.t -= dt; tu.cd -= dt;
                if (tu.cd > 0) continue;
                Enemy best = null; float bd = -1;
                foreach (var e in enemies)
                {
                    if (!Targetable(e)) continue;
                    if (Vec2.Dist(PosOf(e), tu.pos) <= 190 + e.r && e.d > bd) { bd = e.d; best = e; }
                }
                if (best != null)
                {
                    shots.Add(new Shot { pos = new Vec2(tu.pos.x, tu.pos.y - 10), target = best, kind = "bow", dmg = tu.dmg * TowerBuff() });
                    tu.cd = .6f * TowerRate();
                }
            }
            turrets.RemoveAll(t => t.t <= 0);
        }

        void SkillsPostStep(float dt)
        {
            foreach (var k in new List<string>(cds.Keys)) if (cds[k] > 0) cds[k] = Math.Max(0, cds[k] - dt);
            foreach (var k in new List<string>(buffs.Keys)) if (buffs[k] > 0) buffs[k] = Math.Max(0, buffs[k] - dt);
            foreach (var b in burns)
            {
                b.t -= dt;
                if (b.follow) b.pos = heroPos;
                foreach (var e in enemies.ToArray())
                {
                    if (!Active(e)) continue;
                    if (Vec2.Dist(PosOf(e), b.pos) <= b.R + e.r) { Damage(e, b.dps * dt); if (b.slow) e.slow = .5f; }
                }
            }
            burns.RemoveAll(b => b.t <= 0);
        }
    }
}
