using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class AudioLogicTests
    {
        // ---------- Propagation et distance ----------

        [TestCase(0f)]
        [TestCase(10f)]
        [TestCase(100f)]
        [TestCase(200f)]
        public void PropagationDelay_IsDistanceOverSpeedOfSound(float d)
        {
            Assert.AreEqual(d / 343f, Acoustics.PropagationDelay(d), 1e-6f);
        }

        [Test]
        public void PropagationDelay_At200m_IsAboutSixTenths()
        {
            Assert.AreEqual(0.583f, Acoustics.PropagationDelay(200f), 0.002f);
            Assert.AreEqual(0.583f, Acoustics.PropagationDelay(new Vector3(0, 1, 0), new Vector3(0, 1, 200)), 0.002f);
        }

        [Test]
        public void LowPassCutoff_IsOpenUpClose_AndFallsWithDistance()
        {
            Assert.AreEqual(Acoustics.OpenCutoff, Acoustics.LowPassCutoff(0f), 1f);
            Assert.AreEqual(Acoustics.OpenCutoff, Acoustics.LowPassCutoff(3f), 1f);
            float prev = float.MaxValue;
            for (float d = 5f; d <= 400f; d += 5f)
            {
                float c = Acoustics.LowPassCutoff(d);
                Assert.LessOrEqual(c, prev, $"d={d}");
                prev = c;
            }
            Assert.AreEqual(Acoustics.FarCutoff, Acoustics.LowPassCutoff(300f), 1f);
            Assert.AreEqual(Acoustics.FarCutoff, Acoustics.LowPassCutoff(1000f), 1f);
            Assert.That(Acoustics.LowPassCutoff(100f), Is.InRange(5000f, 9000f));
        }

        [Test]
        public void FarBlend_IsZeroNear_OneFar_Monotonic()
        {
            Assert.AreEqual(0f, Acoustics.FarBlend(1f));
            Assert.AreEqual(0f, Acoustics.FarBlend(Acoustics.FarBlendStart));
            Assert.AreEqual(1f, Acoustics.FarBlend(Acoustics.FarBlendEnd));
            Assert.AreEqual(1f, Acoustics.FarBlend(500f));
            Assert.Less(Acoustics.FarBlend(30f), Acoustics.FarBlend(50f));
        }

        // ---------- Variantes ----------

        [Test]
        public void VariantPicker_NeverRepeats_AndReachesAll()
        {
            var rng = new System.Random(3);
            foreach (int count in new[] { 2, 3, 4 })
            {
                int last = -1;
                var seen = new HashSet<int>();
                for (int i = 0; i < 500; i++)
                {
                    int v = VariantPicker.Next(count, last, (float)rng.NextDouble());
                    Assert.That(v, Is.InRange(0, count - 1));
                    Assert.AreNotEqual(last, v, $"count={count} : même variante deux fois de suite");
                    seen.Add(v);
                    last = v;
                }
                Assert.AreEqual(count, seen.Count);
            }
        }

        [Test]
        public void VariantPicker_EdgeCases()
        {
            Assert.AreEqual(0, VariantPicker.Next(1, 0, 0.7f));
            Assert.AreEqual(0, VariantPicker.Next(0, -1, 0.7f));
            Assert.AreEqual(2, VariantPicker.Next(3, -1, 0.9999f));
            Assert.AreEqual(1, VariantPicker.Next(3, 2, 0.9999f));
        }

        // ---------- Pas ----------

        static int Walk(FootstepTracker t, Vector3 from, Vector3 velocity, float seconds, float fps = 90f, float bobAmplitude = 0f)
        {
            int steps = 0; float dt = 1f / fps;
            for (float time = 0f; time < seconds; time += dt)
            {
                var p = from + velocity * time + Vector3.up * (bobAmplitude * Mathf.Sin(time * 12f));
                if (t.Feed(p, dt)) steps++;
            }
            return steps;
        }

        [Test]
        public void Footsteps_OneStepEvery70cm()
        {
            var t = new FootstepTracker();
            int steps = Walk(t, Vector3.zero, new Vector3(2f, 0f, 0f), 3.5f); // 7 m
            Assert.That(steps, Is.InRange(9, 11));
        }

        [Test]
        public void Footsteps_IgnoreVerticalAndStandingStill()
        {
            var t = new FootstepTracker();
            Assert.AreEqual(0, Walk(t, Vector3.zero, Vector3.zero, 10f, bobAmplitude: 0.3f));
            Assert.AreEqual(0, Walk(t, Vector3.zero, new Vector3(0f, 0.01f, 0f), 2f));
        }

        [Test]
        public void Footsteps_IgnoreTeleportAndSnapTurnJumps()
        {
            var t = new FootstepTracker();
            t.Feed(Vector3.zero, 0.011f);
            Assert.IsFalse(t.Feed(new Vector3(0.65f, 0f, 0f), 0.011f)); // saut d'un cran de rotation
            Assert.IsFalse(t.Feed(new Vector3(30f, 0f, 0f), 0.011f));   // téléportation
            Assert.IsFalse(t.Feed(new Vector3(30.02f, 0f, 0f), 0.011f));
        }

        // ---------- Voix ----------

        [Test]
        public void VoiceAllocator_NeverExceedsLimit()
        {
            var a = new VoiceAllocator(24);
            for (int i = 0; i < 100; i++) a.Allocate(50, 0f, 2f);
            Assert.AreEqual(24, a.Active(0.1f));
        }

        [Test]
        public void VoiceAllocator_ReusesFinishedVoices()
        {
            var a = new VoiceAllocator(2);
            Assert.AreEqual(0, a.Allocate(10, 0f, 1f));
            Assert.AreEqual(1, a.Allocate(10, 0f, 3f));
            Assert.AreEqual(0, a.Allocate(10, 1.5f, 1f)); // la voix 0 a fini
        }

        [Test]
        public void VoiceAllocator_StealsLeastImportantThenOldest_RefusesWhenAllMoreImportant()
        {
            var a = new VoiceAllocator(3);
            a.Allocate(90, 0f, 5f);  // 0
            a.Allocate(20, 0.1f, 5f); // 1
            a.Allocate(20, 0.2f, 5f); // 2
            Assert.AreEqual(1, a.Allocate(50, 0.3f, 5f), "vole la moins importante, la plus ancienne");
            Assert.AreEqual(2, a.Allocate(50, 0.4f, 5f));
            Assert.AreEqual(-1, a.Allocate(10, 0.5f, 5f), "toutes plus importantes : refus");
        }

        [Test]
        public void VoiceAllocator_Reassign_RestartsTheVoice()
        {
            var a = new VoiceAllocator(2);
            a.Allocate(90, 0f, 2f);
            Assert.AreEqual(0, a.Reassign(0, 90, 1f, 2f));
            Assert.AreEqual(1f, a.StartTime(0));
            Assert.IsTrue(a.IsActive(0, 2.5f));
            Assert.IsFalse(a.IsActive(1, 0.5f));
        }

        // ---------- Séquences mécaniques ----------

        [Test]
        public void ReloadSequence_FitsInsideReloadTime_ForEveryWeapon()
        {
            foreach (var spec in WeaponCatalog.All)
            foreach (var mag in new[] { 0, spec.MagazineSize / 2 })
            {
                var cues = ReloadSequence.For(spec.Id, mag, spec.ReserveAmmo);
                Assert.IsNotEmpty(cues, spec.Id.ToString());
                float prev = -1f;
                foreach (var c in cues)
                {
                    Assert.GreaterOrEqual(c.Time, prev, "ordre chronologique");
                    Assert.That(c.Time, Is.InRange(0f, spec.ReloadSeconds - ReloadSequence.EndMargin), $"{spec.Id} {c.Id}");
                    prev = c.Time;
                }
            }
        }

        [Test]
        public void ReloadSequence_EmptyReloadReleasesTheAction_TacticalDoesNot()
        {
            Assert.IsTrue(ReloadSequence.For(WeaponId.Pistol, 0, 30).Any(c => c.Id == SoundId.SlideRelease));
            Assert.IsFalse(ReloadSequence.For(WeaponId.Pistol, 5, 30).Any(c => c.Id == SoundId.SlideRelease));
            Assert.IsTrue(ReloadSequence.For(WeaponId.Rifle, 0, 30).Any(c => c.Id == SoundId.ChargingHandle));
            Assert.IsTrue(ReloadSequence.For(WeaponId.Shotgun, 0, 30).Any(c => c.Id == SoundId.PumpRack));
            Assert.IsFalse(ReloadSequence.For(WeaponId.Shotgun, 3, 30).Any(c => c.Id == SoundId.PumpRack));
            var sniper = ReloadSequence.For(WeaponId.Sniper, 2, 10).Select(c => c.Id).ToList();
            CollectionAssert.AreEqual(new[] { SoundId.BoltOpen, SoundId.MagOutSniper, SoundId.MagInSniper, SoundId.BoltClose }, sniper);
        }

        [Test]
        public void ReloadSequence_Shotgun_OneInsertPerMissingShell_LimitedByReserve()
        {
            int Inserts(int mag, int reserve) => ReloadSequence.For(WeaponId.Shotgun, mag, reserve).Count(c => c.Id == SoundId.ShellInsert);
            Assert.AreEqual(3, Inserts(5, 24));
            Assert.AreEqual(8, Inserts(0, 24));
            Assert.AreEqual(2, Inserts(0, 2));
            Assert.AreEqual(1, Inserts(7, 24));
        }

        [Test]
        public void ShotCycle_PumpAndBoltFitBetweenShots()
        {
            foreach (var spec in WeaponCatalog.All)
                foreach (var c in ShotCycle.For(spec.Id))
                    Assert.Less(c.Time, spec.ShotInterval - 0.1f, $"{spec.Id} {c.Id}");
            Assert.IsEmpty(ShotCycle.For(WeaponId.Shotgun), "pompe manœuvrée à la main (E8) : son joué au geste");
            Assert.IsEmpty(ShotCycle.For(WeaponId.Sniper), "verrou manœuvré à la main (E9) : son joué au geste");
            Assert.IsEmpty(ShotCycle.For(WeaponId.Rifle));
        }

        [Test]
        public void ShotIds_MapEachWeapon()
        {
            Assert.AreEqual(SoundId.ShotSniper, Acoustics.ShotSound(WeaponId.Sniper));
            Assert.AreEqual(SoundId.ShotShotgunFar, Acoustics.FarShotSound(WeaponId.Shotgun));
            Assert.AreEqual(SoundId.CasingShell, Acoustics.CasingSound(WeaponId.Shotgun));
            Assert.AreEqual(SoundId.CasingBrass, Acoustics.CasingSound(WeaponId.Rifle));
        }
    }
}
