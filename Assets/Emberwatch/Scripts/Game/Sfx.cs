using System.Collections.Generic;
using UnityEngine;
using W = Emberwatch.Game.Synth.Wave;
using F = Emberwatch.Game.Synth.Filt;

namespace Emberwatch.Game
{
    /// <summary>Alle Soundeffekte, Klang für Klang aus dem Browser-Prototyp übernommen.</summary>
    public static class Sfx
    {
        static readonly Dictionary<string, float> lim = new Dictionary<string, float>();
        static int coinCount; static float coinT;

        static Synth S => Synth.I;
        static float Mf(float m) => Synth.Mf(m);

        static bool Can(string k, float ms)
        {
            if (S == null || !S.sfxOn) return false;
            if (k == null) return true;
            float now = Time.realtimeSinceStartup * 1000f;
            if (lim.TryGetValue(k, out var until) && until > now) return false;
            lim[k] = now + ms;
            return true;
        }

        public static void Shot(string kind)
        {
            switch (kind)
            {
                case "cat": if (!Can("cat", 110)) return; S.Tone(150, .12f, .12f, f2: 60); S.Noise(.07f, .06f, F.Low, 700); break;
                case "frost": if (!Can("frost", 80)) return; S.Tone(1700, .09f, .035f, f2: 2500); S.Tone(2500, .07f, .022f, f2: 3300, at: .03f); break;
                case "fire": if (!Can("fire", 80)) return; S.Noise(.15f, .09f, F.Band, 500, 1800, .8f); break;
                default: if (!Can("bow", 60)) return; S.Noise(.045f, .09f, F.High, 3500); S.Tone(760, .07f, .05f, W.Triangle, 320); break;
            }
        }

        public static void Hero(Sim.AttackType k, bool crit)
        {
            if (!Can("hero", 70)) return;
            if (k == Sim.AttackType.Arrow) { S.Noise(.05f, .08f, F.High, 2500); S.Tone(900, .08f, .05f, W.Triangle, 380); }
            else if (k == Sim.AttackType.Frost) { S.Tone(1200, .12f, .04f, W.Sine, 2000, verb: .3f); S.Noise(.08f, .04f, F.High, 6000); }
            else { S.Noise(.08f, .11f, F.Band, 2600, 700, 1.5f); S.Tone(180, .06f, .05f, W.Triangle, 90); }
            if (crit) S.Tone(1568, .12f, .04f, W.Triangle, at: .02f, verb: .3f);
        }

        public static void Die()
        {
            if (!Can("die", 40)) return;
            float f = 230 + Random.value * 120;
            S.Tone(f, .1f, .03f, W.Square, f * .4f, lp: 1600);
            S.Noise(.07f, .05f, F.Band, 900);
        }

        public static void BossDie()
        {
            if (!Can(null, 0)) return;
            S.Noise(1.6f, .35f, F.Low, 700, 40, verb: .5f);
            S.Tone(80, 1.4f, .3f, f2: 30);
            int[] st = { 0, 4, 7, 12, 16 };
            for (int i = 0; i < st.Length; i++) S.Tone(Mf(62 + st[i]), 1.4f, .07f, W.Triangle, a: .02f, at: .4f + i * .12f, verb: .6f);
        }

        public static void Coin()
        {
            if (!Can("coin", 45)) return;
            float now = Time.realtimeSinceStartup;
            coinCount = now - coinT < .45f ? Mathf.Min(coinCount + 1, 10) : 0;
            coinT = now;
            float f = 1046 * Mathf.Pow(2, coinCount / 24f);
            S.Tone(f, .05f, .04f, W.Triangle);
            S.Tone(f * 1.5f, .12f, .04f, W.Triangle, at: .045f);
        }

        public static void SkillPoint()
        {
            if (!Can("sp", 150)) return;
            int[] st = { 0, 4, 7, 12, 16, 19 };
            for (int i = 0; i < st.Length; i++) S.Tone(Mf(76 + st[i]), .25f, .035f, at: i * .05f, verb: .5f);
        }

        public static void Build()
        {
            if (!Can("build", 120)) return;
            S.Noise(.1f, .14f, F.Low, 900);
            S.Tone(196, .1f, .05f, W.Square, lp: 1200);
            S.Tone(294, .1f, .05f, W.Square, lp: 1200, at: .09f);
            S.Tone(Mf(79), .3f, .035f, W.Triangle, at: .16f, verb: .4f);
        }

        public static void Hit()
        {
            if (!Can("hit", 180)) return;
            S.Tone(120, .3f, .12f, W.Saw, 60, lp: 500);
            S.Noise(.2f, .12f, F.Low, 400);
        }

        public static void Freeze()
        {
            if (!Can("freeze", 120)) return;
            S.Tone(2600, .28f, .035f, f2: 1700, verb: .4f);
            S.Tone(3400, .2f, .02f, f2: 2200, at: .04f);
        }

        public static void Skill(string id)
        {
            if (!Can(null, 0)) return;
            S.Noise(.32f, .12f, F.Band, 300, 2400, .7f);
            switch (id)
            {
                case "fire": case "quake": case "whirl":
                    S.Noise(.6f, .25f, F.Low, 1200, 90, verb: .3f); S.Tone(90, .5f, .22f, f2: 40); break;
                case "horn": case "eagle": case "soul": case "overload": case "poison":
                    { int[] ms = { 50, 57, 62 }; for (int i = 0; i < 3; i++) S.Tone(Mf(ms[i]), .55f, .05f, W.Saw, hold: .2f, lp: 900 + i * 200, a: .06f, verb: .4f); }
                    break;
                case "ban": case "net": case "wall": case "mark":
                    S.Tone(110, .7f, .12f, W.Triangle, a: .03f, verb: .5f); S.Tone(165, .6f, .06f, a: .05f, verb: .5f); S.Tone(Mf(81), .4f, .03f, f2: Mf(74), at: .05f, verb: .5f); break;
                case "storm": case "nova": case "hail":
                    for (int i = 0; i < 6; i++) S.Tone(1800 + Random.value * 2200, .35f, .025f, at: i * .04f, verb: .6f);
                    S.Noise(.5f, .06f, F.High, 5000); break;
                case "magnet": case "vein": case "turret":
                    { int[] ms = { 72, 76, 79, 84 }; for (int i = 0; i < 4; i++) S.Tone(Mf(ms[i]), .2f, .04f, W.Triangle, at: i * .06f, verb: .3f); }
                    break;
                default:
                    S.Noise(.18f, .12f, F.High, 1800); S.Tone(2200, .18f, .04f, W.Saw, 300, lp: 3000); break;
            }
        }

        public static void WaveIn()
        {
            if (!Can("wave", 500)) return;
            S.Tone(95, .22f, .18f, f2: 50);
            S.Tone(95, .25f, .2f, f2: 50, at: .2f);
            S.Tone(Mf(62), .5f, .03f, W.Saw, lp: 700, a: .05f, at: .2f, verb: .4f);
        }

        public static void BossIn()
        {
            if (!Can("bossIn", 2000)) return;
            foreach (var m in new[] { 38, 45 }) S.Tone(Mf(m), 1.6f, .12f, W.Saw, hold: .4f, lp: 520, a: .2f, verb: .6f);
            float[] fs = { 180, 262, 397, 541, 733 };
            for (int i = 0; i < fs.Length; i++) S.Tone(fs[i], 2.6f - i * .3f, .05f, at: .05f, verb: .7f);
            S.Noise(1.2f, .12f, F.Low, 300, verb: .4f);
        }

        public static void Win()
        {
            if (!Can(null, 0)) return;
            int[] st = { 0, 4, 7, 12 };
            for (int i = 0; i < 4; i++) S.Tone(Mf(62 + st[i]), .3f, .045f, W.Square, lp: 2400, at: i * .14f);
            foreach (var m in new[] { 62, 66, 69, 74 }) S.Tone(Mf(m), 1.4f, .05f, W.Triangle, at: .6f, a: .03f, verb: .6f);
        }

        public static void Lose()
        {
            if (!Can(null, 0)) return;
            int[] st = { 0, -3, -7, -12 };
            for (int i = 0; i < 4; i++) S.Tone(Mf(62 + st[i]), .5f, .07f, W.Triangle, at: i * .28f, verb: .5f);
            S.Tone(Mf(38), 2f, .1f, at: .84f, a: .1f, verb: .5f);
        }

        public static void Ui()
        {
            if (!Can("ui", 40)) return;
            S.Tone(900, .035f, .03f, W.Triangle, 1200);
        }
    }
}
