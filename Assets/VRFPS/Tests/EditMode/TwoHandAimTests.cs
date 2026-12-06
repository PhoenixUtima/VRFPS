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
    }
}
