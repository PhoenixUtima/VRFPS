#if UNITY_EDITOR
using System;

namespace VRFPS.Audio.Synth
{
    /// <summary>
    /// Synthèse de la mécanique des armes à partir de quatre briques :
    /// <list type="bullet">
    /// <item>Clack : choc de pièces d'acier massives. 5 modes inharmoniques (rapports 1 ; 2,32 ; 3,88 ; 5,61 ; 7,9) autour de
    /// 1100 Hz / taille, décroissances de 30 ms à 8 ms (plus courtes si la pièce est dure), transitoire de bruit passe-haut
    /// (0,7 ms) et coup sourd (sinus 220 → 120 Hz / taille, 14 ms).</item>
    /// <item>Click : petit clic sec (cran, arrêtoir, gâchette). 3 modes aigus amortis en 2,5 à 6 ms + impulsion de bruit 0,3 ms.</item>
    /// <item>Scrape : frottement métal contre métal. Bruit blanc dans un passe-bande (fréquence éventuellement balayée),
    /// enveloppe en cloche sin², rugosité = modulation par un bruit lent (90 Hz) redressé.</item>
    /// <item>Spring : détente d'un ressort. Sinus aigu à vibrato rapide (90 Hz) + souffle passe-bande, 20 à 50 ms.</item>
    /// </list>
    /// </summary>
    public static class MechSynth
    {
        // ---------- Briques ----------

        public static void Clack(float[] b, double t, float size, float hardness, float gain, Rng r)
        {
            float f0 = 1100f / size;
            float[] ratios = { 1f, 2.32f, 3.88f, 5.61f, 7.9f };
            float[] taus = { 0.03f, 0.021f, 0.015f, 0.011f, 0.008f };
            var modes = new Mode[ratios.Length];
            for (int k = 0; k < ratios.Length; k++)
            {
                float amp = r.Range(0.5f, 1f) / (1f + k * 0.4f) * (k >= 2 ? Math.Min(1.4f, hardness * 0.8f) : 1f);
                modes[k] = new Mode(r.Jitter(f0 * ratios[k], 0.03f), taus[k] * size / hardness, amp, r.Range(0f, 6.28f));
            }
            Dsp.AddModes(b, t, modes, gain * 0.6f);
            Dsp.AddNoise(b, t, 0.004, x => Dsp.Decay(x, 0.0007), r, gain * 0.4f * Math.Min(1.5f, hardness), Biquad.HighPass(1500));
            Dsp.AddSweep(b, t, 0.08, 220f / size, 120f / size, 0.01, x => Dsp.AttackDecay(x, 0.0008, 0.014), gain * 0.5f);
        }

        public static void Click(float[] b, double t, float hz, float gain, Rng r)
        {
            float f = r.Jitter(hz, 0.04f);
            Dsp.AddModes(b, t, new[]
            {
                new Mode(f, 0.006f, 1f), new Mode(f * 1.71f, 0.004f, 0.6f), new Mode(f * 2.93f, 0.0025f, 0.4f),
            }, gain * 0.6f);
            Dsp.AddNoise(b, t, 0.002, x => Dsp.Decay(x, 0.0003), r, gain * 0.6f, Biquad.HighPass(Math.Min(hz * 0.8f, 9000f)));
        }

        /// <param name="sweep">Facteur final de la fréquence centrale (1 = fixe, &gt; 1 = monte, &lt; 1 = descend).</param>
        public static void Scrape(float[] b, double t, double dur, float hz, float q, float gain, Rng r,
            float roughness = 0.6f, float sweep = 1f)
        {
            var bp = Biquad.BandPass(hz, q);
            var rough = Biquad.LowPass(90);
            int start = Dsp.Index(t), len = Dsp.Samples(dur);
            for (int n = 0; n < len && start + n < b.Length; n++)
            {
                double tt = n * (double)Dsp.Dt;
                if ((n & 31) == 0) bp.SetBandPass(hz * (1.0 + (sweep - 1.0) * tt / dur), q);
                float g = 1f - roughness + roughness * Math.Min(1f, Math.Abs(rough.Process(r.Signed())) * 6f);
                b[start + n] += bp.Process(r.Signed()) * Dsp.Bell(tt, dur) * g * gain * 1.5f;
            }
        }

        public static void Spring(float[] b, double t, double dur, float hz, float gain, Rng r)
        {
            int start = Dsp.Index(t), len = Dsp.Samples(dur);
            double phase = 0;
            for (int n = 0; n < len && start + n < b.Length; n++)
            {
                double tt = n * (double)Dsp.Dt;
                phase += 2 * Math.PI * hz * (1 + 0.03 * Math.Sin(2 * Math.PI * 90 * tt)) / Dsp.Rate;
                b[start + n] += (float)Math.Sin(phase) * Dsp.AttackDecay(tt, 0.002, dur / 4) * gain;
            }
            Dsp.AddNoise(b, t, dur, x => Dsp.AttackDecay(x, 0.002, dur / 5), r, gain * 0.5f, Biquad.BandPass(hz * 0.8f, 2));
        }

        /// <summary>Choc de plastique creux : modes graves très amortis (le plastique absorbe), sans transitoire brillant.</summary>
        public static void PlasticKnock(float[] b, double t, float size, float gain, Rng r)
        {
            Dsp.AddModes(b, t, new[]
            {
                new Mode(r.Jitter(650f / size, 0.05f), 0.012f, 1f), new Mode(r.Jitter(1450f / size, 0.05f), 0.008f, 0.6f),
                new Mode(r.Jitter(2700f / size, 0.05f), 0.005f, 0.35f),
            }, gain * 0.7f);
            Dsp.AddNoise(b, t, 0.004, x => Dsp.Decay(x, 0.0008), r, gain * 0.3f, Biquad.BandPass(1800, 0.8));
        }

        // ---------- Sons ----------

        /// <summary>Chargeur sorti : clic du bouton, glissement hors du puits (frottement descendant), dernier choc contre la carcasse.</summary>
        public static void MagOut(float[] b, Rng r, float size)
        {
            Click(b, 0.0, 4200f / size, 0.6f, r);
            double slide = 0.09 * size;
            Scrape(b, 0.015, slide, 2200f / size, 1.2f, 0.45f, r, 0.6f, 0.8f);
            Clack(b, 0.015 + slide * 0.85, size * 0.8f, 0.6f, 0.35f, r);
        }

        /// <summary>Chargeur remis : glissement montant, verrouillage franc (clack dur), arrêtoir qui claque.</summary>
        public static void MagIn(float[] b, Rng r, float size)
        {
            double slide = 0.06 * size;
            Scrape(b, 0, slide, 1800f / size, 1f, 0.35f, r, 0.6f, 1.2f);
            Clack(b, slide, size, 1.3f, 1f, r);
            Click(b, slide + 0.004, 5200f / size, 0.5f, r);
        }

        /// <summary>Glissière du pistolet relâchée : ressort, claquement de la glissière en butée, petit cliquetis.</summary>
        public static void SlideRelease(float[] b, Rng r)
        {
            Spring(b, 0, 0.03, 5200f, 0.2f, r);
            Clack(b, 0.018, 0.8f, 1.4f, 1f, r);
            Click(b, 0.022, 4600f, 0.4f, r);
            Clack(b, 0.05, 0.5f, 1f, 0.15f, r);
        }

        /// <summary>Levier d'armement du fusil d'assaut : tiré (frottement montant, cran), lâché (ressort, culasse qui claque en avant).</summary>
        public static void ChargingHandle(float[] b, Rng r)
        {
            Click(b, 0, 3000f, 0.4f, r);
            Scrape(b, 0.01, 0.11, 2600f, 1.1f, 0.4f, r, 0.6f, 1.3f);
            Click(b, 0.12, 3800f, 0.6f, r);
            Spring(b, 0.2, 0.05, 4800f, 0.2f, r);
            Scrape(b, 0.21, 0.04, 3000f, 1f, 0.3f, r);
            Clack(b, 0.25, 1f, 1.5f, 1f, r);
            Click(b, 0.256, 5000f, 0.4f, r);
        }

        /// <summary>Cartouche glissée dans le magasin tubulaire : frottement plastique doux, choc creux, clic de l'arrêtoir, ressort.</summary>
        public static void ShellInsert(float[] b, Rng r)
        {
            Scrape(b, 0, r.Range(0.05f, 0.07f), r.Jitter(1300f, 0.1f), 0.8f, 0.35f, r, 0.3f, 1.1f);
            PlasticKnock(b, 0.055, 1f, 0.6f, r);
            Click(b, 0.065, 4200f, 0.35f, r);
            Spring(b, 0.06, 0.04, 3600f, 0.08f, r);
        }

        /// <summary>Pompe du fusil à pompe : arrière (frottement descendant, clack lourd), avant (frottement montant, clack plus dur).</summary>
        public static void PumpRack(float[] b, Rng r)
        {
            Scrape(b, 0, 0.09, 1500f, 0.9f, 0.45f, r, 0.6f, 0.85f);
            Clack(b, 0.09, 1.3f, 1f, 0.9f, r);
            Scrape(b, 0.16, 0.08, 1700f, 0.9f, 0.45f, r, 0.6f, 1.15f);
            Clack(b, 0.24, 1.2f, 1.3f, 1f, r);
            Click(b, 0.245, 4500f, 0.4f, r);
        }

        /// <summary>Verrou ouvert : levier relevé (clic de came), verrou tiré en arrière (long frottement), butée.</summary>
        public static void BoltOpen(float[] b, Rng r)
        {
            Click(b, 0, 3200f, 0.7f, r);
            Scrape(b, 0.01, 0.04, 2000f, 1.4f, 0.25f, r);
            Scrape(b, 0.07, 0.12, 2400f, 1.1f, 0.45f, r, 0.6f, 1.2f);
            Clack(b, 0.19, 0.9f, 1.1f, 0.7f, r);
        }

        /// <summary>Verrou fermé : poussé en avant (frottement descendant), choc en butée, levier rabattu (clic de verrouillage).</summary>
        public static void BoltClose(float[] b, Rng r)
        {
            Scrape(b, 0, 0.1, 2600f, 1.1f, 0.45f, r, 0.6f, 0.85f);
            Clack(b, 0.1, 0.9f, 1.3f, 0.9f, r);
            Click(b, 0.19, 3400f, 0.8f, r);
            Clack(b, 0.19, 0.6f, 1.2f, 0.35f, r);
        }

        /// <summary>Clic à vide : percuteur qui tombe sur rien (clic sec et petit choc), ressort à peine audible.</summary>
        public static void DryFire(float[] b, Rng r)
        {
            Click(b, 0, r.Jitter(3600f, 0.06f), 1f, r);
            Clack(b, 0.001, 0.5f, 1.4f, 0.4f, r);
            Spring(b, 0.004, 0.03, 6200f, 0.08f, r);
        }

        /// <summary>Sélecteur de tir : deux crans (aigu puis plus grave) et un frôlement.</summary>
        public static void FireSelector(float[] b, Rng r)
        {
            Click(b, 0, 5200f, 0.8f, r);
            Click(b, 0.012, 3300f, 0.5f, r);
            Scrape(b, 0, 0.012, 3800f, 1.5f, 0.15f, r);
        }

        /// <summary>
        /// Douille en laiton sur le gravier : tube mince en flexion libre (modes ≈ 1 ; 2,76 ; 5,40 ; 8,93 × 3,3–4,3 kHz,
        /// décroissances 160 à 40 ms), cinq rebonds de plus en plus rapprochés et faibles ; à chaque contact,
        /// tic de gravier (bruit passe-bande 3 kHz) et petit coup grave.
        /// </summary>
        public static void CasingBrass(float[] b, Rng r)
        {
            float f0 = r.Range(3300f, 4300f);
            float[] ratios = { 1f, 2.76f, 5.4f, 8.93f };
            float[] taus = { 0.16f, 0.1f, 0.065f, 0.04f };
            float[] weights = { 1f, 0.7f, 0.45f, 0.25f };
            double t = 0;
            float amp = 1f;
            for (int hit = 0; hit < 5; hit++)
            {
                var modes = new Mode[4];
                for (int k = 0; k < 4; k++)
                    modes[k] = new Mode(f0 * ratios[k] * r.Jitter(1f, 0.004f), taus[k] * (hit == 0 ? 1f : 0.8f),
                        weights[k] * r.Range(0.4f, 1f), r.Range(0f, 6.28f));
                Dsp.AddModes(b, t, modes, amp * 0.5f);
                Dsp.AddNoise(b, t, 0.003, x => Dsp.Decay(x, 0.0006), r, amp * 0.35f, Biquad.BandPass(3000, 0.7));
                Dsp.AddSweep(b, t, 0.03, 400, 200, 0.004, x => Dsp.AttackDecay(x, 0.0005, 0.005), amp * 0.1f);
                t += hit switch { 0 => r.Range(0.07f, 0.11f), 1 => r.Range(0.04f, 0.06f), 2 => r.Range(0.02f, 0.03f), _ => r.Range(0.012f, 0.018f) };
                amp *= hit == 0 ? 0.55f : 0.55f;
            }
        }

        /// <summary>
        /// Douille plastique du fusil à pompe : corps creux (modes 820 / 1900 / 3100 Hz très amortis), culot en laiton
        /// (un mode à 5,2 kHz, 30 ms), coup sourd, trois rebonds.
        /// </summary>
        public static void CasingShell(float[] b, Rng r)
        {
            double t = 0;
            float amp = 1f;
            for (int hit = 0; hit < 3; hit++)
            {
                Dsp.AddModes(b, t, new[]
                {
                    new Mode(r.Jitter(820f, 0.06f), 0.025f, 1f), new Mode(r.Jitter(1900f, 0.06f), 0.018f, 0.6f),
                    new Mode(r.Jitter(3100f, 0.06f), 0.012f, 0.35f), new Mode(r.Jitter(5200f, 0.04f), 0.03f, 0.25f * r.Range(0.3f, 1f)),
                }, amp * 0.6f);
                Dsp.AddSweep(b, t, 0.05, 300, 160, 0.01, x => Dsp.AttackDecay(x, 0.0008, 0.01), amp * 0.3f);
                Dsp.AddNoise(b, t, 0.004, x => Dsp.Decay(x, 0.0008), r, amp * 0.3f, Biquad.BandPass(2500, 0.7));
                t += hit == 0 ? r.Range(0.06f, 0.09f) : r.Range(0.035f, 0.05f);
                amp *= hit == 0 ? 0.4f : 0.35f;
            }
        }
    }
}
#endif
