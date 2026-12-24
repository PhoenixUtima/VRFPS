using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Plusieurs chargeurs pour une arme : petit, 30 balles, tambour.</summary>
    public class MagazineKindsTests
    {
        static readonly ItemId Gun = ItemId.Make(1, ItemCreator.Owner, 70);

        static MagazineLedger With(WeaponId id)
        {
            var l = new MagazineLedger(new AmmoSettings(), new ItemIdAllocator(0, ItemCreator.Host));
            l.EnsureWeapon(Gun, id);
            return l;
        }

        [TestCase(AmmoType.RifleDrum, 60)]
        [TestCase(AmmoType.RifleShort, 10)]
        public void Rifle_LoadsTheOtherMagazines(AmmoType type, int rounds)
        {
            var l = With(WeaponId.Rifle);
            Assert.IsTrue(l.GiveMag(type));
            Assert.AreEqual(rounds, l.View(Gun).Reserve, "compté dans la réserve de l'arme");
            Assert.IsTrue(l.TakeFromWeapon(Gun, HandSide.Left, true));
            Assert.IsNull(l.InsertedType(Gun, WeaponId.Rifle));
            Assert.IsTrue(l.StoreInChest(HandSide.Left));
            Assert.IsTrue(l.TakeFromChest(type, HandSide.Left));
            Assert.IsTrue(l.Insert(Gun, HandSide.Left));
            Assert.AreEqual(rounds, l.LoadedRounds(Gun));
            Assert.AreEqual(type, l.InsertedType(Gun, WeaponId.Rifle));
        }

        [Test]
        public void Smg_RefusesThePistolMagazine_ButSharesItsCartridge()
        {
            var l = With(WeaponId.Smg);
            Assert.AreEqual(31, l.LoadedRounds(Gun));
            l.TakeFromWeapon(Gun, HandSide.Left, true);
            Assert.IsTrue(l.StripRound(HandSide.Left, out var round));
            Assert.AreEqual(AmmoType.Pistol9, round);
            l.StoreInChest(HandSide.Left);
            l.GiveMag(AmmoType.Pistol9);
            Assert.IsTrue(l.TakeFromChest(AmmoType.Pistol9, HandSide.Left));
            Assert.IsFalse(l.Insert(Gun, HandSide.Left), "pas le même chargeur");
            l.InHand(HandSide.Left).Rounds--;
            Assert.IsTrue(l.PickRound(HandSide.Right, AmmoType.Pistol9));
            Assert.IsTrue(l.ReturnRound(HandSide.Right, HandSide.Left), "même cartouche");
        }

        [Test]
        public void StartMags_OfTheSmg_OnlyWhenCarried()
        {
            var l = With(WeaponId.Rifle);
            l.FillChest();
            Assert.AreEqual(0, l.PouchCount(AmmoType.Smg9));
            l.EnsureWeapon(ItemId.Make(1, ItemCreator.Owner, 71), WeaponId.Smg);
            l.RefillAll();
            Assert.AreEqual(2, l.PouchCount(AmmoType.Smg9));
        }

        [Test]
        public void Chest_HandNearTheDrum_TakesTheDrum_EvenWithAWideReach()
        {
            var pouches = ChestLayout.Pouches(new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.RifleDrum });
            Vector3 head = new Vector3(0f, 1.6f, 0f);
            int At(int i) => ChestLayout.TakeTarget(head + pouches[i].Local, head, Quaternion.identity, pouches, _ => true, AmmoType.Rifle556, 0.10f);
            Assert.AreEqual(2, At(2));
            Assert.AreEqual(1, At(1));
            Assert.AreEqual(1, At(0), "sinon, celui de l'arme tenue");
        }

        [Test]
        public void Chest_ManyPouches_StayOnTheChest()
        {
            var all = new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308, AmmoType.Smg9, AmmoType.RifleShort, AmmoType.RifleDrum };
            var p = ChestLayout.Pouches(all);
            Assert.LessOrEqual(p[5].Local.x - p[0].Local.x, 0.3401f);
            Assert.Greater(p[1].Local.x - p[0].Local.x, ChestLayout.PouchReach);
        }
    }
}
