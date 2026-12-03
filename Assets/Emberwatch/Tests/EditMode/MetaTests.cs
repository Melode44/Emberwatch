using System.Collections.Generic;
using Emberwatch.Sim;
using NUnit.Framework;

namespace Emberwatch.Tests
{
    /// <summary>Endgame, Ausrüstung, Pass und Missionen wie im Prototyp.</summary>
    public class MetaTests
    {
        static Profile WithItem(string slot, int rar, int val, bool myth = false, int boss = 1)
        {
            var p = new Profile();
            var it = new Item { id = "t1", slot = slot, rar = rar, val = val, myth = myth, boss = boss, name = "Test" };
            p.bag.Add(it); p.ToggleWear(it);
            return p;
        }

        [Test]
        public void Gear_ChangesRunValues()
        {
            var h = Content.Hero("waechterin");
            var baseM = RunMults.From(new Levels(), h);
            Assert.AreEqual(baseM.hero * 1.3f, RunMults.From(new Levels(), h, WithItem("waffe", 4, 30)).hero, .001f);
            Assert.AreEqual(baseM.lives + 12, RunMults.From(new Levels(), h, WithItem("ruestung", 4, 12)).lives);
            var sim = new GameSim(WithItem("helm", 2, 10));
            Assert.AreEqual(15 * .9f, sim.CdOf("fire"), .001f);
        }

        [Test]
        public void HeartOfMist_GivesThirdSlot()
        {
            var p = WithItem("amulett", 4, 24, true, 10);
            p.bossesBeaten = 3;
            Assert.AreEqual(3, p.SkillSlots);
            p.ToggleSkill("waechterin", "horn");
            p.ToggleSkill("waechterin", "magnet");
            var sim = new GameSim(p);
            Assert.AreEqual("magnet", sim.slots[2]);
        }

        [Test]
        public void Hunt_StartsBeforeBossWithCoins()
        {
            var p = new Profile { bossesBeaten = 5 };
            var sim = new GameSim(p, 1, RunMode.Hunt, 3, 4);
            Assert.AreEqual(29, sim.wave);
            Assert.IsTrue(sim.build);
            Assert.AreEqual(Gear.HuntCoins(3, sim.m), sim.coins);
            sim.wave = 30;
            var b = sim.Spawn("boss:3");
            Assert.AreEqual(Balance.BossHp(3, 30) * (1 + .35f * 3), b.max, 1f);
        }

        [Test]
        public void Storm_EndsAfterTenMinutes()
        {
            var sim = new GameSim(new Profile(), 1, RunMode.Storm);
            for (int i = 0; i < 2 * 601 * 20 && !sim.over; i++) { sim.lives = 99; sim.Step(.05f, new Vec2(0, 0)); }
            Assert.IsTrue(sim.timeUp);
        }

        [Test]
        public void DropTable_SumsTo100()
        {
            foreach (int t in new[] { 1, 5, 10 })
            {
                float s = 0; foreach (var v in Gear.DropTable(t)) s += v;
                Assert.AreEqual(100f, s, .01f);
            }
        }

        [Test]
        public void Upgrades_ShareOnePrice()
        {
            var p = new Profile { embers = 1000 };
            int c0 = p.UpgradeCost(0);
            p.BuyUpgrade(2);
            Assert.AreEqual(Balance.UpgradePrice(1), p.UpgradeCost(0));
            Assert.AreEqual(p.UpgradeCost(0), p.UpgradeCost(4));
            Assert.Less(c0, p.UpgradeCost(0));
        }

        [Test]
        public void Pass_RewardsAndClaims()
        {
            var p = new Profile { passXp = 250 * 5 };
            Assert.AreEqual(5, p.PassLevel);
            Assert.IsTrue(p.CanClaim(5, false));
            Assert.IsFalse(p.CanClaim(5, true));
            p.ClaimPass(5, false);
            Assert.AreEqual(50, p.glimmer);
            p.passPrem = true; p.ClaimPass(1, true);
            Assert.IsTrue(p.OwnsSkin("nebelhexe"));
        }

        [Test]
        public void DailyMissions_PickThreeDifferent()
        {
            var l = Missions.PickDaily("2026-12-3");
            Assert.AreEqual(3, l.Count);
            Assert.AreEqual(3, new HashSet<int>(l).Count);
        }
    }
}
