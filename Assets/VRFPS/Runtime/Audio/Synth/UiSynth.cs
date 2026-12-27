#if UNITY_EDITOR
using System;

namespace VRFPS.Audio.Synth
{
    /// <summary>Synthèse des sons d'interface (menus en rond), du viseur sur le rail et de la prise de l'arme.</summary>
    public static class UiSynth
    {
        /// <summary>
        /// Souffle d'ouverture (montant) ou de fermeture (descendant) : bruit blanc dans un passe-bande Q 1,4 dont la
        /// fréquence glisse (350 → 2800 Hz ou 2600 → 300 Hz, en échelle logarithmique), sous un léger sinus qui glisse
        /// dans le même sens ; ouverture = enveloppe qui gonfle puis s'efface, fermeture = attaque 20 ms puis décroissance ;
        /// une touche de réverbération courte.
        /// </summary>
        public static void Whoosh(float[] b, Rng r, bool rising)
        {
            double dur = b.Length * (double)Dsp.Dt;
            var bp = Biquad.BandPass(rising ? 350 : 2600, 1.4);
            var bp2 = Biquad.BandPass(rising ? 350 : 2600, 1.4);
            double phase = 0;
            for (int i = 0; i < b.Length; i++)
            {
                double t = i * (double)Dsp.Dt, frac = t / dur;
                double f = rising ? 350 * Math.Pow(2800.0 / 350, Math.Pow(frac, 0.8)) : 2600 * Math.Pow(300.0 / 2600, Math.Pow(frac, 0.7));
                if ((i & 31) == 0) { bp.SetBandPass(f, 1.4); bp2.SetBandPass(f, 1.4); }
                float env = rising
                    ? (frac < 0.75 ? (float)Math.Pow(frac / 0.75, 2) : (float)(0.5 + 0.5 * Math.Cos(Math.PI * (frac - 0.75) / 0.25)))
                    : Dsp.AttackDecay(t, 0.02, dur * 0.3);
                double toneHz = rising ? 300 + 320 * frac : 620 - 340 * frac;
                phase += 2 * Math.PI * toneHz / Dsp.Rate;
                b[i] = bp2.Process(bp.Process(r.Signed())) * env * 3f + (float)Math.Sin(phase) * env * 0.12f;
            }
            Dsp.Mix(b, Reverb.Wet(b, 0.3f, 0.5f, 0.5f), 0.15f);
        }

        /// <summary>Survol : tic léger, sinus 2,4 kHz amorti en 8 ms (+ partiel à 4,1 kHz) et impulsion de bruit 4 kHz.</summary>
        public static void Hover(float[] b, Rng r)
        {
            Dsp.AddModes(b, 0, new[] { new Mode(2400f, 0.008f, 1f), new Mode(4100f, 0.004f, 0.3f) }, 0.6f);
            Dsp.AddNoise(b, 0, 0.002, t => Dsp.Decay(t, 0.0003), r, 0.3f, Biquad.BandPass(4000, 1));
        }

        /// <summary>Souffle de bande : bruit autour de 3 kHz qui s'éteint en 0,2 s, haché par trois petits accrocs graves.</summary>
        public static void Tape(float[] b, Rng r)
        {
            var bp = Biquad.BandPass(3100, 0.7);
            for (int i = 0; i < b.Length; i++)
            {
                double t = i * (double)Dsp.Dt;
                float beat = t % 0.055 < 0.012 ? 0.45f : 1f;
                b[i] += bp.Process(r.Signed()) * Dsp.AttackDecay(t, 0.006, 0.06) * beat * 0.8f;
            }
            for (int n = 0; n < 3; n++) Dsp.AddNoise(b, n * 0.055, 0.006, t => Dsp.Decay(t, 0.0012), r, 0.35f, Biquad.BandPass(900, 1));
        }

        /// <summary>Bip de chronomètre de tir : petit haut-parleur aigu, un peu carré, sans claquement au début ni à la fin.</summary>
        public static void Beep(float[] b, double hz, double length, double every = 0, int times = 1)
        {
            for (int n = 0; n < times; n++)
            {
                int from = Dsp.Index(n * every), count = Math.Min(Dsp.Index(length), b.Length - from);
                for (int i = 0; i < count; i++)
                {
                    double t = i * (double)Dsp.Dt, w = 2 * Math.PI * hz * t;
                    double edge = Math.Min(1.0, Math.Min(t, (count - i) * (double)Dsp.Dt) / 0.004);
                    b[from + i] += (float)(edge * (0.7 * Math.Sin(w) + 0.2 * Math.Sin(3 * w)));
                }
            }
        }

        /// <summary>Données lues d'un coup : souffle de neige, puis un train de bits qui s'éteint.</summary>
        public static void Burst(float[] b, Rng r)
        {
            var snow = Biquad.BandPass(2600, 0.5);
            float bit = 0f;
            double phase = 0;
            for (int i = 0; i < b.Length; i++)
            {
                double t = i * (double)Dsp.Dt;
                if (i % 160 == 0) bit = r.Signed() > 0f ? 1f : 0f;
                phase += (bit > 0.5f ? 2200 : 1200) * (double)Dsp.Dt;
                float fade = (float)System.Math.Max(0.0, 1.0 - t / 0.9);
                b[i] += snow.Process(r.Signed()) * Dsp.AttackDecay(t, 0.004, 0.16) * 1.1f;
                if (t > 0.1) b[i] += (phase % 1.0 < 0.5 ? 0.16f : -0.16f) * fade * fade;
            }
        }

        /// <summary>Pointe ou pinceau sur le papier : autant d'allers et retours, un souffle qui monte et retombe à chacun.</summary>
        public static void Rub(float[] b, Rng r, int strokes, double hz, float q)
        {
            var bp = Biquad.BandPass(hz, q);
            for (int i = 0; i < b.Length; i++)
            {
                double at = i / (double)b.Length * strokes, k = at - Math.Floor(at);
                float push = (float)Math.Pow(Math.Sin(Math.PI * k), 0.7) * ((int)at % 2 == 0 ? 1f : 0.75f);
                b[i] += bp.Process(r.Signed()) * push * 0.8f;
            }
        }

        /// <summary>Note douce : fondamental + 2e harmonique (0,25) + 3e (0,08), attaque 4 ms, décroissance exponentielle.</summary>
        static void Note(float[] b, double t0, double hz, double tau, float gain)
        {
            int start = Dsp.Index(t0);
            for (int n = 0; start + n < b.Length; n++)
            {
                double t = n * (double)Dsp.Dt, w = 2 * Math.PI * hz * t;
                b[start + n] += (float)(Math.Sin(w) + 0.25 * Math.Sin(2 * w) + 0.08 * Math.Sin(3 * w)) * Dsp.AttackDecay(t, 0.004, tau) * gain;
            }
        }

        /// <summary>Validation : deux notes douces montantes (mi 5 puis si 5, à 75 ms), un peu de réverbération.</summary>
        public static void Select(float[] b, Rng r)
        {
            Note(b, 0, 659.25, 0.12, 0.8f);
            Note(b, 0.075, 987.77, 0.18, 0.9f);
            Dsp.Mix(b, Reverb.Wet(b, 0.35f, 0.5f, 0.6f), 0.2f);
        }

        /// <summary>Ennemi abattu : un coup sec et mat (deux partiels de bois à 420 et 910 Hz, 25 ms) et son claquement, sans note ni écho.</summary>
        public static void Confirm(float[] b, Rng r)
        {
            Dsp.AddModes(b, 0, new[] { new Mode(420f, 0.028f, 1f), new Mode(910f, 0.016f, 0.55f), new Mode(2250f, 0.007f, 0.3f) }, 0.7f);
            Dsp.AddNoise(b, 0, 0.012, t => Dsp.Decay(t, 0.002), r, 0.5f, Biquad.BandPass(1800, 0.9));
        }

        /// <summary>
        /// Tapis de l'établi : moteur grave qui monte puis retombe (dent de scie 38 → 92 → 34 Hz sous 420 Hz), une lame toutes les quelques dizaines
        /// de millisecondes, d'autant plus serrées que le tapis va vite, et l'arrêt sec à 1,7 s.
        /// </summary>
        public static void Belt(float[] b, Rng r)
        {
            const double run = 1.7;
            var lp = Biquad.LowPass(420);
            double phase = 0, way = 0;
            int slat = 0;
            for (int i = 0; i < b.Length; i++)
            {
                double t = i * (double)Dsp.Dt;
                if (t >= run) break;
                double k = t / run, hz = k < 0.45 ? 38 + 54 * (k / 0.45) : 92 - 58 * ((k - 0.45) / 0.55);
                phase = (phase + hz * Dsp.Dt) % 1.0;
                float env = (float)(Math.Min(1, t / 0.12) * Math.Min(1, (run - t) / 0.3));
                b[i] += lp.Process((float)(phase * 2 - 1) + r.Signed() * 0.25f) * env * 0.45f;
                way += Math.Sin(Math.PI * k) * Dsp.Dt / run * Math.PI / 2; // 0 à 1
                if ((int)(way * 16) <= slat) continue;
                slat = (int)(way * 16);
                MechSynth.Clack(b, t, 1.5f, 0.6f, 0.16f + 0.08f * r.Range(0f, 1f), r);
            }
            Dsp.AddModes(b, run, new[] { new Mode(74f, 0.07f, 1f), new Mode(190f, 0.04f, 0.5f) }, 0.9f);
            MechSynth.Clack(b, run, 0.55f, 1.6f, 0.8f, r);
        }

        /// <summary>Jet de peinture : souffle d'air aigu, coupé net, puis le clapet.</summary>
        public static void Spray(float[] b, Rng r)
        {
            Dsp.AddNoise(b, 0, 0.36, t => Dsp.AttackDecay(t, 0.015, 0.3) * (t > 0.33 ? (float)Math.Max(0, (0.36 - t) / 0.03) : 1f), r, 0.9f, Biquad.BandPass(5200, 0.6));
            Dsp.AddNoise(b, 0, 0.05, t => Dsp.Decay(t, 0.012), r, 0.6f, Biquad.BandPass(900, 0.8));
            MechSynth.Click(b, 0.36, 2200f, 0.4f, r);
        }

        /// <summary>
        /// Refus : son mat, deux impulsions graves (sinus 230 → 195 Hz saturé, donc presque carré, puis passe-bas 700 Hz),
        /// 35 ms chacune, à 90 ms d'intervalle.
        /// </summary>
        public static void Denied(float[] b, Rng r)
        {
            var tone = new float[b.Length];
            foreach (var t0 in new[] { 0.0, 0.09 })
                Dsp.AddSweep(tone, t0, 0.12, 230, 195, 0.03, t => Dsp.AttackDecay(t, 0.003, 0.035), 1f);
            Dsp.SoftClip(tone, 3f);
            var lp = Dsp.Filtered(tone, Biquad.LowPass(700), Biquad.LowPass(900));
            Dsp.Mix(b, lp, 1f);
        }

        /// <summary>Viseur monté sur le rail : glissement sur le rail, choc du viseur en butée, clic du cran, verrouillage du levier.</summary>
        public static void OpticAttach(float[] b, Rng r)
        {
            MechSynth.Scrape(b, 0, 0.06, 3000f, 1.2f, 0.3f, r);
            MechSynth.Clack(b, 0.06, 0.8f, 1.3f, 1f, r);
            MechSynth.Click(b, 0.07, 4800f, 0.4f, r);
            MechSynth.Click(b, 0.13, 3200f, 0.6f, r);
        }

        /// <summary>Viseur retiré : levier déverrouillé (clic), glissement hors du rail, petit choc.</summary>
        public static void OpticDetach(float[] b, Rng r)
        {
            MechSynth.Click(b, 0, 2600f, 0.6f, r);
            MechSynth.Scrape(b, 0.03, 0.08, 2400f, 1.1f, 0.5f, r, 0.6f, 0.9f);
            MechSynth.Clack(b, 0.11, 0.7f, 1f, 0.35f, r);
        }

        /// <summary>
        /// Prise de l'arme : frottement du gant (bruit passe-bande large 1,6 kHz très rugueux + froissement aigu 4,5 kHz)
        /// et tape de la paume sur le polymère (choc plastique creux).
        /// </summary>
        public static void Grab(float[] b, Rng r)
        {
            MechSynth.Scrape(b, 0, 0.14, 1600f, 0.7f, 0.5f, r, 0.9f, 1.2f);
            MechSynth.Scrape(b, 0.01, 0.1, 4500f, 0.8f, 0.2f, r, 0.9f);
            MechSynth.PlasticKnock(b, 0.045, 1.3f, 0.45f, r);
        }

        /// <summary>Lâcher de l'arme : frottement court descendant et petite tape plastique.</summary>
        public static void Release(float[] b, Rng r)
        {
            MechSynth.Scrape(b, 0, 0.08, 1400f, 0.7f, 0.4f, r, 0.9f, 0.85f);
            MechSynth.PlasticKnock(b, 0.02, 1.5f, 0.2f, r);
        }
    }
}
#endif
