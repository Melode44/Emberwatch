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

        [Serializable] public class TreeEntry { public string skill; public int nodes; }
        [Serializable] public class Loadout { public string hero; public string slot1, slot2; }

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

        public string[] Slots(string heroId) { var l = LoadoutFor(heroId); return new[] { l.slot1, l.slot2 }; }

        // ---------- Upgrades ----------
        public static readonly int[] UpgradeMax = { 20, 15, 10, 10, 10 }; // Türme, Held, Bastion, Startkasse, Sammler
        public static readonly string[] UpgradeNames = { "Türme", "Held", "Bastion", "Startkasse", "Sammler" };
        public static readonly string[] UpgradeInfo =
        {
            "Turmschaden ×1,12 pro Stufe, wächst mit jeder Stufe", "Heldenschaden ×1,1 pro Stufe, +3 % Tempo",
            "+3 Leben", "+10 Münzen beim Start", "+8 % Münzen, +10 % Sammelradius",
        };

        public int UpgradeLevel(int i) => i switch { 0 => levels.towers, 1 => levels.hero, 2 => levels.bastion, 3 => levels.start, _ => levels.collector };
        public int UpgradeCost(int i) => Balance.UpgradePrice(UpgradeLevel(i));

        public bool BuyUpgrade(int i)
        {
            if (UpgradeLevel(i) >= UpgradeMax[i] || embers < UpgradeCost(i)) return false;
            embers -= UpgradeCost(i);
            switch (i) { case 0: levels.towers++; break; case 1: levels.hero++; break; case 2: levels.bastion++; break; case 3: levels.start++; break; default: levels.collector++; break; }
            return true;
        }

        /// <summary>Ergebnis eines normalen Laufs gutschreiben. Gibt die verdienten Embers zurück.</summary>
        public int ApplyRun(GameSim g)
        {
            int earned = Balance.EmbersFor(g.cleared, g.bossKills);
            embers += earned;
            sp += g.spRun;
            spPity = g.spPity;
            best = Math.Max(best, g.cleared);
            bossesBeaten = Math.Max(bossesBeaten, g.bossesBeaten);
            return earned;
        }
    }
}
