using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class GripModelTests
    {
        static GripModel HeldRight()
        {
            var g = new GripModel();
            g.ForceGrip(HandSide.Right);
            return g;
        }

        [Test]
        public void ForceGrip_SetsFiringHand()
        {
            var g = HeldRight();
            Assert.IsTrue(g.IsHeld);
            Assert.AreEqual(HandSide.Right, g.FiringHand);
            Assert.IsNull(g.BarrelHand);
            Assert.IsFalse(g.TwoHanded);
        }

        [Test]
        public void NotHeld_GrabDoesNothing()
        {
            var g = new GripModel();
            Assert.AreEqual(GrabResult.None, g.TryGrab(HandSide.Left, 0f, 0f));
            Assert.IsFalse(g.IsHeld);
        }

        [TestCase(0f)]
        [TestCase(0.02f)]
        public void SecondHand_OnBarrel_TakesBarrel(float dist)
        {
            var g = HeldRight();
            Assert.AreEqual(GrabResult.TookBarrel, g.TryGrab(HandSide.Left, 0.30f, dist));
            Assert.AreEqual(HandSide.Left, g.BarrelHand);
            Assert.IsTrue(g.TwoHanded);
        }

        [Test]
        public void SecondHand_NotTouching_Nothing()
        {
            var g = HeldRight();
            Assert.AreEqual(GrabResult.None, g.TryGrab(HandSide.Left, 0.30f, 0.05f));
            Assert.IsFalse(g.TwoHanded);
        }

        [Test]
        public void FullHandSwap_Sequence()
        {
            var g = HeldRight();
            Assert.AreEqual(GrabResult.TookBarrel, g.TryGrab(HandSide.Left, 0.30f, 0.0f));
            Assert.AreEqual(ReleaseResult.ReleasedBarrel, g.Release(HandSide.Left));
            Assert.AreEqual(GrabResult.HandoffGrip, g.TryGrab(HandSide.Left, 0.0f, 0.25f));
            Assert.AreEqual(HandSide.Left, g.GripHand);
            Assert.AreEqual(ReleaseResult.None, g.Release(HandSide.Right));
            Assert.AreEqual(GrabResult.TookBarrel, g.TryGrab(HandSide.Right, 0.30f, 0.01f));
            Assert.AreEqual(HandSide.Left, g.FiringHand);
            Assert.AreEqual(HandSide.Right, g.AmmoHoloHand);
        }

        [Test]
        public void ReleaseGrip_WithBarrelHeld_KeepsWeapon_NoFiringHand()
        {
            var g = HeldRight();
            g.TryGrab(HandSide.Left, 0.30f, 0.0f);
            Assert.AreEqual(ReleaseResult.ReleasedGrip, g.Release(HandSide.Right));
            Assert.IsTrue(g.IsHeld);
            Assert.IsNull(g.FiringHand);
            Assert.AreEqual(HandSide.Left, g.BarrelHand);
        }

        [Test]
        public void ReleaseLastHand_ReturnsToInventory()
        {
            var g = HeldRight();
            Assert.AreEqual(ReleaseResult.ReturnedToInventory, g.Release(HandSide.Right));
            Assert.IsFalse(g.IsHeld);
        }

        [Test]
        public void BothHandsSameFrame_NeverShareAPart()
        {
            var g = new GripModel();
            g.Clear();
            g.ForceGrip(HandSide.Right);
            g.TryGrab(HandSide.Left, 0.01f, 0.01f);
            g.TryGrab(HandSide.Right, 0.01f, 0.01f);
            Assert.IsNotNull(g.GripHand);
            Assert.AreNotEqual(g.GripHand, g.BarrelHand);
        }

        [Test]
        public void TrackingLost_OnGripHand_ActsAsRelease()
        {
            var g = HeldRight();
            g.TryGrab(HandSide.Left, 0.30f, 0.0f);
            Assert.AreEqual(ReleaseResult.ReleasedGrip, g.TrackingLost(HandSide.Right));
            Assert.IsNull(g.GripHand);
        }

        [Test]
        public void ForceBarrel_HeldByBarrelOnly()
        {
            var g = new GripModel();
            g.ForceGrip(HandSide.Right);
            g.ForceBarrel(HandSide.Left);
            Assert.AreEqual(HandSide.Left, g.BarrelHand);
            Assert.IsNull(g.GripHand);
            Assert.AreEqual(ReleaseResult.ReturnedToInventory, g.Release(HandSide.Left));
        }
    }
}
