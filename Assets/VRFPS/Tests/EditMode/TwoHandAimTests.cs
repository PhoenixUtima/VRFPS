using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class TwoHandAimTests
    {
        [Test]
        public void TwoHandAim_PointsAtBarrelHand()
        {
            var rot = TwoHandAim.Compute(Vector3.zero, Quaternion.identity, new Vector3(0f, 0f, 0.4f));
            var f = rot * Vector3.forward;
            Assert.AreEqual(0f, f.x, 1e-4f);
            Assert.AreEqual(0f, f.y, 1e-4f);
            Assert.AreEqual(1f, f.z, 1e-4f);
        }

        [Test]
        public void TwoHandAim_KeepsGripRoll()
        {
            var grip = Quaternion.Euler(0f, 0f, 30f);
            var rot = TwoHandAim.Compute(Vector3.zero, grip, new Vector3(0f, 0f, 0.4f));
            Assert.Less(Vector3.Angle(rot * Vector3.up, grip * Vector3.up), 0.01f);
        }

        [Test]
        public void TwoHandAim_HandsTooClose_ReturnsGripRot()
        {
            var grip = Quaternion.Euler(10f, 20f, 0f);
            var rot = TwoHandAim.Compute(Vector3.zero, grip, new Vector3(0f, 0f, 0.03f));
            Assert.Less(Quaternion.Angle(rot, grip), 0.01f);
        }
            /// <summary>Haut de la main presque dans l'axe du canon : un petit geste ne doit pas faire tourner l'arme.</summary>
        [Test]
        public void TwoHandAim_UpAlongBarrel_IsStable()
        {
            var grip = Quaternion.LookRotation(Vector3.up, Vector3.forward); // haut de la main = axe du canon
            var a = TwoHandAim.Compute(Vector3.zero, grip, new Vector3(0.003f, 0f, 0.4f));
            var b = TwoHandAim.Compute(Vector3.zero, grip, new Vector3(-0.003f, 0f, 0.4f));
            var c = TwoHandAim.Compute(Vector3.zero, grip, new Vector3(0f, 0.003f, 0.4f));
            Assert.Less(Vector3.Angle(a * Vector3.up, b * Vector3.up), 5f);
            Assert.Less(Vector3.Angle(a * Vector3.up, c * Vector3.up), 5f);
        }

        // ---------- Soutien en un point quelconque de l'arme (prise libre) ----------

        [Test]
        public void WeaponRotation_PutsSupportPointOnTheLineToTheSupportHand()
        {
            var gripLocal = Vector3.zero;
            var pointLocal = new Vector3(0f, -0.06f, 0.12f); // chargeur, devant et sous la poignée
            var gripRot = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            var support = new Vector3(0.1f, 1.25f, 0.5f);
            var grip = new Vector3(0f, 1.3f, 0.3f);
            var rot = TwoHandAim.WeaponRotation(grip, gripRot, support, gripLocal, pointLocal);
            var worldDir = (rot * (pointLocal - gripLocal)).normalized;
            Assert.Less(Vector3.Angle(worldDir, support - grip), 0.05f);
        }

        [Test]
        public void WeaponRotation_BarrelPoint_SameAsBefore()
        {
            var gripLocal = Vector3.zero;
            var barrelLocal = new Vector3(0f, 0.05f, 0.3f);
            var gripRot = Quaternion.Euler(10f, 20f, 5f);
            var grip = new Vector3(0f, 1.3f, 0f);
            var support = new Vector3(0.05f, 1.36f, 0.35f);
            var expected = TwoHandAim.Compute(grip, gripRot, support)
                           * Quaternion.Inverse(Quaternion.LookRotation(barrelLocal - gripLocal, Vector3.up));
            var rot = TwoHandAim.WeaponRotation(grip, gripRot, support, gripLocal, barrelLocal);
            Assert.Less(Quaternion.Angle(expected, rot), 0.01f);
        }

        [Test]
        public void WeaponRotation_VerticalSupportPoint_StaysFinite()
        {
            var rot = TwoHandAim.WeaponRotation(Vector3.zero, Quaternion.identity, new Vector3(0f, 0.3f, 0.1f),
                Vector3.zero, new Vector3(0f, 0.2f, 0f));
            Assert.IsTrue(float.IsFinite(rot.x) && float.IsFinite(rot.w));
            Assert.AreEqual(1f, new Vector4(rot.x, rot.y, rot.z, rot.w).magnitude, 1e-3f);
        }

        [Test]
        public void WeaponRotation_HandsTooClose_KeepsGripRot()
        {
            var gripRot = Quaternion.Euler(10f, 20f, 0f);
            var rot = TwoHandAim.WeaponRotation(Vector3.zero, gripRot, new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(0f, 0f, 0.3f));
            Assert.Less(Quaternion.Angle(rot, gripRot), 0.01f);
        }

        [TestCase(0.03f, false)]
        [TestCase(0.049f, false)]
        [TestCase(0.06f, true)]
        [TestCase(0.40f, true)]
        public void CanAim_NeedsSpacingFromGrip_InWeaponFrame(float dist, bool expected)
        {
            var gripLocal = new Vector3(0f, 0.01f, -0.02f);
            Assert.AreEqual(expected, TwoHandAim.CanAim(gripLocal, gripLocal + new Vector3(0.6f, 0f, -0.8f) * dist));
        }
    }
}
