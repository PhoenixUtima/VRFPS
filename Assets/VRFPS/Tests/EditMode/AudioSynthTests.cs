using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Audio.Synth;

namespace VRFPS.Tests
{
    public class AudioSynthTests
    {
        static IEnumerable<TestCaseData> AllVariants()
        {
            foreach (var def in SoundCatalog.All)
                for (int v = 0; v < def.Variants; v++)
                    yield return new TestCaseData(def.Id, v).SetName($"Clip_{def.Id}_{v + 1}");
        }

        // ---------- Clips ----------

        [TestCaseSource(nameof(AllVariants))]
        public void Clip_IsAudible_PeakBelowOne_RightLength(SoundId id, int variant)
        {
            var def = SoundCatalog.Get(id);
            var buf = SoundCatalog.Render(def, variant);
            Assert.AreEqual(Dsp.Samples(def.Duration), buf.Length, "durée");
            Assert.IsFalse(buf.Any(x => float.IsNaN(x) || float.IsInfinity(x)), "NaN");
            float peak = Dsp.Peak(buf);
            Assert.LessOrEqual(peak, 1f, "pic");
            Assert.AreEqual(def.Peak, peak, 1e-3f, "normalisation");
            Assert.Greater(Dsp.Rms(buf), 0.005f, "silencieux");
            if (!def.Loop) Assert.Less(Math.Abs(buf[buf.Length - 1]), 1e-3f, "fin sans clic");
        }

        [Test]
        public void Catalog_HasEverySoundId_AndVariantsForRepeatedSounds()
        {
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
                Assert.AreEqual(1, SoundCatalog.All.Count(d => d.Id == id), id.ToString());
            foreach (var id in new[]
                     {
                         SoundId.ShotPistol, SoundId.ShotRifle, SoundId.ShotShotgun, SoundId.ShotSniper,
                         SoundId.CasingBrass, SoundId.CasingShell, SoundId.FootstepGravel, SoundId.SteelDing,
                     })
                Assert.That(SoundCatalog.Get(id).Variants, Is.InRange(2, 4), id.ToString());
        }

        [Test]
        public void Render_IsDeterministic()
        {
            var def = SoundCatalog.Get(SoundId.ShotRifle);
            CollectionAssert.AreEqual(SoundCatalog.Render(def, 1), SoundCatalog.Render(def, 1));
        }

        [Test]
        public void Variants_AreDifferent()
        {
            var def = SoundCatalog.Get(SoundId.ShotPistol);
            var a = SoundCatalog.Render(def, 0);
            var b = SoundCatalog.Render(def, 1);
            Assert.IsFalse(a.SequenceEqual(b));
        }

        [Test]
        public void WindLoop_IsSeamless()
        {
            var def = SoundCatalog.Get(SoundId.WindLoop);
            Assert.IsTrue(def.Loop);
            var buf = SoundCatalog.Render(def, 0);
            // Pas typique entre deux échantillons voisins, et saut au raccord (fin → début).
            double meanStep = 0;
            for (int i = 1; i < buf.Length; i++) meanStep += Math.Abs(buf[i] - buf[i - 1]);
            meanStep /= buf.Length - 1;
            float seam = Math.Abs(buf[0] - buf[buf.Length - 1]);
            Assert.Less(seam, 4 * meanStep + 1e-4, $"saut au raccord {seam} (pas moyen {meanStep})");
            Assert.Less(seam, 0.02f);
            // Le niveau ne s'effondre pas autour du raccord (fondu à puissance constante).
            int w = Dsp.Samples(0.5);
            float edges = Dsp.Rms(buf, 0, w) + Dsp.Rms(buf, buf.Length - w, w);
            Assert.Greater(edges / 2f, 0.3f * Dsp.Rms(buf));
        }

        /// <summary>Le fusil de précision est le plus lourd : plus d'énergie dans le grave que le pistolet.</summary>
        [Test]
        public void Sniper_HasMoreLowEndThanPistol()
        {
            float LowRatio(SoundId id)
            {
                var buf = SoundCatalog.Render(SoundCatalog.Get(id), 0);
                var low = Dsp.Filtered(buf, Biquad.LowPass(150), Biquad.LowPass(150));
                return Dsp.Rms(low, 0, Dsp.Samples(0.3)) / Dsp.Rms(buf, 0, Dsp.Samples(0.3));
            }
            Assert.Greater(LowRatio(SoundId.ShotSniper), LowRatio(SoundId.ShotPistol));
            Assert.Greater(LowRatio(SoundId.ShotShotgun), LowRatio(SoundId.ShotPistol));
        }

        /// <summary>La version lointaine a moins d'aigus que la proche.</summary>
        [Test]
        public void FarShot_IsDarkerThanNear()
        {
            float HighRatio(SoundId id)
            {
                var buf = SoundCatalog.Render(SoundCatalog.Get(id), 0);
                var high = Dsp.Filtered(buf, Biquad.HighPass(4000), Biquad.HighPass(4000));
                return Dsp.Rms(high) / Dsp.Rms(buf);
            }
            Assert.Less(HighRatio(SoundId.ShotRifleFar), HighRatio(SoundId.ShotRifle) * 0.5f);
        }

        [Test]
        public void SteelPlate_PartialsAreInharmonic()
        {
            var modes = TargetSynth.PlateModes(new Rng(1));
            Assert.GreaterOrEqual(modes.Length, 10);
            var f = modes.Select(m => m.Hz).OrderBy(x => x).ToArray();
            int harmonic = 0;
            for (int i = 1; i < f.Length; i++)
            {
                float ratio = f[i] / f[0];
                if (Math.Abs(ratio - Math.Round(ratio)) < 0.02f) harmonic++;
            }
            Assert.Less(harmonic, f.Length / 2, "trop de partiels harmoniques pour une plaque");
        }

        // ---------- DSP ----------

        static float[] Sine(float hz, float seconds = 0.5f)
        {
            var buf = new float[Dsp.Samples(seconds)];
            for (int i = 0; i < buf.Length; i++) buf[i] = Mathf.Sin(2 * Mathf.PI * hz * i / Dsp.Rate);
            return buf;
        }

        static float Gain(float[] input, Biquad f)
        {
            var out_ = Dsp.Filtered(input, f);
            int skip = Dsp.Samples(0.1);
            return Dsp.Rms(out_, skip, out_.Length - skip) / Dsp.Rms(input, skip, input.Length - skip);
        }

        [Test]
        public void Biquad_LowPass_PassesLow_CutsHigh()
        {
            Assert.AreEqual(1f, Gain(Sine(100), Biquad.LowPass(1000)), 0.03f);
            Assert.Less(Gain(Sine(10000), Biquad.LowPass(1000)), 0.02f);
            Assert.AreEqual(0.707f, Gain(Sine(1000), Biquad.LowPass(1000)), 0.03f);
        }

        [Test]
        public void Biquad_HighPass_AndBandPass()
        {
            Assert.Less(Gain(Sine(50), Biquad.HighPass(1000)), 0.01f);
            Assert.AreEqual(1f, Gain(Sine(10000), Biquad.HighPass(1000)), 0.03f);
            Assert.AreEqual(1f, Gain(Sine(2000), Biquad.BandPass(2000, 2)), 0.03f);
            Assert.Less(Gain(Sine(200), Biquad.BandPass(2000, 2)), 0.08f);
        }

        [Test]
        public void Reflection_IsDelayedAndFiltered()
        {
            var src = new float[Dsp.Samples(0.5)];
            src[0] = 1f;
            var dst = new float[src.Length];
            Dsp.AddReflection(dst, src, 0.1, 0.5f, 2000);
            int d = Dsp.Samples(0.1);
            for (int i = 0; i < d; i++) Assert.AreEqual(0f, dst[i]);
            Assert.Greater(Dsp.Peak(dst), 0.01f);
            Assert.Less(Dsp.Peak(dst), 0.5f, "le passe-bas étale l'impulsion");
        }

        [Test]
        public void Reverb_TailDecays()
        {
            var src = new float[Dsp.Samples(2)];
            src[0] = 1f;
            var wet = Reverb.Wet(src, 0.35f, 0.45f, 0.6f);
            Assert.Greater(Dsp.Rms(wet, 0, Dsp.Samples(0.2)), Dsp.Rms(wet, Dsp.Samples(1.5), Dsp.Samples(0.5)) * 20f);
        }

        [Test]
        public void Normalize_SetsPeak_AndModesDecay()
        {
            var buf = new float[Dsp.Samples(1)];
            Dsp.AddModes(buf, 0, new[] { new Mode(440, 0.05f, 1f) }, 1f);
            Assert.Greater(Dsp.Rms(buf, 0, 2400), Dsp.Rms(buf, 24000, 2400) * 100f);
            Dsp.Normalize(buf, 0.5f);
            Assert.AreEqual(0.5f, Dsp.Peak(buf), 1e-5f);
        }

        [Test]
        public void Wav_Is16BitMono48k()
        {
            var bytes = Wav.Encode(new[] { 0f, 1f, -1f, 2f }, 48000);
            Assert.AreEqual(Wav.HeaderBytes + 8, bytes.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.AreEqual(1, BitConverter.ToInt16(bytes, 22), "mono");
            Assert.AreEqual(48000, BitConverter.ToInt32(bytes, 24));
            Assert.AreEqual(16, BitConverter.ToInt16(bytes, 34));
            Assert.AreEqual(32767, BitConverter.ToInt16(bytes, 46));
            Assert.AreEqual(-32767, BitConverter.ToInt16(bytes, 48));
            Assert.AreEqual(32767, BitConverter.ToInt16(bytes, 50), "écrêtage");
        }

        // ---------- Banque générée ----------

        static SoundBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBank.AssetPath);
            Assert.IsNotNull(bank, "banque absente : lancer SceneBuilder.BuildAll");
            return bank;
        }

        [Test]
        public void Bank_ContainsEverySoundId_WithAllClips()
        {
            var bank = Bank();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                var e = bank.Get(id);
                Assert.IsNotNull(e, id.ToString());
                int recorded = RecordedSounds.OnDisk(id).Count;
                Assert.AreEqual(recorded > 0 ? recorded : SoundCatalog.Get(id).Variants, e.Clips.Length, id.ToString());
                foreach (var c in e.Clips)
                {
                    Assert.IsNotNull(c, id.ToString());
                    Assert.AreEqual(48000, c.frequency, id.ToString());
                    Assert.AreEqual(1, c.channels, id.ToString());
                    if (recorded > 0) Assert.LessOrEqual(c.length, RecordedSounds.MaxSeconds + 0.01f, id.ToString());
                    else Assert.AreEqual(SoundCatalog.Get(id).Duration, c.length, 0.002f, id.ToString());
                }
            }
            Assert.IsTrue(bank.Get(SoundId.WindLoop).Loop);
            Assert.IsFalse(bank.Get(SoundId.MenuOpen).Spatial);
            Assert.IsTrue(bank.Get(SoundId.SteelDing).Spatial);
        }

        [Test]
        public void Bank_LoadsFromResources()
        {
            Assert.IsNotNull(Resources.Load<SoundBank>(SoundBank.ResourcePath));
        }
    }
}
