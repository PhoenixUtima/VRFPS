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
            Assert.IsFalse(inv.Contains(It(WeaponId.Shotgun)), "la pompe est au râtelier");
            Assert.AreEqual(It(WeaponId.Rifle), inv.At(BR));
            Assert.AreEqual(0, inv.Held.Count);
        }

        [Test]
        public void Accepts_PistolOnThigh_LongGunsOnBack()
        {
            Assert.IsTrue(WeaponInventory.Accepts(TH, WeaponId.Pistol));
            Assert.IsFalse(WeaponInventory.Accepts(TH, WeaponId.Rifle));
            Assert.IsTrue(WeaponInventory.Accepts(BL, WeaponId.Shotgun));
            Assert.IsFalse(WeaponInventory.Accepts(BR, WeaponId.Pistol));
            Assert.IsFalse(WeaponInventory.Accepts(WeaponLocation.HandRight, WeaponId.Pistol), "la main n'est pas un étui");
        }

        [Test]
        public void Draw_TakesWeaponFromHolster()
        {
            var inv = new WeaponInventory();
            Assert.IsTrue(inv.TryDraw(BR, HandSide.Right, out var id));
            Assert.AreEqual(It(WeaponId.Rifle), id);
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
            Assert.AreEqual(WeaponLocation.HandRight, inv.Location(It(WeaponId.Rifle)));
            Assert.IsNull(inv.At(BR));
            Assert.IsFalse(inv.TryDraw(BR, HandSide.Left, out _), "étui vide");
        }

        [Test]
        public void Draw_WithOtherHand_KeepsFirstWeapon()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(TH, HandSide.Left, out _);                      // pistolet main gauche
            Assert.IsFalse(inv.TryDraw(BR, HandSide.Left, out _), "main prise");
            Assert.IsTrue(inv.TryDraw(BR, HandSide.Right, out _));      // fusil main droite
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
            Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left));
        }

        [Test]
        public void Holster_OnlyInAcceptingEmptyHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, HandSide.Right, out _);
            var r = It(WeaponId.Rifle);
            Assert.IsFalse(inv.TryHolster(r, TH), "fusil refusé à la cuisse");
            Assert.IsFalse(inv.TryHolster(r, BL), "dos gauche occupé");
            Assert.IsTrue(inv.TryHolster(r, BR));
            Assert.IsNull(inv.InHand(HandSide.Right));
            Assert.AreEqual(BR, inv.Location(r));
            Assert.IsFalse(inv.TryHolster(r, BR), "plus en main");
        }

        [Test]
        public void Remove_ThenTryAdd_IntoFreeHand()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, HandSide.Right, out _);
            var rifle = inv.Remove(It(WeaponId.Rifle));
            Assert.IsNull(inv.InHand(HandSide.Right));
            CollectionAssert.DoesNotContain(inv.All, It(WeaponId.Rifle));
            Assert.IsFalse(inv.TryTake(It(WeaponId.Rifle), HandSide.Right), "une arme au sol se ramasse à la main");

            inv.TryDraw(TH, HandSide.Left, out _);
            Assert.IsTrue(inv.TryAdd(rifle, HandSide.Right));
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
            Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left));
        }

        [Test]
        public void Stow_IntoHolsterJustVacated()
        {
            var inv = new WeaponInventory();
            inv.Remove(It(WeaponId.Rifle));
            Assert.IsTrue(inv.TryAdd(WeaponState.CreateDefault(It(WeaponId.Shotgun), WeaponCatalog.Get(WeaponId.Shotgun)), HandSide.Right));
            Assert.IsTrue(inv.TryTake(It(WeaponId.Sniper), HandSide.Left));
            Assert.IsTrue(inv.Stow(It(WeaponId.Shotgun), BL));
            Assert.AreEqual(BL, inv.Location(It(WeaponId.Shotgun)), "prend la place libérée");
        }

        [Test]
        public void Stow_AlwaysFindsAHolster()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, HandSide.Right, out _);
            Assert.IsTrue(inv.Stow(It(WeaponId.Rifle)));
            Assert.AreEqual(BR, inv.Location(It(WeaponId.Rifle)));
            Assert.IsNull(inv.InHand(HandSide.Right));
            Assert.IsFalse(inv.Stow(It(WeaponId.Rifle)), "plus en main");
        }

        [Test]
        public void LoadoutNet_CarriesLocations()
        {
            var inv = new WeaponInventory();
            inv.TryDraw(BR, HandSide.Right, out _);
            inv.Remove(It(WeaponId.Rifle));
            inv.TryDraw(TH, HandSide.Left, out _);
            var net = LoadoutNet.FromInventory(inv);
            Assert.AreEqual(It(WeaponId.Pistol), net.InHand(HandSide.Left));
            Assert.IsTrue(net.HoldsModel(WeaponId.Pistol));
            Assert.IsNull(net.Location(It(WeaponId.Rifle)), "au sol : plus dans l'état partagé");
            Assert.AreEqual(BL, net.Location(It(WeaponId.Sniper)));
            Assert.AreEqual(WeaponLocation.HandLeft, net.Location(It(WeaponId.Pistol)));
            Assert.IsNull(LoadoutNet.Default.Location(It(WeaponId.Shotgun)));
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
            Pose Hips(Vector3 head, float eye) => BodySolver.Anchors(new Pose(head, id), id, eye, BodyDims.Reference).Hips;
            float standing = HolsterLayout.GrabPoint(TH, Head, id, Hips(Head, HolsterLayout.StandingEyeHeight)).y;
            Assert.AreEqual(Head.y - HolsterLayout.ThighDrop, standing, 1e-4f, "debout : inchangé");
            var crouchHead = new Vector3(Head.x, 1.0f, Head.z);
            var hips = Hips(crouchHead, 1.0f);
            float crouched = HolsterLayout.GrabPoint(TH, crouchHead, id, hips).y;
            Assert.That(crouched, Is.InRange(0.28f, 0.55f), "accroupi : à la hanche, pas à la cheville");
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(HolsterLayout.GrabPoint(TH, crouchHead, id, hips), crouchHead, id, hips));
        }

        [Test]
        public void LeftHanded_ThighOnTheLeft_BackUnchanged()
        {
            var id = Quaternion.identity;
            var right = HolsterLayout.GrabPoint(TH, Head, id);
            var lefty = BodyFit.From(SessionValues.Defaults.With(SettingId.LeftHanded, 1));
            var left = HolsterLayout.GrabPoint(TH, Head, id, null, lefty);
            Assert.AreEqual(-right.x, left.x, 1e-5f, "miroir");
            Assert.AreEqual(right.y, left.y, 1e-5f);
            Assert.AreEqual(right.z, left.z, 1e-5f);
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(left, Head, id, null, lefty));
            Assert.IsNull(HolsterLayout.HolsterAt(right, Head, id, null, lefty), "plus d'étui à droite");
            Assert.AreEqual(HolsterLayout.GrabPoint(BR, Head, id), HolsterLayout.GrabPoint(BR, Head, id, null, lefty), "dos inchangé");
            Assert.Less(HolsterLayout.WeaponPose(TH, Vector3.zero, Head, id, null, lefty).position.x, -0.1f, "pistolet rangé à gauche");
        }

        [Test]
        public void Fit_MovesTheThighHolster_AndItsReach()
        {
            var id = Quaternion.identity;
            var v = SessionValues.Defaults.With(SettingId.ThighHeight, SessionRules.Default(SettingId.ThighHeight) + 5)
                .With(SettingId.ThighSide, 25).With(SettingId.ThighReach, 6);
            var fit = BodyFit.From(v);
            var normal = HolsterLayout.GrabPoint(TH, Head, id);
            var moved = HolsterLayout.GrabPoint(TH, Head, id, null, fit);
            Assert.AreEqual(0.25f, moved.x, 1e-5f, "écart");
            Assert.AreEqual(normal.y + 0.10f, moved.y, 1e-5f, "10 cm plus haut");
            Assert.AreEqual(normal.z, moved.z, 1e-5f);
            var near = moved + new Vector3(0f, -0.15f, 0f);
            Assert.IsNull(HolsterLayout.HolsterAt(near, Head, id, null, fit), "sensibilité 12 cm : 15 cm, c'est trop loin");
            Assert.AreEqual(TH, HolsterLayout.HolsterAt(moved + new Vector3(0f, -0.10f, 0f), Head, id, null, fit));
            Assert.Less(Vector3.Distance(moved, HolsterLayout.WeaponPose(TH, Vector3.zero, Head, id, null, fit).position), 1e-5f,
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
                var at = pose.position + pose.rotation * grip;
                if (h == TH) Assert.Less(Vector3.Distance(at, gp), 1e-4f, h.ToString());
                else Assert.AreEqual(h, HolsterLayout.HolsterAt(at, Head, Quaternion.identity), h + " : la main sur la poignée la prend");
                Assert.Less((pose.rotation * Vector3.forward).y, -0.7f, h + " : canon vers le bas");
            }
        }
    }
}
