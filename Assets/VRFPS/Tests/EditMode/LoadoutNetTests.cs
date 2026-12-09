using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    public class LoadoutNetTests
    {
        static LoadoutNet RoundTrip(LoadoutNet value)
        {
            using var writer = new FastBufferWriter(512, Allocator.Temp);
            writer.WriteNetworkSerializable(value);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out LoadoutNet back);
            return back;
        }

        [Test]
        public void FromInventory_CopiesItemsModelsLocations()
        {
            var inv = new WeaponInventory(3);
            var net = LoadoutNet.FromInventory(inv);
            Assert.AreEqual(3, net.Count);
            Assert.IsNull(net.Sole);
            for (int i = 0; i < 3; i++)
            {
                var e = net.Entry(i);
                Assert.AreEqual(inv.All[i], e.Item);
                Assert.AreEqual(inv.Get(e.Item).Model, e.Model);
                Assert.AreEqual(inv.Location(e.Item), e.Location);
            }
        }

        [Test]
        public void InHand_ItemAndModel()
        {
            var inv = new WeaponInventory();
            var r = inv.FindModel(WeaponId.Rifle).Value;
            inv.TryTake(r, HandSide.Right);
            var net = LoadoutNet.FromInventory(inv);
            Assert.AreEqual(r, net.InHand(HandSide.Right));
            Assert.AreEqual(r, net.Sole);
            Assert.IsTrue(net.IsHeld(r));
            Assert.AreEqual(WeaponId.Rifle, net.ModelOf(r));
        }

        [Test]
        public void TwoHands_RoundTrip()
        {
            var inv = new WeaponInventory();
            var p = inv.FindModel(WeaponId.Pistol).Value;
            var r = inv.FindModel(WeaponId.Rifle).Value;
            inv.TryTake(p, HandSide.Left);
            inv.TryTake(r, HandSide.Right);
            var back = RoundTrip(LoadoutNet.FromInventory(inv));
            Assert.AreEqual(p, back.InHand(HandSide.Left));
            Assert.AreEqual(r, back.InHand(HandSide.Right));
            Assert.IsTrue(back.IsHeld(p));
            Assert.IsTrue(back.HoldsModel(WeaponId.Rifle));
            Assert.IsFalse(back.HoldsModel(WeaponId.Sniper));
            Assert.IsNull(back.Sole);
        }

        [Test]
        public void WithHand_ReplacesOnlyThatHand()
        {
            var n = LoadoutNet.Default;
            var r = n.FindModel(WeaponId.Rifle).Value;
            var p = n.FindModel(WeaponId.Pistol).Value;
            var s = n.FindModel(WeaponId.Sniper).Value;
            n = n.WithHand(p, HandSide.Left).WithHand(r, HandSide.Right).WithHand(s, HandSide.Right);
            Assert.AreEqual(s, n.InHand(HandSide.Right));
            Assert.AreEqual(WeaponLocation.BackLeft, n.Location(r), "le fusil prend l'étui libéré par le précision");
            Assert.AreEqual(p, n.InHand(HandSide.Left), "l'autre main garde son arme");
            n = n.WithHand(null, HandSide.Left);
            Assert.IsNull(n.InHand(HandSide.Left));
            Assert.AreEqual(WeaponLocation.Thigh, n.Location(p));
        }

        [Test]
        public void RoundTrip_KeepsEverything()
        {
            var inv = new WeaponInventory(5);
            inv.TryTake(inv.FindModel(WeaponId.Sniper).Value, HandSide.Right);
            var net = LoadoutNet.FromInventory(inv);
            var back = RoundTrip(net);
            Assert.AreEqual(net, back);
            Assert.AreEqual(3, back.Count);
            Assert.AreEqual(net.InHand(HandSide.Right), back.InHand(HandSide.Right));
            Assert.AreEqual(net.Entry(2), back.Entry(2));
        }

        [Test]
        public void Equals_SeesSlotChange()
        {
            var a = LoadoutNet.Default;
            var r = a.FindModel(WeaponId.Rifle).Value;
            var b = a.WithSlot(r, new WeaponSlotNet(Optic.Scope4x, 0.1f, FireMode.Auto));
            Assert.AreNotEqual(a, b);
            Assert.AreEqual(Optic.Scope4x, b.Get(r).Optic);
        }

        [Test]
        public void WithHand_SameHand_SendsPreviousToVacatedHolster()
        {
            var n = LoadoutNet.Default;
            var r = n.FindModel(WeaponId.Rifle).Value;
            var p = n.FindModel(WeaponId.Pistol).Value;
            n = n.WithHand(r, HandSide.Right).WithHand(p, HandSide.Right);
            Assert.AreEqual(p, n.InHand(HandSide.Right));
            Assert.AreEqual(WeaponLocation.BackRight, n.Location(r), "le fusil reprend son étui");
            Assert.AreEqual(WeaponLocation.HandRight, n.Location(p));
        }

        [Test]
        public void InHand_IsTheEntryLocatedInHand()
        {
            var n = LoadoutNet.Default;
            var r = n.FindModel(WeaponId.Rifle).Value;
            Assert.AreEqual(r, n.WithLocation(r, WeaponLocation.HandLeft).InHand(HandSide.Left), "pas de champ séparé : l'emplacement fait foi");
            Assert.IsNull(n.WithHand(r, HandSide.Right).WithLocation(r, WeaponLocation.BackRight).InHand(HandSide.Right));
        }

        [Test]
        public void Location_Unknown_IsNull() => Assert.IsNull(LoadoutNet.Default.Location(ItemId.Make(9, ItemCreator.Owner, 9)));

        [Test]
        public void UnknownItem_IsSafe()
        {
            var n = LoadoutNet.Default;
            var ghost = ItemId.Make(9, ItemCreator.Owner, 9);
            Assert.IsFalse(n.TryFind(ghost, out _));
            Assert.AreEqual(default(WeaponSlotNet), n.Get(ghost));
            Assert.IsNull(n.Location(ghost));
            Assert.Throws<KeyNotFoundException>(() => n.ModelOf(ghost));
            Assert.AreEqual(n, n.WithHand(ghost, HandSide.Right).WithHand(null, HandSide.Right), "numéro inconnu : rien ne change");
        }

        [Test]
        public void Entry_OutOfRange_Throws()
        {
            var n = LoadoutNet.Default;
            Assert.Throws<System.ArgumentOutOfRangeException>(() => n.Entry(4));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => n.Entry(-1));
        }

        [Test]
        public void Default_EqualsFreshInventory() =>
            Assert.AreEqual(LoadoutNet.FromInventory(new WeaponInventory()), LoadoutNet.Default);
    }
}
