#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Audio.Synth
{
    /// <summary>Synthèse des cibles en acier et des impacts.</summary>
    public static class TargetSynth
    {
        public const float PlateWidth = 0.6f, PlateHeight = 0.8f;
        /// <summary>Mode fondamental d'une plaque d'acier 60 × 80 cm de 10 mm simplement appuyée (≈ 107 Hz).</summary>
        public const float PlateF11 = 107f;

        /// <summary>
        /// Modes de la plaque (synthèse modale) : f_mn = f11 · ((m/a)² + (n/b)²) / ((1/a)² + (1/b)²), m, n de 1 à 7,
        /// donc des partiels inharmoniques. Amplitude = forme du mode au point d'impact × sensibilité centrée sur 1,2 kHz
        /// (là où le « ding » porte) ; décroissance 1,4 s vers les graves, plus courte dans l'aigu ;
        /// chaque mode est doublé d'un jumeau désaccordé de 0,15 à 0,4 % (dédoublement des modes : battements chatoyants).
        /// </summary>
        /// <param name="damping">Multiplie les décroissances (1 = plaque libre, &lt; 1 = plaque bloquée par un contact).</param>
        public static Mode[] PlateModes(Rng r, float damping = 1f, int maxModes = 28)
        {
            float f11 = PlateF11 * r.Jitter(1f, 0.04f);
            double x = r.Range(0.25f, 0.75f) * PlateWidth, y = r.Range(0.25f, 0.75f) * PlateHeight;
            double norm = 1.0 / (PlateWidth * PlateWidth) + 1.0 / (PlateHeight * PlateHeight);
            var modes = new List<Mode>();
            for (int m = 1; m <= 7; m++)
            for (int n = 1; n <= 7; n++)
            {
                double ratio = ((m / (double)PlateWidth) * (m / PlateWidth) + (n / (double)PlateHeight) * (n / PlateHeight)) / norm;
                float f = (float)(f11 * ratio);
                if (f > 9000f) continue;
                double shape = Math.Sin(m * Math.PI * x / PlateWidth) * Math.Sin(n * Math.PI * y / PlateHeight);
                double octaves = Math.Log(f / 1200.0, 2) / 1.3;
                float amp = (float)(Math.Abs(shape) / (1.0 + octaves * octaves)) * r.Range(0.7f, 1f);
                float tau = Math.Clamp(2.2f * (float)Math.Pow(300.0 / f, 0.6), 0.12f, 1.4f) * damping;
                float phase = shape < 0 ? (float)Math.PI : 0f;
                modes.Add(new Mode(f, tau, amp, phase));
                modes.Add(new Mode(f * (1f + r.Range(0.0015f, 0.004f)), tau * 0.9f, amp * 0.6f, phase));
            }
            return modes.OrderByDescending(md => md.Amp).Take(maxModes).ToArray();
        }

        /// <summary>
        /// « Ding » d'acier : modes de la plaque frappés par la balle ; claquement de l'impact (bruit passe-haut 0,8 ms avec
        /// bosse à 3,5 kHz) ; petit coup grave de la plaque qui bouge sur son support ; un peu de réverbération (butte derrière).
        /// Les variantes changent le point d'impact (donc le timbre) et l'épaisseur.
        /// </summary>
        public static void SteelDing(float[] b, int variant, Rng r)
        {
            var dry = new float[b.Length];
            Dsp.AddModes(dry, 0.0005, PlateModes(r), 1f);
            Dsp.Normalize(dry, 1f);
            Dsp.AddNoise(dry, 0, 0.006, t => Dsp.Decay(t, 0.0008), r, 0.9f, Biquad.HighPass(900), Biquad.Peak(3500, 1, 6));
            Dsp.AddSweep(dry, 0, 0.12, 160, 110, 0.02, t => Dsp.AttackDecay(t, 0.001, 0.03), 0.25f);
            Dsp.Mix(b, dry, 1f);
            Dsp.Mix(b, Reverb.Wet(dry, 0.4f, 0.5f, 1f), 0.12f);
        }

        /// <summary>
        /// Cible qui tombe : la plaque claque contre sa butée. Modes de plaque très amortis (×0,12, le contact les étouffe),
        /// coup sourd (bruit passe-bas 450 Hz 40 ms + sinus 90 → 55 Hz 50 ms), deux rebonds plus faibles,
        /// et un bref grincement de la charnière au départ.
        /// </summary>
        public static void Fall(float[] b, int variant, Rng r)
        {
            MechSynth.Scrape(b, 0, 0.07, 1600f, 2.5f, 0.12f, r, 0.8f, 1.3f);
            double[] times = { 0.06, 0.06 + r.Range(0.09f, 0.12f), 0.06 + r.Range(0.17f, 0.2f) };
            float[] amps = { 1f, 0.4f, 0.15f };
            for (int i = 0; i < times.Length; i++)
            {
                float a = amps[i];
                Dsp.AddModes(b, times[i], PlateModes(r, 0.12f, 16), a * 0.5f);
                Dsp.AddNoise(b, times[i], 0.25, t => Dsp.AttackDecay(t, 0.001, 0.04), r, a, Biquad.LowPass(450), Biquad.HighPass(40));
                Dsp.AddSweep(b, times[i], 0.3, 90, 55, 0.03, t => Dsp.AttackDecay(t, 0.001, 0.05), a * 0.8f);
            }
        }

        /// <summary>
        /// Cible qui se relève : mécanisme à ressort (grincement passe-bande montant + rochet, un clic toutes les 50 ms),
        /// puis verrouillage (clack massif), coup grave et la plaque qui vibre un peu (modes amortis ×0,35).
        /// </summary>
        public static void Raise(float[] b, int variant, Rng r)
        {
            MechSynth.Scrape(b, 0, 0.38, 900f, 3f, 0.5f, r, 0.8f, 1.4f);
            int k = 0;
            for (double t = 0.03; t < 0.34; t += 0.05, k++)
                MechSynth.Click(b, t, 2400f * (1f + k * 0.02f), 0.25f + k * 0.03f, r);
            MechSynth.Clack(b, 0.38, 1.6f, 1f, 1f, r);
            Dsp.AddModes(b, 0.381, PlateModes(r, 0.35f, 16), 0.3f);
            Dsp.AddSweep(b, 0.38, 0.2, 120, 70, 0.02, t => Dsp.AttackDecay(t, 0.001, 0.04), 0.5f);
        }

        /// <summary>
        /// Balle dans la butte de terre : coup (sinus 140 → 70 Hz, 25 ms), gerbe de terre (bruit passe-bas 1,8 kHz, 50 ms),
        /// retombées (grains de bruit passe-bande 1,5–4,5 kHz de 1 à 3 ms, de plus en plus espacés et faibles jusqu'à 0,45 s).
        /// </summary>
        public static void Dirt(float[] b, Rng r)
        {
            Dsp.AddSweep(b, 0, 0.12, 140, 70, 0.01, t => Dsp.AttackDecay(t, 0.0008, 0.025), 0.4f);
            Dsp.AddNoise(b, 0, 0.3, t => Dsp.AttackDecay(t, 0.001, 0.05), r, 1f, Biquad.LowPass(1800), Biquad.HighPass(150));
            for (double t = 0.03; t < 0.45; t += r.Range(0.004f, 0.02f) * (1 + t * 8))
            {
                double dur = r.Range(0.001f, 0.003f);
                float g = 0.25f * (float)Math.Exp(-t / 0.15) * r.Range(0.3f, 1f);
                Dsp.AddNoise(b, t, dur, x => Dsp.Bell(x, dur), r, g, Biquad.BandPass(r.Range(1500f, 4500f), 1.2));
            }
        }

        /// <summary>Balle qui frôle : coup de fouet très sec, puis le souffle qu'elle laisse, qui descend et s'éteint.</summary>
        public static void Crack(float[] b, Rng r)
        {
            Dsp.AddNoise(b, 0, 0.012, t => Dsp.Decay(t, 0.0011), r, 1f, Biquad.HighPass(r.Range(1500f, 2200f)));
            Dsp.AddSweep(b, 0, 0.02, 1900, 500, 0.003, t => Dsp.AttackDecay(t, 0.0002, 0.003), 0.7f);
            float low = r.Range(1100f, 1600f);
            Dsp.AddNoise(b, 0.004, 0.1, t => Dsp.AttackDecay(t, 0.006, 0.022), r, 0.5f, Biquad.BandPass(low * 2.4f, 2.0));
            Dsp.AddNoise(b, 0.02, 0.3, t => Dsp.AttackDecay(t, 0.02, 0.06), r, 0.4f, Biquad.BandPass(low, 1.6));
        }
    }
}
#endif
