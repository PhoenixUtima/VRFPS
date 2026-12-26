using System;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class VoiceTests
    {
        static float[] Tone(float hz, float force, int from = 0)
        {
            var f = new float[VoiceRules.Frame];
            for (int i = 0; i < f.Length; i++) f[i] = force * (float)Math.Sin(2 * Math.PI * hz * (from + i) / VoiceRules.Rate);
            return f;
        }

        [Test]
        public void Packed_FourTimesSmaller_StillTheSameVoice()
        {
            int index = 0;
            var back = new float[VoiceRules.Frame];
            double error = 0, all = 0;
            for (int n = 0; n < 6; n++)
            {
                var said = Tone(440f, 0.4f, n * VoiceRules.Frame);
                var data = VoiceCodec.Pack(said, ref index);
                Assert.LessOrEqual(data.Length, VoiceRules.Frame * 2 / 4 + 4);
                Assert.IsTrue(VoiceCodec.Unpack(data, back));
                if (n == 0) continue; // il lui faut un instant pour se régler
                for (int i = 0; i < back.Length; i++) { error += Math.Pow(back[i] - said[i], 2); all += said[i] * said[i]; }
            }
            Assert.Less(error / all, 0.01, "moins d'un centième de bruit");
        }

        [Test]
        public void StrangePackets_AreRefused()
        {
            var pcm = new float[VoiceRules.Frame];
            Assert.IsFalse(VoiceCodec.Unpack(null, pcm));
            Assert.IsFalse(VoiceCodec.Unpack(new byte[12], pcm));
            var bad = new byte[VoiceCodec.Bytes];
            bad[2] = 200;
            Assert.IsFalse(VoiceCodec.Unpack(bad, pcm));
        }

        [Test]
        public void MicStaysOff_UntilAsked()
        {
            Assert.IsFalse(VoiceRules.OpensMic(VoiceChoice.Off));
            Assert.IsFalse(VoiceRules.OpensMic(VoiceChoice.Listen));
            Assert.IsTrue(VoiceRules.OpensMic(VoiceChoice.Press));
        }

        [Test]
        public void Buffer_WaitsALittle_ThenPlays_AndNeverLagsBehind()
        {
            var b = new VoiceBuffer();
            var data = new float[960];
            void Ask() { for (int i = 0; i < data.Length; i++) data[i] = 1f; b.Fill(data, 2, 48000); }
            b.Add(Tone(300f, 0.5f), VoiceRules.Frame);
            Ask();
            Assert.AreEqual(0f, data[500], "pas encore assez d'avance");
            for (int n = 1; n < 4; n++) b.Add(Tone(300f, 0.5f, n * VoiceRules.Frame), VoiceRules.Frame);
            Ask(); Ask();
            float top = 0f;
            foreach (var v in data) top = Math.Max(top, Math.Abs(v));
            Assert.Greater(top, 0.3f);
            for (int n = 0; n < 60; n++) b.Add(Tone(300f, 0.5f), VoiceRules.Frame);
            Assert.LessOrEqual(b.Waiting, VoiceBuffer.Most);
            for (int n = 0; n < 200; n++) Ask();
            Assert.AreEqual(0f, data[700], "plus rien : silence");
        }

        [Test]
        public void Bots_HearShoutingFurtherThanWhispering()
        {
            Assert.Less(VoiceRules.BotsHear(0.015f), 5f);
            Assert.Greater(VoiceRules.BotsHear(0.2f), 18f);
            Assert.Less(VoiceRules.BotsHear(1f), VoiceRules.Range);
        }
    }
}
