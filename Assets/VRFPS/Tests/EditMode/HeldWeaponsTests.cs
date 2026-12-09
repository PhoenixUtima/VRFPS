using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Une prise (GripModel) par arme tenue, une arme au plus par main.</summary>
    public class HeldWeaponsTests
    {
        static readonly ItemId Rifle = WeaponInventory.StarterItem(0, WeaponId.Rifle);
        static readonly ItemId Pistol = WeaponInventory.StarterItem(0, WeaponId.Pistol);
        static readonly ItemId Sniper = WeaponInventory.StarterItem(0, WeaponId.Sniper);
        const HandSide L = HandSide.Left, R = HandSide.Right;
        const float Touch = 0f, Far = 1f;

        [Test]
        public void TryTake_OnePerHand()
        {
            var h = new HeldWeapons();
            Assert.IsTrue(h.TryTake(Pistol, L, GripPart.Grip, Pose.identity));
            Assert.IsTrue(h.TryTake(Rifle, R, GripPart.Grip, Pose.identity));
            CollectionAssert.AreEqual(new[] { Pistol, Rifle }, h.Items);
            Assert.AreEqual(Pistol, h.ItemAt(L));
            Assert.AreEqual(Rifle, h.ItemAt(R));
            Assert.AreEqual(L, h.For(Pistol).GripHand);
            Assert.IsFalse(h.HandFree(L));
            Assert.IsTrue(h.Holds(Rifle));
            Assert.IsTrue(h.BothHandsArmed);
            Assert.Throws<KeyNotFoundException>(() => h.For(Sniper));
        }

        [Test]
        public void TryTake_BusyHandOrHeldItem_Refused()
        {
            var h = new HeldWeapons();
            h.TryTake(Rifle, R, GripPart.Barrel, Pose.identity);
            Assert.IsFalse(h.TryTake(Pistol, R, GripPart.Grip, Pose.identity), "main prise");
            Assert.IsFalse(h.TryTake(Rifle, L, GripPart.Grip, Pose.identity), "déjà tenue");
            Assert.IsFalse(h.TryTake(Pistol, L, GripPart.None, Pose.identity), "aucune pièce");
            Assert.AreEqual(1, h.Items.Count);
            Assert.AreEqual(R, h.For(Rifle).BarrelHand);
            Assert.IsFalse(h.BothHandsArmed);
        }

        [Test]
        public void FreeHandOnHeldWeapon_TwoHanded()
        {
            var h = new HeldWeapons();
            h.TryTake(Rifle, R, GripPart.Grip, Pose.identity);
            Assert.AreEqual(GrabResult.TookBarrel, h.TryGrab(Rifle, L, Far, Touch, Far, Pose.identity));
            Assert.IsTrue(h.For(Rifle).TwoHanded);
            Assert.AreEqual(Rifle, h.ItemAt(L));
            Assert.IsFalse(h.BothHandsArmed, "une seule arme à deux mains");
            Assert.AreEqual(GrabResult.None, h.TryGrab(Sniper, L, Touch, Far, Far, Pose.identity), "arme non tenue");
        }

        [Test]
        public void TwoWeapons_NoHandFree_GrabNone()
        {
            var h = new HeldWeapons();
            h.TryTake(Pistol, L, GripPart.Grip, Pose.identity);
            h.TryTake(Rifle, R, GripPart.Grip, Pose.identity);
            Assert.AreEqual(GrabResult.None, h.TryGrab(Rifle, L, Far, Touch, Far, Pose.identity), "la main gauche tient le pistolet");
            Assert.AreEqual(GrabResult.None, h.TryGrab(Pistol, R, Touch, Far, Far, Pose.identity));
            Assert.IsFalse(h.For(Rifle).TwoHanded);
        }

        [Test]
        public void Release_LastHand_ItemLeaves()
        {
            var h = new HeldWeapons();
            h.TryTake(Pistol, L, GripPart.Grip, Pose.identity);
            h.TryTake(Rifle, R, GripPart.Grip, Pose.identity);
            Assert.AreEqual(ReleaseResult.ReturnedToInventory, h.Release(L, out var item));
            Assert.AreEqual(Pistol, item);
            CollectionAssert.AreEqual(new[] { Rifle }, h.Items);
            Assert.IsTrue(h.HandFree(L));
            Assert.IsTrue(h.TryTake(Sniper, L, GripPart.Grip, Pose.identity), "main libérée");
        }

        [Test]
        public void ReleaseEmptyHand_None()
        {
            var h = new HeldWeapons();
            h.TryTake(Rifle, R, GripPart.Grip, Pose.identity);
            Assert.AreEqual(ReleaseResult.None, h.Release(L, out var item));
            Assert.IsNull(item);
            Assert.AreEqual(1, h.Items.Count);
        }

        [Test]
        public void ReleaseGripOfTwoHanded_PrincipalMoves()
        {
            var h = new HeldWeapons();
            h.TryTake(Rifle, R, GripPart.Grip, Pose.identity);
            h.TryGrab(Rifle, L, Far, Touch, Far, Pose.identity);
            Assert.AreEqual(R, h.PrincipalHand(Rifle));
            Assert.AreEqual(ReleaseResult.ReleasedGrip, h.Release(R, out var item));
            Assert.AreEqual(Rifle, item);
            Assert.AreEqual(L, h.PrincipalHand(Rifle), "le canon porte l'arme");
            Assert.IsTrue(h.Holds(Rifle));
            Assert.IsNull(h.PrincipalHand(Sniper));
        }

        [Test]
        public void Triggers_OnePerGripHand()
        {
            var h = new HeldWeapons();
            h.TryTake(Pistol, L, GripPart.Grip, Pose.identity);
            h.TryTake(Rifle, R, GripPart.Barrel, Pose.identity);
            CollectionAssert.AreEqual(new[] { (Pistol, L) }, h.Triggers.ToArray(), "par le canon : pas de gâchette");
        }

        [Test]
        public void GrippedBy_TwoHandedLeftGrip_IsLeft()
        {
            var h = new HeldWeapons();
            h.TryTake(Rifle, L, GripPart.Grip, Pose.identity);
            h.TryGrab(Rifle, R, Far, Touch, Far, Pose.identity);
            Assert.AreEqual(Rifle, h.GrippedBy(L));
            Assert.IsNull(h.GrippedBy(R));
        }

        [Test]
        public void Remove_And_Clear()
        {
            var h = new HeldWeapons();
            h.TryTake(Pistol, L, GripPart.Grip, Pose.identity);
            h.TryTake(Rifle, R, GripPart.Grip, Pose.identity);
            h.Remove(Pistol);
            Assert.IsTrue(h.HandFree(L));
            h.Remove(Sniper);
            h.Clear();
            Assert.AreEqual(0, h.Items.Count);
        }
    }
}
