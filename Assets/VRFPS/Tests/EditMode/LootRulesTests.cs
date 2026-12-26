using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class LootRulesTests
    {
        [Test]
        public void Weapons_EnoughInAHamlet_NotTooManyInTown()
        {
            Assert.AreEqual(14, LootRules.Weapons(3));
            Assert.AreEqual(40, LootRules.Weapons(400));
            Assert.AreEqual(24, LootRules.Weapons(60));
        }

        [Test]
        public void Decks_HoldEverything_InFairShares([Values(1, 2, 3)] int seed)
        {
            var arms = LootRules.WeaponDeck(34, new CityRandom(seed));
            Assert.AreEqual(34, arms.Count);
            Assert.AreEqual(8, arms.Count(i => i.What == (byte)WeaponId.Smg));
            Assert.IsTrue(arms.All(i => i.Kind == LootKind.Weapon));
            Assert.AreEqual(10, arms.Count(i => i.What == (byte)WeaponId.Rifle));
            Assert.AreEqual(4, arms.Count(i => i.What == (byte)WeaponId.Sniper));
            var rest = LootRules.OtherDeck(116, new CityRandom(seed)); // deux tours entiers;
            Assert.IsFalse(rest.Any(i => i.Kind == LootKind.Weapon));
            Assert.AreEqual(2, rest.Count(i => i.Kind == LootKind.Optic && i.What == (byte)Optic.Thermal));
            Assert.AreEqual(8, rest.Count(i => i.Kind == LootKind.Shells));
            Assert.AreEqual(4, rest.Count(i => i.Kind == LootKind.Optic && i.What == (byte)Optic.Suppressor));
            Assert.AreEqual(4, rest.Count(i => i.Kind == LootKind.Optic && i.What == (byte)Optic.Flashlight));
            Assert.AreEqual(4, rest.Count(i => i.Kind == LootKind.Optic && i.What == (byte)Optic.Laser));
            Assert.AreEqual(4, rest.Count(i => i.Kind == LootKind.Magazine && i.What == (byte)AmmoType.RifleDrum));
            Assert.AreEqual(20, rest.Count(i => i.Kind == LootKind.Grenade));
            Assert.AreEqual(18, rest.Count(i => i.Kind == LootKind.Care));
            Assert.AreEqual(12, rest.Count(i => i.Kind == LootKind.Planks));
            foreach (var i in rest.Concat(arms)) Assert.IsNotEmpty(i.Name);
        }

        [Test]
        public void LitterMagazines_NeverFull_SomeEmpty_AndKeepTheirRounds()
        {
            var rng = new CityRandom(5);
            var left = Enumerable.Range(0, 200).Select(_ => LootRules.LeftIn(AmmoType.Rifle556, rng)).ToList();
            Assert.IsTrue(left.All(n => n >= 0 && n < WeaponCatalog.MagazineCapacity(AmmoType.Rifle556)));
            Assert.That(left.Count(n => n == 0), Is.InRange(40, 100));
            var l = new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));
            Assert.IsTrue(l.GiveMag(AmmoType.Rifle556, false, 7));
            Assert.AreEqual(7, l.ChestRounds(AmmoType.Rifle556));
            var boxes = LootRules.BoxDeck(18, rng);
            Assert.IsTrue(boxes.All(b => b.Kind == LootKind.Rounds && b.Name.Length > 0));
            Assert.AreEqual(8, boxes.Count(b => b.What == (byte)AmmoType.Rifle556));
        }

        /// <summary>Ce qu'on laisse sur un meuble tient dessus.</summary>
        [Test]
        public void FurnitureTops_AreOnTheFurniture()
        {
            foreach (FurnitureKind k in System.Enum.GetValues(typeof(FurnitureKind)))
            {
                if (!(Furniture.Top(k) is UnityEngine.Vector3 t)) continue;
                var s = Furniture.Size(k);
                Assert.Less(UnityEngine.Mathf.Abs(t.x) + 0.05f, s.x * 0.5f, k.ToString());
                Assert.That(t.z, Is.InRange(0.05f, s.z - 0.05f), k.ToString());
                float under = Furniture.Solids(k).Where(b => b.min.x <= t.x && b.max.x >= t.x && b.min.z <= t.z && b.max.z >= t.z).Max(b => b.max.y);
                Assert.That(t.y - under, Is.InRange(-0.01f, 0.05f), k.ToString());
            }
        }

        [Test]
        public void StartKit_OnePistol_ItsMagazine_NothingElse()
        {
            var l = new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));
            var pistol = WeaponInventory.StarterItem(0, WeaponId.Pistol);
            l.EnsureWeapon(pistol, WeaponId.Pistol);
            l.FillChest();
            l.TakeFromChest(AmmoType.Rifle556, HandSide.Left);
            int whole = l.LoadedRounds(pistol);
            for (int i = 0; i < 5; i++) l.ConsumeShot(pistol);
            l.StartKit();
            Assert.AreEqual(1, l.Magazines.Count, "le chargeur engagé seulement");
            Assert.AreEqual(0, l.ChestShells);
            Assert.AreEqual(whole, l.LoadedRounds(pistol), "comme neuf");
        }

        [Test]
        public void Given_GoesToThePouch_UntilFull()
        {
            var l = new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));
            for (int i = 0; i < ChestLayout.PouchCapacity; i++) Assert.IsTrue(l.GiveMag(AmmoType.Rifle556));
            Assert.IsFalse(l.GiveMag(AmmoType.Rifle556), "poche pleine");
            Assert.AreEqual(ChestLayout.PouchCapacity * WeaponCatalog.MagazineCapacity(AmmoType.Rifle556), l.ChestRounds(AmmoType.Rifle556));
            Assert.IsTrue(l.GiveShells(5));
            Assert.IsTrue(l.GiveShells(5));
            Assert.AreEqual(BandolierLayout.Capacity, l.ChestShells);
            Assert.IsFalse(l.GiveShells(5));
        }

        /// <summary>Plastron plein : la suite va dans l'inventaire, tant qu'il a la place.</summary>
        [Test]
        public void Given_GoesToTheBag_WhenTheChestIsFull()
        {
            var l = new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));
            Assert.IsTrue(l.GiveMag(AmmoType.Rifle556, true));
            Assert.AreEqual(1, l.PouchCount(AmmoType.Rifle556), "la poche d'abord");
            for (int i = 1; i < ChestLayout.PouchCapacity; i++) l.GiveMag(AmmoType.Rifle556);
            Assert.IsFalse(l.GiveMag(AmmoType.Rifle556), "sac plein aussi");
            Assert.IsTrue(l.GiveMag(AmmoType.Rifle556, true));
            var last = l.Magazines[l.Magazines.Count - 1];
            Assert.AreEqual(MagLocation.Bag, last.Where);
            Assert.AreEqual(WeaponCatalog.MagazineCapacity(AmmoType.Rifle556), last.Rounds);
            Assert.AreEqual(ChestLayout.PouchCapacity, l.PouchCount(AmmoType.Rifle556));

            Assert.IsTrue(l.GiveShells(BandolierLayout.Capacity - 2));
            Assert.IsTrue(l.GiveShells(5, 5));
            Assert.AreEqual(BandolierLayout.Capacity, l.ChestShells);
            Assert.AreEqual(3, l.BagShells);
            Assert.IsTrue(l.GiveShells(5, 1));
            Assert.AreEqual(4, l.BagShells, "ce qui entre");
        }
    }
}
