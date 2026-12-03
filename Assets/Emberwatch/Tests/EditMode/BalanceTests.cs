using Emberwatch.Sim;
using NUnit.Framework;

namespace Emberwatch.Tests
{
    /// <summary>Prüft, dass die Formeln exakt die Werte des Browser-Prototyps liefern.</summary>
    public class BalanceTests
    {
        [Test]
        public void HpN_MatchesPrototype()
        {
            Assert.AreEqual(20f, Balance.HpN(1), .001f);
            Assert.AreEqual(20f * 1.1f, Balance.HpN(2), .01f);
            Assert.AreEqual(20f * (float)System.Math.Pow(1.1, 20), Balance.HpN(21), .1f);
            Assert.AreEqual(20f * (float)System.Math.Pow(1.1, 20) * 1.02f, Balance.HpN(22), .1f);
        }

        [Test]
        public void WaveCountAndCoins()
        {
            Assert.AreEqual(8, Balance.CountN(1));
            Assert.AreEqual(40, Balance.CountN(30));
            Assert.AreEqual(1, Balance.CoinN(4));
            Assert.AreEqual(2, Balance.CoinN(5));
        }

        [Test]
        public void Prices()
        {
            Assert.AreEqual(8, Balance.UpgradePrice(0));
            Assert.AreEqual(10, Balance.UpgradePrice(1));
            Assert.AreEqual(5, Balance.PlotCost(5, 0));
            Assert.AreEqual(20, Balance.PlotCost(5, 2));
        }

        [Test]
        public void BossHp_UsesFactorAndMultiplier()
        {
            Assert.AreEqual(26f * Balance.HpN(10) * 1.99f, Balance.BossHp(1, 10), .5f);
        }

        [Test]
        public void SpreadLevels_IsEven()
        {
            var l = Levels.Spread(7);
            Assert.AreEqual(7, l.Total);
            Assert.AreEqual(2, l.towers);
            Assert.AreEqual(2, l.hero);
            Assert.AreEqual(1, l.collector);
        }
    }

    /// <summary>Der Bot spielt echte Läufe ohne Grafik.</summary>
    public class SimTests
    {
        [Test]
        public void WithoutHero_EnemiesReachBastion()
        {
            var sim = new GameSim(new Levels(), "waechterin", 1);
            sim.heroPos = new Vec2(700, 100); // Held steht weit weg und baut nichts
            for (int i = 0; i < 30 * 120 && !sim.over; i++) sim.Step(1f / 30f, new Vec2(0, 0));
            Assert.Less(sim.lives, 20);
        }

        [Test]
        public void Bot_ClearsEarlyWaves()
        {
            var sim = SimBot.Run(Levels.Spread(2), "waechterin", 5);
            Assert.GreaterOrEqual(sim.cleared, 5, "Der Bot sollte die ersten 5 Wellen schaffen");
            Assert.Greater(sim.plots.FindAll(p => p.level > 0).Count, 0, "Der Bot sollte Türme gebaut haben");
        }

        [Test]
        public void AllHeroes_RunWithoutErrors()
        {
            foreach (var h in Content.Heroes)
            {
                var sim = SimBot.Run(Levels.Spread(6), h.id, 12, maxTime: 900);
                Assert.Greater(sim.cleared, 0, h.name);
            }
        }
    }

    /// <summary>Skills, Skillbaum und Bosstricks.</summary>
    public class SkillTests
    {
        [Test]
        public void Heroes_BoughtWithEmbers()
        {
            var p = new Profile { embers = 100 };
            Assert.IsTrue(p.HeroUnlocked("waechterin"));
            Assert.IsFalse(p.HeroUnlocked("waldlaeufer"));
            Assert.IsFalse(p.BuyHero("frostweberin"), "zu teuer");
            Assert.IsTrue(p.BuyHero("waldlaeufer"));
            Assert.AreEqual(100 - Content.Hero("waldlaeufer").price, p.embers);
            Assert.IsTrue(p.HeroUnlocked("waldlaeufer"));
            Assert.IsFalse(p.BuyHero("waldlaeufer"), "nicht doppelt kaufen");

            var old = new Profile { version = 1, bossesBeaten = 2 };
            old.Migrate();
            Assert.IsTrue(old.HeroUnlocked("frostweberin"), "alte Freischaltungen bleiben");
            Assert.IsFalse(old.HeroUnlocked("brann"));
        }

        [Test]
        public void SkillTree_CostsAndLimits()
        {
            var p = new Profile { sp = 6 };
            Assert.IsTrue(p.BuyNode("fire"));   // 1
            Assert.IsTrue(p.BuyNode("fire"));   // 2
            Assert.IsTrue(p.BuyNode("fire"));   // 3 → 6 ausgegeben
            Assert.IsFalse(p.BuyNode("fire"));  // nächster Knoten kostet 5
            Assert.AreEqual(0, p.SpFree);
            Assert.AreEqual(3, p.Nodes("fire"));
        }

        [Test]
        public void UseSkill_StartsCooldown()
        {
            var sim = new GameSim(new Profile());
            Assert.AreEqual("fire", sim.slots[0]);
            Assert.IsTrue(sim.UseSkill(0));
            Assert.IsFalse(sim.UseSkill(0));
            Assert.AreEqual(15f, sim.CdLeft("fire"), .01f);
        }

        [Test]
        public void CooldownNode_ReducesCooldown()
        {
            var p = new Profile { sp = 20 };
            p.BuyNode("fire"); p.BuyNode("fire"); p.BuyNode("fire"); // Knoten 3 = −20 % Abklingzeit
            var sim = new GameSim(p);
            Assert.AreEqual(12f, sim.CdOf("fire"), .01f);
        }

        [Test]
        public void Upgrades_CostEmbers()
        {
            var p = new Profile { embers = 18 };
            Assert.IsTrue(p.BuyUpgrade(0));  // 8
            Assert.IsTrue(p.BuyUpgrade(0));  // 10
            Assert.IsFalse(p.BuyUpgrade(0)); // 13 > 0
            Assert.AreEqual(2, p.levels.towers);
            Assert.AreEqual(0, p.embers);
        }

        [Test]
        public void Boss5_SplitsAtHalfHealth()
        {
            var sim = new GameSim(new Profile());
            sim.wave = 50;
            var boss = sim.Spawn("boss:5");
            boss.d = 100;
            sim.Damage(boss, boss.max * .6f);
            Assert.AreEqual(2, sim.enemies.FindAll(e => e.boss == 5).Count);
        }

        [Test]
        public void Boss10_HasThreeRandomTricks()
        {
            var sim = new GameSim(new Profile(), 7);
            sim.wave = 100;
            var boss = sim.Spawn("boss:10");
            Assert.AreEqual(3, boss.tricks.Count);
        }

        [Test]
        public void Bot_WithSkills_BeatsFirstBossAtPower2()
        {
            // Im Prototyp fällt Nebelfürst 1 bei Machtstufe 2. Mehrere Seeds, weil Zufall mitspielt.
            int wins = 0;
            for (int seed = 1; seed <= 3; seed++)
                if (SimBot.Run(Levels.Spread(2), "waechterin", 10, seed).bossKills >= 1) wins++;
            Assert.GreaterOrEqual(wins, 2, "Der Bot sollte Nebelfürst 1 bei Machtstufe 2 meist schaffen");
        }
    }
}
