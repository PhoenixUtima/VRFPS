using System;

namespace VRFPS.Core
{
    /// <summary>Réglage « Micro » : on entend les autres par défaut, et son propre micro reste éteint.</summary>
    public enum VoiceChoice : byte { Off, Listen, Press, Always }

    /// <summary>Voix de proximité : taille des paquets, portée, moment où l'on parle (calculs purs).</summary>
    public static class VoiceRules
    {
        public const int Rate = 16000, Frame = 640; // 40 ms
        /// <summary>Portée d'une voix (m) : au-delà, elle n'est même pas envoyée.</summary>
        public const float Range = 32f;
        /// <summary>Force à partir de laquelle c'est une voix, et temps gardé ouvert après (s) : la fin des mots passe.</summary>
        public const float Speaks = 0.012f, Hang = 0.35f;

        public static bool OpensMic(VoiceChoice c) => c == VoiceChoice.Press || c == VoiceChoice.Always;

        public static float Loudness(float[] pcm, int count)
        {
            double sum = 0;
            for (int i = 0; i < count; i++) sum += pcm[i] * pcm[i];
            return count == 0 ? 0f : (float)Math.Sqrt(sum / count);
        }

        /// <summary>Jusqu'où un bot entend cette voix (m) : murmurer près d'eux, passe ; crier, non.</summary>
        public static float BotsHear(float loudness) => 3f + 19f * Math.Clamp((loudness - Speaks) / 0.16f, 0f, 1f);
    }

    /// <summary>
    /// Voix serrée quatre fois (IMA ADPCM, procédé public) : environ 8 ko par seconde. Chaque paquet se lit seul : un paquet perdu ne gâche pas les
    /// suivants.
    /// </summary>
    public static class VoiceCodec
    {
        public const int Header = 3, Bytes = Header + VoiceRules.Frame / 2;

        static readonly int[] Steps =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449,
            494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493,
            10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767,
        };
        static readonly int[] Moves = { -1, -1, -1, -1, 2, 4, 6, 8 };

        static int Clamp16(int v) => v > 32767 ? 32767 : v < -32768 ? -32768 : v;

        static int Decode(int code, ref int last, ref int index)
        {
            int step = Steps[index], d = step >> 3;
            if ((code & 4) != 0) d += step;
            if ((code & 2) != 0) d += step >> 1;
            if ((code & 1) != 0) d += step >> 2;
            last = Clamp16((code & 8) != 0 ? last - d : last + d);
            index = Math.Clamp(index + Moves[code & 7], 0, Steps.Length - 1);
            return last;
        }

        /// <param name="index">Pas en cours, gardé d'un paquet au suivant par celui qui parle.</param>
        public static byte[] Pack(float[] pcm, ref int index)
        {
            var data = new byte[Bytes];
            int last = Clamp16((int)(pcm[0] * 32767f));
            data[0] = (byte)last;
            data[1] = (byte)(last >> 8);
            data[2] = (byte)index;
            for (int i = 0; i < VoiceRules.Frame; i++)
            {
                int diff = Clamp16((int)(pcm[i] * 32767f)) - last, step = Steps[index], code = 0;
                if (diff < 0) { code = 8; diff = -diff; }
                if (diff >= step) { code |= 4; diff -= step; }
                if (diff >= step >> 1) { code |= 2; diff -= step >> 1; }
                if (diff >= step >> 2) code |= 1;
                Decode(code, ref last, ref index);
                data[Header + i / 2] |= (byte)((i & 1) == 0 ? code : code << 4);
            }
            return data;
        }

        /// <summary>Faux : ce n'est pas un paquet de voix (il vient d'une autre machine, tout est vérifié).</summary>
        public static bool Unpack(byte[] data, float[] pcm)
        {
            if (data == null || data.Length != Bytes || pcm.Length < VoiceRules.Frame || data[2] >= Steps.Length) return false;
            int last = (short)(data[0] | data[1] << 8), index = data[2];
            for (int i = 0; i < VoiceRules.Frame; i++)
                pcm[i] = Decode((i & 1) == 0 ? data[Header + i / 2] & 15 : data[Header + i / 2] >> 4, ref last, ref index) / 32768f;
            return true;
        }
    }

    /// <summary>
    /// Attente entre l'arrivée des paquets et le haut-parleur : un petit retard fixe absorbe les irrégularités du réseau. Rempli par le jeu, vidé
    /// par le son, sur deux fils différents.
    /// </summary>
    public sealed class VoiceBuffer
    {
        /// <summary>Avance avant de commencer, et au plus (échantillons).</summary>
        public const int Lead = VoiceRules.Rate * 9 / 100, Most = VoiceRules.Rate * 4 / 10;

        readonly float[] _ring = new float[VoiceRules.Rate];
        readonly object _lock = new object();
        int _read, _count;
        double _part;
        bool _going;

        public int Waiting { get { lock (_lock) return _count; } }

        public void Add(float[] pcm, int n)
        {
            lock (_lock)
            {
                for (int i = 0; i < n; i++) _ring[(_read + _count + i) % _ring.Length] = pcm[i];
                _count += n;
                if (_count > Most) { _read = (_read + _count - Lead) % _ring.Length; _count = Lead; } // trop de retard : on saute
                if (_count >= Lead) _going = true;
            }
        }

        /// <summary>Multiplie ce que la source joue déjà (un son constant, placé dans l'espace par Unity) par la voix.</summary>
        public void Fill(float[] data, int channels, int rate)
        {
            lock (_lock)
            {
                double step = (double)VoiceRules.Rate / rate;
                for (int i = 0; i < data.Length; i += channels)
                {
                    float s = 0f;
                    if (_going && _count > 1)
                    {
                        float a = _ring[_read], b = _ring[(_read + 1) % _ring.Length];
                        s = a + (b - a) * (float)_part;
                        for (_part += step; _part >= 1.0 && _count > 1; _part -= 1.0) { _read = (_read + 1) % _ring.Length; _count--; }
                    }
                    else _going = false;
                    for (int c = 0; c < channels; c++) data[i + c] *= s;
                }
            }
        }
    }
}
