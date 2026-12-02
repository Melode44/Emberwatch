using System;

namespace Emberwatch.Sim
{
    /// <summary>Einfacher 2D-Vektor in Spielkoordinaten (720 × 1280, y wächst nach unten wie im Prototyp).</summary>
    public struct Vec2
    {
        public float x, y;
        public Vec2(float x, float y) { this.x = x; this.y = y; }
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.x + b.x, a.y + b.y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.x - b.x, a.y - b.y);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.x * k, a.y * k);
        public float Length => (float)Math.Sqrt(x * x + y * y);
        public static float Dist(Vec2 a, Vec2 b) => (a - b).Length;
        public override string ToString() => $"({x:0.#}, {y:0.#})";
    }
}
