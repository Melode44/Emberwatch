using System;
using System.Collections.Generic;

namespace Emberwatch.Sim
{
    // ---------- Ausrüstung ----------
    public class GearSlot
    {
        public string id, name, stat, unit;
        public int[] v;      // Wert je Seltenheit (gewöhnlich … mythisch)
        public bool neg;     // Helm senkt die Abklingzeit
    }

    public class Rarity { public string name, color; }

    public class MythDef { public string name, slot, fx; }

    [Serializable]
    public class Item
    {
        public string id, slot, name;
        public int boss, rar, val;
        public bool myth;
    }

    /// <summary>Ausrüstung, Seltenheiten, Drop-Tabelle und die zehn mythischen Gegenstände, wie im Prototyp.</summary>
    public static class Gear
    {
        public static readonly GearSlot[] Slots =
        {
            new GearSlot { id = "waffe", name = "Waffe", stat = "Heldenschaden", v = new[] { 5, 10, 16, 24, 30 }, unit = "%" },
            new GearSlot { id = "ruestung", name = "Rüstung", stat = "Bastion", v = new[] { 2, 4, 6, 9, 12 }, unit = " Leben" },
            new GearSlot { id = "helm", name = "Helm", stat = "Abklingzeit", v = new[] { 3, 6, 9, 13, 16 }, unit = "%", neg = true },
            new GearSlot { id = "laterne", name = "Laterne", stat = "Münzen", v = new[] { 4, 8, 12, 18, 24 }, unit = "%" },
            new GearSlot { id = "amulett", name = "Amulett", stat = "Turmschaden", v = new[] { 4, 8, 12, 18, 24 }, unit = "%" },
        };

        public static readonly Rarity[] Rar =
        {
            new Rarity { name = "Gewöhnlich", color = "#c9cdd2" }, new Rarity { name = "Selten", color = "#5aa9e6" },
            new Rarity { name = "Episch", color = "#b070ff" }, new Rarity { name = "Legendär", color = "#f2a03d" },
            new Rarity { name = "Mythisch", color = "#ff4a6a" },
        };

        /// <summary>Drop-Chancen in Prozent für Stufe 1 und 10 (dazwischen linear): kein Drop, gewöhnlich, selten, episch, legendär, mythisch.</summary>
        public static readonly float[] Drop1 = { 50, 30, 15, 3.9f, 1, .1f }, Drop10 = { 35, 25, 27, 10, 2.5f, .5f };

        public static float[] DropTable(int tier)
        {
            var t = new float[Drop1.Length];
            for (int i = 0; i < t.Length; i++) t[i] = Drop1[i] + (Drop10[i] - Drop1[i]) * (tier - 1) / 9f;
            return t;
        }

        public static readonly MythDef[] Myths =
        {
            new MythDef { name = "Hirtenhorn", slot = "amulett", fx = "Kriegshorn ruft 3 Ember-Geister, die 6 s mitkämpfen" },
            new MythDef { name = "Kolosskern", slot = "amulett", fx = "Türme machen doppelten Schaden gegen Schilde und Rüstung" },
            new MythDef { name = "Weberschleier", slot = "helm", fx = "Bannkreis zieht Gegner im Kreis zurück" },
            new MythDef { name = "Sturmsporen", slot = "ruestung", fx = "Feuerwelle hinterlässt 4 s eine brennende Spur, wo der Held läuft" },
            new MythDef { name = "Grabsiegel", slot = "amulett", fx = "Besiegte Gegner explodieren mit 10 % ihres Lebens" },
            new MythDef { name = "Frostzahn", slot = "waffe", fx = "Jeder 5. Treffer eines Frostturms friert den Gegner ein" },
            new MythDef { name = "Fressring", slot = "laterne", fx = "Jede eingesammelte Münze senkt Skill-Abklingzeiten um 0,2 s" },
            new MythDef { name = "Spiegelsplitter", slot = "helm", fx = "Jeder Skill löst ein zweites Mal mit halber Stärke aus" },
            new MythDef { name = "Hydrazahn", slot = "waffe", fx = "Bogentürme schießen 3 Pfeile gleichzeitig" },
            new MythDef { name = "Herz des Nebels", slot = "amulett", fx = "Ein dritter Skill-Platz (Taste Q)" },
        };

        public const int BagMax = 60;

        public static GearSlot Slot(string id) { foreach (var s in Slots) if (s.id == id) return s; return Slots[0]; }

        public static Item MakeItem(Profile p, int k, int rar, Random rng)
        {
            bool myth = rar == 4;
            var sl = myth ? Slot(Myths[k - 1].slot) : Slots[rng.Next(Slots.Length)];
            int b = sl.v[rar];
            int val = myth ? b : Math.Max(1, (int)Math.Round(b * (.85 + rng.NextDouble() * .3)));
            p.itemN++;
            return new Item
            {
                id = "i" + DateTime.UtcNow.Ticks.ToString("x") + p.itemN, boss = k, slot = sl.id, rar = rar, val = val, myth = myth,
                name = myth ? Myths[k - 1].name : sl.name + " · " + Content.Bosses[(k - 1) % Content.Bosses.Length],
            };
        }

        /// <summary>Beute nach einer gewonnenen Boss-Jagd. null = kein Drop.</summary>
        public static Item RollLoot(Profile p, int k, int tier, Random rng)
        {
            var t = DropTable(tier);
            double r = rng.NextDouble() * 100;
            for (int i = 0; i < t.Length; i++) { r -= t[i]; if (r < 0) return i == 0 ? null : MakeItem(p, k, i - 1, rng); }
            return null;
        }

        public static string StatText(Item it) { var sl = Slot(it.slot); return sl.stat + " " + (sl.neg ? "−" : "+") + it.val + sl.unit; }

        /// <summary>Münzen zum Start einer Boss-Jagd: 70 % von allem, was man bis zum Boss verdient hätte.</summary>
        public static int HuntCoins(int k, RunMults m)
        {
            double s = 0;
            for (int n = 1; n < 10 * k; n++) s += Balance.CountN(n) * Balance.CoinN(n);
            return (int)Math.Round(s * .7 * m.coin + m.start);
        }
    }

    // ---------- Skins und Sammlung ----------
    public class SkinDef
    {
        public string id, hero, name, info, src; // src: bundle, shop, pass
        public int body, cape, hair, cost;
        public bool rare;
    }

    public static class Cosmetics
    {
        public static readonly SkinDef[] Skins =
        {
            new SkinDef { id = "ascheklinge", hero = "waechterin", name = "Ascheklinge", info = "Leichte Lederrüstung, glimmende Ember-Narben", body = 0x5a3d2c, cape = 0xff8a3d, hair = 0x1e1410, src = "bundle" },
            new SkinDef { id = "sonnenpriesterin", hero = "waechterin", name = "Sonnenpriesterin", info = "Gold und Weiß, goldene Feuerwelle", body = 0xf5efe0, cape = 0xf2c14e, hair = 0xf2d38a, src = "shop", cost = 1500, rare = true },
            new SkinDef { id = "schattenjaeger", hero = "waldlaeufer", name = "Schattenjäger", info = "Kapuze, Zwillingsklingen mit Nebelspur", body = 0x2e3238, cape = 0x55606c, hair = 0x101214, src = "pass" },
            new SkinDef { id = "frostwaechter", hero = "waldlaeufer", name = "Frostwächter", info = "Eisharnisch, Frostpfeile", body = 0xa9bccc, cape = 0x3d7fb8, hair = 0xdfe8f0, src = "shop", cost = 800 },
            new SkinDef { id = "frostkriegerin", hero = "frostweberin", name = "Frostkriegerin", info = "Silberne Plattenrüstung, Eisatem", body = 0xd8e4ee, cape = 0x6fc6ff, hair = 0xffffff, src = "shop", cost = 800 },
            new SkinDef { id = "glutritter", hero = "brann", name = "Glutritter", info = "Offener Waffenrock, Ember-Tätowierungen", body = 0x7a4a30, cape = 0xa8321c, hair = 0x2a1a10, src = "bundle" },
            new SkinDef { id = "sonnenpaladin", hero = "brann", name = "Sonnenpaladin", info = "Goldene Plattenrüstung, Flügelhelm", body = 0xe0bb5c, cape = 0xfff1b8, hair = 0xc98a3a, src = "shop", cost = 1500, rare = true },
            new SkinDef { id = "nebelhexe", hero = "schattentaenzerin", name = "Nebelhexe", info = "Dunkles Kleid, Laterne mit violettem Feuer", body = 0x3a2f4a, cape = 0x9b6bff, hair = 0x5a2a6a, src = "pass" },
        };

        public static SkinDef Skin(string id) { if (id == null) return null; foreach (var s in Skins) if (s.id == id) return s; return null; }

        public static readonly (string id, string name)[] Cosm =
        {
            ("nebelbogen", "Turm-Optik: Nebelbogen"), ("violettglut", "Spur: Violette Glut"), ("rahmen1", "Profilrahmen: Nebelmond"),
            ("wink", "Emote: Gruß der Wache"), ("fackel", "Bastion-Optik: Fackelwall"),
        };

        public static string CosmName(string id) { foreach (var c in Cosm) if (c.id == id) return c.name; return id; }
    }

    // ---------- Saison-Pass ----------
    public struct Reward
    {
        public string t;  // gl, em, skin, cosm
        public int n; public string id;
        public string Text => t == "gl" ? n + " Glimmer" : t == "em" ? n + " Embers" : t == "skin" ? "Skin: " + Cosmetics.Skin(id).name : Cosmetics.CosmName(id);
    }

    public static class Pass
    {
        public const int Xp = 250, Tiers = 30;

        public static Reward RewardFor(int lv, bool prem)
        {
            if (!prem)
            {
                if (lv % 5 == 0) return new Reward { t = "gl", n = 50 };
                if (lv == 12) return new Reward { t = "cosm", id = "rahmen1" };
                return new Reward { t = "em", n = 5 + lv };
            }
            switch (lv)
            {
                case 1: return new Reward { t = "skin", id = "nebelhexe" };
                case 15: return new Reward { t = "skin", id = "schattenjaeger" };
                case 10: return new Reward { t = "cosm", id = "nebelbogen" };
                case 20: return new Reward { t = "cosm", id = "violettglut" };
                case 25: return new Reward { t = "cosm", id = "wink" };
                case 30: return new Reward { t = "cosm", id = "fackel" };
            }
            return new Reward { t = "gl", n = lv % 2 == 1 ? 40 : 60 };
        }
    }

    // ---------- Missionen ----------
    public class MissionDef { public string k, text; public int goal; }

    public class MissionState { public MissionDef def; public int id, v; public bool got; public bool Done => v >= def.goal; }

    public static class Missions
    {
        public static readonly MissionDef[] Daily =
        {
            new MissionDef { k = "kills", goal = 150, text = "Besiege 150 Gegner" }, new MissionDef { k = "waves", goal = 20, text = "Schaffe insgesamt 20 Wellen" },
            new MissionDef { k = "towers", goal = 12, text = "Baue oder verbessere 12 Türme" }, new MissionDef { k = "skills", goal = 10, text = "Setze 10 Skills ein" },
            new MissionDef { k = "boss", goal = 1, text = "Besiege einen Nebelfürsten" },
        };
        public static readonly MissionDef[] Weekly =
        {
            new MissionDef { k = "kills", goal = 1500, text = "Besiege 1500 Gegner" }, new MissionDef { k = "waves", goal = 150, text = "Schaffe insgesamt 150 Wellen" },
            new MissionDef { k = "boss", goal = 5, text = "Besiege 5 Nebelfürsten" },
        };
        public const int DailyXp = 100, DailyEm = 10, WeeklyXp = 400, WeeklyEm = 40;

        public static string DayKey(DateTime d) => d.Year + "-" + d.Month + "-" + d.Day;

        /// <summary>Wochennummer wie im Prototyp: Tage seit 1970 (Ortszeit), Woche beginnt montags.</summary>
        public static int WeekKey(DateTime d)
        {
            int days = (int)Math.Floor((d - new DateTime(1970, 1, 1)).TotalDays);
            return (int)Math.Floor((days + 3) / 7.0);
        }

        /// <summary>Wählt die drei Tagesmissionen aus dem Datum, für alle Spieler gleich.</summary>
        public static List<int> PickDaily(string dayKey)
        {
            uint h = 0;
            foreach (char c in dayKey) h = unchecked(h * 31 + c);
            var idx = new List<int> { 0, 1, 2, 3, 4 };
            var pick = new List<int>();
            while (pick.Count < 3) { int i = (int)(h % (uint)idx.Count); pick.Add(idx[i]); idx.RemoveAt(i); h = h / 7 + 11; }
            return pick;
        }
    }

    [Serializable]
    public class Stats
    {
        public int kills, waves, towers, skills, boss;
        public int Get(string k) => k switch { "kills" => kills, "waves" => waves, "towers" => towers, "skills" => skills, _ => boss };
        public void Add(Stats o) { kills += o.kills; waves += o.waves; towers += o.towers; skills += o.skills; boss += o.boss; }
    }

    [Serializable]
    public class StormRecord { public int best, bestB, week, wBest, wB, runs; }

    [Serializable]
    public class Pair { public string k, v; }
}
