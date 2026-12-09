using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>R4 : règles du sac — quadrillage 8 × 6 en réel (première place libre), pages sans limite en créatif.</summary>
    public class InventoryBagTests
    {
        static ItemId Mag(uint n) => new ItemId(n);

        static BagItem Add(InventoryBag bag, BagItem item)
        {
            Assert.IsTrue(bag.TryAdd(ref item), $"{item.Kind} accepté");
            return item;
        }

        [Test]
        public void Footprints_MatchSpec()
        {
            Assert.AreEqual(new Vector2Int(1, 2), InventoryBag.Footprint(BagItem.OfMag(Mag(1), AmmoType.Pistol9)));
            Assert.AreEqual(new Vector2Int(2, 3), InventoryBag.Footprint(BagItem.OfMag(Mag(1), AmmoType.Rifle556)));
            Assert.AreEqual(new Vector2Int(2, 2), InventoryBag.Footprint(BagItem.OfMag(Mag(1), AmmoType.Sniper308)));
            Assert.AreEqual(new Vector2Int(1, 1), InventoryBag.Footprint(BagItem.OfShell()));
            Assert.AreEqual(new Vector2Int(2, 2), InventoryBag.Footprint(BagItem.OfOptic(Optic.RedDot)));
            Assert.AreEqual(new Vector2Int(2, 3), InventoryBag.Footprint(BagItem.OfOptic(Optic.Holo)));
            Assert.AreEqual(new Vector2Int(2, 4), InventoryBag.Footprint(BagItem.OfOptic(Optic.Scope4x)));
            Assert.AreEqual(new Vector2Int(2, 5), InventoryBag.Footprint(BagItem.OfOptic(Optic.Scope8x)));
            Assert.AreEqual(new Vector2Int(3, 3), InventoryBag.Footprint(BagItem.OfOptic(Optic.NightVision)));
            Assert.AreEqual(new Vector2Int(3, 3), InventoryBag.Footprint(BagItem.OfOptic(Optic.Thermal)));
            Assert.AreEqual(48, InventoryBag.Columns * InventoryBag.Rows);
        }

        [Test]
        public void Real_FirstFreeCell_LeftToRightTopToBottom()
        {
            var bag = new InventoryBag(GameMode.Real);
            var a = Add(bag, BagItem.OfMag(Mag(1), AmmoType.Rifle556));
            var b = Add(bag, BagItem.OfMag(Mag(2), AmmoType.Rifle556));
            var c = Add(bag, BagItem.OfMag(Mag(3), AmmoType.Pistol9));
            Assert.AreEqual(new RectInt(0, 0, 2, 3), bag.CellOf(a.Serial));
            Assert.AreEqual(new RectInt(2, 0, 2, 3), bag.CellOf(b.Serial));
            Assert.AreEqual(new RectInt(4, 0, 1, 2), bag.CellOf(c.Serial));
            Assert.AreEqual(c.Serial, bag.SerialAt(4, 1));
            Assert.IsNull(bag.SerialAt(4, 2));
            Assert.AreNotEqual(a.Serial, b.Serial);
        }

        [Test]
        public void Real_FullBag_Refuses()
        {
            var bag = new InventoryBag(GameMode.Real);
            for (uint i = 1; i <= 4; i++) Add(bag, BagItem.OfMag(Mag(i), AmmoType.Rifle556));
            Add(bag, BagItem.OfOptic(Optic.NightVision));
            Add(bag, BagItem.OfOptic(Optic.Thermal));
            var third = BagItem.OfOptic(Optic.NightVision);
            Assert.IsFalse(bag.CanAdd(third));
            Assert.IsFalse(bag.TryAdd(ref third));
            Assert.AreEqual(6, bag.Items.Count, "rien ajouté");
            Assert.IsTrue(bag.CanAdd(BagItem.OfOptic(Optic.Holo)), "2 × 3 restent libres en bas à droite");
        }

        [Test]
        public void Real_RefusesWeapons()
        {
            var bag = new InventoryBag(GameMode.Real);
            var w = BagItem.OfWeapon(WeaponId.Pistol, Optic.None, 0f, ItemId.None);
            Assert.IsFalse(bag.CanAdd(w));
            Assert.IsFalse(bag.TryAdd(ref w));
            Assert.AreEqual(0, bag.Items.Count);
        }

        [Test]
        public void Remove_FreesCells_ReusedBySmallerItem()
        {
            var bag = new InventoryBag(GameMode.Real);
            var a = Add(bag, BagItem.OfMag(Mag(1), AmmoType.Rifle556));
            Add(bag, BagItem.OfMag(Mag(2), AmmoType.Rifle556));
            var removed = bag.Remove(a.Serial);
            Assert.AreEqual(Mag(1), removed.Value.Mag);
            Assert.IsNull(bag.Remove(a.Serial), "déjà retiré");
            var p = Add(bag, BagItem.OfMag(Mag(3), AmmoType.Pistol9));
            Assert.AreEqual(new RectInt(0, 0, 1, 2), bag.CellOf(p.Serial));
        }

        [Test]
        public void Creative_Unlimited_AcceptsWeapons_PagedByCategory()
        {
            var bag = new InventoryBag(GameMode.Creative);
            for (int i = 0; i < 30; i++) Add(bag, BagItem.OfWeapon(WeaponId.Rifle, Optic.Holo, 0.3f, ItemId.None));
            Add(bag, BagItem.OfMag(Mag(1), AmmoType.Pistol9));
            Add(bag, BagItem.OfShell());
            Add(bag, BagItem.OfOptic(Optic.Scope8x));
            Assert.AreEqual(30, bag.Page(BagPage.Weapons).Count);
            Assert.AreEqual(new[] { BagKind.Magazine, BagKind.Shell }, bag.Page(BagPage.Magazines).Select(i => i.Kind).ToArray());
            Assert.AreEqual(Optic.Scope8x, bag.Page(BagPage.Optics).Single().Optic);
            Assert.IsNull(bag.CellOf(bag.Items[0].Serial), "pas de quadrillage en créatif");
        }

        [Test]
        public void CreativeToReal_DropsWeaponsThenSurplusInArrivalOrder()
        {
            var bag = new InventoryBag(GameMode.Creative);
            var w = Add(bag, BagItem.OfWeapon(WeaponId.Sniper, Optic.Scope8x, 0.5f, ItemId.None));
            for (uint i = 1; i <= 4; i++) Add(bag, BagItem.OfMag(Mag(i), AmmoType.Rifle556));
            Add(bag, BagItem.OfOptic(Optic.NightVision));
            Add(bag, BagItem.OfOptic(Optic.Thermal));
            var last = Add(bag, BagItem.OfOptic(Optic.NightVision));
            var gone = bag.SetMode(GameMode.Real);
            Assert.AreEqual(new[] { w.Serial, last.Serial }, gone.Select(i => i.Serial).ToArray());
            Assert.AreEqual(6, bag.Items.Count);
            Assert.AreEqual(new RectInt(0, 0, 2, 3), bag.CellOf(bag.Items[0].Serial), "replacé dans l'ordre d'arrivée");
            Assert.AreEqual(GameMode.Real, bag.Mode);
        }

        [Test]
        public void RealToCreative_KeepsAll()
        {
            var bag = new InventoryBag(GameMode.Real);
            Add(bag, BagItem.OfMag(Mag(1), AmmoType.Sniper308));
            Add(bag, BagItem.OfShell());
            Assert.AreEqual(0, bag.SetMode(GameMode.Creative).Count);
            Assert.AreEqual(2, bag.Items.Count);
        }

        [Test]
        public void SyncAmmo_AddsRemovesMagsAndShells()
        {
            var bag = new InventoryBag(GameMode.Real);
            Add(bag, BagItem.OfMag(Mag(1), AmmoType.Rifle556));
            var optic = Add(bag, BagItem.OfOptic(Optic.RedDot));
            bag.SyncAmmo(new[] { (Mag(2), AmmoType.Pistol9) }, 2);
            Assert.IsFalse(bag.Items.Any(i => i.Kind == BagKind.Magazine && i.Mag == Mag(1)), "sorti du sac");
            Assert.AreEqual(1, bag.Items.Count(i => i.Kind == BagKind.Magazine && i.Mag == Mag(2)));
            Assert.AreEqual(2, bag.Items.Count(i => i.Kind == BagKind.Shell));
            Assert.IsNotNull(bag.CellOf(optic.Serial), "le viseur ne bouge pas");
            var shells = bag.Items.Where(i => i.Kind == BagKind.Shell).Select(i => i.Serial).ToArray();
            bag.SyncAmmo(new[] { (Mag(2), AmmoType.Pistol9) }, 1);
            Assert.AreEqual(new[] { shells[0] }, bag.Items.Where(i => i.Kind == BagKind.Shell).Select(i => i.Serial).ToArray(),
                "la plus récente part");
            int before = bag.Items.Count;
            bag.SyncAmmo(new[] { (Mag(2), AmmoType.Pistol9) }, 1);
            Assert.AreEqual(before, bag.Items.Count, "déjà d'accord : rien ne change");
        }
    }
}
