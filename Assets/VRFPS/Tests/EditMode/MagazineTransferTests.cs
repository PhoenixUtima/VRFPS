using NUnit.Framework;
using System.Linq;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Une arme ramassée par un autre joueur passe d'un registre à l'autre avec sa chambre et son chargeur inséré.</summary>
    public class MagazineTransferTests
    {
        static readonly ItemId Rifle = WeaponInventory.StarterItem(1, WeaponId.Rifle);
        static readonly ItemId Shotgun = WeaponInventory.StarterItem(1, WeaponId.Shotgun);

        static MagazineLedger Ledger(ulong owner) => new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(owner, ItemCreator.Host));

        [Test]
        public void Detach_ThenAttach_KeepsRoundsChamberAndMagazineId()
        {
            var a = Ledger(1); var b = Ledger(2);
            a.EnsureWeapon(Rifle, WeaponId.Rifle);
            for (int i = 0; i < 5; i++) a.ConsumeShot(Rifle);
            var magId = a.Chamber(Rifle).Inserted;
            var (chamber, inserted) = a.DetachWeapon(Rifle);
            b.AttachWeapon(chamber, inserted);
            Assert.AreEqual(24, b.LoadedRounds(Rifle));
            Assert.IsTrue(b.Chamber(Rifle).Chambered);
            Assert.AreEqual(magId, b.Chamber(Rifle).Inserted);
            Assert.IsNull(a.Chamber(Rifle));
            Assert.IsFalse(a.Magazines.Any(m => m.Id == magId));
        }

        [Test]
        public void Attach_ReplacesFreshState()
        {
            var a = Ledger(1); var b = Ledger(2);
            a.EnsureWeapon(Rifle, WeaponId.Rifle);
            for (int i = 0; i < 5; i++) a.ConsumeShot(Rifle);
            b.EnsureWeapon(Rifle, WeaponId.Rifle); // état neuf créé trop tôt
            var (chamber, inserted) = a.DetachWeapon(Rifle);
            b.AttachWeapon(chamber, inserted);
            Assert.AreEqual(24, b.LoadedRounds(Rifle));
            Assert.AreEqual(1, b.Chambers.Count(c => c.Weapon == Rifle));
            Assert.AreEqual(1, b.Magazines.Count(m => m.Where == MagLocation.InWeapon && m.Weapon == Rifle));
        }

        [Test]
        public void Detach_Unknown_IsNull()
        {
            var (chamber, inserted) = Ledger(1).DetachWeapon(Rifle);
            Assert.IsNull(chamber);
            Assert.IsNull(inserted);
        }

        [Test]
        public void Forget_RemovesChamberAndInsertedOnly()
        {
            var a = Ledger(1);
            a.EnsureWeapon(Rifle, WeaponId.Rifle);
            a.FillChest();
            int chest = a.Magazines.Count(m => m.Where == MagLocation.Chest);
            a.ForgetWeapon(Rifle);
            Assert.IsNull(a.Chamber(Rifle));
            Assert.IsFalse(a.Magazines.Any(m => m.Where == MagLocation.InWeapon));
            Assert.AreEqual(chest, a.Magazines.Count(m => m.Where == MagLocation.Chest));
        }

        [Test]
        public void Shotgun_TubeTravelsWithWeapon()
        {
            var a = Ledger(1); var b = Ledger(2);
            a.EnsureWeapon(Shotgun, WeaponId.Shotgun);
            a.ForceState(Shotgun, 3, true);
            var (chamber, inserted) = a.DetachWeapon(Shotgun);
            Assert.IsNull(inserted);
            b.AttachWeapon(chamber, inserted);
            Assert.AreEqual(3, b.LoadedRounds(Shotgun));
            Assert.IsTrue(b.Chamber(Shotgun).Chambered);
        }
    }
}
