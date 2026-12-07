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

        [Test]
        public void StarterItems_NumberedByCatalog()
        {
            var inv = new WeaponInventory(7);
            CollectionAssert.AreEqual(new uint[] { 1, 2, 3, 4 }, inv.All.Select(i => i.Serial).ToArray());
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
        public void InHandModel_FollowsInHand()
        {
            var inv = new WeaponInventory();
            Assert.IsNull(inv.InHandModel);
            inv.TryTake(It(WeaponId.Sniper), out _);
            Assert.AreEqual(It(WeaponId.Sniper), inv.InHand);
            Assert.AreEqual(WeaponId.Sniper, inv.InHandModel);
        }

        [Test]
        public void UnknownItem_IsRefused()
        {
            var inv = new WeaponInventory(); var ghost = ItemId.Make(0, ItemCreator.Owner, 99);
            Assert.IsFalse(inv.Contains(ghost));
            Assert.IsFalse(inv.TryTake(ghost, out _));
            Assert.IsFalse(inv.TryPickUp(ghost));
            Assert.IsFalse(inv.Recover(ghost));
            Assert.Throws<KeyNotFoundException>(() => inv.Get(ghost));
            Assert.IsNull(inv.InHand);
        }

        [Test]
        public void OtherOwnersItems_AreUnknown()
        {
            var inv = new WeaponInventory(1);
            Assert.IsFalse(inv.Contains(WeaponInventory.StarterItem(2, WeaponId.Rifle)));
            Assert.IsFalse(inv.TryTake(WeaponInventory.StarterItem(2, WeaponId.Rifle), out _));
        }

        [Test]
        public void Defaults()
        {
            var inv = new WeaponInventory();
            Assert.IsNull(inv.InHand);
            Assert.AreEqual(4, inv.Stored.Count);
            Assert.AreEqual(Optic.None, inv.Get(It(WeaponId.Pistol)).Optic);
            Assert.AreEqual(Optic.RedDot, inv.Get(It(WeaponId.Rifle)).Optic);
            Assert.AreEqual(Optic.Holo, inv.Get(It(WeaponId.Shotgun)).Optic);
            Assert.AreEqual(Optic.Scope8x, inv.Get(It(WeaponId.Sniper)).Optic);
            Assert.AreEqual(0.08f, inv.Get(It(WeaponId.Rifle)).RailPos);
            CollectionAssert.AreEqual(new[] { Optic.Scope4x, Optic.NightVision, Optic.Thermal }, new OpticInventory().Stored);
        }

        [Test]
        public void TryTake_FromEmptyHand()
        {
            var inv = new WeaponInventory();
            Assert.IsTrue(inv.TryTake(It(WeaponId.Rifle), out var prev));
            Assert.IsNull(prev);
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand);
            CollectionAssert.DoesNotContain(inv.Stored, It(WeaponId.Rifle));
        }

        [Test]
        public void TryTake_Swaps()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), out _);
            Assert.IsTrue(inv.TryTake(It(WeaponId.Sniper), out var prev));
            Assert.AreEqual(It(WeaponId.Rifle), prev);
            Assert.AreEqual(It(WeaponId.Sniper), inv.InHand);
            CollectionAssert.Contains(inv.Stored, It(WeaponId.Rifle));
            Assert.AreEqual(3, inv.Stored.Count);
        }

        [Test]
        public void TryTake_NotStored_False()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), out _);
            Assert.IsFalse(inv.TryTake(It(WeaponId.Rifle), out _));
            Assert.AreEqual(It(WeaponId.Rifle), inv.InHand);
        }

        [Test]
        public void Stow_PutsWeaponBack()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Pistol), out _);
            inv.Stow();
            Assert.IsNull(inv.InHand);
            Assert.AreEqual(4, inv.Stored.Count);
        }

        [Test]
        public void NewWeapons_StartInSemi()
        {
            var inv = new WeaponInventory();
            foreach (var spec in WeaponCatalog.All) Assert.AreEqual(FireMode.Semi, inv.Get(It(spec.Id)).Mode, spec.Id.ToString());
        }

        /// <summary>Une arme rangée en SÉCU ressort en SÉCU.</summary>
        [Test]
        public void SafeMode_KeptWhenStored()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), out _);
            inv.Get(It(WeaponId.Rifle)).Mode = FireMode.Safe;
            inv.TryTake(It(WeaponId.Pistol), out _);
            inv.TryTake(It(WeaponId.Rifle), out _);
            Assert.AreEqual(FireMode.Safe, inv.Get(It(WeaponId.Rifle)).Mode);
        }

        [Test]
        public void WeaponKeepsStateWhenStored()
        {
            var inv = new WeaponInventory();
            inv.TryTake(It(WeaponId.Rifle), out _);
            var s = inv.Get(It(WeaponId.Rifle));
            s.Ammo = new AmmoState(12, true, 50);
            s.Mode = FireMode.Auto;
            inv.TryTake(It(WeaponId.Pistol), out _);
            inv.TryTake(It(WeaponId.Rifle), out _);
            Assert.AreEqual(12, inv.Get(It(WeaponId.Rifle)).Ammo.Magazine);
            Assert.AreEqual(FireMode.Auto, inv.Get(It(WeaponId.Rifle)).Mode);
        }

        [Test]
        public void Detach_PutsOpticInInventory()
        {
            var inv = new WeaponInventory(); var optics = new OpticInventory();
            var rifle = inv.Get(It(WeaponId.Rifle));
            Assert.IsTrue(optics.Detach(rifle));
            Assert.AreEqual(Optic.None, rifle.Optic);
            Assert.IsTrue(optics.Contains(Optic.RedDot));
            Assert.IsFalse(optics.Detach(rifle));
        }

        [Test]
        public void Attach_ScopeOnPistol_Accepted()
        {
            var inv = new WeaponInventory(); var optics = new OpticInventory();
            optics.Detach(inv.Get(It(WeaponId.Sniper)));          // Scope8x en inventaire
            var pistol = inv.Get(It(WeaponId.Pistol));
            Assert.IsTrue(optics.TryAttach(pistol, Optic.Scope8x, 0.01f));
            Assert.AreEqual(Optic.Scope8x, pistol.Optic);
            Assert.IsFalse(optics.Contains(Optic.Scope8x));
        }

        [Test]
        public void Attach_Occupied_SwapsOptic()
        {
            var inv = new WeaponInventory(); var optics = new OpticInventory();
            var rifle = inv.Get(It(WeaponId.Rifle));
            Assert.IsTrue(optics.TryAttach(rifle, Optic.Scope4x, 0.1f));
            Assert.AreEqual(Optic.Scope4x, rifle.Optic);
            Assert.IsTrue(optics.Contains(Optic.RedDot));
            Assert.IsFalse(optics.Contains(Optic.Scope4x));
        }

        [Test]
        public void Attach_ClampsRailPos()
        {
            var inv = new WeaponInventory(); var optics = new OpticInventory();
            var rifle = inv.Get(It(WeaponId.Rifle));
            optics.TryAttach(rifle, Optic.Scope4x, 0.5f);
            Assert.AreEqual(0.18f, rifle.RailPos, 1e-6f);
        }

        [Test]
        public void Attach_NotInInventory_Refused()
        {
            var inv = new WeaponInventory(); var optics = new OpticInventory();
            Assert.IsFalse(optics.TryAttach(inv.Get(It(WeaponId.Shotgun)), Optic.RedDot, 0.05f));
        }

        [Test]
        public void OpticCount_IsConserved()
        {
            var inv = new WeaponInventory(); var optics = new OpticInventory();
            var rng = new Random(42);
            var ids = (WeaponId[])Enum.GetValues(typeof(WeaponId));
            var all = new[] { Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.Scope8x };
            for (int i = 0; i < 500; i++)
            {
                var w = inv.Get(It(ids[rng.Next(ids.Length)]));
                if (rng.Next(2) == 0) optics.Detach(w);
                else optics.TryAttach(w, all[rng.Next(all.Length)], (float)rng.NextDouble() * 0.3f);

                foreach (var o in all)
                {
                    int mounted = ids.Count(id => inv.Get(It(id)).Optic == o);
                    int stored = optics.Stored.Count(s => s == o);
                    Assert.AreEqual(1, mounted + stored, $"op {i}, {o}");
                }
            }
        }
    }
}
