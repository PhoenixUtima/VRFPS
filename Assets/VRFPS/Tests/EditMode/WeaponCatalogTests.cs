using System;
using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class WeaponCatalogTests
    {
        [Test]
        public void All_HasFourWeapons()
        {
            Assert.AreEqual(5, WeaponCatalog.All.Count);
            Assert.AreEqual(5, WeaponCatalog.All.Select(w => w.Id).Distinct().Count());
        }

        /// <summary>Chaque arme a la SÉCU en premier cran et le coup par coup.</summary>
        [Test]
        public void EveryWeapon_HasSafeFirst_AndSemi()
        {
            foreach (var spec in WeaponCatalog.All)
            {
                Assert.AreEqual(FireMode.Safe, spec.FireModes[0], spec.Id.ToString());
                CollectionAssert.Contains(spec.FireModes, FireMode.Semi, spec.Id.ToString());
            }
            CollectionAssert.AreEqual(new[] { FireMode.Safe, FireMode.Semi }, WeaponCatalog.Get(WeaponId.Pistol).FireModes);
        }

        [Test]
        public void AmmoTypes_AndFeed()
        {
            Assert.AreEqual(AmmoType.Pistol9, WeaponCatalog.Get(WeaponId.Pistol).Ammo);
            Assert.AreEqual(AmmoType.Rifle556, WeaponCatalog.Get(WeaponId.Rifle).Ammo);
            Assert.AreEqual(AmmoType.Shell12, WeaponCatalog.Get(WeaponId.Shotgun).Ammo);
            Assert.AreEqual(AmmoType.Sniper308, WeaponCatalog.Get(WeaponId.Sniper).Ammo);
            Assert.AreEqual(FeedKind.TubeShells, WeaponCatalog.Get(WeaponId.Shotgun).Feed);
            Assert.AreEqual(FeedKind.DetachableMag, WeaponCatalog.Get(WeaponId.Pistol).Feed);
            Assert.AreEqual(FeedKind.DetachableMag, WeaponCatalog.Get(WeaponId.Rifle).Feed);
            Assert.AreEqual(FeedKind.DetachableMag, WeaponCatalog.Get(WeaponId.Sniper).Feed);
        }

        [Test]
        public void MagazineCapacity_ByAmmoType()
        {
            Assert.AreEqual(15, WeaponCatalog.MagazineCapacity(AmmoType.Pistol9));
            Assert.AreEqual(30, WeaponCatalog.MagazineCapacity(AmmoType.Rifle556));
            Assert.AreEqual(8, WeaponCatalog.MagazineCapacity(AmmoType.Shell12));
            Assert.AreEqual(5, WeaponCatalog.MagazineCapacity(AmmoType.Sniper308));
        }

        [Test]
        public void Rifle_Values()
        {
            var r = WeaponCatalog.Get(WeaponId.Rifle);
            Assert.AreEqual(30, r.MagazineSize);
            Assert.AreEqual(700f, r.RoundsPerMinute);
            CollectionAssert.AreEqual(new[] { FireMode.Safe, FireMode.Semi, FireMode.Burst, FireMode.Auto }, r.FireModes);
            Assert.IsTrue(r.LongGun);
        }

        [Test]
        public void Shotgun_Values()
        {
            var s = WeaponCatalog.Get(WeaponId.Shotgun);
            Assert.AreEqual(8, s.Pellets);
            Assert.AreEqual(12f, s.DamagePerPellet);
            Assert.AreEqual(4f, s.SpreadDeg);
        }

        [Test]
        public void Rifle_TakesThreeMagazines_AllOfTheSameRound()
        {
            CollectionAssert.AreEqual(new[] { AmmoType.Rifle556, AmmoType.RifleShort, AmmoType.RifleDrum }, WeaponCatalog.MagazinesFor(WeaponId.Rifle));
            Assert.AreEqual(30, WeaponCatalog.MagazineCapacity(AmmoType.Rifle556));
            Assert.AreEqual(10, WeaponCatalog.MagazineCapacity(AmmoType.RifleShort));
            Assert.AreEqual(60, WeaponCatalog.MagazineCapacity(AmmoType.RifleDrum));
            foreach (var m in WeaponCatalog.MagazinesFor(WeaponId.Rifle)) Assert.AreEqual(AmmoType.Rifle556, WeaponCatalog.RoundOf(m));
            Assert.IsFalse(WeaponCatalog.Accepts(WeaponId.Sniper, AmmoType.RifleShort));
        }

        [Test]
        public void Smg_NineMillimetre_ButItsOwnMagazine()
        {
            var s = WeaponCatalog.Get(WeaponId.Smg);
            Assert.AreEqual(32, s.MagazineSize);
            Assert.AreEqual(AmmoType.Pistol9, WeaponCatalog.RoundOf(s.Ammo));
            Assert.IsFalse(WeaponCatalog.Accepts(WeaponId.Smg, AmmoType.Pistol9));
            Assert.IsFalse(WeaponCatalog.Accepts(WeaponId.Pistol, AmmoType.Smg9));
            CollectionAssert.Contains(s.FireModes, FireMode.Auto);
        }

        [Test]
        public void Compatibility_EveryOpticOnEveryWeapon()
        {
            foreach (var w in WeaponCatalog.All)
                foreach (Optic o in Enum.GetValues(typeof(Optic)))
                    Assert.AreEqual(o != Optic.Suppressor || w.Id != WeaponId.Shotgun, WeaponCatalog.IsCompatible(w.Id, o), $"{w.Id} + {o}");
        }

        [Test]
        public void RailDefault_WithinBounds()
        {
            foreach (var w in WeaponCatalog.All)
            {
                Assert.LessOrEqual(w.RailMin, w.RailDefault, w.DisplayName);
                Assert.LessOrEqual(w.RailDefault, w.RailMax, w.DisplayName);
            }
        }
    }
}
