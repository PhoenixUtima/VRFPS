using NUnit.Framework;
using VRFPS.Core;
using static VRFPS.Tests.MagazineLedgerTests;

namespace VRFPS.Tests
{
    /// <summary>
    /// Cartouches à l'unité (E11) : chargeur en main + B → la cartouche du dessus tombe ; ramassée, elle se chambre dans
    /// une arme sans chargeur, retourne dans un chargeur tenu, ou retombe.
    /// </summary>
    public class LooseRoundTests
    {
        /// <summary>Main droite : le chargeur de fusil d'assaut le plus plein du plastron.</summary>
        static MagazineState RifleMagInRight(MagazineLedger l)
        {
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, HandSide.Right));
            return l.InHand(HandSide.Right);
        }

        [Test]
        public void Strip_TakesTopRound_ItFalls()
        {
            var l = New();
            var m = RifleMagInRight(l);
            int before = m.Rounds;
            Assert.IsTrue(l.StripRound(HandSide.Right, out var type));
            Assert.AreEqual(AmmoType.Rifle556, type);
            Assert.AreEqual(before - 1, m.Rounds);
            Assert.AreEqual(1, l.LooseRounds(AmmoType.Rifle556));
            Assert.IsNull(l.RoundInHand(HandSide.Right), "elle tombe, pas dans la main");
        }

        [Test]
        public void Strip_Refused_EmptyOrNoMag()
        {
            var l = New();
            Assert.IsFalse(l.StripRound(HandSide.Right, out _), "pas de chargeur");
            var m = RifleMagInRight(l);
            m.Rounds = 0;
            Assert.IsFalse(l.StripRound(HandSide.Right, out _), "vide");
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Rifle556));
        }

        [Test]
        public void Pick_NeedsLooseRound_AndFreeHand()
        {
            var l = New();
            Assert.IsFalse(l.PickRound(HandSide.Left, AmmoType.Rifle556), "aucune au sol");
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsFalse(l.PickRound(HandSide.Right, AmmoType.Rifle556), "main qui tient un chargeur");
            Assert.IsFalse(l.PickRound(HandSide.Left, AmmoType.Pistol9), "pas de 9 mm au sol");
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.AreEqual(AmmoType.Rifle556, l.RoundInHand(HandSide.Left));
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Rifle556));
            Assert.IsFalse(l.PickRound(HandSide.Left, AmmoType.Rifle556), "une seule par main");
        }

        [Test]
        public void HandWithRound_CannotTakeMagOrShell()
        {
            var l = New();
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.IsFalse(l.TakeFromChest(AmmoType.Rifle556, HandSide.Left));
            Assert.IsFalse(l.TakeShell(HandSide.Left));
        }

        /// <summary>Fusil d'assaut sans chargeur, chambre vide, culasse fermée ; une cartouche 5,56 dans la main gauche.</summary>
        static ItemId RifleNoMag_RoundInLeft(MagazineLedger l)
        {
            var rifle = W(WeaponId.Rifle);
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.IsTrue(l.StoreInChest(HandSide.Right));
            Assert.IsTrue(l.TakeFromWeapon(rifle, HandSide.Right, true));
            Assert.IsTrue(l.StoreInChest(HandSide.Right));
            var c = l.Chamber(rifle);
            c.Chambered = false;
            c.BoltLocked = false;
            return rifle;
        }

        // Demande utilisateur 2026-12-10 : « pour pouvoir mettre une balle seule la culasse doit être reculée (et
        // bloquée) puis relockée puis ensuite tirer ».
        [Test]
        public void Chamber_BoltClosed_Refused()
        {
            var l = New();
            var rifle = RifleNoMag_RoundInLeft(l);
            Assert.IsFalse(l.ChamberRound(rifle, HandSide.Left), "culasse fermée : pas d'accès à la chambre");
            Assert.AreEqual(AmmoType.Rifle556, l.RoundInHand(HandSide.Left));
        }

        [Test]
        public void Chamber_BoltLocked_RoundPlaced_ReleaseThenFire()
        {
            var l = New();
            var rifle = RifleNoMag_RoundInLeft(l);
            l.Chamber(rifle).BoltLocked = true;
            Assert.IsTrue(l.ChamberRound(rifle, HandSide.Left));
            var c = l.Chamber(rifle);
            Assert.IsTrue(c.Chambered);
            Assert.IsTrue(c.BoltLocked, "la culasse reste bloquée en arrière");
            Assert.IsFalse(l.ConsumeShot(rifle), "culasse ouverte : pas de tir");
            Assert.IsTrue(c.Chambered, "la balle reste");
            var r = l.ReleaseLock(rifle);
            Assert.IsTrue(r.Chambered);
            Assert.IsFalse(c.BoltLocked, "culasse relâchée");
            Assert.IsTrue(l.ConsumeShot(rifle), "elle part");
            Assert.IsTrue(c.BoltLocked, "puis culasse bloquée, sans chargeur");
        }

        [Test]
        public void Chamber_BoltLocked_RackClosesOnPlacedRound()
        {
            var l = New();
            var rifle = RifleNoMag_RoundInLeft(l);
            l.Chamber(rifle).BoltLocked = true;
            Assert.IsTrue(l.ChamberRound(rifle, HandSide.Left));
            var r = l.Rack(rifle);
            Assert.IsFalse(r.EjectedLive, "culasse déjà en arrière : rien n'est extrait");
            Assert.IsTrue(r.Chambered);
            Assert.IsFalse(l.Chamber(rifle).BoltLocked);
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Rifle556));
        }

        [Test]
        public void Chamber_BoltLocked_LockOpenAgain_KeepsRound()
        {
            var l = New();
            var rifle = RifleNoMag_RoundInLeft(l);
            l.Chamber(rifle).BoltLocked = true;
            Assert.IsTrue(l.ChamberRound(rifle, HandSide.Left));
            var r = l.LockOpen(rifle);
            Assert.IsFalse(r.EjectedLive);
            Assert.IsTrue(l.Chamber(rifle).Chambered);
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Rifle556));
        }

        [Test]
        public void Chamber_Sniper_BoltOpen_StaysOpenUntilClosed()
        {
            var l = New();
            var sniper = W(WeaponId.Sniper);
            Assert.IsTrue(l.TakeFromWeapon(sniper, HandSide.Right, true));
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Sniper308));
            l.Chamber(sniper).Chambered = false;
            Assert.IsTrue(l.ChamberRound(sniper, HandSide.Left), "verrou ouvert (vérifié chez le joueur)");
            var c = l.Chamber(sniper);
            Assert.IsTrue(c.BoltLocked, "verrou encore ouvert, balle posée");
            Assert.IsFalse(l.ConsumeShot(sniper));
            var r = l.Rack(sniper);
            Assert.IsFalse(r.EjectedLive, "fermer le verrou pousse la balle, sans l'éjecter");
            Assert.IsTrue(c.Chambered);
            Assert.IsFalse(c.BoltLocked);
            Assert.IsTrue(l.ConsumeShot(sniper));
        }

        [Test]
        public void Chamber_WeaponWithoutMag_ChambersAndCloses()
        {
            var l = New();
            var rifle = W(WeaponId.Rifle);
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.IsFalse(l.ChamberRound(rifle, HandSide.Left), "chargeur engagé : refusé");
            Assert.IsTrue(l.StoreInChest(HandSide.Right));
            l.ForceState(rifle, 0, false);
            Assert.IsTrue(l.TakeFromWeapon(rifle, HandSide.Right, true));
            Assert.IsTrue(l.Chamber(rifle).BoltLocked);
            Assert.IsTrue(l.ChamberRound(rifle, HandSide.Left));
            var c = l.Chamber(rifle);
            Assert.IsTrue(c.Chambered);
            Assert.IsNull(l.RoundInHand(HandSide.Left));
            l.ReleaseLock(rifle);
            Assert.IsTrue(l.ConsumeShot(rifle), "elle part");
            Assert.IsTrue(l.Chamber(rifle).BoltLocked, "puis culasse bloquée, sans chargeur");
        }

        [Test]
        public void Chamber_Refused_WrongAmmo_Chambered_OrShotgun()
        {
            var l = New();
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.IsTrue(l.StoreInChest(HandSide.Right));
            var pistol = W(WeaponId.Pistol);
            Assert.IsTrue(l.TakeFromWeapon(pistol, HandSide.Right, true));
            Assert.IsTrue(l.StoreInChest(HandSide.Right));
            l.Chamber(pistol).Chambered = false;
            Assert.IsFalse(l.ChamberRound(pistol, HandSide.Left), "5,56 dans le pistolet");
            var rifle = W(WeaponId.Rifle);
            Assert.IsTrue(l.TakeFromWeapon(rifle, HandSide.Right, true));
            Assert.IsTrue(l.Chamber(rifle).Chambered);
            Assert.IsFalse(l.ChamberRound(rifle, HandSide.Left), "chambre déjà pleine");
            Assert.IsFalse(l.ChamberRound(W(WeaponId.Shotgun), HandSide.Left));
            Assert.AreEqual(AmmoType.Rifle556, l.RoundInHand(HandSide.Left), "toujours en main");
        }

        [Test]
        public void Return_IntoHeldMag_NotFull()
        {
            var l = New();
            var m = RifleMagInRight(l);
            int full = m.Rounds;
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.IsTrue(l.ReturnRound(HandSide.Left, HandSide.Right));
            Assert.AreEqual(full, m.Rounds);
            Assert.IsNull(l.RoundInHand(HandSide.Left));
            Assert.IsFalse(l.ReturnRound(HandSide.Left, HandSide.Right), "plus rien en main");
        }

        [Test]
        public void Return_Refused_FullOrWrongType()
        {
            var l = New();
            var m = RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            m.Rounds = m.Capacity;
            Assert.IsFalse(l.ReturnRound(HandSide.Left, HandSide.Right), "plein");
            Assert.IsTrue(l.StoreInChest(HandSide.Right));
            Assert.IsTrue(l.TakeFromChest(AmmoType.Pistol9, HandSide.Right));
            l.InHand(HandSide.Right).Rounds = 3;
            Assert.IsFalse(l.ReturnRound(HandSide.Left, HandSide.Right), "chargeur de 9 mm");
        }

        [Test]
        public void Drop_FallsAgain_StillPickable()
        {
            var l = New();
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            Assert.IsTrue(l.DropRound(HandSide.Left, out var type));
            Assert.AreEqual(AmmoType.Rifle556, type);
            Assert.AreEqual(1, l.LooseRounds(AmmoType.Rifle556));
            Assert.IsNull(l.RoundInHand(HandSide.Left));
            Assert.IsFalse(l.DropRound(HandSide.Left, out _));
        }

        [Test]
        public void RoundHands_RestoredInMirror()
        {
            var l = New();
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            var mirror = new MagazineLedger(new AmmoSettings(), null);
            mirror.Restore(l.Magazines, l.Chambers, l.ChestShells, l.ShellHands, l.RoundHands);
            Assert.AreEqual(AmmoType.Rifle556, mirror.RoundInHand(HandSide.Left));
            Assert.IsNull(mirror.RoundInHand(HandSide.Right));
        }

        [Test]
        public void Rack_EjectedLiveRound_IsLoose_Pickable()
        {
            var l = New();
            var rifle = W(WeaponId.Rifle);
            l.ForceState(rifle, 10, true);
            Assert.IsTrue(l.Rack(rifle).EjectedLive);
            Assert.AreEqual(1, l.LooseRounds(AmmoType.Rifle556), "balle éjectée au sol");
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Rifle556));
            l.ForceState(rifle, 10, false);
            Assert.IsFalse(l.Rack(rifle).EjectedLive);
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Rifle556), "rien éjecté : rien au sol");
        }

        [Test]
        public void LockOpen_EjectedLiveRound_IsLoose()
        {
            var l = New();
            var pistol = W(WeaponId.Pistol);
            l.ForceState(pistol, 5, true);
            Assert.IsTrue(l.LockOpen(pistol).EjectedLive);
            Assert.AreEqual(1, l.LooseRounds(AmmoType.Pistol9));
        }

        /// <summary>Demande utilisateur : la cartouche pleine éjectée par la pompe est ramassable.</summary>
        [Test]
        public void Rack_Shotgun_LiveShell_IsLoose_PickedAsHeldShell_Loads()
        {
            var l = New();
            var shotgun = W(WeaponId.Shotgun);
            l.ForceState(shotgun, 3, true);
            Assert.IsTrue(l.Rack(shotgun).EjectedLive);
            Assert.AreEqual(1, l.LooseRounds(AmmoType.Shell12));
            Assert.IsTrue(l.PickRound(HandSide.Left, AmmoType.Shell12));
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Shell12));
            Assert.IsTrue(l.ShellInHand(HandSide.Left), "tenue comme une cartouche de la cartouchière");
            Assert.IsNull(l.RoundInHand(HandSide.Left));
            Assert.IsFalse(l.PickRound(HandSide.Left, AmmoType.Shell12), "main déjà prise");
            int tube = l.LoadedRounds(shotgun);
            Assert.IsTrue(l.LoadShell(shotgun, HandSide.Left));
            Assert.AreEqual(tube + 1, l.LoadedRounds(shotgun));
        }

        [Test]
        public void Refill_ClearsLooseRounds()
        {
            var l = New();
            RifleMagInRight(l);
            Assert.IsTrue(l.StripRound(HandSide.Right, out _));
            l.RefillAll();
            Assert.AreEqual(0, l.LooseRounds(AmmoType.Rifle556));
        }

        [Test]
        public void TopRounds_ParityAndEmpty()
        {
            Assert.AreEqual((false, false), MagazineTop.Shown(0));
            Assert.AreEqual((true, false), MagazineTop.Shown(1));
            Assert.AreEqual((true, true), MagazineTop.Shown(2));
            Assert.AreEqual(1, MagazineTop.TopSide(1));
            Assert.AreEqual(0, MagazineTop.TopSide(2));
            Assert.AreEqual(1, MagazineTop.TopSide(29));
        }
    }
}
