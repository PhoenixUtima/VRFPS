using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Armes dans le dos / à la cuisse / en réserve / au sol.</summary>
    public class HolsterTests
    {
        static ItemId It(WeaponId m) => WeaponInventory.StarterItem(0, m);

        const WeaponLocation BL = WeaponLocation.BackLeft, BR = WeaponLocation.BackRight, TH = WeaponLocation.Thigh;

        [Test]
        public void DefaultLocations()
        {
            var inv = new WeaponInventory();
            Assert.AreEqual(TH, inv.Location(It(WeaponId.Pistol)));
            Assert.AreEqual(BR, inv.Location(It(WeaponId.Rifle)));
            Assert.AreEqual(BL, inv.Location(It(WeaponId.Sniper)));
            Assert.AreEqual(WeaponLocation.Reserve, inv.Location(It(WeaponId.Shotgun)));
            Assert.AreEqual(It(WeaponId.Rifle), inv.At(BR));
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
            Assert.AreEqual(It(WeaponId.Rifle), id);
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand);
            Assert.AreEqual(WeaponLocation.Hand, inv.Location(It(WeaponId.Rifle)));
            Assert.IsNull(inv.At(BR));
            Assert.IsFalse(inv.TryDraw(BR, out _), "étui vide");
        }

        [Test]
        public void Draw_WhileHolding_PutsHeldWeaponBackInAFreeHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(TH, out _);                       // pistolet en main
            Assert.IsTrue(inv.TryDraw(BR, out _));        // fusil
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand);
            Assert.AreEqual(TH, inv.Location(It(WeaponId.Pistol)));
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
            Assert.AreEqual(BR, inv.Location(It(WeaponId.Rifle)));
            Assert.IsFalse(inv.TryHolster(BR), "plus rien en main");
        }

        [Test]
        public void Drop_ThenPickUp()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            Assert.AreEqual(It(WeaponId.Rifle), inv.Drop());
            Assert.IsNull(inv.InHand);
            Assert.AreEqual(WeaponLocation.Dropped, inv.Location(It(WeaponId.Rifle)));
            CollectionAssert.DoesNotContain(inv.Stored, It(WeaponId.Rifle));
            Assert.IsFalse(inv.TryTake(It(WeaponId.Rifle), out _), "une arme au sol se ramasse à la main");
            Assert.IsNull(inv.Drop(), "rien en main");

            inv.TryDraw(TH, out _);
            Assert.IsTrue(inv.TryPickUp(It(WeaponId.Rifle)));
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand);
            Assert.AreEqual(TH, inv.Location(It(WeaponId.Pistol)));
            Assert.IsFalse(inv.TryPickUp(It(WeaponId.Sniper)), "pas au sol");
        }

        [Test]
        public void Take_FromReserve_PutsHeldWeaponInFreeHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            Assert.IsTrue(inv.TryTake(It(WeaponId.Shotgun), out var prev));
            Assert.AreEqual(It(WeaponId.Rifle), prev);
            Assert.AreEqual(It(WeaponId.Shotgun), inv.InHand);
            Assert.AreEqual(BR, inv.Location(It(WeaponId.Rifle)));
        }

        [Test]
        public void Take_FromHolster_SwapsIntoThatHolster()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Shotgun), out _);          // de la réserve
            Assert.IsTrue(inv.TryTake(It(WeaponId.Sniper), out _));
            Assert.AreEqual(BL, inv.Location(It(WeaponId.Shotgun)), "prend la place libérée");
        }

        [Test]
        public void Stow_NoFreeHolster_GoesToReserve()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            inv.TryTake(It(WeaponId.Shotgun), out _);         // fusil remis dans le dos
            inv.Stow();
            Assert.AreEqual(WeaponLocation.Reserve, inv.Location(It(WeaponId.Shotgun)));
            Assert.IsNull(inv.InHand);
        }

        [Test]
        public void Recover_DroppedWeapon()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, out _);
            inv.Drop();
            Assert.IsTrue(inv.Recover(It(WeaponId.Rifle)));
            Assert.AreEqual(BR, inv.Location(It(WeaponId.Rifle)));
            Assert.IsFalse(inv.Recover(It(WeaponId.Rifle)));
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
            Assert.AreEqual(WeaponLocation.Dropped, net.Location(It(WeaponId.Rifle)));
            Assert.AreEqual(BL, net.Location(It(WeaponId.Sniper)));
            Assert.AreEqual(WeaponLocation.Hand, net.Location(It(WeaponId.Pistol)));
            Assert.AreEqual(WeaponLocation.Reserve, LoadoutNet.Default.Location(It(WeaponId.Shotgun)));
        }

        // --- Disposition des étuis autour du corps ---

        static readonly Vector3 Head = new Vector3(0f, 1.6f, 0f);

        [Test]
        public void Layout_BackHolsters_BehindShoulders_ThighLow()
        {
            var br = HolsterLayout.GrabPoint(BR, Head, Quaternion.identity);
            var bl = HolsterLayout.GrabPoint(BL, Head, Quaternion.identity);
            var th = HolsterLayout.GrabPoint(TH, Head, Quaternion.identity);
            Assert.Greater(br.x, 0.1f); Assert.Less(br.z, -0.05f); Assert.Less(br.y, Head.y);
            Assert.AreEqual(-br.x, bl.x, 1e-5f); Assert.AreEqual(br.z, bl.z, 1e-5f);
            Assert.Greater(th.x, 0.1f);
            Assert.That(th.y, Is.InRange(0.65f, 0.95f));
        }

        [Test]
        public void Layout_FollowsBodyYaw()
        {
            var yaw = Quaternion.Euler(0f, 90f, 0f);   // le corps regarde vers +X
            var br = HolsterLayout.GrabPoint(BR, Head, yaw);
            Assert.Less(br.z, -0.1f, "épaule droite côté -Z");
            Assert.Less(br.x, -0.05f, "derrière = -X");
        }

        [Test]
        public void HolsterAt_FindsNearestInReach()
        {
            var br = HolsterLayout.GrabPoint(BR, Head, Quaternion.identity);
            Assert.AreEqual(BR, HolsterLayout.HolsterAt(br + new Vector3(0.03f, 0.02f, 0f), Head, Quaternion.identity));
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0f, -0.3f, 0.4f), Head, Quaternion.identity), "devant soi");
        }

        [Test]
        public void Layout_FollowsTheHead_NotTheGround()
        {
            var onHill = Head + new Vector3(0f, 9f, 0f);   // en haut d'une butte : l'origine du joueur peut rester en bas
            var th = HolsterLayout.GrabPoint(TH, onHill, Quaternion.identity);
            Assert.That(th.y, Is.InRange(onHill.y - 0.95f, onHill.y - 0.65f));
            var br = HolsterLayout.GrabPoint(BR, onHill, Quaternion.identity);
            Assert.AreEqual(onHill.y - 0.14f, br.y, 0.05f);
        }

        [Test]
        public void Thigh_FollowsCrouching_ThroughEyeHeight()
        {
            var id = Quaternion.identity;
            float standing = HolsterLayout.GrabPoint(TH, Head, id, HolsterLayout.StandingEyeHeight).y;
            Assert.AreEqual(Head.y - HolsterLayout.ThighDrop, standing, 1e-4f, "debout : inchangé");
            var crouchHead = new Vector3(Head.x, 1.0f, Head.z);
            float crouched = HolsterLayout.GrabPoint(TH, crouchHead, id, 1.0f).y;
            Assert.That(crouched, Is.InRange(0.4f, 0.55f), "accroupi : à la cuisse, pas à la cheville");
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(HolsterLayout.GrabPoint(TH, crouchHead, id, 1.0f), crouchHead, id, 1.0f));
        }

        [Test]
        public void LeftHanded_ThighOnTheLeft_BackUnchanged()
        {
            var id = Quaternion.identity;
            const float eye = HolsterLayout.StandingEyeHeight;
            var right = HolsterLayout.GrabPoint(TH, Head, id);
            var lefty = BodyFit.From(SessionValues.Defaults.With(SettingId.LeftHanded, 1));
            var left = HolsterLayout.GrabPoint(TH, Head, id, eye, lefty);
            Assert.AreEqual(-right.x, left.x, 1e-5f, "miroir");
            Assert.AreEqual(right.y, left.y, 1e-5f);
            Assert.AreEqual(right.z, left.z, 1e-5f);
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(left, Head, id, eye, lefty));
            Assert.IsNull(HolsterLayout.HolsterAt(right, Head, id, eye, lefty), "plus d'étui à droite");
            Assert.AreEqual(HolsterLayout.GrabPoint(BR, Head, id), HolsterLayout.GrabPoint(BR, Head, id, eye, lefty), "dos inchangé");
            Assert.Less(HolsterLayout.WeaponPose(TH, Vector3.zero, Head, id, eye, lefty).position.x, -0.1f, "pistolet rangé à gauche");
        }

        [Test]
        public void Fit_MovesTheThighHolster_AndItsReach()
        {
            var id = Quaternion.identity;
            const float eye = HolsterLayout.StandingEyeHeight;
            var v = SessionValues.Defaults.With(SettingId.ThighHeight, SessionRules.Default(SettingId.ThighHeight) + 5)
                .With(SettingId.ThighSide, 25).With(SettingId.ThighReach, 6);
            var fit = BodyFit.From(v);
            var normal = HolsterLayout.GrabPoint(TH, Head, id);
            var moved = HolsterLayout.GrabPoint(TH, Head, id, eye, fit);
            Assert.AreEqual(0.25f, moved.x, 1e-5f, "écart");
            Assert.AreEqual(normal.y + 0.10f, moved.y, 1e-5f, "10 cm plus haut");
            Assert.AreEqual(normal.z, moved.z, 1e-5f);
            var near = moved + new Vector3(0f, -0.15f, 0f);
            Assert.IsNull(HolsterLayout.HolsterAt(near, Head, id, eye, fit), "sensibilité 12 cm : 15 cm, c'est trop loin");
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(moved + new Vector3(0f, -0.10f, 0f), Head, id, eye, fit));
            Assert.Less(Vector3.Distance(moved, HolsterLayout.WeaponPose(TH, Vector3.zero, Head, id, eye, fit).position), 1e-5f,
                "le pistolet rangé suit l'étui");
        }

        [Test]
        public void HolsterAt_ChestAndFrontOfShoulder_AreNotTheBack()
        {
            var id = Quaternion.identity;
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0.12f, -0.3f, 0.0f), Head, id), "main contre la poitrine");
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0.2f, -0.25f, -0.02f), Head, id), "devant l'épaule");
            Assert.AreEqual(BR, HolsterLayout.HolsterAt(Head + new Vector3(0.2f, -0.25f, -0.12f), Head, id), "derrière l'épaule");
        }

        [Test]
        public void HolsterAt_BackZone_IsGenerous()
        {
            var id = Quaternion.identity;
            Assert.AreEqual(BR, HolsterLayout.HolsterAt(Head + new Vector3(0.05f, -0.05f, -0.15f), Head, id), "derrière la tête, côté droit");
            Assert.AreEqual(BR, HolsterLayout.HolsterAt(Head + new Vector3(0.3f, -0.35f, -0.08f), Head, id), "par-dessus l'épaule, bas");
            Assert.AreEqual(BR, HolsterLayout.HolsterAt(Head + new Vector3(0.2f, 0.15f, 0f), Head, id), "à hauteur de l'oreille");
            Assert.AreEqual(BL, HolsterLayout.HolsterAt(Head + new Vector3(-0.25f, 0.1f, -0.05f), Head, id), "côté gauche");
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0.2f, -0.3f, 0.3f), Head, id), "devant soi (visée)");
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0.05f, -0.1f, 0.15f), Head, id), "arme contre la joue");
            Assert.IsNull(HolsterLayout.HolsterAt(Head + new Vector3(0.1f, -0.6f, -0.1f), Head, id), "au niveau de la taille");
        }

        [Test]
        public void HolsterAt_Thigh_HasRoomyReach()
        {
            var th = HolsterLayout.GrabPoint(TH, Head, Quaternion.identity);
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(th + new Vector3(0.12f, 0.08f, 0.05f), Head, Quaternion.identity));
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
                var pose = HolsterLayout.WeaponPose(h, grip, Head, Quaternion.identity);
                var gp = HolsterLayout.GrabPoint(h, Head, Quaternion.identity);
                Assert.Less(Vector3.Distance(pose.position + pose.rotation * grip, gp), 1e-4f, h.ToString());
                Assert.Less((pose.rotation * Vector3.forward).y, -0.7f, h + " : canon vers le bas");
            }
        }
    }
}
