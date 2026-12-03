using System.Collections.Generic;

namespace Emberwatch.Sim
{
    public class Enemy
    {
        static int nextId;
        public readonly int id = ++nextId;
        // Hinweis: Clone() kopiert auch die id. Zwillinge (Boss 5) teilen sie, die Darstellung nutzt die Objekt-Referenz.
        public EnemyType type;          // null bei Bossen
        public int boss;                // 0 = kein Boss, sonst Nebelfürst 1..n
        public string name;
        public List<int> tricks = new List<int>();
        public float hp, max, speed, d, r;
        public int coins;
        public bool elite, armor, heal, fly, split, phase, child;
        public float slow, invis, sprint, trickT, t2;
        public float root, marked, poison, poisonDps;
        public bool frozen;
        // Bosstricks
        public bool splitDone, twin;
        public int heads; public float headT, headFloor, reflect;
        public bool leaked;
        public Enemy Clone() => (Enemy)MemberwiseClone();
        public bool Alive => hp > 0;
    }

    public class Plot
    {
        public Vec2 pos;
        public int baseCost;
        public int level;
        public string kind;   // null = noch nicht gebaut
        public float hold, cd, frozen;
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

    /// <summary>Brennender Boden, Eisfeld, Pfeilhagel, Klingenwirbel: Fläche mit Schaden pro Sekunde.</summary>
    public class Burn
    {
        public Vec2 pos;
        public float R, t, dps;
        public bool slow, follow;
        public string kind;
    }

    public class Turret
    {
        public Vec2 pos;
        public float t, cd, dmg;
        public bool spirit; // Ember-Geist aus dem Hirtenhorn
    }

    public class IceWall
    {
        public float d, t, dps;
        public bool stopsBosses;
    }

    public class SpDrop
    {
        public Vec2 pos;
        public bool got;
    }

    public enum Phase { Pause, Spawn, Fight }

    public enum RunMode { Normal, Storm, Hunt }

    /// <summary>Ereignisse für Grafik und Sound (die Simulation selbst zeichnet nichts).</summary>
    public enum SimEventKind { WaveStart, BossAppears, EnemyDied, BossDied, Leak, TowerBuilt, TowerUpgraded, HeroHit, TowerShot, CoinPicked, SkillPicked, SkillCast, BossTrick, RunOver, Boom, HuntWon, TimeUp }

    public struct SimEvent
    {
        public SimEventKind kind;
        public Vec2 pos;
        public int value;
        public string text;
    }
}
