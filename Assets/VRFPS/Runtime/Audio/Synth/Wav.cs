#if UNITY_EDITOR
using System;
using System.IO;

namespace VRFPS.Audio.Synth
{
    /// <summary>Encodage WAV PCM 16 bits mono (en-tête RIFF de 44 octets).</summary>
    public static class Wav
    {
        public const int HeaderBytes = 44;

        public static byte[] Encode(float[] samples, int sampleRate = Dsp.Rate)
        {
            int dataBytes = samples.Length * 2;
            using var ms = new MemoryStream(HeaderBytes + dataBytes);
            using var w = new BinaryWriter(ms);
            w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
            w.Write(36 + dataBytes);
            w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
            w.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
            w.Write(16);                 // taille du bloc fmt
            w.Write((short)1);           // PCM
            w.Write((short)1);           // mono
            w.Write(sampleRate);
            w.Write(sampleRate * 2);     // octets par seconde
            w.Write((short)2);           // octets par trame
            w.Write((short)16);          // bits par échantillon
            w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
            w.Write(dataBytes);
            foreach (var s in samples)
            {
                float c = Math.Clamp(s, -1f, 1f);
                w.Write((short)Math.Round(c * 32767f));
            }
            w.Flush();
            return ms.ToArray();
        }
    }
}
#endif
