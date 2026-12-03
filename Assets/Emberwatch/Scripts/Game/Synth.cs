using System;
using System.Collections.Generic;
using UnityEngine;

namespace Emberwatch.Game
{
    /// <summary>
    /// Kleiner Software-Synthesizer wie im Browser-Prototyp (dort WebAudio): Oszillatoren, gefiltertes Rauschen,
    /// Hüllkurven, Hall und Echo. Alle Töne entstehen live, es gibt keine Sounddateien.
    /// Läuft im Audio-Thread über OnAudioFilterRead. Die Musik (D-Moll, Menü / Kampf / Boss) wird dort auch gespielt.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class Synth : MonoBehaviour
    {
        public static Synth I;

        public enum Wave { Sine, Triangle, Square, Saw, Noise }
        public enum Filt { None, Low, High, Band }

        // Einstellungen (Hauptthread schreibt, Audio-Thread liest)
        public volatile bool musicOn = true, sfxOn = true, paused;
        public volatile int musicMode; // 0 Menü, 1 Kampf, 2 Boss
        const float VM = .45f, VS = .8f;

        struct Voice
        {
            public Wave wave; public Filt filt;
            public double f, f2, ff, ff2, det, q, lp;
            public float v, a, hold, d, verb, echo;
            public bool music;
            public long start, len;           // in Samples
            public double phase;
            public float x1, x2, y1, y2;      // Filterzustand
            public float b0, b1, b2, a1, a2; public int coefAge;
            public float delaySec;            // Startverzögerung beim Einreihen
        }

        readonly List<Voice> pending = new List<Voice>();
        readonly object gate = new object();
        Voice[] voices = new Voice[160];
        int voiceCount;
        int fs = 48000;
        long clock;
        uint rng = 2463534242;

        // Hall (vereinfachter Freeverb) und Echo
        float[][] comb; int[] combIdx; float[] combStore;
        float[][] ap; int[] apIdx;
        float[] dly; int dlyIdx;
        float musGain, sfxGain;

        void Awake()
        {
            I = this;
            fs = AudioSettings.outputSampleRate;
            musicOn = PlayerPrefs.GetInt("ew-music", 1) == 1;
            sfxOn = PlayerPrefs.GetInt("ew-sfx", 1) == 1;
            int[] cl = { 1116, 1188, 1277, 1356, 1422, 1491 };
            comb = new float[cl.Length][]; combIdx = new int[cl.Length]; combStore = new float[cl.Length];
            for (int i = 0; i < cl.Length; i++) comb[i] = new float[cl[i] * fs / 44100];
            int[] al = { 556, 441, 341 };
            ap = new float[al.Length][]; apIdx = new int[al.Length];
            for (int i = 0; i < al.Length; i++) ap[i] = new float[al[i] * fs / 44100];
            dly = new float[(int)(fs * .42f)];
            var src = GetComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0;
            src.loop = true;
            src.Play();
        }

        public void SetMusic(bool on) { musicOn = on; PlayerPrefs.SetInt("ew-music", on ? 1 : 0); }
        public void SetSfx(bool on) { sfxOn = on; PlayerPrefs.SetInt("ew-sfx", on ? 1 : 0); }

        public static float Mf(float m) => 440f * Mathf.Pow(2f, (m - 69f) / 12f);

        // ---------- Töne einreihen (Hauptthread) ----------
        public void Tone(float f, float d, float v, Wave wave = Wave.Sine, float f2 = 0, float a = .004f, float hold = 0, float lp = 0, float q = .7f,
                         float det = 0, float at = 0, float verb = 0, float echo = 0)
        {
            if (!sfxOn) return;
            Enqueue(MakeTone(f, d, v, wave, f2, a, hold, lp, q, det, verb, echo, false), at);
        }

        public void Noise(float d, float v, Filt ft = Filt.Band, float ff = 1000, float ff2 = 0, float q = 1, float a = .004f, float at = 0, float verb = 0)
        {
            if (!sfxOn) return;
            Enqueue(MakeNoise(d, v, ft, ff, ff2, q, a, verb, false), at);
        }

        void Enqueue(Voice vo, float at) { vo.delaySec = at; lock (gate) pending.Add(vo); }

        static Voice MakeTone(float f, float d, float v, Wave wave, float f2, float a, float hold, float lp, float q, float det, float verb, float echo, bool music) =>
            new Voice { wave = wave, f = f, f2 = f2, d = d, v = v, a = a, hold = hold, lp = lp, q = q, det = det, verb = verb, echo = echo, music = music, filt = lp > 0 ? Filt.Low : Filt.None, ff = lp, ff2 = 0 };

        static Voice MakeNoise(float d, float v, Filt ft, float ff, float ff2, float q, float a, float verb, bool music) =>
            new Voice { wave = Wave.Noise, d = d, v = v, filt = ft, ff = ff, ff2 = ff2, q = q, a = a, verb = verb, music = music };

        void Start_(ref Voice vo, long at)
        {
            vo.start = at;
            vo.len = (long)((vo.a + vo.hold + vo.d + .05f) * fs);
            if (vo.wave == Wave.Noise) vo.phase = 0;
            vo.coefAge = 999;
            if (voiceCount >= voices.Length)
            {
                // ältesten Ton ersetzen
                int old = 0; for (int i = 1; i < voiceCount; i++) if (voices[i].start < voices[old].start) old = i;
                voices[old] = vo; return;
            }
            voices[voiceCount++] = vo;
        }

        // ---------- Musik (Audio-Thread) ----------
        static readonly int[][] Chords =
        {
            new[] { 38, 50, 53, 57 }, new[] { 34, 50, 53, 58 }, new[] { 41, 48, 53, 57 }, new[] { 36, 48, 52, 55 },
            new[] { 43, 50, 55, 58 }, new[] { 33, 49, 52, 57 }, new[] { 39, 51, 55, 58 },
        }; // Dm Bb F C Gm A Eb
        class MT { public float bpm, pad, bl, arpV; public int[] prog, bass, arp, kick, hat, sn; public int arpO; }
        static readonly MT[] Moods =
        {
            new MT { bpm = 68, prog = new[] { 0, 1, 2, 3 }, pad = .022f, bass = new[] { 0 }, bl = 14, arp = new[] { 0, 6, 10 }, arpO = 12, arpV = .03f, kick = new int[0], hat = new int[0], sn = new int[0] },
            new MT { bpm = 96, prog = new[] { 0, 3, 1, 5 }, pad = .016f, bass = new[] { 0, 7, 8, 14 }, bl = 2, arp = new[] { 0, 2, 4, 6, 8, 10, 12, 14 }, arpO = 12, arpV = .018f, kick = new[] { 0, 8 }, hat = new[] { 4, 12 }, sn = new int[0] },
            new MT { bpm = 118, prog = new[] { 0, 6, 0, 5 }, pad = .02f, bass = new[] { 0, 2, 4, 6, 8, 10, 12, 14 }, bl = 1.5f, arp = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 }, arpO = 0, arpV = .014f, kick = new[] { 0, 4, 8, 12 }, hat = new[] { 2, 6, 10, 14 }, sn = new[] { 4, 12 } },
        };
        int mode = -1, step, ai;
        long nextStep;

        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xffffff) / 16777216f; }

        void MusicTone(long at, float f, float d, float v, Wave w, float lp, float hold = 0, float a = .004f, float det = 0, float verb = 0, float echo = 0, float f2 = 0)
        {
            var vo = MakeTone(f, d, v, w, f2, a, hold, lp, .7f, det, verb, echo, true);
            Start_(ref vo, at);
        }

        void MusStep(long at)
        {
            var P = Moods[mode];
            float q = 60f / P.bpm / 4f;
            int s = step % 16, bar = step / 16;
            var ch = Chords[P.prog[(bar / 2) % P.prog.Length]];
            if (s == 0 && bar % 2 == 0)
                for (int i = 1; i < 4; i++)
                    foreach (var dt in new[] { -7f, 7f })
                        MusicTone(at, Mf(ch[i]), q * 10, P.pad, Wave.Saw, mode == 2 ? 650 : 850, q * 20, q * 6, dt, .5f);
            if (Array.IndexOf(P.bass, s) >= 0) MusicTone(at, Mf(ch[0] + 12), q * P.bl, mode == 0 ? .09f : .12f, Wave.Triangle, 500);
            if (Array.IndexOf(P.arp, s) >= 0)
            {
                int n;
                if (mode == 2) n = ch[new[] { 1, 1, 2, 1, 3, 1, 2, 1 }[s % 8]];
                else if (mode == 1) n = ch[1 + new[] { 0, 1, 2, 1 }[ai++ % 4]] + (bar % 4 >= 2 && s >= 8 ? 12 : 0);
                else n = ch[1 + (int)(Rand() * 3)] + (Rand() < .3f ? 12 : 0);
                MusicTone(at, Mf(n + P.arpO), mode == 0 ? q * 6 : q * 1.6f, P.arpV, mode == 2 ? Wave.Saw : Wave.Triangle, mode == 2 ? 1100 : 3000, 0, .004f, 0, 0, mode == 2 ? 0 : .6f);
            }
            if (Array.IndexOf(P.kick, s) >= 0) MusicTone(at, 130, .2f, .22f, Wave.Sine, 0, 0, .004f, 0, 0, 0, 42);
            if (Array.IndexOf(P.hat, s) >= 0) { var vo = MakeNoise(.035f, .025f, Filt.High, 7000, 0, 1, .004f, 0, true); Start_(ref vo, at); }
            if (Array.IndexOf(P.sn, s) >= 0)
            {
                var vo = MakeNoise(.12f, .07f, Filt.Band, 1800, 0, 1, .004f, .3f, true); Start_(ref vo, at);
                MusicTone(at, 190, .08f, .05f, Wave.Sine, 0, 0, .004f, 0, 0, 0, 140);
            }
        }

        // ---------- Klangerzeugung (Audio-Thread) ----------
        void Coefs(ref Voice vo, double f)
        {
            f = Math.Min(Math.Max(f, 20), fs * .45);
            double w0 = 2 * Math.PI * f / fs, c = Math.Cos(w0), sn = Math.Sin(w0), al = sn / (2 * Math.Max(.1, vo.q));
            double b0, b1, b2, a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
            switch (vo.filt)
            {
                case Filt.High: b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; break;
                case Filt.Band: b0 = al; b1 = 0; b2 = -al; break;
                default: b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; break;
            }
            vo.b0 = (float)(b0 / a0); vo.b1 = (float)(b1 / a0); vo.b2 = (float)(b2 / a0); vo.a1 = (float)(a1 / a0); vo.a2 = (float)(a2 / a0);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            lock (gate)
            {
                foreach (var p in pending) { var vo = p; Start_(ref vo, clock + (long)(p.delaySec * fs)); }
                pending.Clear();
            }
            int frames = data.Length / channels;
            float musT = musicOn ? VM * (paused ? .4f : 1f) : 0f, sfxT = sfxOn ? VS : 0f;
            float k = 1f - Mathf.Exp(-1f / (fs * .08f));

            for (int n = 0; n < frames; n++)
            {
                long now = clock + n;
                // Musik-Takt
                if (now >= nextStep)
                {
                    int want = musicMode;
                    if (mode < 0 || (step % 16 == 0 && want != mode)) { mode = want; step = 0; }
                    if (musicOn) MusStep(now);
                    nextStep = now + (long)(60.0 / Moods[mode].bpm / 4 * fs);
                    step++;
                }

                musGain += (musT - musGain) * k;
                sfxGain += (sfxT - sfxGain) * k;
                float mus = 0, sfx = 0, rev = 0, echo = 0;
                for (int i = 0; i < voiceCount; i++)
                {
                    ref var vo = ref voices[i];
                    long ts = now - vo.start;
                    if (ts < 0) continue;
                    if (ts >= vo.len) { voices[i] = voices[--voiceCount]; i--; continue; }
                    float t = ts / (float)fs;
                    // Hüllkurve
                    float env;
                    if (t < vo.a) env = .0001f + (vo.v - .0001f) * t / vo.a;
                    else if (t < vo.a + vo.hold) env = vo.v;
                    else env = vo.v * Mathf.Pow(.0001f / vo.v, Mathf.Min(1f, (t - vo.a - vo.hold) / vo.d));
                    float total = vo.a + vo.hold + vo.d;
                    float s;
                    if (vo.wave == Wave.Noise)
                    {
                        s = Rand() * 2 - 1;
                    }
                    else
                    {
                        double f = vo.f2 > 0 ? vo.f * Math.Pow(vo.f2 / vo.f, Math.Min(1.0, t / total)) : vo.f;
                        if (vo.det != 0) f *= Math.Pow(2, vo.det / 1200.0);
                        vo.phase += f / fs; if (vo.phase >= 1) vo.phase -= Math.Floor(vo.phase);
                        float ph = (float)vo.phase;
                        switch (vo.wave)
                        {
                            case Wave.Triangle: s = 1f - 4f * Mathf.Abs(ph - .5f); break;
                            case Wave.Square: s = ph < .5f ? 1f : -1f; break;
                            case Wave.Saw: s = 2f * ph - 1f; break;
                            default: s = Mathf.Sin(ph * 6.2831853f); break;
                        }
                    }
                    if (vo.filt != Filt.None)
                    {
                        if (++vo.coefAge >= 32)
                        {
                            vo.coefAge = 0;
                            double ff = vo.ff2 > 0 ? vo.ff * Math.Pow(vo.ff2 / vo.ff, Math.Min(1.0, t / (vo.a + vo.d))) : vo.ff;
                            Coefs(ref vo, ff);
                        }
                        float y = vo.b0 * s + vo.b1 * vo.x1 + vo.b2 * vo.x2 - vo.a1 * vo.y1 - vo.a2 * vo.y2;
                        vo.x2 = vo.x1; vo.x1 = s; vo.y2 = vo.y1; vo.y1 = y; s = y;
                    }
                    s *= env;
                    if (vo.music) mus += s; else sfx += s;
                    rev += s * vo.verb * (vo.music ? musGain : sfxGain);
                    echo += s * vo.echo;
                }

                // Echo (nur Musik)
                float dOut = dly[dlyIdx];
                dly[dlyIdx] = echo + dOut * .3f;
                dlyIdx = (dlyIdx + 1) % dly.Length;
                mus += dOut * .45f;

                // Hall
                float rin = rev * .06f, rout = 0;
                for (int c = 0; c < comb.Length; c++)
                {
                    var buf = comb[c]; int ix = combIdx[c];
                    float o = buf[ix];
                    combStore[c] = o * .75f + combStore[c] * .25f;
                    buf[ix] = rin + combStore[c] * .86f;
                    combIdx[c] = (ix + 1) % buf.Length;
                    rout += o;
                }
                for (int c = 0; c < ap.Length; c++)
                {
                    var buf = ap[c]; int ix = apIdx[c];
                    float bo = buf[ix];
                    buf[ix] = rout + bo * .5f;
                    rout = bo - rout;
                    apIdx[c] = (ix + 1) % buf.Length;
                }

                float m = (mus * musGain + sfx * sfxGain + rout * .3f) * .9f;
                // weicher Begrenzer statt Kompressor
                m = Mathf.Clamp(m, -3f, 3f);
                m = m * (27f + m * m) / (27f + 9f * m * m);
                for (int c = 0; c < channels; c++) data[n * channels + c] = m;
            }
            clock += frames;
        }
    }
}
