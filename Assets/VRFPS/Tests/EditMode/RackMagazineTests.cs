using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>0.5.2 : le râtelier à chargeurs, côté hôte.</summary>
    public class RackMagazineTests
    {
        static MagazineLedger Ledger() => new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));

        [Test]
        public void GivesAFullMagazine_ToAnEmptyHandOnly()
        {
            var l = Ledger();
            Assert.IsTrue(l.TakeFromRack(AmmoType.RifleDrum, HandSide.Left));
            Assert.AreEqual(WeaponCatalog.MagazineCapacity(AmmoType.RifleDrum), l.InHand(HandSide.Left).Rounds);
            Assert.IsFalse(l.TakeFromRack(AmmoType.Rifle556, HandSide.Left), "main prise");
            Assert.IsTrue(l.ReturnToRack(HandSide.Left));
            Assert.IsNull(l.InHand(HandSide.Left));
            Assert.IsFalse(l.ReturnToRack(HandSide.Left), "rien à rendre");
            Assert.IsFalse(l.TakeFromRack(AmmoType.Shell12, HandSide.Left), "pas de chargeur de cartouches");
        }

        [Test]
        public void StopsAtTheLimit()
        {
            var l = Ledger();
            int taken = 0;
            for (int i = 0; i < 50; i++)
            {
                if (!l.TakeFromRack(AmmoType.Rifle556, HandSide.Right)) break;
                taken++;
                if (!l.StoreInChest(HandSide.Right)) break; // poche pleine : il reste en main
            }
            Assert.LessOrEqual(l.Magazines.Count(m => m.Type == AmmoType.Rifle556 && m.Where != MagLocation.InWeapon), RackRules.MagLimit);
            Assert.Greater(taken, 0);
        }
    }
}
