using NUnit.Framework;
using UnityEngine;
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

        // ---------- Prise libre (n'importe où sur l'arme) ----------

        const float Far = 0.30f;
        static readonly Pose SomeAnchor = new Pose(new Vector3(0.01f, -0.02f, -0.25f), Quaternion.Euler(5f, 10f, 0f));

        static void AssertPose(Pose expected, Pose? actual, string msg = null)
        {
            Assert.IsTrue(actual.HasValue, msg ?? "ancre attendue");
            Assert.Less(Vector3.Distance(expected.position, actual.Value.position), 1e-5f, msg);
            Assert.Less(Quaternion.Angle(expected.rotation, actual.Value.rotation), 0.01f, msg);
        }

        [TestCase(0f)]
        [TestCase(0.02f)]
        public void SecondHand_ElsewhereOnBody_TakesFreeHold_WithAnchor(float bodyDist)
        {
            var g = HeldRight();
            Assert.AreEqual(GrabResult.TookFree, g.TryGrab(HandSide.Left, Far, Far, bodyDist, SomeAnchor));
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            Assert.AreEqual(HandSide.Left, g.SupportHand);
            Assert.IsNull(g.BarrelHand);
            Assert.AreEqual(GripPart.Free, g.PartOf(HandSide.Left));
            Assert.AreEqual(HandSide.Right, g.FiringHand, "le tir reste à la poignée");
            AssertPose(SomeAnchor, g.Anchor);
        }

        [Test]
        public void SecondHand_NotTouchingBody_Nothing()
        {
            var g = HeldRight();
            Assert.AreEqual(GrabResult.None, g.TryGrab(HandSide.Left, Far, Far, 0.05f, SomeAnchor));
            Assert.IsNull(g.SupportHand);
            Assert.IsNull(g.Anchor);
        }

        [Test]
        public void GripAndBarrelZones_WinOverBody()
        {
            var g = new GripModel();
            g.ForceFree(HandSide.Right, SomeAnchor);
            Assert.AreEqual(GrabResult.TookGrip, g.TryGrab(HandSide.Left, 0.01f, Far, 0f, Pose.identity));
            var h = HeldRight();
            Assert.AreEqual(GrabResult.TookBarrel, h.TryGrab(HandSide.Left, Far, 0.01f, 0f, Pose.identity));
            Assert.IsNull(h.Anchor, "le canon tenu avec la poignée n'a pas d'ancre");
        }

        [Test]
        public void ForceFree_HeldOnlyThere_CannotFire()
        {
            var g = new GripModel();
            g.ForceFree(HandSide.Left, SomeAnchor);
            Assert.IsTrue(g.IsHeld);
            Assert.IsNull(g.FiringHand);
            Assert.IsNull(g.GripHand);
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            AssertPose(SomeAnchor, g.Anchor);
            Assert.AreEqual(ReleaseResult.ReturnedToInventory, g.Release(HandSide.Left));
            Assert.IsFalse(g.IsHeld);
            Assert.IsNull(g.Anchor);
        }

        [Test]
        public void FreeHold_OtherHandTakesGrip_FreeHandBecomesSupport_KeepsAnchor()
        {
            var g = new GripModel();
            g.ForceFree(HandSide.Left, SomeAnchor);
            Assert.AreEqual(GrabResult.TookGrip, g.TryGrab(HandSide.Right, 0f, Far, 0f, Pose.identity));
            Assert.AreEqual(HandSide.Right, g.GripHand);
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            AssertPose(SomeAnchor, g.Anchor, "le point d'ancrage reste celui de la prise");
        }

        [Test]
        public void FreeHold_OtherHandTakesBarrel_BothHold_KeepsAnchor()
        {
            // Choix utilisateur 2026-12-09 : arme tenue par la crosse, rien n'empêche de prendre le canon de l'autre main.
            var g = new GripModel();
            g.ForceFree(HandSide.Left, SomeAnchor);
            Assert.AreEqual(GrabResult.TookBarrel, g.TryGrab(HandSide.Right, Far, 0f, 0f, Pose.identity));
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            Assert.AreEqual(HandSide.Right, g.BarrelHand);
            Assert.IsNull(g.GripHand, "personne sur la poignée : on ne tire pas");
            Assert.AreEqual(HandSide.Left, g.SupportHand, "la main de la crosse porte l'arme");
            Assert.AreEqual(GripPart.Free, g.PartOf(HandSide.Left));
            Assert.AreEqual(GripPart.Barrel, g.PartOf(HandSide.Right));
            AssertPose(SomeAnchor, g.Anchor, "le point d'ancrage reste celui de la crosse");
        }

        [Test]
        public void FreeHold_OtherHandElsewhereOnBody_Nothing()
        {
            var g = new GripModel();
            g.ForceFree(HandSide.Left, SomeAnchor);
            Assert.AreEqual(GrabResult.None, g.TryGrab(HandSide.Right, Far, Far, 0f, Pose.identity));
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            Assert.IsNull(g.BarrelHand);
        }

        [Test]
        public void BarrelHold_OtherHandOnBody_BothHold_AnchorOfThatHand()
        {
            var g = new GripModel();
            g.ForceBarrel(HandSide.Left);
            Assert.AreEqual(GrabResult.TookFree, g.TryGrab(HandSide.Right, Far, Far, 0f, SomeAnchor));
            Assert.AreEqual(HandSide.Left, g.BarrelHand);
            Assert.AreEqual(HandSide.Right, g.FreeHand);
            AssertPose(SomeAnchor, g.Anchor);
        }

        [Test]
        public void FreeAndBarrel_ReleaseEither_OtherKeepsWeapon()
        {
            var g = new GripModel();
            g.ForceFree(HandSide.Left, SomeAnchor);
            g.TryGrab(HandSide.Right, Far, 0f, 0f, Pose.identity);
            Assert.AreEqual(ReleaseResult.ReleasedFree, g.Release(HandSide.Left));
            Assert.IsTrue(g.IsHeld);
            Assert.AreEqual(HandSide.Right, g.BarrelHand);
            Assert.AreEqual(HandSide.Right, g.SupportHand);
            Assert.IsNull(g.FreeHand);
            Assert.AreEqual(GrabResult.TookGrip, g.TryGrab(HandSide.Left, 0f, Far), "la main revient sur la poignée");

            g.ForceFree(HandSide.Left, SomeAnchor);
            g.TryGrab(HandSide.Right, Far, 0f, 0f, Pose.identity);
            Assert.AreEqual(ReleaseResult.ReleasedBarrel, g.Release(HandSide.Right));
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            Assert.IsNull(g.BarrelHand);
            AssertPose(SomeAnchor, g.Anchor);
            Assert.AreEqual(ReleaseResult.ReturnedToInventory, g.Release(HandSide.Left));
        }

        [Test]
        public void Set_FromNetwork_RestoresFreeAndBarrelTogether()
        {
            var g = new GripModel();
            g.Set(null, HandSide.Right, HandSide.Left, SomeAnchor);
            Assert.AreEqual(HandSide.Right, g.BarrelHand);
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            AssertPose(SomeAnchor, g.Anchor);
        }

        [Test]
        public void GripReleased_FreeHandKeepsWeapon_ThenTakesNewAnchor()
        {
            var g = HeldRight();
            g.TryGrab(HandSide.Left, Far, Far, 0f, SomeAnchor);
            Assert.AreEqual(ReleaseResult.ReleasedGrip, g.Release(HandSide.Right));
            Assert.IsTrue(g.IsHeld);
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            var now = new Pose(new Vector3(0.1f, 0.2f, 0.3f), Quaternion.Euler(0f, 45f, 0f));
            g.SetAnchor(now);
            AssertPose(now, g.Anchor);
        }

        [Test]
        public void GripReleased_BarrelHandCarriesWithAnchor_UntilGripRetaken()
        {
            var g = HeldRight();
            g.TryGrab(HandSide.Left, Far, 0f);
            Assert.AreEqual(ReleaseResult.ReleasedGrip, g.Release(HandSide.Right));
            g.SetAnchor(SomeAnchor);
            Assert.AreEqual(HandSide.Left, g.BarrelHand);
            AssertPose(SomeAnchor, g.Anchor);
            Assert.AreEqual(GrabResult.TookGrip, g.TryGrab(HandSide.Right, 0f, Far));
            Assert.IsNull(g.Anchor, "canon + poignée : l'arme suit les deux mains, plus d'ancre");
        }

        [Test]
        public void SetAnchor_WithoutSupportHand_Ignored()
        {
            var g = HeldRight();
            g.SetAnchor(SomeAnchor);
            Assert.IsNull(g.Anchor);
        }

        [Test]
        public void ReleaseFreeHand_WithGripHeld_KeepsWeapon_ClearsAnchor()
        {
            var g = HeldRight();
            g.TryGrab(HandSide.Left, Far, Far, 0f, SomeAnchor);
            Assert.AreEqual(ReleaseResult.ReleasedFree, g.Release(HandSide.Left));
            Assert.IsNull(g.FreeHand);
            Assert.IsNull(g.Anchor);
            Assert.AreEqual(HandSide.Right, g.GripHand);
            Assert.AreEqual(ReleaseResult.None, g.TrackingLost(HandSide.Left), "déjà lâchée");
        }

        [Test]
        public void HandOnAPart_CannotGrabAgain()
        {
            var g = HeldRight();
            g.TryGrab(HandSide.Left, Far, Far, 0f, SomeAnchor);
            Assert.AreEqual(GrabResult.None, g.TryGrab(HandSide.Left, 0f, 0f, 0f, Pose.identity));
            Assert.AreEqual(HandSide.Left, g.FreeHand);
        }

        [Test]
        public void Set_FromNetwork_RestoresFreeHandAndAnchor()
        {
            var g = new GripModel();
            g.Set(HandSide.Right, null, HandSide.Left, SomeAnchor);
            Assert.AreEqual(HandSide.Right, g.GripHand);
            Assert.AreEqual(HandSide.Left, g.FreeHand);
            AssertPose(SomeAnchor, g.Anchor);
            g.Set(HandSide.Right, HandSide.Left);
            Assert.AreEqual(HandSide.Left, g.BarrelHand);
            Assert.IsNull(g.FreeHand);
            Assert.IsNull(g.Anchor);
        }

        // ---------- Ancre : pose de l'arme dans le repère de prise ----------

        [Test]
        public void Anchor_RoundTrip_WeaponDoesNotJump()
        {
            var frame = new Pose(new Vector3(0.3f, 1.2f, 0.4f), Quaternion.Euler(20f, -35f, 70f));
            var weapon = new Pose(new Vector3(0.1f, 1.3f, 0.6f), Quaternion.Euler(-5f, 15f, 3f));
            var anchor = GripModel.AnchorFrom(frame, weapon);
            var back = GripModel.Carry(frame, anchor);
            Assert.Less(Vector3.Distance(weapon.position, back.position), 1e-5f);
            Assert.Less(Quaternion.Angle(weapon.rotation, back.rotation), 0.01f);

            // La main bouge : l'arme suit rigidement.
            var moved = new Pose(frame.position + new Vector3(0f, 0.1f, 0f), Quaternion.Euler(0f, 90f, 0f) * frame.rotation);
            var carried = GripModel.Carry(moved, anchor);
            var handInWeapon = Quaternion.Inverse(weapon.rotation) * (frame.position - weapon.position);
            var handInCarried = Quaternion.Inverse(carried.rotation) * (moved.position - carried.position);
            Assert.Less(Vector3.Distance(handInWeapon, handInCarried), 1e-5f);
        }

        [Test]
        public void HandPointInWeapon_IsWhereTheHandGrabbed()
        {
            var frame = new Pose(new Vector3(0.3f, 1.2f, 0.4f), Quaternion.Euler(20f, -35f, 70f));
            var weapon = new Pose(new Vector3(0.1f, 1.3f, 0.6f), Quaternion.Euler(-5f, 15f, 3f));
            var p = GripModel.HandPointInWeapon(GripModel.AnchorFrom(frame, weapon));
            var expected = Quaternion.Inverse(weapon.rotation) * (frame.position - weapon.position);
            Assert.Less(Vector3.Distance(expected, p), 1e-5f);
        }
    }
}
