#if UNITY_EDITOR
using System;

namespace VRFPS.Audio.Synth
{
    /// <summary>
    /// Sons des alentours, de secours : le jeu se sert des enregistrements libres (Recorded/CREDITS.md) quand ils sont là. Recettes courtes, à base de
    /// bruit filtré et de quelques partiels.
    /// </summary>
    public static class WorldSynth
    {
        static float[] Hiss(int n, Rng r, params Biquad[] filters)
        {
            var b = new float[n];
            for (int i = 0; i < n; i++) b[i] = r.Signed();
            return Dsp.Filtered(b, filters);
        }

        /// <summary>Boucle : la fin se fond dans le début.</summary>
        static void Loop(float[] b, float[] longer)
        {
            int fade = longer.Length - b.Length;
            for (int i = 0; i < b.Length; i++)
            {
                double a = Math.PI * 0.5 * Math.Min(1.0, i / (double)fade);
                b[i] = i < fade ? (float)(longer[i] * Math.Sin(a) + longer[b.Length + i] * Math.Cos(a)) : longer[i];
            }
        }

        static void Voice(float[] b, double t0, double length, double f0, double f1, float gain, float rough, Rng r)
        {
            int start = Dsp.Index(t0), n = Dsp.Samples(length);
            double phase = 0;
            for (int i = 0; i < n && start + i < b.Length; i++)
            {
                double s = i / (double)n;
                phase += (f0 + (f1 - f0) * s) * (1 + rough * r.Signed()) / Dsp.Rate;
                float saw = (float)(2 * (phase - Math.Floor(phase)) - 1);
                b[start + i] += (saw + 0.4f * r.Signed()) * gain * Dsp.Bell(s * length, length);
            }
        }

        public static void Bark(float[] b, Rng r)
        {
            foreach (double t in new[] { 0.05, 0.5 }) Voice(b, t, 0.16, 520, 300, 1f, 0.2f, r);
            Biquad.BandPass(700, 1).Process(b);
        }

        public static void Caw(float[] b, Rng r)
        {
            foreach (double t in new[] { 0.02, 0.45 }) Voice(b, t, 0.32, 700, 560, 1f, 0.5f, r);
            Biquad.BandPass(1500, 1.2).Process(b);
        }

        /// <summary>Une volée qui part : chacun claque des ailes à son rythme, vite d'abord, puis s'éloigne.</summary>
        public static void Wings(float[] b, Rng r)
        {
            for (int bird = 0; bird < 6; bird++)
            {
                double rate = r.Range(8.5f, 11f);
                float own = r.Range(0.5f, 1f);
                for (double t = 0.01 + bird * 0.045; t < 2.0; t += 1.0 / rate)
                {
                    float fade = (float)System.Math.Exp(-t * 1.5) * own;
                    Dsp.AddNoise(b, t, 0.055, x => Dsp.AttackDecay(x, 0.004, 0.016), r, fade, Biquad.BandPass(r.Range(700f, 1300f), 0.8));
                    Dsp.AddNoise(b, t + 0.4 / rate, 0.05, x => Dsp.AttackDecay(x, 0.012, 0.02), r, fade * 0.35f, Biquad.BandPass(2600, 0.6)); // l'air entre deux coups
                    rate *= 0.985;
                }
            }
        }

        public static void Rumble(float[] b, Rng r)
        {
            for (double t = 0.1; t < 4; t += r.Range(0.5f, 1.4f)) Dsp.AddNoise(b, t, 1.8, x => Dsp.AttackDecay(x, 0.03, 0.5), r, r.Range(0.4f, 1f), Biquad.LowPass(160), Biquad.LowPass(240));
        }

        public static void Crickets(float[] b, Rng r)
        {
            var a = new float[b.Length + Dsp.Rate];
            for (int c = 0; c < 5; c++)
            {
                double hz = r.Range(3800f, 5200f), beat = r.Range(14f, 24f), slow = r.Range(0.6f, 1.4f), p = r.Range(0f, 6f);
                float g = r.Range(0.3f, 1f);
                for (int i = 0; i < a.Length; i++)
                {
                    double t = i / (double)Dsp.Rate;
                    a[i] += (float)(Math.Sin(2 * Math.PI * hz * t) * Math.Max(0, Math.Sin(2 * Math.PI * beat * t)) * Math.Max(0, Math.Sin(2 * Math.PI * slow * t + p))) * g;
                }
            }
            Loop(b, a);
        }

        public static void Rain(float[] b, Rng r)
        {
            var a = new float[b.Length + Dsp.Rate];
            var hp = Biquad.HighPass(900); var lp = Biquad.LowPass(9000);
            for (int i = 0; i < a.Length; i++) a[i] = lp.Process(hp.Process(r.Signed()));
            Loop(b, a);
        }

        public static void Creak(float[] b, Rng r)
        {
            for (double t = 0.05; t < 0.8; t += r.Range(0.012f, 0.03f)) Dsp.AddNoise(b, t, 0.03, x => Dsp.Decay(x, 0.005), r, r.Range(0.3f, 1f), Biquad.BandPass(500 + 700 * t, 6));
        }

        public static void Thud(float[] b, Rng r)
        {
            Dsp.AddNoise(b, 0, 0.4, t => Dsp.AttackDecay(t, 0.002, 0.05), r, 1f, Biquad.LowPass(420));
            Dsp.AddNoise(b, 0.03, 0.1, t => Dsp.Decay(t, 0.01), r, 0.5f, Biquad.BandPass(1800, 2));
        }

        public static void Glass(float[] b, Rng r)
        {
            Dsp.AddNoise(b, 0, 0.12, t => Dsp.Decay(t, 0.02), r, 0.9f, Biquad.HighPass(2500));
            for (int i = 0; i < 40; i++) Dsp.AddModes(b, r.Range(0f, 0.7f), new[] { new Mode(r.Range(2200f, 9500f), r.Range(0.01f, 0.09f), 1f) }, r.Range(0.05f, 0.3f));
        }

        public static void Splinter(float[] b, Rng r)
        {
            for (int i = 0; i < 14; i++) Dsp.AddNoise(b, r.Range(0f, 0.35f), 0.1, t => Dsp.Decay(t, 0.012), r, r.Range(0.3f, 1f), Biquad.BandPass(r.Range(500f, 2400f), 1.5));
        }

        /// <summary>Court-circuit : claquement sourd, grésillement par paquets, et le ronflement du réseau qui descend.</summary>
        public static void PowerCut(float[] b, Rng r)
        {
            Dsp.AddNoise(b, 0, 0.25, t => Dsp.AttackDecay(t, 0.0006, 0.035), r, 1f, Biquad.LowPass(2600), Biquad.HighPass(70));
            Dsp.AddSweep(b, 0, 0.4, 120, 48, 0.05, t => Dsp.AttackDecay(t, 0.001, 0.09), 0.8f);
            for (double t0 = 0.05; t0 < 0.9; t0 += r.Range(0.008f, 0.07f)) Dsp.AddNoise(b, t0, 0.02, t => Dsp.Decay(t, 0.004), r, r.Range(0.1f, 0.6f) * (float)(1 - t0), Biquad.HighPass(2800));
            foreach (int h in new[] { 1, 2, 3, 5 }) Dsp.AddSweep(b, 0.03, 2, 100 * h, 34 * h, 0.8, t => Dsp.AttackDecay(t, 0.02, 0.45), 0.28f / h);
        }

        static void Pass(float[] b, float[] body)
        {
            double half = b.Length * 0.5;
            for (int i = 0; i < b.Length; i++)
            {
                double x = (i - half) / half;
                b[i] = body[i] * (float)Math.Exp(-x * x * 7);
            }
        }

        public static void Jet(float[] b, Rng r) => Pass(b, Hiss(b.Length, r, Biquad.LowPass(900), Biquad.HighPass(60)));

        public static void Drone(float[] b, Rng r)
        {
            var body = Hiss(b.Length, r, Biquad.LowPass(300));
            for (int i = 0; i < b.Length; i++)
            {
                double t = i / (double)Dsp.Rate;
                for (int h = 1; h < 7; h++) body[i] += (float)(Math.Sin(2 * Math.PI * 71 * h * t) + Math.Sin(2 * Math.PI * 73.5 * h * t)) * 0.12f / h;
            }
            Pass(b, body);
        }

        public static void Guns(float[] b, Rng r)
        {
            for (double t = 0; t < 0.7; t += 0.05) Dsp.AddNoise(b, t, 0.2, x => Dsp.AttackDecay(x, 0.002, 0.03), r, 0.8f, Biquad.LowPass(700));
        }

        public static void Boom(float[] b, Rng r)
        {
            Dsp.AddNoise(b, 0, 3.5, t => Dsp.AttackDecay(t, 0.005, 0.7), r, 1f, Biquad.LowPass(260));
            Dsp.AddNoise(b, 0, 0.6, t => Dsp.Decay(t, 0.08), r, 0.8f, Biquad.LowPass(2500));
            Dsp.AddSweep(b, 0, 1.2, 90, 32, 0.2, t => Dsp.AttackDecay(t, 0.004, 0.35), 0.9f);
        }

        public static void Fire(float[] b, Rng r)
        {
            var a = Hiss(b.Length + Dsp.Rate, r, Biquad.LowPass(420));
            for (double t = 0; t < a.Length / (double)Dsp.Rate - 0.1; t += r.Range(0.01f, 0.12f)) Dsp.AddNoise(a, t, 0.02, x => Dsp.Decay(x, 0.002), r, r.Range(0.1f, 0.9f), Biquad.HighPass(1500));
            Loop(b, a);
        }
    }
}
#endif
