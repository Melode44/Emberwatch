using System.Collections.Generic;

namespace Emberwatch.Sim
{
    public enum AttackType { Melee, Arrow, Frost }

    public class HeroDef
    {
        public string id, name, role, desc, passive;
        public int unlockBoss;   // alter Freischaltweg, nur noch für alte Spielstände
        public int price;        // Preis in Embers, 0 = von Anfang an da
        public float dmg, rate, range;
        public AttackType type;
        public float crit, splash, slow, bossMul = 1f, towerBonus = 1f;
        public int chain, lives;
        public float speed = 1f;
    }

    public class EnemyType
    {
        public string id, name, info;
        public float hp, speed, r;
        public int coins;
        public bool elite, armor, heal, fly, split, phase;
        public string color;
    }

    public class TowerDef
    {
        public string id, name, info;
        public int unlockBoss;
        public float dmg, rate, range, splash, slow, bossDmg;
        public bool groundOnly;
    }

    /// <summary>Alle Spielinhalte aus dem Prototyp. In Phase 2 wandern sie in ScriptableObjects.</summary>
    public static class Content
    {
        // ---------- Karte ----------
        public static readonly Vec2[] Path =
        {
            new Vec2(80, -30), new Vec2(80, 250), new Vec2(620, 250), new Vec2(620, 560), new Vec2(120, 560),
            new Vec2(120, 880), new Vec2(600, 880), new Vec2(600, 1090), new Vec2(360, 1090), new Vec2(360, 1175),
        };
        public static readonly Vec2 Bastion = new Vec2(360, 1205);
        public const float BastionR = 38f;
        public static readonly Vec2 FlyStart = new Vec2(360, -30);
        public static readonly Vec2 FlyEnd = new Vec2(360, 1185);
        public static readonly Vec2 HeroStart = new Vec2(360, 1080);

        /// <summary>Bauplätze: Position und Grundpreis in Münzen.</summary>
        public static readonly (Vec2 pos, int cost)[] Plots =
        {
            (new Vec2(250, 1170), 5), (new Vec2(470, 1170), 10), (new Vec2(250, 990), 15), (new Vec2(480, 990), 20),
            (new Vec2(360, 790), 30), (new Vec2(520, 720), 40), (new Vec2(230, 720), 60), (new Vec2(470, 400), 80),
            (new Vec2(250, 400), 110), (new Vec2(200, 160), 150),
        };

        // ---------- Helden ----------
        public static readonly HeroDef[] Heroes =
        {
            new HeroDef { id = "waechterin", desc = "Ausgewogen im Nahkampf. Stärkt Türme mit dem Kriegshorn und sammelt Münzen mit dem Magneten.", passive = "Keine Schwäche", name = "Wächterin", role = "Schwert · Allrounderin", unlockBoss = 0, dmg = 6, rate = .5f, range = 95, type = AttackType.Melee },
            new HeroDef { id = "waldlaeufer", desc = "Schießt aus großer Entfernung und hält mit Netzen die vordersten Gegner auf.", passive = "20 % Chance auf doppelten Schaden", price = 60, name = "Waldläufer", role = "Bogen · Fernkampf", unlockBoss = 1, dmg = 7, rate = .7f, range = 230, type = AttackType.Arrow, crit = .2f, speed = .95f },
            new HeroDef { id = "frostweberin", desc = "Eisbolzen verlangsamen und springen auf einen zweiten Gegner. Stark gegen große Wellen.", passive = "Angriffe verlangsamen um 40 %", price = 150, name = "Frostweberin", role = "Eismagie · Kontrolle", unlockBoss = 2, dmg = 4, rate = .5f, range = 170, type = AttackType.Frost, chain = 1, slow = 1.5f, speed = .95f },
            new HeroDef { id = "brann", desc = "Langsam, aber jeder Hammerschlag trifft mehrere Gegner. Er macht Türme stärker und baut Geschütze.", passive = "Türme +10 % Schaden, Bastion +5", price = 300, name = "Brann", role = "Hammer · Schmied", unlockBoss = 3, dmg = 14, rate = 1.1f, range = 80, type = AttackType.Melee, splash = 55, speed = .85f, lives = 5, towerBonus = 1.1f },
            new HeroDef { id = "schattentaenzerin", desc = "Sehr schnell, sticht in hohem Tempo zu und springt zum vordersten Gegner.", passive = "+30 % Schaden gegen Bosse, Bastion −3", price = 600, name = "Schattentänzerin", role = "Dolche · Bossjägerin", unlockBoss = 5, dmg = 4, rate = .25f, range = 70, type = AttackType.Melee, bossMul = 1.3f, speed = 1.25f, lives = -3 },
        };

        public static HeroDef Hero(string id)
        {
            foreach (var h in Heroes) if (h.id == id) return h;
            return Heroes[0];
        }

        // ---------- Gegner ----------
        public static readonly Dictionary<string, EnemyType> Enemies = new Dictionary<string, EnemyType>
        {
            ["schlurfer"] = new EnemyType { id = "schlurfer", hp = 1, speed = 42, coins = 1, r = 13, color = "#8d97a6" },
            ["flitzer"] = new EnemyType { id = "flitzer", hp = .5f, speed = 80, coins = 1, r = 10, color = "#b9a3e8" },
            ["brocken"] = new EnemyType { id = "brocken", name = "Brocken", info = "langsam, viel Leben", hp = 3, speed = 26, coins = 3, r = 18, color = "#6c7a5c", elite = true },
            ["schild"] = new EnemyType { id = "schild", name = "Schildträger", info = "Türme machen nur 40 % Schaden, der Held vollen", hp = 1.6f, speed = 34, coins = 1, r = 15, color = "#7f9bb8", armor = true },
            ["heiler"] = new EnemyType { id = "heiler", name = "Nebelheiler", info = "heilt Gegner in der Nähe", hp = 1.2f, speed = 36, coins = 1, r = 13, color = "#7fd08a", elite = true, heal = true },
            ["flieger"] = new EnemyType { id = "flieger", name = "Aschenkrähe", info = "fliegt direkt zur Bastion", hp = .7f, speed = 55, coins = 1, r = 11, color = "#e0c27a", fly = true },
            ["spalter"] = new EnemyType { id = "spalter", name = "Spalter", info = "zerfällt in zwei kleine Gegner", hp = 1.5f, speed = 38, coins = 1, r = 15, color = "#c47a5a", split = true },
            ["geist"] = new EnemyType { id = "geist", name = "Nebelgeist", info = "wird immer wieder kurz unangreifbar", hp = .9f, speed = 48, coins = 1, r = 12, color = "#cfd6ff", phase = true },
        };

        /// <summary>Ab welcher Welle eine Gegnerart dazukommt.</summary>
        public static readonly (int wave, string type)[] Unlocks =
        {
            (3, "flitzer"), (4, "brocken"), (6, "schild"), (8, "heiler"), (11, "flieger"), (14, "spalter"), (17, "geist"),
        };

        public static readonly string[] Bosses =
        {
            "Der Grauhirte", "Aschenkoloss", "Nebelweberin", "Sturmreiter", "Grabfürst",
            "Frostmaul", "Funkenfresser", "Spiegelwächter", "Nebelhydra", "Die Nebelmutter",
        };

        // ---------- Türme ----------
        public static readonly Dictionary<string, TowerDef> Towers = new Dictionary<string, TowerDef>
        {
            ["bow"] = new TowerDef { id = "bow", name = "Bogenturm", unlockBoss = 0, dmg = 10, rate = 1, range = 175, info = "ein Ziel, große Reichweite" },
            ["cat"] = new TowerDef { id = "cat", name = "Katapult", unlockBoss = 1, dmg = 9, rate = 1.5f, range = 200, splash = 60, groundOnly = true, info = "Flächenschaden, trifft keine Flieger" },
            ["frost"] = new TowerDef { id = "frost", name = "Frostturm", unlockBoss = 2, dmg = 3, rate = 1, range = 150, slow = 1.5f, info = "verlangsamt um 40 %" },
            ["fire"] = new TowerDef { id = "fire", name = "Feuerturm", unlockBoss = 3, dmg = 6, rate = 1, range = 160, bossDmg = 15, info = "stark gegen Bosse" },
        };
    }
}
