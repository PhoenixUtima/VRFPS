using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Plaque porte-chargeurs : une poche par type de munition à chargeur amovible, en une rangée sur la poitrine ;
    /// zone de prise et de rangement devant le buste.
    /// </summary>
    public class ChestLayoutTests
    {
        static readonly Vector3 head = new Vector3(0f, 1.6f, 0f);
        static readonly Quaternion yaw = Quaternion.identity;

        /// <summary>Chargement de départ : pistolet, fusil d'assaut, fusil de précision (fusil à pompe en réserve).</summary>
        static IReadOnlyList<ChestPouch> Start =>
            ChestLayout.Pouches(ChestLayout.TypesShown(new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Sniper }, new AmmoType[0]));

        [Test]
        public void TypesShown_CarriedWeapons_NoShells()
        {
            CollectionAssert.AreEqual(new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 },
                ChestLayout.TypesShown(new[] { WeaponId.Sniper, WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun }, new AmmoType[0]));
        }

        /// <summary>Les chargeurs restent visibles même sans l'arme (décision Q12).</summary>
        [Test]
        public void TypesShown_IncludesHeldAndStoredTypes()
        {
            CollectionAssert.AreEqual(new[] { AmmoType.Pistol9, AmmoType.Sniper308 },
                ChestLayout.TypesShown(new[] { WeaponId.Pistol }, new[] { AmmoType.Sniper308, AmmoType.Sniper308 }));
        }

        [Test]
        public void TypesShown_NeverShells_EvenIfOwned()
        {
            CollectionAssert.IsEmpty(ChestLayout.TypesShown(new[] { WeaponId.Shotgun }, new[] { AmmoType.Shell12 }));
        }

        [Test]
        public void IsCarried_HandAndHolsters_NotReserveOrGround()
        {
            Assert.IsTrue(ChestLayout.IsCarried(WeaponLocation.Hand));
            Assert.IsTrue(ChestLayout.IsCarried(WeaponLocation.BackLeft));
            Assert.IsTrue(ChestLayout.IsCarried(WeaponLocation.BackRight));
            Assert.IsTrue(ChestLayout.IsCarried(WeaponLocation.Thigh));
            Assert.IsFalse(ChestLayout.IsCarried(WeaponLocation.Reserve));
            Assert.IsFalse(ChestLayout.IsCarried(WeaponLocation.Dropped));
        }

        [Test]
        public void Pouches_OnePerType_CenteredRow()
        {
            var p = Start;
            Assert.AreEqual(3, p.Count);
            Assert.AreEqual(AmmoType.Pistol9, p[0].Type);
            Assert.AreEqual(AmmoType.Sniper308, p[2].Type);
            Assert.AreEqual(0f, p[1].Local.x, 1e-4f, "rangée centrée");
            Assert.AreEqual(ChestLayout.PouchPitch, p[2].Local.x - p[1].Local.x, 1e-4f);
            Assert.AreEqual(-ChestLayout.PlateDrop, p[0].Local.y, 1e-4f);
            Assert.AreEqual(ChestLayout.PlateForward, p[0].Local.z, 1e-4f);
        }

        [Test]
        public void PouchPose_FollowsBodyYaw()
        {
            var turned = Quaternion.Euler(0f, 90f, 0f);
            var pose = ChestLayout.PouchPose(Start[2], head, turned);
            Assert.Less(Vector3.Distance(head + turned * Start[2].Local, pose.position), 1e-5f);
            Assert.AreEqual(turned, pose.rotation);
        }

        /// <summary>Arme tenue : n'importe où sur la plaque, la main prend un chargeur de cette arme (P6).</summary>
        [Test]
        public void TakeTarget_WithWeaponType_AnywhereOnPlate()
        {
            var palmOverPistol = head + Start[0].Local + new Vector3(0f, 0f, 0.03f);
            Assert.AreEqual(1, ChestLayout.TakeTarget(palmOverPistol, head, yaw, Start, _ => true, AmmoType.Rifle556),
                "poche de l'arme tenue (P6)");
            Assert.AreEqual(0, ChestLayout.TakeTarget(palmOverPistol, head, yaw, Start, t => t != AmmoType.Rifle556, AmmoType.Rifle556),
                "vide : la plus proche");
        }

        [Test]
        public void TakeTarget_NoWeapon_NearestNonEmptyWithinReach()
        {
            var palm = head + Start[2].Local + new Vector3(-0.02f, 0.02f, 0.02f);
            Assert.AreEqual(2, ChestLayout.TakeTarget(palm, head, yaw, Start, _ => true, null));
            Assert.AreEqual(1, ChestLayout.TakeTarget(palm, head, yaw, Start, t => t != AmmoType.Sniper308, null), "poche vide ignorée");
            Assert.AreEqual(-1, ChestLayout.TakeTarget(head + new Vector3(0f, -0.36f, 0.5f), head, yaw, Start, _ => true, null), "trop loin");
        }

        [Test]
        public void TakeTarget_PreferredOutsideZone_FallsBackToReach()
        {
            var farAway = head + new Vector3(0f, -0.36f, 0.5f);
            Assert.AreEqual(-1, ChestLayout.TakeTarget(farAway, head, yaw, Start, _ => true, AmmoType.Rifle556));
        }

        /// <summary>Rangement : dans la poche de son type, où que la main le relâche sur la plaque (décision Q14).</summary>
        [Test]
        public void StoreTarget_ItsTypeAnywhereInZone_UnlessFull()
        {
            var palm = head + Start[0].Local;
            Assert.AreEqual(2, ChestLayout.StoreTarget(palm, head, yaw, Start, AmmoType.Sniper308, _ => false));
            Assert.AreEqual(-1, ChestLayout.StoreTarget(palm, head, yaw, Start, AmmoType.Sniper308, t => t == AmmoType.Sniper308), "poche pleine");
            Assert.AreEqual(-1, ChestLayout.StoreTarget(head + new Vector3(0f, 0f, 0.6f), head, yaw, Start, AmmoType.Sniper308, _ => false), "hors zone");
        }

        [Test]
        public void StoreTarget_TypeNotShown_Refused()
        {
            var onlyPistol = ChestLayout.Pouches(new[] { AmmoType.Pistol9 });
            Assert.AreEqual(-1, ChestLayout.StoreTarget(head + onlyPistol[0].Local, head, yaw, onlyPistol, AmmoType.Rifle556, _ => false));
        }

        [Test]
        public void InZone_FrontOfChestOnly()
        {
            Assert.IsTrue(ChestLayout.InZone(head + new Vector3(0f, -0.36f, 0.15f), head, yaw, Start));
            Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0f, -0.36f, -0.1f), head, yaw, Start), "dans le dos");
            Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0.2f, -0.83f, 0.02f), head, yaw, Start), "cuisse");
            Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0f, -0.36f, 0.15f), head, yaw, new ChestPouch[0]), "sans poche");
        }

        [Test]
        public void InZone_FollowsBodyYaw()
        {
            var turned = Quaternion.Euler(0f, 90f, 0f);
            Assert.IsTrue(ChestLayout.InZone(head + turned * new Vector3(0f, -0.36f, 0.15f), head, turned, Start));
            Assert.IsFalse(ChestLayout.InZone(head + new Vector3(0f, -0.36f, 0.15f), head, turned, Start), "devant l'ancien cap");
        }

        /// <summary>La zone de la plaque ne mord ni sur les étuis du dos ni sur celui de la cuisse.</summary>
        [Test]
        public void Zone_DoesNotOverlapHolsterGrabPoints()
        {
            foreach (var h in new[] { WeaponLocation.BackLeft, WeaponLocation.BackRight, WeaponLocation.Thigh })
                Assert.IsFalse(ChestLayout.InZone(HolsterLayout.GrabPoint(h, head, yaw), head, yaw, Start), h.ToString());
        }
    }
}
