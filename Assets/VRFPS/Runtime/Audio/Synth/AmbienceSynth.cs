#if UNITY_EDITOR
using System;

namespace VRFPS.Audio.Synth
{
    /// <summary>Synthèse de l'ambiance : vent en boucle, oiseaux, pas sur le gravier.</summary>
    public static class AmbienceSynth
    {
        public const float WindLoopSeconds = 12f;
        public const float WindCrossfadeSeconds = 1.5f;

        /// <summary>
        /// Vent en boucle sans couture (12 s) :
        /// <list type="bullet">
        /// <item>souffle : bruit brun (intégration fuyante du bruit blanc), passe-haut 60 Hz, passe-bas 900 Hz ;</item>
        /// <item>sifflement : bruit blanc dans un passe-bande étroit (Q 4) dont le centre ondule entre 500 et 1000 Hz,
        /// plus présent dans les rafales ;</item>
        /// <item>bruissement des herbes : bruit passe-bande 3 kHz très discret, seulement au cœur des rafales ;</item>
        /// <item>rafales : enveloppe lente faite de sinus à nombre entier de cycles sur la boucle (donc périodique).</item>
        /// </list>
        /// Raccord : on calcule 12 s + 1,5 s, puis les 1,5 premières secondes sont fondues (à puissance constante) avec les
        /// 1,5 s qui suivent la fin. La dernière valeur de la boucle précède donc exactement la première : aucun clic.
        /// </summary>
        public static void Wind(float[] b, Rng r)
        {
            int loop = b.Length, fade = Dsp.Samples(WindCrossfadeSeconds), total = loop + fade;

            var breath = new float[total];
            double y = 0;
            var hp = Biquad.HighPass(60); var lp = Biquad.LowPass(900); var lp2 = Biquad.LowPass(1200);
            for (int i = 0; i < total; i++)
            {
                y = 0.998 * y + 0.02 * r.Signed();
                breath[i] = lp2.Process(lp.Process(hp.Process((float)y)));
            }
            Dsp.Scale(breath, 0.25f / Math.Max(1e-6f, Dsp.Rms(breath)));

            var whistle = new float[total];
            var bp = Biquad.BandPass(750, 4);
            double p1 = r.Range(0f, 6.28f), p2 = r.Range(0f, 6.28f), p3 = r.Range(0f, 6.28f), p4 = r.Range(0f, 6.28f);
            for (int i = 0; i < total; i++)
            {
                if ((i & 63) == 0)
                {
                    double ph = 2 * Math.PI * i / loop;
                    bp.SetBandPass(750 + 200 * Math.Sin(2 * ph + p4) + 60 * Math.Sin(5 * ph + p1), 4);
                }
                whistle[i] = bp.Process(r.Signed());
            }
            Dsp.Scale(whistle, 0.08f / Math.Max(1e-6f, Dsp.Rms(whistle)));

            var rustle = Dsp.Filtered(Noise(total, r), Biquad.BandPass(3000, 0.7));
            Dsp.Scale(rustle, 0.025f / Math.Max(1e-6f, Dsp.Rms(rustle)));

            var full = new float[total];
            for (int i = 0; i < total; i++)
            {
                double ph = 2 * Math.PI * i / loop; // périodique sur la boucle
                double g = 0.6 + 0.22 * Math.Sin(ph + p1) + 0.12 * Math.Sin(3 * ph + p2) + 0.07 * Math.Sin(7 * ph + p3);
                g = Math.Max(0.15, g);
                full[i] = (float)(breath[i] * g + whistle[i] * g * g + rustle[i] * g * g * g);
            }

            for (int i = 0; i < loop; i++)
            {
                if (i < fade)
                {
                    double a = Math.PI * 0.5 * i / fade;
                    b[i] = (float)(full[i] * Math.Sin(a) + full[loop + i] * Math.Cos(a));
                }
                else b[i] = full[i];
            }
        }

        static float[] Noise(int n, Rng r)
        {
            var buf = new float[n];
            for (int i = 0; i < n; i++) buf[i] = r.Signed();
            return buf;
        }

        /// <summary>
        /// Syllabe d'oiseau en synthèse FM : porteuse dont la fréquence glisse de f0 à f1 (courbe réglable), modulée en
        /// phase par un sinus (fmHz, indice) pour le vibrato ou le grain ; 2e harmonique faible ; enveloppe en cloche.
        /// </summary>
        static void Syllable(float[] b, double t0, double dur, double f0, double f1, double fmHz, double index, float gain, double curve = 1)
        {
            int start = Dsp.Index(t0), len = Dsp.Samples(dur);
            double phase = 0;
            for (int n = 0; n < len && start + n < b.Length; n++)
            {
                double t = n * (double)Dsp.Dt, frac = t / dur;
                double fc = f0 + (f1 - f0) * Math.Pow(frac, curve);
                phase += 2 * Math.PI * fc / Dsp.Rate;
                double ph = phase + index * Math.Sin(2 * Math.PI * fmHz * t);
                float env = (float)Math.Pow(Dsp.Bell(t, dur), 0.7);
                b[start + n] += (float)(Math.Sin(ph) + 0.1 * Math.Sin(2 * ph)) * env * gain;
            }
        }

        /// <summary>
        /// Chants d'oiseaux (4 espèces imaginaires) : 0 = trille descendante (7 à 10 syllabes de 45 ms) ;
        /// 1 = sifflement en deux notes, la seconde glissant vers le bas, avec vibrato FM ; 2 = gazouillis de chirps
        /// aléatoires ; 3 = appel de trois chirps montants puis un descendant, répété plus doucement.
        /// Puis passe-haut 1,2 kHz, passe-bas 8 kHz et réverbération de plein air.
        /// </summary>
        public static void Bird(float[] b, int variant, Rng r)
        {
            switch (variant % 4)
            {
                case 0:
                {
                    int count = r.Range(7, 11);
                    double baseHz = r.Range(4300f, 4900f);
                    for (int k = 0; k < count; k++)
                    {
                        double f0 = baseHz - k * 45;
                        float g = 0.6f + 0.4f * (float)Math.Sin(Math.PI * (k + 0.5) / count);
                        Syllable(b, 0.1 + k * 0.068, 0.045, f0, f0 - 1000, 0, 0, g);
                    }
                    break;
                }
                case 1:
                    Syllable(b, 0.15, 0.35, 3200, 3450, 28, 2.1, 0.8f);
                    Syllable(b, 0.58, 0.3, 3800, 2600, 30, 1.5, 1f, 0.6);
                    break;
                case 2:
                    for (double t = 0.08; t < 1.7;)
                    {
                        double dur = r.Range(0.025f, 0.06f), f0 = r.Range(2500f, 6000f);
                        Syllable(b, t, dur, f0, f0 * r.Range(0.7f, 1.4f), r.Range(40f, 120f), r.Range(0f, 1.2f), r.Range(0.4f, 1f));
                        t += dur + r.Range(0.02f, 0.06f);
                    }
                    break;
                default:
                    foreach (var (t0, g) in new[] { (0.0, 1f), (1.0, 0.6f) })
                    {
                        for (int k = 0; k < 3; k++) Syllable(b, 0.1 + t0 + k * 0.16, 0.06, 2200, 5200, 0, 0, g, 0.5);
                        Syllable(b, 0.62 + t0, 0.12, 5000, 2400, 50, 0.4, g);
                    }
                    break;
            }
            var dry = Dsp.Filtered(b, Biquad.HighPass(1200), Biquad.LowPass(8000));
            Array.Copy(dry, b, b.Length);
            Dsp.Mix(b, Reverb.Wet(dry, 0.5f, 0.3f, 1.4f), 0.18f);
        }

        /// <summary>
        /// Craquement de gravier : grains (processus de Poisson) de bruit très courts (0,5 à 4 ms, attaque franche),
        /// chacun dans son propre passe-bande (1,2 à 7 kHz, Q 0,8 à 2,5), amplitudes au carré (quelques gros cailloux,
        /// beaucoup de petits), densité en cloche sur la durée.
        /// </summary>
        static void Crunch(float[] b, double t0, double dur, double density, float gain, Rng r)
        {
            for (double t = 0; t < dur; t += -Math.Log(1 - r.Float() * 0.999) / density)
            {
                if (r.Float() > Math.Sqrt(Dsp.Bell(t, dur))) continue;
                double gd = r.Range(0.0005f, 0.004f);
                float a = r.Range(0.2f, 1f);
                Dsp.AddNoise(b, t0 + t, gd * 4, x => Dsp.Decay(x, gd / 3), r, a * a * gain,
                    Biquad.BandPass(r.Range(1200f, 7000f), r.Range(0.8f, 2.5f)));
            }
        }

        /// <summary>
        /// Pas sur le gravier : talon (craquement dense de 120 ms, coup sourd sinus 110 → 70 Hz et poids en bruit
        /// passe-bas 600 Hz), puis pointe du pied vers 0,13 s (craquement plus léger de 80 ms).
        /// </summary>
        public static void Footstep(float[] b, Rng r)
        {
            Crunch(b, 0, 0.12, 2600, 1f, r);
            Dsp.AddSweep(b, 0, 0.08, 110, 70, 0.01, t => Dsp.AttackDecay(t, 0.002, 0.02), 0.12f);
            Dsp.AddNoise(b, 0, 0.06, t => Dsp.AttackDecay(t, 0.002, 0.015), r, 0.15f, Biquad.LowPass(600));
            Crunch(b, r.Range(0.12f, 0.15f), 0.08, 1800, 0.6f, r);
        }
    }
}
#endif
