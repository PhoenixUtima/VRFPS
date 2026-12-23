using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class HurtSideTests
    {
        static Pose Head(float pitch, float yaw) => new Pose(new Vector3(3f, 1.7f, -2f), Quaternion.Euler(pitch, yaw, 0f));

        [TestCase(0f, 0f, 1f)]
        [TestCase(90f, 1f, 0f)]
        [TestCase(-90f, -1f, 0f)]
        [TestCase(180f, 0f, -1f)]
        public void Angle_SaysWhereTheShotCameFrom(float expected, float x, float z)
        {
            foreach (float height in new[] { -10f, 0f, 30f })
                Assert.AreEqual(0f, Mathf.DeltaAngle(expected, HurtSide.Angle(Head(0f, 0f), new Vector3(3f + x * 40f, height, -2f + z * 40f))), 0.01f);
        }

        [Test]
        public void Turning_TowardsTheShooter_BringsItAhead()
        {
            var from = new Vector3(43f, 0f, -2f);
            Assert.AreEqual(90f, HurtSide.Angle(Head(0f, 0f), from), 0.01f);
            Assert.AreEqual(0f, HurtSide.Angle(Head(0f, 90f), from), 0.01f);
        }

        [Test]
        public void HeadStraightDownOrUp_KeepsTheSameSide([Values(-90f, -89f, 60f, 89f, 90f)] float pitch) =>
            Assert.AreEqual(90f, HurtSide.Angle(Head(pitch, 0f), new Vector3(43f, 0f, -2f)), 0.5f);

        [Test]
        public void Place_FrontIsUp_BackIsDown_RightIsRight()
        {
            Assert.AreEqual(20f, HurtSide.Place(0f, 30f, 20f).y, 0.01f);
            Assert.AreEqual(-20f, HurtSide.Place(180f, 30f, 20f).y, 0.01f);
            Assert.AreEqual(30f, HurtSide.Place(90f, 30f, 20f).x, 0.01f);
            Assert.AreEqual(-30f, HurtSide.Place(-90f, 30f, 20f).x, 0.01f);
        }
    }
}
