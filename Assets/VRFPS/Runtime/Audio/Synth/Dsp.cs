#if UNITY_EDITOR
using System;

// Module DSP de la synthèse des sons. Utilisé uniquement à la génération (éditeur) : rien n'est calculé en jeu.
// Tous les traitements travaillent sur des tampons float mono à Dsp.Rate (48 kHz).
namespace VRFPS.Audio.Synth
{
    /// <summary>Générateur pseudo-aléatoire déterministe (xorshift32) : même graine, mêmes sons, sur toute machine.</summary>
    public sealed class Rng
    {
        uint _s;

        public Rng(int seed)
        {
            _s = unchecked((uint)seed * 2654435761u) ^ 0x9E3779B9u;
            if (_s == 0) _s = 1;
            for (int i = 0; i < 8; i++) Next();
        }

        public uint Next()
        {
            _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
            return _s;
        }

        /// <summary>Uniforme dans [0, 1).</summary>
        public float Float() => (Next() >> 8) * (1f / 16777216f);
        /// <summary>Uniforme dans [-1, 1).</summary>
        public float Signed() => Float() * 2f - 1f;
        public float Range(float a, float b) => a + (b - a) * Float();
        public int Range(int a, int bExclusive) => a + (int)(Float() * (bExclusive - a));
        /// <summary>Valeur multipliée par un facteur aléatoire dans [1 - amount, 1 + amount].</summary>
        public float Jitter(float value, float amount) => value * (1f + amount * Signed());
    }

    /// <summary>
    /// Filtre biquad (formules de R. Bristow-Johnson), forme directe transposée II, coefficients en double.
    /// Les réglages peuvent changer en cours de route (balayages) sans remettre l'état à zéro.
    /// </summary>
    public sealed class Biquad
    {
        double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

        public static Biquad LowPass(double hz, double q = 0.7071) { var f = new Biquad(); f.SetLowPass(hz, q); return f; }
        public static Biquad HighPass(double hz, double q = 0.7071) { var f = new Biquad(); f.SetHighPass(hz, q); return f; }
        public static Biquad BandPass(double hz, double q) { var f = new Biquad(); f.SetBandPass(hz, q); return f; }
        public static Biquad Peak(double hz, double q, double gainDb) { var f = new Biquad(); f.SetPeak(hz, q, gainDb); return f; }

        static double W0(double hz) => 2.0 * Math.PI * Math.Min(Math.Max(hz, 10.0), Dsp.Rate * 0.49) / Dsp.Rate;

        public void SetLowPass(double hz, double q = 0.7071)
        {
            double w = W0(hz), c = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * q);
            Set((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + alpha, -2 * c, 1 - alpha);
        }

        public void SetHighPass(double hz, double q = 0.7071)
        {
            double w = W0(hz), c = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * q);
            Set((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + alpha, -2 * c, 1 - alpha);
        }

        /// <summary>Passe-bande à gain de crête 0 dB (la fréquence centrale passe telle quelle).</summary>
        public void SetBandPass(double hz, double q)
        {
            double w = W0(hz), c = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * q);
            Set(alpha, 0, -alpha, 1 + alpha, -2 * c, 1 - alpha);
        }

        /// <summary>Égaliseur en cloche (renforce ou creuse autour de hz).</summary>
        public void SetPeak(double hz, double q, double gainDb)
        {
            double a = Math.Pow(10, gainDb / 40), w = W0(hz), c = Math.Cos(w), alpha = Math.Sin(w) / (2.0 * q);
            Set(1 + alpha * a, -2 * c, 1 - alpha * a, 1 + alpha / a, -2 * c, 1 - alpha / a);
        }

        void Set(double b0, double b1, double b2, double a0, double a1, double a2)
        {
            _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = a1 / a0; _a2 = a2 / a0;
        }

        public void Reset() { _z1 = _z2 = 0; }

        public float Process(float x)
        {
            double y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return (float)y;
        }

        public void Process(float[] buf, int start = 0, int count = -1)
        {
            int end = count < 0 ? buf.Length : Math.Min(buf.Length, start + count);
            for (int i = start; i < end; i++) buf[i] = Process(buf[i]);
        }
    }

    /// <summary>Passe-bas à un pôle (lissage d'enveloppes, bruit brun).</summary>
    public sealed class OnePole
    {
        readonly double _a;
        double _y;
        public OnePole(double hz) { _a = Math.Exp(-2.0 * Math.PI * hz / Dsp.Rate); }
        public float Process(float x) { _y = x + _a * (_y - x); return (float)_y; }
    }

    /// <summary>
    /// Réverbération de Schroeder (4 filtres en peigne amortis en parallèle, puis 2 passe-tout en série),
    /// mono. Sert de petite acoustique (auvent du pas de tir) ou de longue queue (tir lointain).
    /// </summary>
    public sealed class Reverb
    {
        static readonly int[] CombMs = { 1116, 1188, 1277, 1356 };  // longueurs Freeverb à 44,1 kHz (en échantillons)
        static readonly int[] AllpassMs = { 556, 441 };

        /// <summary>Renvoie le signal réverbéré seul (même longueur que l'entrée).</summary>
        /// <param name="size">0..1 : longueur de la queue (rétroaction des peignes).</param>
        /// <param name="damp">0..1 : amortissement des aigus dans la queue.</param>
        /// <param name="scale">Échelle des longueurs de ligne (petite pièce &lt; 1 &lt; grand espace).</param>
        public static float[] Wet(float[] input, float size, float damp, float scale = 1f)
        {
            var output = new float[input.Length];
            float feedback = 0.7f + 0.28f * size;
            foreach (var len44 in CombMs)
            {
                int len = Math.Max(8, (int)(len44 * scale * Dsp.Rate / 44100f));
                var line = new float[len];
                int idx = 0; float store = 0f;
                for (int i = 0; i < input.Length; i++)
                {
                    float y = line[idx];
                    store = y * (1f - damp) + store * damp;
                    line[idx] = input[i] + store * feedback;
                    output[i] += y * 0.25f;
                    if (++idx >= len) idx = 0;
                }
            }
            foreach (var len44 in AllpassMs)
            {
                int len = Math.Max(4, (int)(len44 * scale * Dsp.Rate / 44100f));
                var line = new float[len];
                int idx = 0;
                for (int i = 0; i < output.Length; i++)
                {
                    float buffered = line[idx];
                    float x = output[i];
                    output[i] = buffered - x;
                    line[idx] = x + buffered * 0.5f;
                    if (++idx >= len) idx = 0;
                }
            }
            return output;
        }
    }

    /// <summary>Un mode de vibration : fréquence (Hz), constante de décroissance (s), amplitude, phase.</summary>
    public struct Mode
    {
        public float Hz, Tau, Amp, Phase;
        public Mode(float hz, float tau, float amp, float phase = 0f) { Hz = hz; Tau = tau; Amp = amp; Phase = phase; }
    }

    /// <summary>Briques de synthèse sur tampons : enveloppes, bruit, modes, balayages, échos, normalisation.</summary>
    public static class Dsp
    {
        public const int Rate = 48000;
        public const float Dt = 1f / Rate;

        public static int Samples(double seconds) => (int)Math.Round(seconds * Rate);
        public static int Index(double seconds) => (int)(seconds * Rate);

        // ---------- Enveloppes ----------

        /// <summary>Décroissance exponentielle exp(-t/tau), nulle avant 0.</summary>
        public static float Decay(double t, double tau) => t < 0 ? 0f : (float)Math.Exp(-t / tau);

        /// <summary>Montée en demi-cosinus sur attack, puis décroissance exponentielle.</summary>
        public static float AttackDecay(double t, double attack, double tau)
        {
            if (t < 0) return 0f;
            if (t < attack) return (float)(0.5 - 0.5 * Math.Cos(Math.PI * t / attack));
            return (float)Math.Exp(-(t - attack) / tau);
        }

        /// <summary>Cloche sin² sur [0, length] (grains, frottements, syllabes d'oiseau).</summary>
        public static float Bell(double t, double length)
        {
            if (t < 0 || t > length) return 0f;
            double s = Math.Sin(Math.PI * t / length);
            return (float)(s * s);
        }

        public static float Smoothstep(float a, float b, float x)
        {
            float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        // ---------- Générateurs additifs ----------

        /// <summary>Somme de modes amortis (synthèse modale) frappés à t0. Chaque mode s'arrête sous -80 dB.</summary>
        public static void AddModes(float[] dst, double t0, Mode[] modes, float gain)
        {
            int start = Index(t0);
            foreach (var m in modes)
            {
                if (m.Amp == 0f || m.Hz >= Rate * 0.48f) continue;
                int len = Math.Min(dst.Length - start, Samples(m.Tau * 9.2));
                double w = 2.0 * Math.PI * m.Hz / Rate, k = Math.Exp(-1.0 / (m.Tau * Rate));
                // Oscillateur récursif amorti : y = A·k^n·sin(w n + φ), calculé par rotation (rapide, exact).
                double c = Math.Cos(w), s = Math.Sin(w), re = Math.Cos(m.Phase), im = Math.Sin(m.Phase), env = m.Amp * gain;
                for (int n = 0; n < len; n++)
                {
                    int i = start + n;
                    if (i >= 0) dst[i] += (float)(env * im);
                    double nr = re * c - im * s; im = re * s + im * c; re = nr;
                    env *= k;
                }
            }
        }

        /// <summary>Bruit blanc filtré, multiplié par une enveloppe env(t local), ajouté à partir de t0.</summary>
        public static void AddNoise(float[] dst, double t0, double length, Func<double, float> env, Rng rng, float gain,
            params Biquad[] filters)
        {
            int start = Index(t0), len = Samples(length);
            for (int n = 0; n < len; n++)
            {
                int i = start + n;
                if (i >= dst.Length) break;
                float x = rng.Signed();
                foreach (var f in filters) x = f.Process(x);
                if (i >= 0) dst[i] += x * env(n * (double)Dt) * gain;
            }
        }

        /// <summary>
        /// Sinus dont la fréquence glisse exponentiellement de f0 vers f1 (constante sweepTau), enveloppe env(t).
        /// La phase est intégrée : aucun saut, même avec un balayage rapide.
        /// </summary>
        public static void AddSweep(float[] dst, double t0, double length, double f0, double f1, double sweepTau,
            Func<double, float> env, float gain, double phase = 0)
        {
            int start = Index(t0), len = Samples(length);
            for (int n = 0; n < len; n++)
            {
                int i = start + n;
                if (i >= dst.Length) break;
                double t = n * (double)Dt;
                double f = f1 + (f0 - f1) * Math.Exp(-t / sweepTau);
                phase += 2.0 * Math.PI * f / Rate;
                if (i >= 0) dst[i] += (float)Math.Sin(phase) * env(t) * gain;
            }
        }

        // ---------- Traitements ----------

        /// <summary>Réflexion : copie retardée, atténuée et filtrée (passe-bas, passe-haut) de src ajoutée à dst.</summary>
        public static void AddReflection(float[] dst, float[] src, double delay, float gain, double lowpassHz, double highpassHz = 120)
        {
            var lp1 = Biquad.LowPass(lowpassHz); var lp2 = Biquad.LowPass(lowpassHz * 1.3);
            var hp = Biquad.HighPass(highpassHz);
            int d = Samples(delay);
            for (int i = 0; i + d < dst.Length && i < src.Length; i++)
                dst[i + d] += hp.Process(lp2.Process(lp1.Process(src[i]))) * gain;
        }

        /// <summary>Diffuseur : 3 passe-tout en série, étale une attaque sans changer son spectre moyen (échos moins « copiés »).</summary>
        public static float[] Diffuse(float[] src, float spreadMs = 9f, float g = 0.6f)
        {
            var buf = (float[])src.Clone();
            foreach (var mul in new[] { 1f, 0.63f, 0.37f })
            {
                int len = Math.Max(2, Samples(spreadMs * mul / 1000.0));
                var line = new float[len];
                int idx = 0;
                for (int i = 0; i < buf.Length; i++)
                {
                    float d = line[idx], x = buf[i];
                    float y = -g * x + d;
                    line[idx] = x + g * y;
                    buf[i] = y;
                    if (++idx >= len) idx = 0;
                }
            }
            return buf;
        }

        public static void Mix(float[] dst, float[] src, float gain, int offset = 0)
        {
            for (int i = 0; i < src.Length && i + offset < dst.Length; i++)
                if (i + offset >= 0) dst[i + offset] += src[i] * gain;
        }

        public static void Scale(float[] buf, float gain)
        {
            for (int i = 0; i < buf.Length; i++) buf[i] *= gain;
        }

        public static float[] Filtered(float[] src, params Biquad[] filters)
        {
            var buf = (float[])src.Clone();
            foreach (var f in filters) f.Process(buf);
            return buf;
        }

        /// <summary>Saturation douce tanh normalisée (densifie une attaque, ajoute des harmoniques).</summary>
        public static void SoftClip(float[] buf, float drive)
        {
            float norm = (float)Math.Tanh(drive);
            for (int i = 0; i < buf.Length; i++) buf[i] = (float)Math.Tanh(buf[i] * drive) / norm;
        }

        public static void RemoveDc(float[] buf, double hz = 25) => Biquad.HighPass(hz).Process(buf);

        public static void FadeOut(float[] buf, double seconds)
        {
            int len = Math.Min(buf.Length, Samples(seconds));
            for (int n = 0; n < len; n++)
                buf[buf.Length - 1 - n] *= (float)(0.5 - 0.5 * Math.Cos(Math.PI * n / len));
        }

        public static void FadeIn(float[] buf, double seconds)
        {
            int len = Math.Min(buf.Length, Samples(seconds));
            for (int n = 0; n < len; n++) buf[n] *= (float)(0.5 - 0.5 * Math.Cos(Math.PI * n / len));
        }

        public static void Sanitize(float[] buf)
        {
            for (int i = 0; i < buf.Length; i++)
                if (float.IsNaN(buf[i]) || float.IsInfinity(buf[i])) buf[i] = 0f;
        }

        public static float Peak(float[] buf)
        {
            float p = 0f;
            foreach (var x in buf) p = Math.Max(p, Math.Abs(x));
            return p;
        }

        public static float Rms(float[] buf, int start = 0, int count = -1)
        {
            int end = count < 0 ? buf.Length : Math.Min(buf.Length, start + count);
            if (end <= start) return 0f;
            double sum = 0;
            for (int i = start; i < end; i++) sum += buf[i] * (double)buf[i];
            return (float)Math.Sqrt(sum / (end - start));
        }

        /// <summary>Met le pic à la valeur demandée (gain unique : la forme et la boucle éventuelle sont préservées).</summary>
        public static void Normalize(float[] buf, float peak)
        {
            float p = Peak(buf);
            if (p > 1e-9f) Scale(buf, peak / p);
        }
    }
}
#endif
