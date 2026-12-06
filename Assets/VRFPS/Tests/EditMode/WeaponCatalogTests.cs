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
            Assert.AreEqual(4, WeaponCatalog.All.Count);
            Assert.AreEqual(4, WeaponCatalog.All.Select(w => w.Id).Distinct().Count());
        }

        [Test]
        public void Rifle_Values()
        {
            var r = WeaponCatalog.Get(WeaponId.Rifle);
            Assert.AreEqual(30, r.MagazineSize);
            Assert.AreEqual(700f, r.RoundsPerMinute);
            CollectionAssert.AreEqual(new[] { FireMode.Semi, FireMode.Burst, FireMode.Auto }, r.FireModes);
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
        public void Compatibility()
        {
            Assert.IsFalse(WeaponCatalog.IsCompatible(WeaponId.Pistol, Optic.Scope8x));
            Assert.IsTrue(WeaponCatalog.IsCompatible(WeaponId.Sniper, Optic.Scope8x));
            Assert.IsTrue(WeaponCatalog.IsCompatible(WeaponId.Shotgun, Optic.None));
            Assert.IsFalse(WeaponCatalog.IsCompatible(WeaponId.Rifle, Optic.Scope8x));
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
