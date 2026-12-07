using System;
using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class ItemIdTests
    {
        [Test]
        public void Make_RoundTrips()
        {
            var id = ItemId.Make(5, ItemCreator.Host, 42);
            Assert.AreEqual(5, id.Owner);
            Assert.AreEqual(ItemCreator.Host, id.Creator);
            Assert.AreEqual(42u, id.Serial);
            Assert.IsFalse(id.IsNone);
        }

        [Test]
        public void None_IsDefault()
        {
            Assert.AreEqual(ItemId.None, default(ItemId));
            Assert.IsTrue(ItemId.None.IsNone);
            Assert.AreEqual(0u, ItemId.None.Value);
        }

        [Test]
        public void Make_SerialOutOfRange_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ItemId.Make(0, ItemCreator.Owner, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => ItemId.Make(0, ItemCreator.Owner, ItemId.MaxSerial + 1));
            Assert.AreEqual(ItemId.MaxSerial, ItemId.Make(4095, ItemCreator.Host, ItemId.MaxSerial).Serial);
        }

        [Test]
        public void OwnerAndHost_NeverCollide()
        {
            Assert.AreNotEqual(ItemId.Make(3, ItemCreator.Owner, 7), ItemId.Make(3, ItemCreator.Host, 7));
            Assert.AreNotEqual(ItemId.Make(3, ItemCreator.Owner, 7), ItemId.Make(4, ItemCreator.Owner, 7));
        }

        [Test]
        public void Owner_WrapsAt4096() => Assert.AreEqual(3, ItemId.Make(4096 + 3, ItemCreator.Owner, 1).Owner);

        [Test]
        public void CreatedFor_MatchesOwnerOnly()
        {
            var id = ItemId.Make(2, ItemCreator.Host, 1);
            Assert.IsTrue(id.CreatedFor(2));
            Assert.IsFalse(id.CreatedFor(1));
            Assert.IsFalse(ItemId.None.CreatedFor(0));
        }

        [Test]
        public void ToString_IsReadable()
        {
            Assert.AreEqual("#1o2", ItemId.Make(1, ItemCreator.Owner, 2).ToString());
            Assert.AreEqual("#0h7", ItemId.Make(0, ItemCreator.Host, 7).ToString());
            Assert.AreEqual("#none", ItemId.None.ToString());
        }

        [Test]
        public void Allocator_StartsAtOne_AllDistinct()
        {
            var a = new ItemIdAllocator(9, ItemCreator.Owner);
            var ids = Enumerable.Range(0, 1000).Select(_ => a.Next()).ToList();
            Assert.AreEqual(1u, ids[0].Serial);
            Assert.AreEqual(1000, ids.Distinct().Count());
            Assert.IsTrue(ids.All(i => i.CreatedFor(9) && i.Creator == ItemCreator.Owner));
        }

        [Test]
        public void Allocator_Exhausted_Throws()
        {
            var a = new ItemIdAllocator(0, ItemCreator.Host, ItemId.MaxSerial);
            Assert.AreEqual(ItemId.MaxSerial, a.Next().Serial);
            Assert.Throws<InvalidOperationException>(() => a.Next());
        }
    }
}
