#if UNITY_EDITOR
using System;
using VRFPS.Core;

namespace VRFPS.Audio.Synth
{
    /// <summary>
    /// Synthèse des tirs. Recette commune, en couches normalisées séparément puis mélangées :
    /// <list type="number">
    /// <item>Claquement : onde de pression en N (demi-arche positive très brève puis creux négatif deux fois plus long)
    /// + crépitement de bruit passe-haut à décroissance d'environ 1 ms.</item>
    /// <item>Corps (souffle de bouche) : bruit blanc dans un passe-bas dont la coupure glisse de l'aigu vers le médium,
    /// enveloppe attaque 0,4 ms puis décroissance rapide (6 à 20 ms) + une traîne 4 fois plus lente.</item>
    /// <item>Souffle : bruit dans un passe-bande large (Q 0,7) centré entre 450 et 900 Hz, décroissance 18 à 45 ms :
    /// c'est là que se trouve l'essentiel de l'énergie d'un vrai tir.</item>
    /// <item>Grave : sinus balayé exponentiellement (ex. 85 → 30 Hz), saturé (tanh) pour garder des harmoniques
    /// audibles au casque.</item>
    /// <item>Queue : bruit passe-bas (1 à 2 kHz) à décroissance lente (85 à 330 ms), les gaz qui se détendent.</item>
    /// <item>Mécanique : petit claquement modal de la culasse ou de la glissière qui recule (armes semi-automatiques).</item>
    /// </list>
    /// Le son direct est saturé doucement (densité), puis on ajoute l'environnement du stand :
    /// réflexion du sol à 4 ms, petite réverbération de l'auvent, et deux ou trois échos des buttes de terre
    /// (≈ 0,11 s pour les buttes latérales, ≈ 0,28 s pour la butte du fond, ≈ 0,55 s pour la lisière),
    /// chacun diffusé (passe-tout) et filtré passe-bas de plus en plus fort.
    /// La version lointaine retire presque tout le claquement, filtre le direct à 1,5 kHz, l'atténue et renforce
    /// échos et réverbération : de loin, on entend surtout le grave et l'écho.
    /// </summary>
    public static class GunSynth
    {
        public struct GunParams
        {
            public float CrackGain, CrackHz, CrackTau, SpikeWidth;
            public float BodyGain, BodyTau, BodyHzStart, BodyHzEnd;
            public float BlastGain, BlastHz, BlastTau;
            public float BoomGain, BoomHzStart, BoomHzEnd, BoomSweepTau, BoomTau;
            public float TailGain, TailTau, TailHz;
            public float MechGain, MechDelay, MechHz;
            public float Drive;
            public float Echo1Delay, Echo1Gain, Echo2Delay, Echo2Gain, Echo3Delay, Echo3Gain, EchoHz;
            public float RoomWet;
            public float Duration, FarDuration;
        }

        /// <summary>Tir avec silencieux : le même tir, étouffé et sans écho ; reste un souffle bref et le claquement de la culasse.</summary>
        public static void RenderQuiet(float[] buf, WeaponId id, int variant, Rng rng)
        {
            var full = new float[Dsp.Samples(Params(id).Duration)];
            Render(full, id, variant, rng, far: false);
            var soft = Dsp.Filtered(full, Biquad.LowPass(1500), Biquad.LowPass(2600), Biquad.HighPass(90));
            for (int i = 0; i < buf.Length && i < soft.Length; i++) buf[i] = soft[i] * Dsp.Decay(i / (double)Dsp.Rate, 0.055);
        }

        /// <summary>
        /// Caractère de chaque arme : pistolet sec (claquement, corps très court, peu de grave) ; fusil d'assaut
        /// claquant et brillant ; fusil à pompe sourd et large (claquement faible, corps long et sombre, gros grave) ;
        /// fusil de précision le plus lourd (claquement supersonique, grave très bas et long, échos puissants).
        /// </summary>
        public static GunParams Params(WeaponId id) => id switch
        {
            WeaponId.Pistol => new GunParams
            {
                CrackGain = 0.85f, CrackHz = 2500f, CrackTau = 0.0008f, SpikeWidth = 0.00022f,
                BodyGain = 1f, BodyTau = 0.008f, BodyHzStart = 9000f, BodyHzEnd = 1800f,
                BlastGain = 0.5f, BlastHz = 900f, BlastTau = 0.018f,
                BoomGain = 0.12f, BoomHzStart = 190f, BoomHzEnd = 80f, BoomSweepTau = 0.010f, BoomTau = 0.028f,
                TailGain = 0.22f, TailTau = 0.085f, TailHz = 1700f,
                MechGain = 0.1f, MechDelay = 0.032f, MechHz = 2600f, Drive = 1.6f,
                Echo1Delay = 0.105f, Echo1Gain = 0.30f, Echo2Delay = 0.26f, Echo2Gain = 0.17f, Echo3Delay = 0.52f, Echo3Gain = 0.06f,
                EchoHz = 2600f, RoomWet = 0.10f, Duration = 1.4f, FarDuration = 2f,
            },
            WeaponId.Smg => new GunParams
            {
                CrackGain = 0.75f, CrackHz = 2700f, CrackTau = 0.0007f, SpikeWidth = 0.0002f,
                BodyGain = 1f, BodyTau = 0.007f, BodyHzStart = 9500f, BodyHzEnd = 2000f,
                BlastGain = 0.45f, BlastHz = 1000f, BlastTau = 0.014f,
                BoomGain = 0.10f, BoomHzStart = 200f, BoomHzEnd = 90f, BoomSweepTau = 0.010f, BoomTau = 0.024f,
                TailGain = 0.2f, TailTau = 0.07f, TailHz = 1800f,
                MechGain = 0.14f, MechDelay = 0.028f, MechHz = 2300f, Drive = 1.6f,
                Echo1Delay = 0.105f, Echo1Gain = 0.27f, Echo2Delay = 0.26f, Echo2Gain = 0.15f, Echo3Delay = 0.52f, Echo3Gain = 0.05f,
                EchoHz = 2700f, RoomWet = 0.10f, Duration = 1.2f, FarDuration = 1.9f,
            },
            WeaponId.Rifle => new GunParams
            {
                CrackGain = 1f, CrackHz = 3200f, CrackTau = 0.0007f, SpikeWidth = 0.00016f,
                BodyGain = 0.9f, BodyTau = 0.011f, BodyHzStart = 11000f, BodyHzEnd = 2400f,
                BlastGain = 0.6f, BlastHz = 700f, BlastTau = 0.025f,
                BoomGain = 0.14f, BoomHzStart = 150f, BoomHzEnd = 58f, BoomSweepTau = 0.014f, BoomTau = 0.045f,
                TailGain = 0.3f, TailTau = 0.14f, TailHz = 1900f,
                MechGain = 0.07f, MechDelay = 0.026f, MechHz = 3100f, Drive = 2f,
                Echo1Delay = 0.11f, Echo1Gain = 0.33f, Echo2Delay = 0.28f, Echo2Gain = 0.21f, Echo3Delay = 0.55f, Echo3Gain = 0.08f,
                EchoHz = 2800f, RoomWet = 0.12f, Duration = 1.8f, FarDuration = 2.4f,
            },
            WeaponId.Shotgun => new GunParams
            {
                CrackGain = 0.4f, CrackHz = 1500f, CrackTau = 0.0014f, SpikeWidth = 0.00042f,
                BodyGain = 1f, BodyTau = 0.022f, BodyHzStart = 5000f, BodyHzEnd = 800f,
                BlastGain = 0.8f, BlastHz = 450f, BlastTau = 0.045f,
                BoomGain = 0.3f, BoomHzStart = 100f, BoomHzEnd = 40f, BoomSweepTau = 0.028f, BoomTau = 0.095f,
                TailGain = 0.5f, TailTau = 0.25f, TailHz = 1100f,
                MechGain = 0f, MechDelay = 0f, MechHz = 0f, Drive = 2.4f,
                Echo1Delay = 0.115f, Echo1Gain = 0.40f, Echo2Delay = 0.30f, Echo2Gain = 0.27f, Echo3Delay = 0.58f, Echo3Gain = 0.10f,
                EchoHz = 1800f, RoomWet = 0.16f, Duration = 2.2f, FarDuration = 2.8f,
            },
            _ => new GunParams
            {
                CrackGain = 1f, CrackHz = 2800f, CrackTau = 0.001f, SpikeWidth = 0.00034f,
                BodyGain = 1f, BodyTau = 0.017f, BodyHzStart = 9000f, BodyHzEnd = 1400f,
                BlastGain = 0.75f, BlastHz = 500f, BlastTau = 0.04f,
                BoomGain = 0.32f, BoomHzStart = 85f, BoomHzEnd = 30f, BoomSweepTau = 0.03f, BoomTau = 0.13f,
                TailGain = 0.55f, TailTau = 0.33f, TailHz = 1300f,
                MechGain = 0f, MechDelay = 0f, MechHz = 0f, Drive = 2.6f,
                Echo1Delay = 0.11f, Echo1Gain = 0.42f, Echo2Delay = 0.30f, Echo2Gain = 0.32f, Echo3Delay = 0.60f, Echo3Gain = 0.13f,
                EchoHz = 2200f, RoomWet = 0.15f, Duration = 2.6f, FarDuration = 3.2f,
            },
        };

        /// <summary>Petites variations d'une variante à l'autre (même arme, cartouche et tir légèrement différents).</summary>
        static GunParams Vary(GunParams p, Rng r)
        {
            p.CrackGain = r.Jitter(p.CrackGain, 0.1f);
            p.BodyTau = r.Jitter(p.BodyTau, 0.12f);
            p.BlastHz = r.Jitter(p.BlastHz, 0.1f);
            p.BlastTau = r.Jitter(p.BlastTau, 0.1f);
            p.BodyHzStart = r.Jitter(p.BodyHzStart, 0.1f);
            p.BodyHzEnd = r.Jitter(p.BodyHzEnd, 0.1f);
            p.BoomHzStart = r.Jitter(p.BoomHzStart, 0.06f);
            p.BoomHzEnd = r.Jitter(p.BoomHzEnd, 0.05f);
            p.BoomTau = r.Jitter(p.BoomTau, 0.1f);
            p.TailTau = r.Jitter(p.TailTau, 0.1f);
            p.Echo1Delay = r.Jitter(p.Echo1Delay, 0.06f);
            p.Echo2Delay = r.Jitter(p.Echo2Delay, 0.06f);
            p.Echo3Delay = r.Jitter(p.Echo3Delay, 0.06f);
            p.Echo1Gain = r.Jitter(p.Echo1Gain, 0.1f);
            p.Echo2Gain = r.Jitter(p.Echo2Gain, 0.1f);
            return p;
        }

        public static void Render(float[] buf, WeaponId id, int variant, Rng rng, bool far)
        {
            var p = Vary(Params(id), rng);
            int n = buf.Length;

            // 1. Claquement : onde en N + crépitement passe-haut.
            var crack = new float[n];
            int sw = Math.Max(2, Dsp.Samples(p.SpikeWidth));
            for (int i = 0; i < 3 * sw && i < n; i++)
                crack[i] = i < sw ? (float)Math.Sin(Math.PI * i / sw) : -0.5f * (float)Math.Sin(Math.PI * (i - sw) / (2.0 * sw));
            Dsp.AddNoise(crack, 0, p.CrackTau * 8, t => Dsp.Decay(t, p.CrackTau), rng, 0.8f,
                Biquad.HighPass(p.CrackHz), Biquad.HighPass(p.CrackHz * 0.7));
            Dsp.Normalize(crack, 1f);

            // 2. Corps : bruit dans un passe-bas balayé de BodyHzStart à BodyHzEnd.
            var body = new float[n];
            var lp = Biquad.LowPass(p.BodyHzStart, 0.8);
            var lp2 = Biquad.LowPass(p.BodyHzStart * 1.4, 0.6);
            int bodyLen = Math.Min(n, Dsp.Samples(p.BodyTau * 14));
            for (int i = 0; i < bodyLen; i++)
            {
                double t = i * (double)Dsp.Dt;
                if ((i & 15) == 0)
                {
                    double fc = p.BodyHzEnd + (p.BodyHzStart - p.BodyHzEnd) * Math.Exp(-t / (p.BodyTau * 2));
                    lp.SetLowPass(fc, 0.8); lp2.SetLowPass(fc * 1.4, 0.6);
                }
                float env = Dsp.AttackDecay(t, 0.0004, p.BodyTau) + 0.3f * Dsp.Decay(t - 0.0004, p.BodyTau * 4);
                body[i] = lp2.Process(lp.Process(rng.Signed())) * env;
            }
            Dsp.Normalize(body, 1f);

            // 2 bis. Souffle : bruit dans un passe-bande large centré sur le médium (le gros de l'énergie d'un tir).
            var blast = new float[n];
            Dsp.AddNoise(blast, 0, p.BlastTau * 9, t => Dsp.AttackDecay(t, 0.001, p.BlastTau), rng, 1f,
                Biquad.BandPass(p.BlastHz, 0.7), Biquad.LowPass(p.BlastHz * 3));
            Dsp.Normalize(blast, 1f);

            // 3. Grave : sinus balayé, saturé pour rester audible.
            var boom = new float[n];
            Dsp.AddSweep(boom, 0, p.BoomTau * 9, p.BoomHzStart, p.BoomHzEnd, p.BoomSweepTau,
                t => Dsp.AttackDecay(t, 0.0015, p.BoomTau), 1f);
            Dsp.SoftClip(boom, 1.8f);
            Dsp.Normalize(boom, 1f);

            // 4. Queue : bruit passe-bas à décroissance lente.
            var tail = new float[n];
            Dsp.AddNoise(tail, 0, p.TailTau * 8, t => Dsp.AttackDecay(t, 0.004, p.TailTau), rng, 1f,
                Biquad.LowPass(p.TailHz), Biquad.LowPass(p.TailHz * 1.2), Biquad.HighPass(70));
            Dsp.Normalize(tail, 1f);

            // 5. Mécanique de l'arme (culasse ou glissière qui recule puis revient).
            var mech = new float[n];
            if (p.MechGain > 0f)
            {
                float f = p.MechHz;
                Dsp.AddModes(mech, p.MechDelay, new[]
                {
                    new Mode(f, 0.012f, 1f), new Mode(f * 1.47f, 0.009f, 0.7f), new Mode(f * 2.09f, 0.007f, 0.5f),
                    new Mode(f * 2.83f, 0.005f, 0.35f), new Mode(f * 3.6f, 0.004f, 0.25f),
                }, 1f);
                Dsp.Normalize(mech, 1f);
            }

            float crackGain = far ? p.CrackGain * 0.12f : p.CrackGain;
            var direct = new float[n];
            Dsp.Mix(direct, crack, crackGain);
            Dsp.Mix(direct, body, p.BodyGain * (far ? 0.7f : 1f));
            Dsp.Mix(direct, blast, p.BlastGain);
            Dsp.Mix(direct, boom, p.BoomGain);
            Dsp.Mix(direct, tail, p.TailGain);
            if (!far) Dsp.Mix(direct, mech, p.MechGain);
            Dsp.SoftClip(direct, p.Drive);
            if (far)
            {
                // L'air et le terrain mangent les aigus sur la distance.
                direct = Dsp.Filtered(direct, Biquad.LowPass(1500), Biquad.LowPass(1700), Biquad.HighPass(45));
                Dsp.Normalize(direct, 1f);
            }

            // Environnement : sol, auvent, buttes.
            float directGain = far ? 0.55f : 1f, echoMul = far ? 1.5f : 1f;
            var mix = new float[n];
            Dsp.Mix(mix, direct, directGain);
            Dsp.AddReflection(mix, direct, 0.004, 0.3f * directGain, 6000, 80);
            var room = Reverb.Wet(direct, far ? 0.5f : 0.35f, 0.45f, far ? 1.6f : 0.6f);
            Dsp.Mix(mix, room, p.RoomWet * (far ? 2.5f : 1f));
            var diffused = Dsp.Diffuse(direct, 11f, 0.6f);
            Dsp.AddReflection(mix, diffused, p.Echo1Delay, p.Echo1Gain * echoMul, p.EchoHz);
            var diffused2 = Dsp.Diffuse(diffused, 17f, 0.6f);
            Dsp.AddReflection(mix, diffused2, p.Echo2Delay, p.Echo2Gain * echoMul, p.EchoHz * 0.65);
            if (p.Echo3Gain > 0f)
                Dsp.AddReflection(mix, Dsp.Diffuse(diffused2, 23f, 0.65f), p.Echo3Delay, p.Echo3Gain * echoMul * 1.1f, p.EchoHz * 0.45);
            if (far)
            {
                // Grande queue diffuse : le son a rebondi sur tout le terrain avant d'arriver.
                var wash = Reverb.Wet(Dsp.Filtered(mix, Biquad.LowPass(1200)), 0.55f, 0.6f, 2.2f);
                Dsp.Mix(mix, wash, 0.35f);
            }
            Array.Copy(mix, buf, n);
        }
    }
}
#endif
