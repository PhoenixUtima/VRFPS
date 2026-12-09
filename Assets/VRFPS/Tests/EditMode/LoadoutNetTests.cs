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
            Assert.IsNull(net.InHandItem);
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
            inv.TryTake(r, out _);
            var net = LoadoutNet.FromInventory(inv);
            Assert.AreEqual(r, net.InHandItem);
            Assert.AreEqual(WeaponId.Rifle, net.InHandWeapon);
            Assert.AreEqual(WeaponId.Rifle, net.ModelOf(r));
        }

        [Test]
        public void RoundTrip_KeepsEverything()
        {
            var inv = new WeaponInventory(5);
            inv.TryTake(inv.FindModel(WeaponId.Sniper).Value, out _);
            var net = LoadoutNet.FromInventory(inv);
            var back = RoundTrip(net);
            Assert.AreEqual(net, back);
            Assert.AreEqual(3, back.Count);
            Assert.AreEqual(net.InHandItem, back.InHandItem);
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
        public void WithInHandItem_SendsPreviousToVacatedHolster()
        {
            var n = LoadoutNet.Default;
            var r = n.FindModel(WeaponId.Rifle).Value;
            var p = n.FindModel(WeaponId.Pistol).Value;
            n = n.WithInHandItem(r).WithInHandItem(p);
            Assert.AreEqual(p, n.InHandItem);
            Assert.AreEqual(WeaponLocation.BackRight, n.Location(r), "le fusil reprend son étui");
            Assert.AreEqual(WeaponLocation.Hand, n.Location(p));
        }

        [Test]
        public void InHand_IsTheEntryLocatedInHand()
        {
            var n = LoadoutNet.Default;
            var r = n.FindModel(WeaponId.Rifle).Value;
            Assert.AreEqual(r, n.WithLocation(r, WeaponLocation.Hand).InHandItem, "pas de champ séparé : l'emplacement fait foi");
            Assert.IsNull(n.WithInHandItem(r).WithLocation(r, WeaponLocation.BackRight).InHandItem);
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
            Assert.AreEqual(n, n.WithInHandItem(ghost).WithInHandItem(null), "numéro inconnu : rien ne change");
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
