using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using VRFPS.Core;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace VRFPS.Tests
{
    /// <summary>
    /// Règles relues à chaque image : elles ne doivent rien laisser au ramasse-miettes, dont les passages font des à-coups
    /// dans le casque. La scène entière est surveillée par FrameMemoryTests.
    /// </summary>
    public class AllocationTests
    {
        static MagazineLedger Ledger()
        {
            var l = new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));
            l.FillChest();
            return l;
        }

        static void Free(TestDelegate call)
        {
            call(); // première fois : initialisations
            Assert.That(call, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Catalog_ReadsWithoutGarbage()
        {
            Free(() => WeaponCatalog.Get(WeaponId.Sniper));
            Free(() => WeaponCatalog.MagazineCapacity(AmmoType.Sniper308));
        }

        [Test]
        public void Catalog_StillRefusesUnknown()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WeaponCatalog.Get((WeaponId)99));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WeaponCatalog.MagazineCapacity((AmmoType)99));
        }

        [Test]
        public void Pouch_CountAndFullest_WithoutGarbage()
        {
            var l = Ledger();
            Free(() => l.PouchCount(AmmoType.Rifle556));
            Free(() => l.Fullest(AmmoType.Rifle556, ItemId.None, ItemId.None));
        }

        [Test]
        public void Pouch_CountAndFullest_MatchTheSortedPouch()
        {
            var l = Ledger();
            var pouch = l.PouchMags(AmmoType.Rifle556);
            Assert.GreaterOrEqual(pouch.Count, 2, "dotation de départ");
            Assert.AreEqual(pouch.Count, l.PouchCount(AmmoType.Rifle556));
            Assert.AreSame(pouch[0], l.Fullest(AmmoType.Rifle556, ItemId.None, ItemId.None), "à égalité : le plus petit rang");
            Assert.AreSame(pouch[1], l.Fullest(AmmoType.Rifle556, pouch[0].Id, ItemId.None), "déjà pris : le suivant");
            pouch[0].Rounds -= 3;
            Assert.AreSame(pouch[1], l.Fullest(AmmoType.Rifle556, ItemId.None, ItemId.None), "le plus plein d'abord");
            Assert.IsNull(l.Fullest(AmmoType.Shell12, ItemId.None, ItemId.None));
        }

        [Test]
        public void Inventory_CountsWithoutGarbage()
        {
            var inv = new WeaponInventory();
            Free(() => inv.CountOf(WeaponId.Rifle));
            Free(() => { var _ = inv.Sole; });
        }
    }
}
