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
    }
}
