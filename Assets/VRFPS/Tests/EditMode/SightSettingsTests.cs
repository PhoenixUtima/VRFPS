using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Réticules et couleurs des viseurs point rouge / holo, appui court / long sur le bouton.</summary>
    public class SightSettingsTests
    {
        [Test]
        public void Reticles_PerOptic_AsValidated()
        {
            CollectionAssert.AreEqual(new[] { Reticle.Dot, Reticle.DotCircle, Reticle.Chevron }, SightReticles.For(Optic.RedDot).ToArray());
            CollectionAssert.AreEqual(new[] { Reticle.CircleDot, Reticle.CircleCross, Reticle.Triangle, Reticle.Horseshoe },
                SightReticles.For(Optic.Holo).ToArray());
            Assert.IsEmpty(SightReticles.For(Optic.Scope4x));
            Assert.IsEmpty(SightReticles.For(Optic.None));
            Assert.IsTrue(SightReticles.IsAdjustable(Optic.Holo));
            Assert.IsFalse(SightReticles.IsAdjustable(Optic.Scope8x));
        }

        [Test]
        public void Defaults_MatchTodaysLook()
        {
            Assert.AreEqual(new SightSettings(Reticle.Dot, ReticleColor.Red), SightReticles.Default(Optic.RedDot));
            Assert.AreEqual(new SightSettings(Reticle.CircleDot, ReticleColor.Red), SightReticles.Default(Optic.Holo));
        }

        [Test]
        public void NextReticle_Cycles_WithinTheOpticsList()
        {
            var r = Reticle.Dot;
            r = SightReticles.Next(Optic.RedDot, r); Assert.AreEqual(Reticle.DotCircle, r);
            r = SightReticles.Next(Optic.RedDot, r); Assert.AreEqual(Reticle.Chevron, r);
            r = SightReticles.Next(Optic.RedDot, r); Assert.AreEqual(Reticle.Dot, r);
            Assert.AreEqual(Reticle.CircleCross, SightReticles.Next(Optic.Holo, Reticle.CircleDot));
            Assert.AreEqual(Reticle.CircleDot, SightReticles.Next(Optic.Holo, Reticle.Horseshoe));
            Assert.AreEqual(Reticle.CircleDot, SightReticles.Next(Optic.Holo, Reticle.Chevron), "réticule étranger → premier de la liste");
        }

        [Test]
        public void NextColor_RedGreen()
        {
            Assert.AreEqual(ReticleColor.Green, SightReticles.NextColor(ReticleColor.Red));
            Assert.AreEqual(ReticleColor.Red, SightReticles.NextColor(ReticleColor.Green));
        }

        [Test]
        public void Colors_AsSpecified()
        {
            Assert.AreEqual(new Color(1f, 0.12f, 0.06f, 1f), SightReticles.ToColor(ReticleColor.Red));
            Assert.AreEqual(new Color(0.2f, 1f, 0.25f, 1f), SightReticles.ToColor(ReticleColor.Green));
        }

        [Test]
        public void RingRadius_OnlyForReticlesWithACircle()
        {
            Assert.AreEqual(0f, SightReticles.RingRadiusDeg(Reticle.Dot));
            Assert.AreEqual(0f, SightReticles.RingRadiusDeg(Reticle.Chevron));
            Assert.Greater(SightReticles.RingRadiusDeg(Reticle.DotCircle), 0.3f);
            Assert.AreEqual(1.08f, SightReticles.RingRadiusDeg(Reticle.CircleDot), 1e-6f, "cercle du holo actuel");
            foreach (var r in new[] { Reticle.CircleCross, Reticle.Horseshoe })
                Assert.Greater(SightReticles.RingRadiusDeg(r), 0.3f, r.ToString());
        }

        [Test]
        public void ShaderIndex_StableValues()
        {
            // Valeurs lues par ReflexSight.shader (_ReticleType) : ne pas renuméroter.
            Assert.AreEqual(0, (int)Reticle.Dot);
            Assert.AreEqual(1, (int)Reticle.DotCircle);
            Assert.AreEqual(2, (int)Reticle.Chevron);
            Assert.AreEqual(3, (int)Reticle.CircleDot);
            Assert.AreEqual(4, (int)Reticle.CircleCross);
            Assert.AreEqual(5, (int)Reticle.Triangle);
            Assert.AreEqual(6, (int)Reticle.Horseshoe);
        }

        [Test]
        public void Book_PerOptic_DefaultsThenOwnSettings()
        {
            var book = new SightSettingsBook();
            Assert.AreEqual(SightReticles.Default(Optic.Holo), book.Get(Optic.Holo));
            book.NextReticle(Optic.RedDot);
            book.NextColor(Optic.RedDot);
            Assert.AreEqual(new SightSettings(Reticle.DotCircle, ReticleColor.Green), book.Get(Optic.RedDot));
            Assert.AreEqual(SightReticles.Default(Optic.Holo), book.Get(Optic.Holo), "chaque viseur garde ses réglages");
            Assert.IsFalse(book.NextReticle(Optic.Scope4x), "une lunette ne se règle pas");
            Assert.IsFalse(book.NextColor(Optic.None));
        }

        [Test]
        public void Book_Set_IgnoresForeignReticle()
        {
            var book = new SightSettingsBook();
            book.Set(Optic.RedDot, new SightSettings(Reticle.Triangle, ReticleColor.Green));
            Assert.AreEqual(new SightSettings(Reticle.Dot, ReticleColor.Green), book.Get(Optic.RedDot));
        }

        // ---------- Appui court / long ----------

        [Test]
        public void Press_ShortOnRelease()
        {
            var p = new PressTimer();
            p.Down(10f);
            Assert.IsFalse(p.Tick(10.3f));
            Assert.AreEqual(PressKind.Short, p.Up(10.3f));
            Assert.IsFalse(p.IsDown);
        }

        [Test]
        public void Press_LongFiresOnceWhileHeld_NoShortAfter()
        {
            var p = new PressTimer();
            p.Down(10f);
            Assert.IsFalse(p.Tick(10f + PressTimer.LongSeconds - 0.01f));
            Assert.IsTrue(p.Tick(10f + PressTimer.LongSeconds), "long dès le seuil, sans attendre le relâchement");
            Assert.IsFalse(p.Tick(12f), "une seule fois");
            Assert.AreEqual(PressKind.None, p.Up(12.5f));
        }

        [Test]
        public void Press_LongReachedWithoutTick_ReportedOnRelease()
        {
            var p = new PressTimer();
            p.Down(0f);
            Assert.AreEqual(PressKind.Long, p.Up(PressTimer.LongSeconds + 0.1f));
        }

        [Test]
        public void Press_UpWithoutDown_Nothing()
        {
            var p = new PressTimer();
            Assert.AreEqual(PressKind.None, p.Up(1f));
            Assert.IsFalse(p.Tick(5f));
        }

        [Test]
        public void Press_Cancel_ForgetsThePress()
        {
            var p = new PressTimer();
            p.Down(0f);
            p.Cancel();
            Assert.IsFalse(p.Tick(5f));
            Assert.AreEqual(PressKind.None, p.Up(5f));
        }
    }
}
