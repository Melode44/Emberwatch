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
}
