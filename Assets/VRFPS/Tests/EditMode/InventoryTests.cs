using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class InventoryTests
    {
        static ItemId It(WeaponId m) => WeaponInventory.StarterItem(0, m);
        static WeaponState New(WeaponId m, uint serial) =>
            WeaponState.CreateDefault(ItemId.Make(0, ItemCreator.Owner, serial), WeaponCatalog.Get(m));
        /// <summary>Pompe de départ hors inventaire (elle est au râtelier) : pour les tests de viseurs.</summary>
        static readonly WeaponState Pump = WeaponState.CreateDefault(It(WeaponId.Shotgun), WeaponCatalog.Get(WeaponId.Shotgun));

        [Test]
        public void Start_ThreeWeapons_ShotgunNotCarried()
        {
            var inv = new WeaponInventory(5);
            Assert.AreEqual(3, inv.All.Count);
            Assert.AreEqual(0, inv.CountOf(WeaponId.Shotgun), "la pompe est au râtelier");
            Assert.AreEqual(WeaponLocation.Thigh, inv.Location(WeaponInventory.StarterItem(5, WeaponId.Pistol)));
            Assert.AreEqual(WeaponLocation.BackRight, inv.Location(WeaponInventory.StarterItem(5, WeaponId.Rifle)));
            Assert.AreEqual(WeaponLocation.BackLeft, inv.Location(WeaponInventory.StarterItem(5, WeaponId.Sniper)));
        }

        [Test]
        public void TryAdd_BusyHand_Refused_FreeHand_Ok()
        {
            var inv = new WeaponInventory();
            inv.Remove(It(WeaponId.Rifle));
            inv.TryTake(It(WeaponId.Sniper), HandSide.Right);
            var pump = New(WeaponId.Shotgun, 64);
            Assert.IsFalse(inv.TryAdd(pump, HandSide.Right), "la main tient déjà une arme");
            Assert.IsTrue(inv.TryAdd(pump, HandSide.Left));
            Assert.AreEqual(pump.Item, inv.InHand(HandSide.Left));
            Assert.AreEqual(It(WeaponId.Sniper), inv.InHand(HandSide.Right), "l'autre main garde son arme");
            Assert.AreSame(pump, inv.Get(pump.Item), "l'état est gardé tel quel");
        }

        [Test]
        public void TwoWeapons_OnePerHand()
        {
            var inv = new WeaponInventory();
            Assert.IsTrue(inv.TryTake(It(WeaponId.Pistol), HandSide.Left));
            Assert.IsTrue(inv.TryTake(It(WeaponId.Rifle), HandSide.Right));
            Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left));
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
            CollectionAssert.AreEqual(new[] { It(WeaponId.Pistol), It(WeaponId.Rifle) }, inv.Held, "gauche puis droite");
            Assert.AreEqual(WeaponLocation.HandLeft, inv.Location(It(WeaponId.Pistol)));
            Assert.IsTrue(inv.IsHeld(It(WeaponId.Rifle)));
            Assert.IsFalse(inv.IsHeld(It(WeaponId.Sniper)));
            Assert.IsNull(inv.Sole, "deux armes : pas d'arme unique");
        }

        [Test]
        public void TryTake_BusyHand_Refused()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsFalse(inv.TryTake(It(WeaponId.Sniper), HandSide.Right));
            Assert.AreEqual(WeaponLocation.BackLeft, inv.Location(It(WeaponId.Sniper)), "reste rangée");
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
        }

        [Test]
        public void TryAdd_FreeHand_SecondPistol_Accepted()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Pistol), HandSide.Left);
            Assert.IsTrue(inv.TryAdd(New(WeaponId.Pistol, 64), HandSide.Right), "deux pistolets, un par main");
            Assert.AreEqual(2, inv.CountOf(WeaponId.Pistol));
            Assert.IsFalse(inv.TryAdd(New(WeaponId.Pistol, 65), HandSide.Right), "main prise");
        }

        [Test]
        public void TryAdd_HoldingLongGun_OtherHandTakesAnother()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsTrue(inv.TryAdd(New(WeaponId.Shotgun, 64), HandSide.Left), "main gauche libre : prise acceptée");
            Assert.AreEqual(4, inv.All.Count);
        }

        [Test]
        public void HasFreeHolster_FullHolsters_HeldWeaponStaysInHand()
        {
            var inv = new WeaponInventory();
            Assert.IsFalse(inv.HasFreeHolster(WeaponId.Shotgun), "dos occupé");
            Assert.IsFalse(inv.HasFreeHolster(WeaponId.Pistol), "cuisse occupée");
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsTrue(inv.HasFreeHolster(WeaponId.Shotgun), "le fusil en main libère son étui");
            inv.TryAdd(New(WeaponId.Shotgun, 64), HandSide.Left);
            Assert.IsTrue(inv.Stow(New(WeaponId.Shotgun, 64).Item));
            Assert.IsFalse(inv.Stow(It(WeaponId.Rifle)), "plus d'étui libre");
            Assert.AreEqual(WeaponLocation.HandRight, inv.Location(It(WeaponId.Rifle)), "reste en main");
        }

        [Test]
        public void TryHolster_ByItem_OtherHandKeeps()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Pistol), HandSide.Left);
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsFalse(inv.TryHolster(It(WeaponId.Rifle), WeaponLocation.Thigh), "fusil refusé à la cuisse");
            Assert.IsTrue(inv.TryHolster(It(WeaponId.Rifle), WeaponLocation.BackRight));
            Assert.IsNull(inv.InHand(HandSide.Right));
            Assert.AreEqual(It(WeaponId.Pistol), inv.InHand(HandSide.Left));
            Assert.IsFalse(inv.TryHolster(It(WeaponId.Sniper), WeaponLocation.BackRight), "arme non tenue");
        }

        [Test]
        public void Stow_OnlyThatWeapon_PrefersGivenHolster()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Pistol), HandSide.Left);
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsTrue(inv.Stow(It(WeaponId.Pistol)));
            Assert.AreEqual(WeaponLocation.Thigh, inv.Location(It(WeaponId.Pistol)));
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
            inv.TryTake(It(WeaponId.Sniper), HandSide.Left);
            Assert.IsTrue(inv.Stow(It(WeaponId.Rifle), WeaponLocation.BackLeft), "étui demandé, libre");
            Assert.AreEqual(WeaponLocation.BackLeft, inv.Location(It(WeaponId.Rifle)));
            Assert.IsFalse(inv.Stow(It(WeaponId.Rifle)), "déjà rangée");
        }

        [Test]
        public void SetHand_MovesPrincipal_RefusesOccupiedHand()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsTrue(inv.SetHand(It(WeaponId.Rifle), HandSide.Left));
            Assert.AreEqual(WeaponLocation.HandLeft, inv.Location(It(WeaponId.Rifle)));
            inv.TryTake(It(WeaponId.Pistol), HandSide.Right);
            Assert.IsFalse(inv.SetHand(It(WeaponId.Pistol), HandSide.Left), "main déjà prise");
            Assert.IsFalse(inv.SetHand(It(WeaponId.Sniper), HandSide.Left), "arme non tenue");
            Assert.IsTrue(inv.SetHand(It(WeaponId.Rifle), HandSide.Left), "déjà dans cette main");
        }

        [Test]
        public void HandLocation_RoundTrips()
        {
            foreach (HandSide h in Enum.GetValues(typeof(HandSide)))
            {
                Assert.AreEqual(h, WeaponInventory.HandOf(WeaponInventory.HandLocation(h)));
                Assert.IsTrue(WeaponInventory.IsHand(WeaponInventory.HandLocation(h)));
            }
            Assert.IsNull(WeaponInventory.HandOf(WeaponLocation.Thigh));
            Assert.IsFalse(WeaponInventory.IsHand(WeaponLocation.BackLeft));
        }

        [Test]
        public void TryAdd_FullHolsters_FreeHand_Accepted_NumberOnce()
        {
            var inv = new WeaponInventory();
            Assert.IsTrue(inv.TryAdd(New(WeaponId.Shotgun, 64), HandSide.Right), "étuis pleins mais main libre");
            Assert.IsTrue(inv.TryAdd(New(WeaponId.Pistol, 65), HandSide.Left), "second pistolet, autre main");
            Assert.AreEqual(5, inv.All.Count, "3 étuis + 2 mains");
            inv.Remove(New(WeaponId.Pistol, 65).Item);
            Assert.IsFalse(inv.TryAdd(inv.Get(It(WeaponId.Rifle)), HandSide.Left), "numéro déjà porté");
        }

        [Test]
        public void Remove_ReturnsState_AndFreesSlot()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            inv.Get(It(WeaponId.Rifle)).Mode = FireMode.Auto;
            var s = inv.Remove(It(WeaponId.Rifle));
            Assert.AreEqual(FireMode.Auto, s.Mode);
            Assert.AreEqual(Optic.RedDot, s.Optic);
            Assert.IsNull(inv.InHand(HandSide.Right));
            Assert.IsFalse(inv.Contains(It(WeaponId.Rifle)));
            Assert.IsNull(inv.Remove(It(WeaponId.Rifle)), "absente : null");
            Assert.IsTrue(inv.HasFreeHolster(WeaponId.Shotgun), "son étui est libre");
        }

        [Test]
        public void TryStore_AcceptingFreeHolster_ElseFalse()
        {
            var inv = new WeaponInventory();
            var rifle = inv.Remove(It(WeaponId.Rifle));
            Assert.IsTrue(inv.TryStore(rifle));
            Assert.AreEqual(WeaponLocation.BackRight, inv.Location(rifle.Item));
            Assert.IsFalse(inv.TryStore(New(WeaponId.Shotgun, 64)), "dos plein");
            Assert.IsFalse(inv.TryStore(New(WeaponId.Pistol, 65)), "cuisse prise");
        }

        [Test]
        public void StarterItems_NumberedByCatalog()
        {
            var inv = new WeaponInventory(7);
            CollectionAssert.AreEqual(new uint[] { 1, 2, 4 }, inv.All.Select(i => i.Serial).ToArray());
            Assert.IsTrue(inv.All.All(i => i.CreatedFor(7) && i.Creator == ItemCreator.Owner));
            Assert.AreEqual(WeaponId.Sniper, inv.Get(WeaponInventory.StarterItem(7, WeaponId.Sniper)).Model);
            Assert.AreEqual(WeaponLocation.Thigh, inv.Location(inv.FindModel(WeaponId.Pistol).Value));
        }

        [Test]
        public void StateCarriesItemAndModel()
        {
            var inv = new WeaponInventory(); var r = It(WeaponId.Rifle);
            Assert.AreEqual(r, inv.Get(r).Item);
            Assert.AreEqual(WeaponId.Rifle, inv.Get(r).Model);
        }

        [Test]
        public void Sole_FollowsTheOnlyHeldWeapon()
        {
            var inv = new WeaponInventory();
            Assert.IsNull(inv.SoleModel);
            inv.TryTake(It(WeaponId.Sniper), HandSide.Left);
            Assert.AreEqual(It(WeaponId.Sniper), inv.Sole);
            Assert.AreEqual(WeaponId.Sniper, inv.SoleModel);
        }

        [Test]
        public void UnknownItem_IsRefused()
        {
            var inv = new WeaponInventory(); var ghost = ItemId.Make(0, ItemCreator.Owner, 99);
            Assert.IsFalse(inv.Contains(ghost));
            Assert.IsFalse(inv.TryTake(ghost, HandSide.Right));
            Assert.IsNull(inv.Remove(ghost));
            Assert.Throws<KeyNotFoundException>(() => inv.Get(ghost));
            Assert.IsNull(inv.Sole);
        }

        [Test]
        public void OtherOwnersItems_AreUnknown()
        {
            var inv = new WeaponInventory(1);
            Assert.IsFalse(inv.Contains(WeaponInventory.StarterItem(2, WeaponId.Rifle)));
            Assert.IsFalse(inv.TryTake(WeaponInventory.StarterItem(2, WeaponId.Rifle), HandSide.Right));
        }

        [Test]
        public void Defaults()
        {
            var inv = new WeaponInventory();
            Assert.AreEqual(0, inv.Held.Count);
            Assert.AreEqual(3, inv.Stored.Count);
            Assert.AreEqual(Optic.None, inv.Get(It(WeaponId.Pistol)).Optic);
            Assert.AreEqual(Optic.RedDot, inv.Get(It(WeaponId.Rifle)).Optic);
            Assert.AreEqual(Optic.Holo, Pump.Optic);
            Assert.AreEqual(Optic.Scope8x, inv.Get(It(WeaponId.Sniper)).Optic);
            Assert.AreEqual(0.08f, inv.Get(It(WeaponId.Rifle)).RailPos);
        }

        [Test]
        public void TryTake_FromEmptyHand()
        {
            var inv = new WeaponInventory();
            Assert.IsTrue(inv.TryTake(It(WeaponId.Rifle), HandSide.Right));
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
            Assert.AreEqual(WeaponLocation.HandRight, inv.Location(It(WeaponId.Rifle)));
            CollectionAssert.DoesNotContain(inv.Stored, It(WeaponId.Rifle));
        }

        [Test]
        public void TryTake_NotStored_False()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.IsFalse(inv.TryTake(It(WeaponId.Rifle), HandSide.Left), "déjà tenue");
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand(HandSide.Right));
        }

        [Test]
        public void Stow_PutsWeaponBack()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Pistol), HandSide.Right);
            Assert.IsTrue(inv.Stow(It(WeaponId.Pistol)));
            Assert.IsNull(inv.InHand(HandSide.Right));
            Assert.AreEqual(3, inv.Stored.Count);
        }

        [Test]
        public void NewWeapons_StartInSemi()
        {
            var inv = new WeaponInventory();
            foreach (var item in inv.All) Assert.AreEqual(FireMode.Semi, inv.Get(item).Mode, item.ToString());
            Assert.AreEqual(FireMode.Semi, Pump.Mode);
        }

        /// <summary>Une arme rangée en SÉCU ressort en SÉCU.</summary>
        [Test]
        public void SafeMode_KeptWhenStored()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            inv.Get(It(WeaponId.Rifle)).Mode = FireMode.Safe;
            inv.Stow(It(WeaponId.Rifle));
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.AreEqual(FireMode.Safe, inv.Get(It(WeaponId.Rifle)).Mode);
        }

        [Test]
        public void WeaponKeepsStateWhenStored()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            var s = inv.Get(It(WeaponId.Rifle));
            s.Ammo = new AmmoState(12, true, 50);
            s.Mode = FireMode.Auto;
            inv.Stow(It(WeaponId.Rifle));
            inv.TryTake(It(WeaponId.Rifle), HandSide.Right);
            Assert.AreEqual(12, inv.Get(It(WeaponId.Rifle)).Ammo.Magazine);
            Assert.AreEqual(FireMode.Auto, inv.Get(It(WeaponId.Rifle)).Mode);
        }
    }
}
