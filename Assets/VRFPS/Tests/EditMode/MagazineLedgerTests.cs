using System.Linq;
using NUnit.Framework;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>
    /// Registre des munitions (l'hôte fait foi) : chargeurs numérotés qui gardent leurs balles, chambre de chaque
    /// arme, dotation de départ du plastron.
    /// </summary>
    public class MagazineLedgerTests
    {
        internal static ItemId W(WeaponId model) => WeaponInventory.StarterItem(1, model);

        internal static MagazineLedger New(GameMode mode = GameMode.Real) => New(new AmmoSettings { Mode = mode });

        internal static MagazineLedger New(AmmoSettings settings)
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

        // --- Échange provisoire (B), jusqu'à l'étape 4 ; mode créatif ---

        [Test]
        public void QuickSwap_HalfEmptyMag_KeepsItsRounds()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 12, true);
            var old = l.Chamber(r).Inserted;
            Assert.IsTrue(l.QuickSwap(r));
            Assert.AreEqual(30, l.LoadedRounds(r));
            Assert.IsTrue(l.Chamber(r).Chambered);
            var back = l.Magazines.Single(m => m.Id.Equals(old));
            Assert.AreEqual(MagLocation.Chest, back.Where);
            Assert.AreEqual(12, back.Rounds);
            Assert.AreEqual(60 + 12, l.ChestRounds(AmmoType.Rifle556));
        }

        [Test]
        public void QuickSwap_TakesFullestMag_AndReusesItsPouch()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 12, true); l.QuickSwap(r); // une poche : 12
            l.ForceState(r, 5, true);
            var fullest = l.Magazines.Where(m => m.Where == MagLocation.Chest && m.Type == AmmoType.Rifle556)
                .OrderByDescending(m => m.Rounds).First();
            int pouch = fullest.Slot;
            l.QuickSwap(r);
            Assert.AreEqual(30, l.LoadedRounds(r));
            Assert.AreEqual(pouch, l.Magazines.Single(m => m.Where == MagLocation.Chest && m.Type == AmmoType.Rifle556 && m.Rounds == 5).Slot);
        }

        [Test]
        public void QuickSwap_Refused_WhenNoFullerMagOnChest()
        {
            var l = New(); var p = W(WeaponId.Pistol);
            foreach (var m in l.Magazines.Where(m => m.Type == AmmoType.Pistol9 && m.Where == MagLocation.Chest)) m.Rounds = 3;
            l.ForceState(p, 3, true);
            Assert.IsFalse(l.CanQuickSwap(p));
            Assert.IsFalse(l.QuickSwap(p));
            Assert.AreEqual(3, l.LoadedRounds(p));
            Assert.AreEqual(6, l.ChestRounds(AmmoType.Pistol9));
        }

        [Test]
        public void QuickSwap_Empty_RechambersFromNewMag()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false);
            Assert.IsTrue(l.Chamber(r).BoltLocked);
            Assert.IsTrue(l.QuickSwap(r));
            Assert.AreEqual(29, l.LoadedRounds(r));
            Assert.IsTrue(l.Chamber(r).Chambered);
            Assert.IsFalse(l.Chamber(r).BoltLocked);
        }

        [Test]
        public void QuickSwap_TotalRoundsConserved_Real()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 7, true);
            int before = 7 + 1 + l.ChestRounds(AmmoType.Rifle556);
            l.QuickSwap(r);
            Assert.AreEqual(before, l.LoadedRounds(r) + 1 + l.ChestRounds(AmmoType.Rifle556));
        }

        [Test]
        public void QuickSwap_Creative_FreshMag_ChestUntouched()
        {
            var l = New(GameMode.Creative); var r = W(WeaponId.Rifle); l.ForceState(r, 3, true);
            var old = l.Chamber(r).Inserted;
            Assert.IsTrue(l.QuickSwap(r));
            Assert.AreEqual(30, l.LoadedRounds(r));
            Assert.IsFalse(l.Chamber(r).Inserted.Equals(old));
            Assert.IsFalse(l.Magazines.Any(m => m.Id.Equals(old)));
            Assert.AreEqual(30, l.ChestRounds(AmmoType.Rifle556));
        }

        /// <summary>Le miroir (sans allocateur) répond comme l'hôte en créatif ; seul l'hôte crée le chargeur neuf.</summary>
        [Test]
        public void Mirror_Creative_CanQuickSwap()
        {
            var settings = new AmmoSettings { Mode = GameMode.Creative };
            var host = New(settings); var r = W(WeaponId.Rifle); host.ForceState(r, 10, true);
            var mirror = new MagazineLedger(settings, null);
            mirror.Restore(host.Magazines.Select(m => MagazineNet.From(m).ToState()),
                host.Chambers.Select(c => ChamberNet.From(c).ToState()), host.ChestShells);
            Assert.IsTrue(host.CanQuickSwap(r));
            Assert.IsTrue(mirror.CanQuickSwap(r), "B accepté chez le propriétaire");
            Assert.IsFalse(mirror.QuickSwap(r), "le miroir ne fabrique pas de chargeur");
        }

        [Test]
        public void QuickSwap_Creative_Refused_WhenInsertedFull()
        {
            var l = New(GameMode.Creative); var r = W(WeaponId.Rifle); l.ForceState(r, 30, true);
            Assert.IsFalse(l.QuickSwap(r));
        }

        [Test]
        public void QuickSwap_Shotgun_LoadsShellsFromChest()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 2, true);
            Assert.IsTrue(l.QuickSwap(s));
            Assert.AreEqual(7, l.Chamber(s).TubeRounds, "tube de 7 (+ 1 chambrée)");
            Assert.AreEqual(3, l.ChestShells);
        }

        /// <summary>Pompe neuve : 7 + 1, tube déjà plein (décision de utilisateur-52, relecture point 3).</summary>
        [Test]
        public void QuickSwap_NewShotgun_Refused()
        {
            Assert.IsFalse(New().CanQuickSwap(W(WeaponId.Shotgun)));
        }

        [Test]
        public void QuickSwap_Shotgun_Refused_WhenTubeFullOrNoShells()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 7, true);
            Assert.IsFalse(l.QuickSwap(s), "tube plein");
            var empty = New(new AmmoSettings { StartShells = 0 }); empty.ForceState(s, 2, true);
            Assert.IsFalse(empty.QuickSwap(s), "plus de cartouches");
        }

        [Test]
        public void RefillAll_RestoresNewState()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false); l.QuickSwap(r); l.RefillAll();
            Assert.AreEqual(29, l.LoadedRounds(r));
            Assert.AreEqual(90, l.ChestRounds(AmmoType.Rifle556));
            Assert.AreEqual(3 + 8, l.Magazines.Count, "aucun chargeur en trop");
        }
    }
}
