using System;

namespace Emberwatch.Sim
{
    /// <summary>
    /// Der Balancing-Bot aus dem Prototyp: baut und verbessert immer den günstigsten bezahlbaren Turm,
    /// sammelt Münzen ein, setzt Skills ein, sobald sie bereit sind, und läuft sonst zum vordersten Gegner.
    /// </summary>
    public class SimBot
    {
        readonly GameSim g;
        float lastDt = 1f / 30f;
        public SimBot(GameSim sim) { g = sim; }

        public Vec2 Decide(float dt)
        {
            lastDt = dt;
            if (g.enemies.Count > 0) { g.UseSkill(0); g.UseSkill(1); } // Skills einsetzen, sobald sie bereit sind
            if (g.onPlot != null && g.onPlot.level == 0 && g.coins >= g.onPlot.Cost) g.BuildKind("bow"); // bei mehreren Turmarten: Bogenturm wählen
            Plot target = null;
            foreach (var pl in g.plots)
                if (pl.level < Balance.TowerMaxLevel && g.coins >= pl.Cost && (target == null || pl.Cost < target.Cost)) target = pl;
            if (target != null) return Toward(target.pos, 4);

            CoinDrop coin = null; float cd = 1e9f;
            foreach (var c in g.drops) { float d = Vec2.Dist(c.pos, g.heroPos); if (d < cd) { cd = d; coin = c; } }
            if (coin != null) return Toward(coin.pos, 2);

            Enemy front = null;
            foreach (var e in g.enemies) if (e.d > 0 && (front == null || e.d > front.d)) front = e;
            if (front != null) return Toward(g.PosOf(front), g.hero.range * .6f);
            return Toward(Content.HeroStart, 4);
        }

        Vec2 Toward(Vec2 p, float stopAt)
        {
            var d = p - g.heroPos; float l = d.Length;
            if (l <= stopAt) return new Vec2(0, 0);
            float step = g.m.heroSpeed * lastDt; // nicht über das Ziel hinauslaufen
            return d * (1 / Math.Max(l, step));
        }

        /// <summary>Spielt einen Lauf bis zum Ende oder bis maxWave und gibt die geschafften Wellen zurück.</summary>
        public static GameSim Run(Levels levels, string heroId, int maxWave, int seed = 1, float dt = 1f / 30f, float maxTime = 7200f, int bossesBeaten = 0)
        {
            var sim = new GameSim(levels, heroId, seed, bossesBeaten);
            return Play(sim, maxWave, dt, maxTime);
        }

        public static GameSim Play(GameSim sim, int maxWave, float dt = 1f / 30f, float maxTime = 7200f)
        {
            var bot = new SimBot(sim);
            while (!sim.over && sim.cleared < maxWave && sim.time < maxTime) sim.Step(dt, bot.Decide(dt));
            return sim;
        }
    }
}
