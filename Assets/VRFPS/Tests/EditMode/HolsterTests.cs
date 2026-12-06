using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Armes dans le dos / à la cuisse / en réserve / au sol.</summary>
    public class HolsterTests
    {
        const WeaponLocation BL = WeaponLocation.BackLeft, BR = WeaponLocation.BackRight, TH = WeaponLocation.Thigh;

        [Test]
        public void DefaultLocations()
        {
            var inv = new WeaponInventory();
            Assert.AreEqual(TH, inv.Location(WeaponId.Pistol));
            Assert.AreEqual(BR, inv.Location(WeaponId.Rifle));
            Assert.AreEqual(BL, inv.Location(WeaponId.Sniper));
            Assert.AreEqual(WeaponLocation.Reserve, inv.Location(WeaponId.Shotgun));
            Assert.AreEqual(WeaponId.Rifle, inv.At(BR));
            Assert.IsNull(inv.InHand);
        }

        [Test]
        public void Accepts_PistolOnThigh_LongGunsOnBack()
        {
            Assert.IsTrue(WeaponInventory.Accepts(TH, WeaponId.Pistol));
            Assert.IsFalse(WeaponInventory.Accepts(TH, WeaponId.Rifle));
            Assert.IsTrue(WeaponInventory.Accepts(BL, WeaponId.Shotgun));
            Assert.IsFalse(WeaponInventory.Accepts(BR, WeaponId.Pistol));
            Assert.IsFalse(WeaponInventory.Accepts(WeaponLocation.Reserve, WeaponId.Pistol), "la réserve n'est pas un étui");
        }

        [Test]
        public void Draw_TakesWeaponFromHolster()
        {
            var inv = new WeaponInventory();
            Assert.IsTrue(inv.TryDraw(BR, out var id));
            Assert.AreEqual(WeaponId.Rifle, id);
            Assert.AreEqual(WeaponId.Rifle, inv.InHand);
            Assert.AreEqual(WeaponLocation.Hand, inv.Location(WeaponId.Rifle));
            Assert.IsNull(inv.At(BR));
            Assert.IsFalse(inv.TryDraw(BR, out _), "étui vide");
        }

        [Test]
        public void Draw_WhileHolding_PutsHeldWeaponBackInAFreeHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(TH, out _);                       // pistolet en main
            Assert.IsTrue(inv.TryDraw(BR, out _));        // fusil
            Assert.AreEqual(WeaponId.Rifle, inv.InHand);
            Assert.AreEqual(TH, inv.Location(WeaponId.Pistol));
        }

        [Test]
        public void Holster_OnlyInAcceptingEmptyHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            Assert.IsFalse(inv.TryHolster(TH), "fusil refusé à la cuisse");
            Assert.IsFalse(inv.TryHolster(BL), "dos gauche occupé");
            Assert.IsTrue(inv.TryHolster(BR));
            Assert.IsNull(inv.InHand);
            Assert.AreEqual(BR, inv.Location(WeaponId.Rifle));
            Assert.IsFalse(inv.TryHolster(BR), "plus rien en main");
        }

        [Test]
        public void Drop_ThenPickUp()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            Assert.AreEqual(WeaponId.Rifle, inv.Drop());
            Assert.IsNull(inv.InHand);
            Assert.AreEqual(WeaponLocation.Dropped, inv.Location(WeaponId.Rifle));
            CollectionAssert.DoesNotContain(inv.Stored, WeaponId.Rifle);
            Assert.IsFalse(inv.TryTake(WeaponId.Rifle, out _), "une arme au sol se ramasse à la main");
            Assert.IsNull(inv.Drop(), "rien en main");

            inv.TryDraw(TH, out _);
            Assert.IsTrue(inv.TryPickUp(WeaponId.Rifle));
            Assert.AreEqual(WeaponId.Rifle, inv.InHand);
            Assert.AreEqual(TH, inv.Location(WeaponId.Pistol));
            Assert.IsFalse(inv.TryPickUp(WeaponId.Sniper), "pas au sol");
        }

        [Test]
        public void Take_FromReserve_PutsHeldWeaponInFreeHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            Assert.IsTrue(inv.TryTake(WeaponId.Shotgun, out var prev));
            Assert.AreEqual(WeaponId.Rifle, prev);
            Assert.AreEqual(WeaponId.Shotgun, inv.InHand);
            Assert.AreEqual(BR, inv.Location(WeaponId.Rifle));
        }

        [Test]
        public void Take_FromHolster_SwapsIntoThatHolster()
        {
            var inv = new WeaponInventory();
            inv.TryTake(WeaponId.Shotgun, out _);          // de la réserve
            Assert.IsTrue(inv.TryTake(WeaponId.Sniper, out _));
            Assert.AreEqual(BL, inv.Location(WeaponId.Shotgun), "prend la place libérée");
        }

        [Test]
        public void Stow_NoFreeHolster_GoesToReserve()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            inv.TryTake(WeaponId.Shotgun, out _);         // fusil remis dans le dos
            inv.Stow();
            Assert.AreEqual(WeaponLocation.Reserve, inv.Location(WeaponId.Shotgun));
            Assert.IsNull(inv.InHand);
        }

        [Test]
        public void Recover_DroppedWeapon()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            inv.Drop();
            Assert.IsTrue(inv.Recover(WeaponId.Rifle));
            Assert.AreEqual(BR, inv.Location(WeaponId.Rifle));
            Assert.IsFalse(inv.Recover(WeaponId.Rifle));
        }

        [Test]
        public void LoadoutNet_CarriesLocations()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            inv.Drop();
            inv.TryDraw(TH, out _);
            var net = LoadoutNet.FromInventory(inv);
            Assert.AreEqual(WeaponId.Pistol, net.InHandWeapon);
            Assert.AreEqual(WeaponLocation.Dropped, net.Location(WeaponId.Rifle));
            Assert.AreEqual(BL, net.Location(WeaponId.Sniper));
            Assert.AreEqual(WeaponLocation.Hand, net.Location(WeaponId.Pistol));
            Assert.AreEqual(WeaponLocation.Reserve, LoadoutNet.Default.Location(WeaponId.Shotgun));
        }

        // --- Disposition des étuis autour du corps ---

        static readonly Vector3 Head = new Vector3(0f, 1.6f, 0f);

        [Test]
        public void Layout_BackHolsters_BehindShoulders_ThighLow()
        {
            var br = HolsterLayout.GrabPoint(BR, Head, Quaternion.identity, 0f);
            var bl = HolsterLayout.GrabPoint(BL, Head, Quaternion.identity, 0f);
            var th = HolsterLayout.GrabPoint(TH, Head, Quaternion.identity, 0f);
            Assert.Greater(br.x, 0.1f); Assert.Less(br.z, -0.05f); Assert.Less(br.y, Head.y);
            Assert.AreEqual(-br.x, bl.x, 1e-5f); Assert.AreEqual(br.z, bl.z, 1e-5f);
            Assert.Greater(th.x, 0.1f);
            Assert.That(th.y, Is.InRange(0.65f, 0.95f));
        }

        [Test]
        public void Layout_FollowsBodyYaw()
        {
            var yaw = Quaternion.Euler(0f, 90f, 0f);   // le corps regarde vers +X
            var br = HolsterLayout.GrabPoint(BR, Head, yaw, 0f);
            Assert.Less(br.z, -0.1f, "épaule droite côté -Z");
            Assert.Less(br.x, -0.05f, "derrière = -X");
        }

        [Test]
        public void HolsterAt_FindsNearestInReach()
        {
            var br = HolsterLayout.GrabPoint(BR, Head, Quaternion.identity, 0f);
            Assert.AreEqual(BR, HolsterLayout.HolsterAt(br + new Vector3(0.03f, 0.02f, 0f), Head, Quaternion.identity, 0f));
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0f, -0.3f, 0.4f), Head, Quaternion.identity, 0f), "devant soi");
        }

        [Test]
        public void BodyYaw_FollowsHeadOutsideDeadzone()
        {
            Assert.AreEqual(0f, HolsterLayout.FollowYaw(0f, 20f), 1e-4f);
            Assert.AreEqual(60f - HolsterLayout.YawDeadzone, HolsterLayout.FollowYaw(0f, 60f), 1e-4f);
            Assert.AreEqual(-60f + HolsterLayout.YawDeadzone, Mathf.DeltaAngle(0f, HolsterLayout.FollowYaw(0f, 300f)), 1e-3f);
        }

        [Test]
        public void WeaponPose_PutsGripOnGrabPoint_BarrelDown()
        {
            var grip = new Vector3(0f, -0.05f, 0.1f);
            foreach (var h in new[] { BL, BR, TH })
            {
                var pose = HolsterLayout.WeaponPose(h, grip, Head, Quaternion.identity, 0f);
                var gp = HolsterLayout.GrabPoint(h, Head, Quaternion.identity, 0f);
                Assert.Less(Vector3.Distance(pose.position + pose.rotation * grip, gp), 1e-4f, h.ToString());
                Assert.Less((pose.rotation * Vector3.forward).y, -0.7f, h + " : canon vers le bas");
            }
        }
    }
}
