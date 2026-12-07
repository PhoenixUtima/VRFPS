using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Registre des munitions (l'hôte fait foi) : chargeurs numérotés qui gardent leurs balles, chambre de chaque
    /// arme, dotation de départ du plastron.
    /// </summary>
    public class MagazineLedgerTests
    {
        static ItemId W(WeaponId model) => WeaponInventory.StarterItem(1, model);

        static MagazineLedger New(GameMode mode = GameMode.Real) => New(new AmmoSettings { Mode = mode });

        static MagazineLedger New(AmmoSettings settings)
        {
            var l = new MagazineLedger(settings, new ItemIdAllocator(1, ItemCreator.Host));
            foreach (var spec in WeaponCatalog.All) l.EnsureWeapon(W(spec.Id), spec.Id);
            l.FillChest();
            return l;
        }

        [Test]
        public void NewWeapon_IsLoadedAndChambered()
        {
            var l = New();
            Assert.AreEqual(29, l.LoadedRounds(W(WeaponId.Rifle)));
            Assert.IsTrue(l.Chamber(W(WeaponId.Rifle)).Chambered);
            Assert.AreEqual(14, l.LoadedRounds(W(WeaponId.Pistol)));
            Assert.AreEqual(4, l.LoadedRounds(W(WeaponId.Sniper)));
            Assert.AreEqual(7, l.Chamber(W(WeaponId.Shotgun)).TubeRounds);
            Assert.IsTrue(l.Chamber(W(WeaponId.Shotgun)).Inserted.IsNone);
        }

        [Test]
        public void Chest_HasStartingAllowance()
        {
            var l = New();
            Assert.AreEqual(90, l.ChestRounds(AmmoType.Rifle556));
            Assert.AreEqual(30, l.ChestRounds(AmmoType.Pistol9));
            Assert.AreEqual(15, l.ChestRounds(AmmoType.Sniper308));
            Assert.AreEqual(8, l.ChestRounds(AmmoType.Shell12));
            Assert.AreEqual(3 + 8, l.Magazines.Count, "3 insérés + 3 + 3 + 2 en poche");
            CollectionAssert.AreEqual(new[] { 0, 1, 2 },
                l.Magazines.Where(m => m.Where == MagLocation.Chest && m.Type == AmmoType.Rifle556).Select(m => m.Slot).OrderBy(s => s));
        }

        [Test]
        public void MagIds_AreUnique_HostCreated_ForPlayer()
        {
            var l = New();
            Assert.AreEqual(l.Magazines.Count, l.Magazines.Select(m => m.Id).Distinct().Count());
            Assert.IsTrue(l.Magazines.All(m => m.Id.Creator == ItemCreator.Host && m.Id.CreatedFor(1)));
        }

        [Test]
        public void EnsureWeapon_IsIdempotent()
        {
            var l = New();
            int n = l.Magazines.Count;
            Assert.AreSame(l.Chamber(W(WeaponId.Rifle)), l.EnsureWeapon(W(WeaponId.Rifle), WeaponId.Rifle));
            Assert.AreEqual(n, l.Magazines.Count);
        }

        [Test]
        public void Creative_OneMagPerType()
        {
            Assert.AreEqual(30, New(GameMode.Creative).ChestRounds(AmmoType.Rifle556));
        }

        /// <summary>Remplir à nouveau le plastron ne touche pas aux chargeurs insérés.</summary>
        [Test]
        public void FillChest_Again_KeepsInsertedMags()
        {
            var l = New();
            var inserted = l.Chamber(W(WeaponId.Rifle)).Inserted;
            l.FillChest();
            Assert.AreEqual(3 + 8, l.Magazines.Count);
            Assert.IsTrue(l.Magazines.Any(m => m.Id == inserted && m.Where == MagLocation.InWeapon));
        }

        // --- Tir : chambre, puis chargeur ou tube ; culasse bloquée à vide ---

        [Test]
        public void Shot_ConsumesChamber_ThenFeedsFromMag()
        {
            var l = New(); var r = W(WeaponId.Rifle);
            Assert.IsTrue(l.ConsumeShot(r));
            Assert.AreEqual(28, l.LoadedRounds(r));
            Assert.IsTrue(l.Chamber(r).Chambered);
        }

        [Test]
        public void LastRound_LocksBolt_ThenRefuses()
        {
            var l = New(); var p = W(WeaponId.Pistol); l.ForceState(p, 0, true);
            Assert.IsTrue(l.ConsumeShot(p));
            Assert.IsFalse(l.Chamber(p).Chambered);
            Assert.IsTrue(l.Chamber(p).BoltLocked);
            Assert.IsFalse(l.ConsumeShot(p));
        }

        [Test]
        public void FullMagazine_GivesCapacityShots()
        {
            var l = New(); var p = W(WeaponId.Pistol); int n = 0;
            while (l.ConsumeShot(p)) n++;
            Assert.AreEqual(15, n);
        }

        [Test]
        public void Shotgun_FeedsFromTube()
        {
            var l = New(); var s = W(WeaponId.Shotgun);
            Assert.IsTrue(l.ConsumeShot(s));
            Assert.AreEqual(6, l.Chamber(s).TubeRounds);
        }

        [Test]
        public void UnknownWeapon_Refused()
        {
            Assert.IsFalse(New().ConsumeShot(ItemId.Make(1, ItemCreator.Owner, 99)));
        }
    }
}
