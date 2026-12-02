using System.Collections.Generic;

namespace Emberwatch.Sim
{
    public class Enemy
    {
        static int nextId;
        public readonly int id = ++nextId;
        public EnemyType type;          // null bei Bossen
        public int boss;                // 0 = kein Boss, sonst Nebelfürst 1..n
        public string name;
        public List<int> tricks = new List<int>();
        public float hp, max, speed, d, r;
        public int coins;
        public bool elite, armor, heal, fly, split, phase, child;
        public float slow, invis, sprint, trickT, t2;
        public bool leaked;
        public bool Alive => hp > 0;
    }

    public class Plot
    {
        public Vec2 pos;
        public int baseCost;
        public int level;
        public string kind;   // null = noch nicht gebaut
        public float hold, cd;
        public int Cost => Balance.PlotCost(baseCost, level);
    }

    public class Shot
    {
        public Vec2 pos;
        public Enemy target;
        public string kind;
        public float dmg, bossDmg;
        public bool dead;
    }

    public class CoinDrop
    {
        public Vec2 pos;
        public int value;
        public bool got;
    }

    public enum Phase { Pause, Spawn, Fight }

    /// <summary>Ereignisse für Grafik und Sound (die Simulation selbst zeichnet nichts).</summary>
    public enum SimEventKind { WaveStart, BossAppears, EnemyDied, BossDied, Leak, TowerBuilt, TowerUpgraded, HeroHit, TowerShot, CoinPicked, RunOver }

    public struct SimEvent
    {
        public SimEventKind kind;
        public Vec2 pos;
        public int value;
        public string text;
    }
}
