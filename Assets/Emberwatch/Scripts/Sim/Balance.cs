using System;

namespace Emberwatch.Sim
{
    /// <summary>
    /// Alle Balancing-Formeln, 1:1 aus dem Browser-Prototyp (Version 9, bot-kalibriert).
    /// Ziel: Nebelfürst k fällt ab Machtstufe 2, 6, 10, …, 38.
    /// </summary>
    public static class Balance
    {
        public const float FieldW = 720f, FieldH = 1280f;
        /// <summary>Der Prototyp rechnet zwei Simulationsschritte pro Bild. "Normal" ist also doppelte Zeit.</summary>
        public const int BaseSpeed = 2;

        public const int HpGrowthWaves = 20;   // BAL.g1
        public const float HpLateGrowth = 1.02f; // BAL.g2
        public const float BossFactor = 26f;
        public static readonly float[] BossMul = { 1.99f, 2.0f, 2.15f, 3.01f, 3.3f, 3.3f, 4.75f, 4.2f, 1.4f, 1.4f };
        public const int TowerMaxLevel = 7;

        /// <summary>Grund-Leben eines normalen Gegners in Welle n.</summary>
        public static float HpN(int n) =>
            20f * (float)Math.Pow(1.10, Math.Min(n - 1, HpGrowthWaves)) * (float)Math.Pow(HpLateGrowth, Math.Max(0, n - 1 - HpGrowthWaves));

        public static int CountN(int n) => Math.Min(6 + 2 * n, 40);
        public static int CoinN(int n) => 1 + n / 5;

        /// <summary>Preis einer dauerhaften Upgrade-Stufe (in Embers).</summary>
        public static int UpgradePrice(int level) => (int)Math.Round(8 * Math.Pow(1.25, level));

        /// <summary>Münzkosten eines Bauplatzes: Bau = Grundpreis, jede weitere Stufe verdoppelt.</summary>
        public static int PlotCost(int basePrice, int level) => level == 0 ? basePrice : basePrice * (1 << level);

        public static float TowerLevelMul(int level) => (float)Math.Pow(1.5, level - 1);

        public static float BossHp(int bossIndex1, int wave, int huntTier = 0) =>
            BossFactor * HpN(wave) * BossMul[(bossIndex1 - 1) % 10] * (huntTier > 0 ? 1 + .35f * (huntTier - 1) : 1);

        /// <summary>Embers am Ende eines Laufs.</summary>
        public static int EmbersFor(int cleared, int bosses)
        {
            int s = 0;
            for (int n = 1; n <= cleared; n++) s += 1 + n / 10;
            return s + 10 * bosses;
        }
    }

    /// <summary>Dauerhafte Upgrade-Stufen (Meta-Fortschritt).</summary>
    [Serializable]
    public class Levels
    {
        public int towers, hero, bastion, start, collector;
        public int Total => towers + hero + bastion + start + collector;

        /// <summary>Verteilt eine Machtstufe gleichmäßig auf alle fünf Kategorien (wie der Balancing-Bot).</summary>
        public static Levels Spread(int total)
        {
            var l = new Levels();
            for (int i = 0; i < total; i++)
                switch (i % 5) { case 0: l.towers++; break; case 1: l.hero++; break; case 2: l.bastion++; break; case 3: l.start++; break; default: l.collector++; break; }
            return l;
        }
    }

    /// <summary>Aus Upgrades und Held berechnete Werte für einen Lauf.</summary>
    public struct RunMults
    {
        public float tower, hero, heroSpeed, coin, magnet;
        public int lives, start;

        /// <summary>Werte aus Upgrades, Held und (wenn angegeben) angelegter Ausrüstung.</summary>
        public static RunMults From(Levels L, HeroDef h, Profile gear = null)
        {
            float G(string slot) => gear == null ? 0 : gear.GearStat(slot);
            return new RunMults
            {
                tower = (float)Math.Pow(1.12, L.towers) * h.towerBonus * (1 + G("amulett") / 100f),
                hero = (float)Math.Pow(1.1, L.hero) * (1 + G("waffe") / 100f),
                heroSpeed = 210f * (1 + .03f * L.hero) * h.speed,
                lives = 20 + 3 * L.bastion + h.lives + (int)G("ruestung"),
                start = 15 + 10 * L.start,
                coin = (1 + .08f * L.collector) * (1 + G("laterne") / 100f),
                magnet = 75f * (1 + .1f * L.collector),
            };
        }
    }
}
