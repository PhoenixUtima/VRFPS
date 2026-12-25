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
            Assert.AreEqual(4 + 10, l.Magazines.Count, "4 insérés + 3 + 3 + 2 + 2 en poche");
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
            Assert.AreEqual(4 + 10, l.Magazines.Count);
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
        public void Shotgun_FeedsFromTube_WhenPumped()
        {
            var l = New(); var s = W(WeaponId.Shotgun);
            Assert.IsTrue(l.ConsumeShot(s));
            l.Rack(s);
            Assert.AreEqual(6, l.Chamber(s).TubeRounds);
        }

        // --- E8 : fusil à pompe manœuvré à la main, cartouches tenues en main ---

        [Test]
        public void Shotgun_Shot_LeavesSpentCase_NoFeed()
        {
            var l = New(); var s = W(WeaponId.Shotgun);
            Assert.IsTrue(l.ConsumeShot(s));
            var c = l.Chamber(s);
            Assert.IsFalse(c.Chambered);
            Assert.IsTrue(c.Spent);
            Assert.IsFalse(c.BoltLocked);
            Assert.AreEqual(7, c.TubeRounds);
            Assert.IsFalse(l.ConsumeShot(s), "second tir sans pomper refusé");
        }

        [Test]
        public void Rack_Shotgun_AfterShot_EjectsSpentAndFeeds()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ConsumeShot(s);
            var r = l.Rack(s);
            Assert.IsTrue(r.EjectedSpent);
            Assert.IsFalse(r.EjectedLive);
            Assert.IsTrue(r.Chambered);
            Assert.IsFalse(l.Chamber(s).Spent);
            Assert.AreEqual(6, l.Chamber(s).TubeRounds);
        }

        [Test]
        public void Rack_Shotgun_ChamberedLive_LosesOne()
        {
            var l = New(); var s = W(WeaponId.Shotgun);
            var r = l.Rack(s);
            Assert.IsTrue(r.EjectedLive);
            Assert.IsFalse(r.EjectedSpent);
            Assert.IsTrue(r.Chambered);
            Assert.AreEqual(6, l.Chamber(s).TubeRounds);
        }

        [Test]
        public void Rack_Shotgun_EmptyTube_NeverLocksOpen()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 0, true); l.ConsumeShot(s);
            var r = l.Rack(s);
            Assert.IsFalse(r.Chambered);
            Assert.IsFalse(l.Chamber(s).BoltLocked);
            Assert.IsFalse(l.Chamber(s).Spent);
        }

        [Test]
        public void Rifle_Shot_StillAutoFeeds()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ConsumeShot(r);
            Assert.IsTrue(l.Chamber(r).Chambered);
            Assert.IsFalse(l.Chamber(r).Spent);
        }

        [Test]
        public void RefillAll_ClearsSpentCase()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ConsumeShot(s); l.RefillAll();
            Assert.IsFalse(l.Chamber(s).Spent);
            Assert.IsTrue(l.Chamber(s).Chambered);
        }

        [Test]
        public void TakeShell_Real_TakesFromChest_OnePerHand()
        {
            var l = New(); Assert.AreEqual(8, l.ChestShells);
            Assert.IsTrue(l.TakeShell(HandSide.Left));
            Assert.AreEqual(7, l.ChestShells);
            Assert.IsTrue(l.ShellInHand(HandSide.Left));
            Assert.IsFalse(l.ShellInHand(HandSide.Right));
            Assert.IsFalse(l.TakeShell(HandSide.Left), "une à la fois");
            Assert.AreEqual(1, l.ShellHands);
            Assert.IsTrue(l.TakeShell(HandSide.Right));
            Assert.AreEqual(3, l.ShellHands);
        }

        [Test]
        public void TakeShell_Refused_WhenChestEmpty()
        {
            var l = New(new AmmoSettings { StartShells = 0 });
            Assert.IsFalse(l.TakeShell(HandSide.Left));
            Assert.AreEqual(0, l.ShellHands);
        }

        [Test]
        public void TakeShell_Refused_WhenHandHoldsMag_AndMagRefused_WhenHandHoldsShell()
        {
            var l = New();
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
            Assert.IsFalse(l.TakeShell(HandSide.Left), "main qui tient un chargeur");
            Assert.IsTrue(l.TakeShell(HandSide.Right));
            Assert.IsFalse(l.TakeFromChest(AmmoType.Rifle556, HandSide.Right), "main qui tient une cartouche");
        }

        [Test]
        public void TakeShell_Creative_ChestUnchanged()
        {
            var l = New(GameMode.Creative); int n = l.ChestShells;
            Assert.IsTrue(l.TakeShell(HandSide.Left));
            Assert.AreEqual(n, l.ChestShells);
        }

        [Test]
        public void LoadShell_AddsToTube_HandEmpty()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 5, true); l.TakeShell(HandSide.Left);
            Assert.IsTrue(l.LoadShell(s, HandSide.Left));
            Assert.AreEqual(6, l.Chamber(s).TubeRounds);
            Assert.IsFalse(l.ShellInHand(HandSide.Left));
        }

        [Test]
        public void LoadShell_TubeFull_StaysInHand()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.TakeShell(HandSide.Left);
            Assert.IsFalse(l.LoadShell(s, HandSide.Left));
            Assert.IsTrue(l.ShellInHand(HandSide.Left));
            Assert.AreEqual(7, l.Chamber(s).TubeRounds);
        }

        [Test]
        public void LoadShell_Refused_ForMagWeaponOrNoShell()
        {
            var l = New(); var s = W(WeaponId.Shotgun); l.ForceState(s, 3, true);
            Assert.IsFalse(l.LoadShell(s, HandSide.Left), "main vide");
            l.TakeShell(HandSide.Left);
            Assert.IsFalse(l.LoadShell(W(WeaponId.Rifle), HandSide.Left), "arme à chargeur");
            Assert.IsTrue(l.ShellInHand(HandSide.Left));
        }

        [Test]
        public void ReturnShell_BackToChest_DropShell_FallsPickable()
        {
            var l = New(); l.TakeShell(HandSide.Left); l.TakeShell(HandSide.Right);
            Assert.IsTrue(l.ReturnShell(HandSide.Left));
            Assert.AreEqual(7, l.ChestShells);
            Assert.IsTrue(l.DropShell(HandSide.Right));
            Assert.AreEqual(7, l.ChestShells);
            Assert.AreEqual(1, l.LooseRounds(AmmoType.Shell12), "tombée au sol, ramassable (demande utilisateur)");
            Assert.AreEqual(0, l.ShellHands);
            Assert.IsFalse(l.ReturnShell(HandSide.Left), "plus rien en main");
            Assert.IsFalse(l.DropShell(HandSide.Right));
        }

        [Test]
        public void Restore_KeepsShellHands()
        {
            var l = New(); l.TakeShell(HandSide.Right);
            var m = new MagazineLedger(l.Settings, null);
            m.Restore(l.Magazines, l.Chambers, l.ChestShells, l.ShellHands);
            Assert.IsTrue(m.ShellInHand(HandSide.Right));
            Assert.IsFalse(m.ShellInHand(HandSide.Left));
        }

        [Test]
        public void UnknownWeapon_Refused()
        {
            Assert.IsFalse(New().ConsumeShot(ItemId.Make(1, ItemCreator.Owner, 99)));
        }

        // --- E4 : retirer et insérer à la main ---

        [Test]
        public void TakeFromWeapon_RequiresSafe_WhenRoundsLeft()
        {
            var l = New(); var r = W(WeaponId.Rifle);
            Assert.IsFalse(l.TakeFromWeapon(r, HandSide.Left, safe: false));
            Assert.IsTrue(l.TakeFromWeapon(r, HandSide.Left, safe: true));
            Assert.AreEqual(29, l.InHand(HandSide.Left).Rounds);
            Assert.IsTrue(l.Chamber(r).Inserted.IsNone);
            Assert.IsTrue(l.Chamber(r).Chambered, "rechargement tactique : la chambre reste");
        }

        [Test]
        public void TakeFromWeapon_EmptyMag_NoSafeNeeded()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false);
            Assert.IsTrue(l.TakeFromWeapon(r, HandSide.Left, safe: false));
        }

        [Test]
        public void TakeFromWeapon_Refused_HandFull_NoMag_Tube()
        {
            var l = New(); var r = W(WeaponId.Rifle);
            l.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
            Assert.IsFalse(l.TakeFromWeapon(r, HandSide.Left, true), "main déjà chargée");
            Assert.IsTrue(l.TakeFromWeapon(r, HandSide.Right, true));
            Assert.IsFalse(l.TakeFromWeapon(r, HandSide.Right, true), "plus de chargeur engagé");
            Assert.IsFalse(l.TakeFromWeapon(W(WeaponId.Shotgun), HandSide.Right, true), "tube");
        }

        [Test]
        public void Insert_Rifle_DoesNotChamber_BoltStaysLocked()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false);
            l.TakeFromWeapon(r, HandSide.Right, false);
            l.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
            Assert.IsTrue(l.Insert(r, HandSide.Left));
            Assert.IsNull(l.InHand(HandSide.Left));
            Assert.AreEqual(new AmmoState(30, false, 60), l.View(r), "levier d'armement à tirer (E10)");
            Assert.IsTrue(l.Chamber(r).BoltLocked);
        }

        [Test]
        public void LockOpen_EjectsChambered_LocksEmpty()
        {
            var l = New(); var p = W(WeaponId.Pistol);
            var r = l.LockOpen(p);
            Assert.IsTrue(r.EjectedLive, "la balle chambrée part");
            Assert.IsFalse(r.Chambered);
            Assert.IsFalse(l.Chamber(p).Chambered);
            Assert.IsTrue(l.Chamber(p).BoltLocked);
            Assert.AreEqual(14, l.LoadedRounds(p), "rien ne remonte du chargeur");
        }

        [Test]
        public void LockOpen_RefusedForPumpAndBolt()
        {
            var l = New();
            foreach (var id in new[] { WeaponId.Shotgun, WeaponId.Sniper })
            {
                var w = W(id);
                Assert.IsFalse(l.LockOpen(w).EjectedLive, id.ToString());
                Assert.IsTrue(l.Chamber(w).Chambered, id + " : inchangée");
                Assert.IsFalse(l.Chamber(w).BoltLocked);
            }
        }

        [Test]
        public void ReleaseLock_FeedsAndUnlocks()
        {
            var l = New(); var r = W(WeaponId.Rifle);
            l.LockOpen(r);
            var res = l.ReleaseLock(r);
            Assert.IsTrue(res.Chambered);
            Assert.IsFalse(l.Chamber(r).BoltLocked);
            Assert.AreEqual(28, l.LoadedRounds(r));
        }

        [Test]
        public void ReleaseLock_EmptyMag_GoesForwardEmpty()
        {
            var l = New(); var p = W(WeaponId.Pistol); l.ForceState(p, 0, false);
            Assert.IsTrue(l.Chamber(p).BoltLocked);
            Assert.IsFalse(l.ReleaseLock(p).Chambered);
            Assert.IsFalse(l.Chamber(p).BoltLocked, "libérée, elle avance même à vide");
        }

        [Test]
        public void ReleaseLock_NotLocked_DoesNothing()
        {
            var l = New(); var p = W(WeaponId.Pistol);
            Assert.IsFalse(l.ReleaseLock(p).Chambered);
            Assert.IsTrue(l.Chamber(p).Chambered, "balle chambrée intacte");
            Assert.AreEqual(14, l.LoadedRounds(p));
        }

        [Test]
        public void Insert_Pistol_DoesNotChamber_SlideStaysLocked()
        {
            var l = New(); var p = W(WeaponId.Pistol); l.ForceState(p, 0, false);
            Assert.IsTrue(l.Chamber(p).BoltLocked);
            l.TakeFromWeapon(p, HandSide.Right, false);
            l.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
            Assert.IsTrue(l.Insert(p, HandSide.Left));
            Assert.AreEqual(new AmmoState(15, false, 15), l.View(p), "culasse à armer à la main");
            Assert.IsTrue(l.Chamber(p).BoltLocked);
        }

        [Test]
        public void Insert_Sniper_DoesNotChamber_BoltNeverLocks()
        {
            var l = New(); var w = W(WeaponId.Sniper); l.ForceState(w, 0, false);
            Assert.IsFalse(l.Chamber(w).BoltLocked, "verrou : jamais bloqué ouvert");
            l.TakeFromWeapon(w, HandSide.Right, false);
            l.TakeFromChest(AmmoType.Sniper308, HandSide.Left);
            Assert.IsTrue(l.Insert(w, HandSide.Left));
            Assert.IsFalse(l.Chamber(w).Chambered, "verrou à manœuvrer (E9)");
            Assert.IsFalse(l.Chamber(w).BoltLocked);
        }

        [Test]
        public void Sniper_Shot_LeavesSpentCase_RackFeeds_LastNeverLocks()
        {
            var l = New(); var w = W(WeaponId.Sniper); l.ForceState(w, 1, true);
            Assert.IsTrue(l.ConsumeShot(w));
            Assert.IsTrue(l.Chamber(w).Spent);
            Assert.IsFalse(l.ConsumeShot(w), "second tir sans manœuvrer refusé");
            var r = l.Rack(w);
            Assert.IsTrue(r.EjectedSpent);
            Assert.IsTrue(r.Chambered);
            l.ConsumeShot(w);
            r = l.Rack(w);
            Assert.IsFalse(r.Chambered);
            Assert.IsFalse(l.Chamber(w).BoltLocked, "chargeur vide : le verrou se referme quand même");
        }

        [Test]
        public void Rack_Chambered_EjectsLiveRound_FeedsNext()
        {
            var l = New(); var p = W(WeaponId.Pistol);
            var r = l.Rack(p);
            Assert.IsTrue(r.EjectedLive);
            Assert.IsTrue(r.Chambered);
            Assert.AreEqual(new AmmoState(13, true, 30), l.View(p), "balle éjectée perdue");
        }

        [Test]
        public void Rack_EmptyChamber_FeedsFromMag_Unlocks()
        {
            var l = New(); var p = W(WeaponId.Pistol); l.ForceState(p, 15, false);
            l.Chamber(p).BoltLocked = true;
            var r = l.Rack(p);
            Assert.IsFalse(r.EjectedLive);
            Assert.IsTrue(r.Chambered);
            Assert.AreEqual(new AmmoState(14, true, 30), l.View(p));
            Assert.IsFalse(l.Chamber(p).BoltLocked);
        }

        [Test]
        public void Rack_EmptyMag_StaysLockedOpen()
        {
            var l = New(); var p = W(WeaponId.Pistol); l.ForceState(p, 0, false);
            var r = l.Rack(p);
            Assert.IsFalse(r.Chambered);
            Assert.IsTrue(l.Chamber(p).BoltLocked);
        }

        [Test]
        public void Rack_NoMag_EjectsRound_SlideCloses()
        {
            var l = New(); var p = W(WeaponId.Pistol);
            l.TakeFromWeapon(p, HandSide.Right, true);
            var r = l.Rack(p);
            Assert.IsTrue(r.EjectedLive);
            Assert.IsFalse(r.Chambered);
            Assert.IsFalse(l.Chamber(p).BoltLocked, "pas de chargeur vide pour retenir la culasse");
            Assert.IsFalse(l.ConsumeShot(p));
        }

        [Test]
        public void Rack_UnknownWeapon_Nothing()
        {
            var l = New();
            var r = l.Rack(new ItemIdAllocator(9, ItemCreator.Host).Next());
            Assert.IsFalse(r.EjectedLive || r.Chambered);
        }

        [Test]
        public void Insert_Refused_WrongType()
        {
            var l = New(); var r = W(WeaponId.Rifle);
            l.TakeFromWeapon(r, HandSide.Right, true);
            l.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
            Assert.IsFalse(l.Insert(r, HandSide.Left));
            Assert.IsNotNull(l.InHand(HandSide.Left));
        }

        [Test]
        public void Insert_Refused_WhenMagInserted()
        {
            var l = New(); var r = W(WeaponId.Rifle);
            l.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
            Assert.IsFalse(l.Insert(r, HandSide.Left));
            Assert.IsNotNull(l.InHand(HandSide.Left));
        }

        /// <summary>L'ancien échange B, fait à la main : le chargeur à moitié vide garde ses balles.</summary>
        [Test]
        public void ManualReload_KeepsRounds()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 12, true);
            var old = l.Chamber(r).Inserted;
            int before = 12 + 1 + l.ChestRounds(AmmoType.Rifle556);
            Assert.IsTrue(l.TakeFromWeapon(r, HandSide.Left, true));
            Assert.IsTrue(l.StoreInChest(HandSide.Left));
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
            Assert.IsTrue(l.Insert(r, HandSide.Left));
            Assert.AreEqual(30, l.LoadedRounds(r));
            Assert.AreEqual(12, l.Magazines.Single(m => m.Id.Equals(old)).Rounds);
            Assert.AreEqual(before, l.LoadedRounds(r) + 1 + l.ChestRounds(AmmoType.Rifle556));
        }

        [Test]
        public void RefillAll_RestoresNewState()
        {
            var l = New(); var r = W(WeaponId.Rifle); l.ForceState(r, 0, false); l.RefillAll();
            Assert.AreEqual(29, l.LoadedRounds(r));
            Assert.AreEqual(90, l.ChestRounds(AmmoType.Rifle556));
            Assert.AreEqual(4 + 10, l.Magazines.Count, "aucun chargeur en trop");
        }

        // --- E3 : prendre, ranger, lâcher, ramasser ---

        [Test]
        public void Take_FullestMag_ToHand_RanksCompacted()
        {
            var l = New(); var p = l.PouchMags(AmmoType.Rifle556); p[0].Rounds = 10; p[2].Rounds = 20; var fullest = p[1];
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
            Assert.AreSame(fullest, l.InHand(HandSide.Left));
            Assert.AreEqual(MagLocation.Hand, fullest.Where);
            CollectionAssert.AreEqual(new[] { 0, 1 }, l.PouchMags(AmmoType.Rifle556).Select(m => m.Slot));
        }

        [Test]
        public void ToFill_FinishesTheStartedOne_AndThatOneIsTaken()
        {
            var l = New(); var p = l.PouchMags(AmmoType.Rifle556);
            Assert.IsNull(l.ToFill(AmmoType.Rifle556), "tous pleins");
            p[0].Rounds = 0; p[2].Rounds = 12;
            Assert.AreSame(p[2], l.ToFill(AmmoType.Rifle556));
            Assert.AreSame(p[0], l.ToFill(AmmoType.Rifle556, p[2].Id), "celui-là est déjà pris");
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left, p[2].Id));
            Assert.AreSame(p[2], l.InHand(HandSide.Left));
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Right, new ItemId(9999)), "introuvable : le plus plein");
            Assert.AreSame(p[1], l.InHand(HandSide.Right));
        }

        [Test]
        public void BoxRound_GoesFromTheHandIntoTheMagazine_OneByOne()
        {
            var l = New(); var m = l.PouchMags(AmmoType.Pistol9)[0]; m.Rounds = m.Capacity - 1;
            l.TakeFromChest(AmmoType.Pistol9, HandSide.Left, m.Id);
            Assert.IsFalse(l.BoxRound(HandSide.Left, AmmoType.Pistol9), "cette main tient le chargeur");
            Assert.IsTrue(l.BoxRound(HandSide.Right, AmmoType.Pistol9));
            Assert.IsFalse(l.BoxRound(HandSide.Right, AmmoType.Pistol9), "une à la fois");
            Assert.IsTrue(l.ReturnRound(HandSide.Right, HandSide.Left));
            Assert.AreEqual(m.Capacity, m.Rounds);
            Assert.IsTrue(l.BoxRound(HandSide.Right, AmmoType.Pistol9));
            Assert.IsFalse(l.ReturnRound(HandSide.Right, HandSide.Left), "plein");
        }

        [Test]
        public void Take_Refused_WhenHandFull_OrPouchEmpty()
        {
            var l = New(); l.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
            Assert.IsFalse(l.TakeFromChest(AmmoType.Pistol9, HandSide.Left), "main déjà chargée");
            l.TakeFromChest(AmmoType.Pistol9, HandSide.Right);
            l.Drop(HandSide.Left);
            Assert.IsFalse(l.TakeFromChest(AmmoType.Pistol9, HandSide.Left), "poche vide");
        }

        [Test]
        public void Store_KeepsRounds_AtEndOfPouch()
        {
            var l = New(); l.TakeFromChest(AmmoType.Rifle556, HandSide.Left); var m = l.InHand(HandSide.Left); m.Rounds = 12;
            Assert.IsTrue(l.StoreInChest(HandSide.Left));
            Assert.AreEqual(MagLocation.Chest, m.Where);
            Assert.AreEqual(2, m.Slot);
            Assert.AreEqual(12, m.Rounds);
            Assert.IsNull(l.InHand(HandSide.Left));
        }

        [Test]
        public void Store_Refused_WhenPouchFull()
        {
            var l = New(new AmmoSettings { RifleMags = 5 });
            var sixth = l.Magazines.First(m => m.Where == MagLocation.InWeapon && m.Type == AmmoType.Rifle556);
            sixth.Where = MagLocation.Hand; sixth.Slot = (int)HandSide.Left; // le chargeur inséré, mis en main
            Assert.IsFalse(l.StoreInChest(HandSide.Left));
            Assert.AreSame(sixth, l.InHand(HandSide.Left));
        }

        [Test]
        public void Drop_ThenPickUp_KeepsRounds()
        {
            var l = New(); l.TakeFromChest(AmmoType.Sniper308, HandSide.Right); var m = l.InHand(HandSide.Right); m.Rounds = 3;
            Assert.AreSame(m, l.Drop(HandSide.Right));
            Assert.AreEqual(MagLocation.Dropped, m.Where);
            Assert.IsNull(l.InHand(HandSide.Right));
            Assert.IsTrue(l.PickUp(m.Id, HandSide.Left));
            Assert.AreSame(m, l.InHand(HandSide.Left));
            Assert.AreEqual(3, m.Rounds);
            Assert.IsFalse(l.PickUp(m.Id, HandSide.Right), "n'est plus au sol");
        }

        [Test]
        public void DroppedOldestFirst_FollowsDropOrder_RemoveForgets()
        {
            var l = New(); l.TakeFromChest(AmmoType.Rifle556, HandSide.Left); var a = l.Drop(HandSide.Left);
            l.TakeFromChest(AmmoType.Pistol9, HandSide.Left); var b = l.Drop(HandSide.Left);
            CollectionAssert.AreEqual(new[] { a, b }, l.DroppedOldestFirst());
            Assert.IsTrue(l.Remove(a.Id));
            CollectionAssert.AreEqual(new[] { b }, l.DroppedOldestFirst());
            Assert.IsFalse(l.Magazines.Contains(a), "le chargeur disparu emporte ses balles");
        }

        [Test]
        public void Creative_TakeNeverEmptiesPouch_StoreRemovesMag()
        {
            var l = New(GameMode.Creative); int n = l.Magazines.Count; var pouch = l.PouchMags(AmmoType.Rifle556)[0];
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
            Assert.AreNotSame(pouch, l.InHand(HandSide.Left));
            Assert.AreEqual(30, l.InHand(HandSide.Left).Rounds);
            Assert.AreEqual(1, l.PouchMags(AmmoType.Rifle556).Count);
            Assert.AreEqual(n + 1, l.Magazines.Count);
            Assert.IsTrue(l.StoreInChest(HandSide.Left));
            Assert.AreEqual(n, l.Magazines.Count, "aucune accumulation");
        }

        [Test]
        public void Mirror_CannotCreateCreativeMag()
        {
            var src = New(GameMode.Creative); var mirror = new MagazineLedger(src.Settings, null);
            mirror.Restore(src.Magazines, src.Chambers, src.ChestShells);
            Assert.IsFalse(mirror.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
        }
    }
}
