using System;
using System.Collections.Generic;

namespace Emberwatch.Sim
{
    /// <summary>
    /// Dauerhafter Spielstand: Embers, Upgrades, Skillpunkte, Skillbaum, Helden und Ausrüstung der Skills.
    /// Nur einfache Felder und Listen, damit Unitys JsonUtility ihn speichern kann.
    /// </summary>
    [Serializable]
    public class Profile
    {
        public int version = 2;
        public int embers;
        public Levels levels = new Levels();
        public int sp;          // gesammelte Skillpunkte (frei = sp − ausgegeben)
        public int spPity;
        public int bossesBeaten;
        public int best;
        public string hero = "waechterin";
        public List<TreeEntry> tree = new List<TreeEntry>();
        public List<Loadout> loadouts = new List<Loadout>();
        public List<string> heroesOwned = new List<string>();

        // Optik, Pass, Shop
        public int glimmer;
        public List<string> skins = new List<string>();
        public List<Pair> skinBy = new List<Pair>();
        public List<string> cosm = new List<string>();
        public int passXp;
        public bool passPrem, bundle, ff;
        public List<int> passGotF = new List<int>(), passGotP = new List<int>();
        // Missionen
        public string msDay; public int msWeek = -1;
        public Stats msD = new Stats(), msW = new Stats();
        public List<int> msDList = new List<int>(), msDGot = new List<int>(), msWGot = new List<int>();
        // Ausrüstung und Endgame
        public List<Pair> gear = new List<Pair>();
        public List<Item> bag = new List<Item>();
        public int[] hunt = new int[11];
        public StormRecord storm = new StormRecord();
        public bool egTest;
        public int itemN;

        [Serializable] public class TreeEntry { public string skill; public int nodes; }
        [Serializable] public class Loadout { public string hero; public string slot1, slot2, slot3; }

        // ---------- Skillbaum ----------
        public int Nodes(string skill) { foreach (var t in tree) if (t.skill == skill) return t.nodes; return 0; }
        public bool Has(string skill, int node) => Nodes(skill) > node;

        public int SpSpent()
        {
            int s = 0;
            foreach (var t in tree) for (int k = 0; k < t.nodes && k < SkillBook.NodeCost.Length; k++) s += SkillBook.NodeCost[k];
            return s;
        }
        public int SpFree => sp - SpSpent();

        public bool CanBuyNode(string skill)
        {
            int n = Nodes(skill);
            return SkillBook.Get(skill) != null && n < SkillBook.NodeCost.Length && SpFree >= SkillBook.NodeCost[n];
        }

        public bool BuyNode(string skill)
        {
            if (!CanBuyNode(skill)) return false;
            foreach (var t in tree) if (t.skill == skill) { t.nodes++; return true; }
            tree.Add(new TreeEntry { skill = skill, nodes = 1 });
            return true;
        }

        // ---------- Helden und Skills ----------
        public bool HeroUnlocked(string heroId) => Content.Hero(heroId).price <= 0 || heroesOwned.Contains(heroId);
        public int HeroPrice(string heroId) => Content.Hero(heroId).price;
        public bool CanBuyHero(string heroId) => !HeroUnlocked(heroId) && embers >= HeroPrice(heroId);

        /// <summary>Held mit Embers kaufen. Gibt false zurück, wenn er schon gehört oder das Geld fehlt.</summary>
        public bool BuyHero(string heroId)
        {
            if (!CanBuyHero(heroId)) return false;
            embers -= HeroPrice(heroId);
            heroesOwned.Add(heroId);
            return true;
        }

        /// <summary>Ältere Spielstände anpassen: Helden, die früher über Bosse frei wurden, bleiben erhalten.</summary>
        public void Migrate()
        {
            heroesOwned ??= new List<string>();
            skins ??= new List<string>(); skinBy ??= new List<Pair>(); cosm ??= new List<string>();
            passGotF ??= new List<int>(); passGotP ??= new List<int>();
            msD ??= new Stats(); msW ??= new Stats(); msDList ??= new List<int>(); msDGot ??= new List<int>(); msWGot ??= new List<int>();
            gear ??= new List<Pair>(); bag ??= new List<Item>(); storm ??= new StormRecord();
            foreach (var lo in loadouts)
            {
                if (string.IsNullOrEmpty(lo.slot1)) lo.slot1 = null;
                if (string.IsNullOrEmpty(lo.slot2)) lo.slot2 = null;
                if (string.IsNullOrEmpty(lo.slot3)) lo.slot3 = null;
            }
            if (hunt == null || hunt.Length < 11) { var h = new int[11]; if (hunt != null) Array.Copy(hunt, h, hunt.Length); hunt = h; }
            if (version < 2)
            {
                foreach (var h in Content.Heroes)
                    if (h.price > 0 && bossesBeaten >= h.unlockBoss && !heroesOwned.Contains(h.id)) heroesOwned.Add(h.id);
                version = 2;
            }
        }
        public bool SkillUnlocked(string skill) { var s = SkillBook.Get(skill); return s != null && bossesBeaten >= s.unlockBoss; }

        public Loadout LoadoutFor(string heroId)
        {
            foreach (var l in loadouts) if (l.hero == heroId) return l;
            var first = SkillBook.ForHero(heroId);
            var nl = new Loadout { hero = heroId, slot1 = first.Count > 0 ? first[0].id : null };
            loadouts.Add(nl);
            return nl;
        }

        public string[] Slots(string heroId) { var l = LoadoutFor(heroId); return new[] { l.slot1, l.slot2, l.slot3 }; }

        /// <summary>Skill aus- oder abwählen, wie im Prototyp: freier Platz, sonst der letzte; mindestens einer bleibt.</summary>
        public void ToggleSkill(string heroId, string id)
        {
            var lo = LoadoutFor(heroId);
            var L = new List<string> { lo.slot1, lo.slot2, lo.slot3 };
            int n = SkillSlots;
            if (L.Contains(id)) { int c = 0; foreach (var x in L) if (x != null) c++; if (c > 1) L[L.IndexOf(id)] = null; }
            else { int f = -1; for (int i = 0; i < n; i++) if (L[i] == null) { f = i; break; } L[f < 0 ? n - 1 : f] = id; }
            var packed = L.FindAll(x => x != null);
            lo.slot1 = packed.Count > 0 ? packed[0] : null; lo.slot2 = packed.Count > 1 ? packed[1] : null; lo.slot3 = packed.Count > 2 ? packed[2] : null;
        }

        public bool Equipped(string heroId, string skill) { var lo = LoadoutFor(heroId); return lo.slot1 == skill || lo.slot2 == skill || lo.slot3 == skill; }

        // ---------- Ausrüstung ----------
        static string Get(List<Pair> l, string k) { foreach (var p in l) if (p.k == k) return p.v; return null; }
        static void Set(List<Pair> l, string k, string v) { l.RemoveAll(p => p.k == k); if (v != null) l.Add(new Pair { k = k, v = v }); }

        public Item ItemById(string id) { if (id == null) return null; foreach (var it in bag) if (it.id == id) return it; return null; }
        public Item GearIn(string slot) => ItemById(Get(gear, slot));
        public bool IsWorn(Item it) => Get(gear, it.slot) == it.id;
        public List<Item> EquippedItems() { var l = new List<Item>(); foreach (var p in gear) { var it = ItemById(p.v); if (it != null) l.Add(it); } return l; }
        public int GearStat(string slot) { int s = 0; foreach (var it in EquippedItems()) if (it.slot == slot) s += it.val; return s; }
        public bool HasMyth(int k) { foreach (var it in EquippedItems()) if (it.myth && it.boss == k) return true; return false; }
        public int SkillSlots => HasMyth(10) ? 3 : 2;

        public void ToggleWear(Item it)
        {
            Set(gear, it.slot, IsWorn(it) ? null : it.id);
            if (!HasMyth(10)) foreach (var lo in loadouts) lo.slot3 = null;
        }

        public void Discard(Item it) { if (!IsWorn(it)) bag.Remove(it); }

        public void AddLoot(Item it)
        {
            bag.Add(it);
            if (bag.Count > Gear.BagMax) { int i = bag.FindIndex(x => !IsWorn(x)); if (i >= 0) bag.RemoveAt(i); }
        }

        public bool EgOpen => bossesBeaten >= 5 || egTest;
        public int HuntMax => Math.Min(10, Math.Max(bossesBeaten, egTest ? 5 : 0));

        // ---------- Skins ----------
        public string SkinOf(string heroId) => Get(skinBy, heroId);
        public void SetSkin(string heroId, string skin) => Set(skinBy, heroId, skin);
        public bool OwnsSkin(string id) => skins.Contains(id);

        public bool BuySkin(string id)
        {
            var k = Cosmetics.Skin(id);
            if (k == null || k.src != "shop" || OwnsSkin(id) || glimmer < k.cost) return false;
            glimmer -= k.cost; skins.Add(id); return true;
        }

        public void TakeBundle(string skin)
        {
            if (bundle) return;
            bundle = true; glimmer += 500;
            if (!skins.Contains(skin)) skins.Add(skin);
        }

        // ---------- Saison-Pass ----------
        public int PassLevel => Math.Min(Pass.Tiers, passXp / Pass.Xp);
        public bool PassGot(int lv, bool prem) => (prem ? passGotP : passGotF).Contains(lv);
        public bool CanClaim(int lv, bool prem) => lv <= PassLevel && !PassGot(lv, prem) && (!prem || passPrem);

        public bool CanClaimAnyPass()
        {
            for (int i = 1; i <= PassLevel; i++) { if (!passGotF.Contains(i)) return true; if (passPrem && !passGotP.Contains(i)) return true; }
            return false;
        }

        public void ClaimPass(int lv, bool prem)
        {
            if (!CanClaim(lv, prem)) return;
            (prem ? passGotP : passGotF).Add(lv);
            Give(Pass.RewardFor(lv, prem));
        }

        public void Give(Reward r)
        {
            if (r.t == "gl") glimmer += r.n;
            else if (r.t == "em") embers += r.n;
            else if (r.t == "skin") { if (!skins.Contains(r.id)) skins.Add(r.id); }
            else if (!cosm.Contains(r.id)) cosm.Add(r.id);
        }

        // ---------- Missionen ----------
        public void EnsureMissions(DateTime now)
        {
            string dk = Missions.DayKey(now); int wk = Missions.WeekKey(now);
            if (msDay != dk) { msDay = dk; msD = new Stats(); msDGot = new List<int>(); msDList = Missions.PickDaily(dk); }
            if (msWeek != wk) { msWeek = wk; msW = new Stats(); msWGot = new List<int>(); }
        }

        public void AddStats(Stats s) { EnsureMissions(DateTime.Now); msD.Add(s); msW.Add(s); }

        public List<MissionState> DailyList()
        {
            EnsureMissions(DateTime.Now);
            var l = new List<MissionState>();
            foreach (int i in msDList) { var d = Missions.Daily[i]; l.Add(new MissionState { def = d, id = i, v = msD.Get(d.k), got = msDGot.Contains(i) }); }
            return l;
        }

        public List<MissionState> WeeklyList()
        {
            EnsureMissions(DateTime.Now);
            var l = new List<MissionState>();
            for (int i = 0; i < Missions.Weekly.Length; i++) { var d = Missions.Weekly[i]; l.Add(new MissionState { def = d, id = i, v = msW.Get(d.k), got = msWGot.Contains(i) }); }
            return l;
        }

        public bool AnyMissionReady()
        {
            foreach (var m in DailyList()) if (!m.got && m.Done) return true;
            foreach (var m in WeeklyList()) if (!m.got && m.Done) return true;
            return false;
        }

        public void ClaimMission(MissionState m, bool weekly)
        {
            var got = weekly ? msWGot : msDGot;
            if (got.Contains(m.id) || !m.Done) return;
            got.Add(m.id);
            passXp += weekly ? Missions.WeeklyXp : Missions.DailyXp;
            embers += weekly ? Missions.WeeklyEm : Missions.DailyEm;
        }

        public StormRecord StormNow()
        {
            int wk = Missions.WeekKey(DateTime.Now);
            if (storm.week != wk) { storm.week = wk; storm.wBest = 0; storm.wB = 0; }
            return storm;
        }

        // ---------- Upgrades ----------
        public static readonly int[] UpgradeMax = { 20, 15, 10, 10, 10 }; // Türme, Held, Bastion, Startkasse, Sammler
        public static readonly string[] UpgradeNames = { "Türme", "Held", "Bastion", "Startkasse", "Sammler" };
        public static readonly string[] UpgradeInfo =
        {
            "Turmschaden ×1,12 pro Stufe, wächst mit jeder Stufe", "Heldenschaden ×1,1 pro Stufe, +3 % Tempo",
            "+3 Leben", "+10 Münzen beim Start", "+8 % Münzen, +10 % Sammelradius",
        };

        public int UpgradeLevel(int i) => i switch { 0 => levels.towers, 1 => levels.hero, 2 => levels.bastion, 3 => levels.start, _ => levels.collector };
        /// <summary>Wie im Prototyp: ein gemeinsamer Preis, der mit jeder gekauften Stufe (egal welche) steigt.</summary>
        public int UpgradeCost(int i) => Balance.UpgradePrice(levels.Total);

        public bool BuyUpgrade(int i)
        {
            if (UpgradeLevel(i) >= UpgradeMax[i] || embers < UpgradeCost(i)) return false;
            embers -= UpgradeCost(i);
            switch (i) { case 0: levels.towers++; break; case 1: levels.hero++; break; case 2: levels.bastion++; break; case 3: levels.start++; break; default: levels.collector++; break; }
            return true;
        }

        /// <summary>Was ein Lauf eingebracht hat (für die Ergebniskarte).</summary>
        public class RunResult { public int embers, sp, passXp; public bool weekRecord; public Item loot; }

        Stats RunStats(GameSim g, int waves, int boss) => new Stats { kills = g.kills, skills = g.skillsUsed, towers = g.towersBuilt, waves = waves, boss = boss };

        /// <summary>Ende eines Laufs (verloren, aufgegeben oder Zeit um): Embers, Skillpunkte, Pass, Missionen, Sturm-Rekorde.</summary>
        public RunResult ApplyRun(GameSim g)
        {
            var r = new RunResult { embers = Balance.EmbersFor(g.cleared, g.bossKills), sp = g.spRun, passXp = g.cleared * 5 + g.bossKills * 50 };
            embers += r.embers;
            sp += g.spRun;
            spPity = g.spPity;
            best = Math.Max(best, g.cleared);
            bossesBeaten = Math.Max(bossesBeaten, g.bossesBeaten);
            passXp += r.passXp;
            AddStats(RunStats(g, g.cleared, g.bossKills));
            if (g.mode == RunMode.Storm)
            {
                var S = StormNow(); S.runs++;
                r.weekRecord = g.cleared > S.wBest;
                if (g.cleared > S.wBest || (g.cleared == S.wBest && g.bossKills > S.wB)) { S.wBest = g.cleared; S.wB = g.bossKills; }
                if (g.cleared > S.best) { S.best = g.cleared; S.bestB = g.bossKills; }
            }
            return r;
        }

        /// <summary>Gewonnene Boss-Jagd: Stufe merken, Embers, Pass-Erfahrung und ein Beutewurf.</summary>
        public RunResult ApplyHuntWin(GameSim g, Random rng)
        {
            int k = g.huntBoss, t = g.tier;
            hunt[k] = Math.Max(hunt[k], t);
            var r = new RunResult { embers = 10 + 5 * t, passXp = 60 };
            embers += r.embers; passXp += 60;
            AddStats(RunStats(g, 0, 1));
            r.loot = Gear.RollLoot(this, k, t, rng);
            if (r.loot != null) AddLoot(r.loot);
            return r;
        }
    }
}
