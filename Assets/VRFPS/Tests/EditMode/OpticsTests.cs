using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class OpticsTests
    {
        // Lentille à l'origine, axe vers +Z : l'œil se place derrière, en -Z.
        static readonly Vector3 Lens = Vector3.zero, Fwd = Vector3.forward;

        static float Scope(Vector3 eye, Vector3 look) => EyeBox.Alignment(eye, look, Lens, Fwd, EyeBoxParams.Scope);

        [Test]
        public void Centered_AtRelief_IsOne()
        {
            Assert.GreaterOrEqual(Scope(new Vector3(0, 0, -0.08f), Fwd), 0.999f);
        }

        [Test]
        public void LateralAtRadius_IsZero()
        {
            Assert.AreEqual(0f, Scope(new Vector3(0.015f, 0, -0.08f), Fwd), 1e-5f);
        }

        [Test]
        public void EyeInFrontOfLens_IsZero()
        {
            Assert.AreEqual(0f, Scope(new Vector3(0, 0, 0.05f), Fwd), 1e-5f);
        }

        [Test]
        public void HalfRadius_IsBetween()
        {
            float a = Scope(new Vector3(0.0075f, 0, -0.08f), Fwd);
            Assert.Greater(a, 0f);
            Assert.Less(a, 1f);
        }

        [Test]
        public void TooFarFromLens_IsZero()
        {
            Assert.AreEqual(0f, Scope(new Vector3(0, 0, -0.13f), Fwd), 1e-5f);
        }

        [Test]
        public void LookingAway_IsZero()
        {
            var look = Quaternion.Euler(0, 20f, 0) * Fwd;
            Assert.AreEqual(0f, Scope(new Vector3(0, 0, -0.08f), look), 1e-5f);
        }

        [Test]
        public void ReflexIsForgiving()
        {
            var eye = new Vector3(0.01f, 0, -0.3f);
            Assert.GreaterOrEqual(EyeBox.Alignment(eye, Fwd, Lens, Fwd, EyeBoxParams.Reflex), EyeBox.HudThreshold);
            Assert.AreEqual(0f, EyeBox.Alignment(eye, Fwd, Lens, Fwd, EyeBoxParams.Scope), 1e-5f);
        }

        [Test]
        public void ParamsForOptic()
        {
            Assert.AreEqual(EyeBoxParams.Scope.Radius, EyeBoxParams.For(Optic.Scope8x).Radius);
            Assert.AreEqual(EyeBoxParams.Reflex.Radius, EyeBoxParams.For(Optic.Holo).Radius);
        }

        [Test]
        public void LateralOffset_InLensSpace()
        {
            var rot = Quaternion.Euler(0, 90f, 0); // axe vers +X, droite locale = -Z monde
            var off = EyeBox.LateralOffset(new Vector3(-0.08f, 0.01f, -0.005f), Lens, rot);
            Assert.AreEqual(0.005f, off.x, 1e-5f);
            Assert.AreEqual(0.01f, off.y, 1e-5f);
        }

        [Test]
        public void ScopeFov_4x()
        {
            Assert.AreEqual(7.15f, ScopeOptics.CameraFovDeg(0.02f, 0.08f, 4f), 0.01f);
        }

        [Test]
        public void ScopeFov_8x_HalfOf4x_Approx()
        {
            float f4 = ScopeOptics.CameraFovDeg(0.02f, 0.08f, 4f);
            float f8 = ScopeOptics.CameraFovDeg(0.02f, 0.08f, 8f);
            Assert.AreEqual(f4 / 2f, f8, 0.01f);
        }

        [Test]
        public void FixedFov_DoesNotDependOnEyeDistance_AndZooms()
        {
            float f8 = ScopeOptics.FixedFovDeg(0.018f, 8f);
            Assert.AreEqual(ScopeOptics.CameraFovDeg(0.018f, ScopeOptics.NominalEyeRelief, 8f), f8, 1e-4f);
            Assert.Less(f8, ScopeOptics.FixedFovDeg(0.018f, 4f));
        }

        [Test]
        public void ReversedFov_IsWide_Dezoom()
        {
            float r4 = ScopeOptics.ReversedFovDeg(0.017f, 4f);
            float r8 = ScopeOptics.ReversedFovDeg(0.018f, 8f);
            Assert.Greater(r4, 2f * ScopeOptics.FixedFovDeg(0.017f, 1f), "bien plus large que la lentille vue à l'œil nu");
            Assert.Greater(r8, r4, "le ×8 à l'envers dézoome davantage");
            Assert.LessOrEqual(r8, ScopeOptics.MaxReversedFov);
        }

        [Test]
        public void Magnification()
        {
            Assert.AreEqual(4f, ScopeOptics.Magnification(Optic.Scope4x));
            Assert.AreEqual(8f, ScopeOptics.Magnification(Optic.Scope8x));
            Assert.AreEqual(1f, ScopeOptics.Magnification(Optic.RedDot));
        }
    }
}
