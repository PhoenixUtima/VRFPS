using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>Étape 13 : lunettes vision nocturne ×4 et thermique ×3 (partie pure).</summary>
    public class NightVisionTests
    {
        [Test]
        public void NewOptics_AreAppended_ExistingValuesUnchanged()
        {
            Assert.AreEqual(3, (int)Optic.Scope4x);
            Assert.AreEqual(4, (int)Optic.Scope8x);
            Assert.AreEqual(5, (int)Optic.NightVision);
            Assert.AreEqual(6, (int)Optic.Thermal);
        }

        [Test]
        public void Magnification_NightVision4_Thermal3()
        {
            Assert.AreEqual(4f, ScopeOptics.Magnification(Optic.NightVision));
            Assert.AreEqual(3f, ScopeOptics.Magnification(Optic.Thermal));
        }

        [TestCase(Optic.Scope4x, true)]
        [TestCase(Optic.Scope8x, true)]
        [TestCase(Optic.NightVision, true)]
        [TestCase(Optic.Thermal, true)]
        [TestCase(Optic.RedDot, false)]
        [TestCase(Optic.Holo, false)]
        [TestCase(Optic.None, false)]
        public void IsScope(Optic o, bool expected)
        {
            Assert.AreEqual(expected, ScopeOptics.IsScope(o));
            Assert.AreEqual(expected ? EyeBoxParams.Scope.Radius : EyeBoxParams.Reflex.Radius, EyeBoxParams.For(o).Radius);
        }

        [Test]
        public void Only_NightVision_UsesAnHdrTexture()
        {
            Assert.IsTrue(ScopeOptics.IsHdr(Optic.NightVision));
            Assert.IsFalse(ScopeOptics.IsHdr(Optic.Thermal));
            Assert.IsFalse(ScopeOptics.IsHdr(Optic.Scope4x));
            Assert.AreEqual(768, ScopeCamera.TextureSize(Optic.NightVision));
            Assert.AreEqual(768, ScopeCamera.TextureSize(Optic.Thermal));
            Assert.AreEqual(1024, ScopeCamera.TextureSize(Optic.Scope8x));
        }

        [Test]
        public void LensMode_PerOptic()
        {
            Assert.AreEqual(0, ScopeOptics.LensMode(Optic.Scope4x));
            Assert.AreEqual(1, ScopeOptics.LensMode(Optic.NightVision));
            Assert.AreEqual(2, ScopeOptics.LensMode(Optic.Thermal));
        }

        [Test]
        public void NewOptics_FitEveryWeapon_AndStartInTheInventory()
        {
            foreach (var spec in WeaponCatalog.All)
            {
                Assert.IsTrue(WeaponCatalog.IsCompatible(spec.Id, Optic.NightVision), spec.DisplayName);
                Assert.IsTrue(WeaponCatalog.IsCompatible(spec.Id, Optic.Thermal), spec.DisplayName);
            }
            var inv = new OpticInventory();
            Assert.IsTrue(inv.Contains(Optic.NightVision));
            Assert.IsTrue(inv.Contains(Optic.Thermal));
        }

        [Test]
        public void Names_InHudAndWheel()
        {
            Assert.AreEqual("Vision nocturne ×4", HudText.Optic(Optic.NightVision));
            Assert.AreEqual("Thermique ×3", HudText.Optic(Optic.Thermal));
            Assert.AreEqual("Vision nocturne", OpticWheel.Name(Optic.NightVision));
            Assert.AreEqual("Thermique", OpticWheel.Name(Optic.Thermal));
            Assert.GreaterOrEqual(OpticWheel.IndexOf(Optic.NightVision), 0);
            Assert.GreaterOrEqual(OpticWheel.IndexOf(Optic.Thermal), 0);
        }

        [Test]
        public void Heat_ShotWarms_ThenCools_Bounded()
        {
            float h = 0f;
            h = HeatModel.AfterShot(h);
            Assert.AreEqual(HeatModel.PerShot, h, 1e-6f);
            for (int i = 0; i < 100; i++) h = HeatModel.AfterShot(h);
            Assert.AreEqual(1f, h, 1e-6f);
            float later = HeatModel.Cool(h, HeatModel.CoolTau);
            Assert.AreEqual(Mathf.Exp(-1f), later, 1e-4f);
            Assert.Less(HeatModel.Cool(h, 60f), 0.01f);
            Assert.AreEqual(h, HeatModel.Cool(h, 0f), 1e-6f);
        }

        [Test]
        public void Palette_OnlyForNightVisionAndThermal()
        {
            Assert.IsTrue(SightReticles.HasPalette(Optic.NightVision));
            Assert.IsTrue(SightReticles.HasPalette(Optic.Thermal));
            Assert.IsFalse(SightReticles.HasPalette(Optic.RedDot));
            Assert.IsFalse(SightReticles.HasPalette(Optic.Scope4x));
            Assert.IsTrue(SightReticles.IsTunable(Optic.Thermal));
            Assert.IsTrue(SightReticles.IsTunable(Optic.Holo));
            Assert.IsFalse(SightReticles.IsTunable(Optic.Scope8x));
        }

        [Test]
        public void Book_PaletteCycles_PerOptic()
        {
            var book = new SightSettingsBook();
            Assert.AreEqual(LensPalette.Normal, book.GetPalette(Optic.Thermal));
            Assert.IsTrue(book.NextPalette(Optic.Thermal));
            Assert.AreEqual(LensPalette.Alternate, book.GetPalette(Optic.Thermal));
            Assert.AreEqual(LensPalette.Normal, book.GetPalette(Optic.NightVision), "propre à chaque lunette");
            Assert.IsTrue(book.NextPalette(Optic.Thermal));
            Assert.AreEqual(LensPalette.Normal, book.GetPalette(Optic.Thermal));
            Assert.IsFalse(book.NextPalette(Optic.RedDot));
            Assert.IsFalse(book.NextPalette(Optic.Scope4x));
        }

        [Test]
        public void Net_CarriesPalettes()
        {
            var book = new SightSettingsBook();
            book.NextPalette(Optic.NightVision);
            book.NextReticle(Optic.RedDot);
            var net = SightSettingsNet.From(book);
            Assert.AreEqual(LensPalette.Alternate, net.Palette(Optic.NightVision));
            Assert.AreEqual(LensPalette.Normal, net.Palette(Optic.Thermal));
            Assert.AreEqual(Reticle.DotCircle, net.Get(Optic.RedDot).Reticle);
            Assert.AreEqual(LensPalette.Normal, net.Palette(Optic.Holo));
            Assert.AreNotEqual(SightSettingsNet.Default, net);
        }

        [Test]
        public void Heat_Constants()
        {
            Assert.AreEqual(1f, HeatModel.Player);
            Assert.Greater(HeatModel.Target, HeatModel.AmbientMax);
            Assert.Less(HeatModel.Target, HeatModel.Player);
        }
    }
}
