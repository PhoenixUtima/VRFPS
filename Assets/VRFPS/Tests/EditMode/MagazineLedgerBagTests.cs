using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>R4 : chargeurs et cartouches de chasse rangés dans le sac, au registre des munitions de l'hôte.</summary>
    public class MagazineLedgerBagTests
    {
        static MagazineLedger New(GameMode mode = GameMode.Real) => MagazineLedgerTests.New(mode);

        static MagazineState TakeRifleMag(MagazineLedger l, HandSide hand = HandSide.Left)
        {
            Assert.IsTrue(l.TakeFromChest(AmmoType.Rifle556, hand));
            return l.InHand(hand);
        }

        [Test]
        public void StoreInBag_KeepsRounds_TakeBack()
        {
            var l = New();
            var m = TakeRifleMag(l);
            m.Rounds = 17;
            Assert.IsTrue(l.StoreInBag(HandSide.Left));
            Assert.IsNull(l.InHand(HandSide.Left));
            Assert.AreEqual(MagLocation.Bag, m.Where);
            Assert.AreEqual(new[] { m.Id }, l.BagMags().Select(b => b.Id).ToArray());
            Assert.IsFalse(l.StoreInBag(HandSide.Left), "plus rien en main");
            Assert.IsTrue(l.TakeFromBag(m.Id, HandSide.Right));
            Assert.AreSame(m, l.InHand(HandSide.Right));
            Assert.AreEqual(17, m.Rounds);
            Assert.AreEqual(0, l.BagMags().Count);
        }

        [Test]
        public void StoreInBag_Creative_KeepsTheMag()
        {
            var l = New(GameMode.Creative);
            var m = TakeRifleMag(l);
            Assert.IsTrue(l.StoreInBag(HandSide.Left));
            Assert.AreEqual(MagLocation.Bag, l.Magazine(m.Id).Where, "le sac garde le chargeur, même en créatif");
        }

        [Test]
        public void TakeFromBag_HandBusy_Refused()
        {
            var l = New();
            var m = TakeRifleMag(l);
            Assert.IsTrue(l.StoreInBag(HandSide.Left));
            TakeRifleMag(l, HandSide.Right);
            Assert.IsFalse(l.TakeFromBag(m.Id, HandSide.Right), "la main tient un chargeur");
            Assert.IsTrue(l.TakeShell(HandSide.Left));
            Assert.IsFalse(l.TakeFromBag(m.Id, HandSide.Left), "la main tient une cartouche");
            Assert.IsFalse(l.TakeFromBag(new ItemId(999999), HandSide.Left), "pas dans le sac");
            Assert.AreEqual(MagLocation.Bag, m.Where);
        }

        [Test]
        public void Shells_StoreTake_Count()
        {
            var l = New();
            int chest = l.ChestShells;
            Assert.IsTrue(l.TakeShell(HandSide.Left));
            Assert.IsTrue(l.StoreShellInBag(HandSide.Left));
            Assert.IsFalse(l.ShellInHand(HandSide.Left));
            Assert.AreEqual(1, l.BagShells);
            Assert.AreEqual(chest - 1, l.ChestShells, "pas rendue à la cartouchière");
            Assert.IsFalse(l.StoreShellInBag(HandSide.Left), "plus de cartouche en main");
            Assert.IsTrue(l.TakeShellFromBag(HandSide.Right));
            Assert.IsTrue(l.ShellInHand(HandSide.Right));
            Assert.AreEqual(0, l.BagShells);
            Assert.IsFalse(l.TakeShellFromBag(HandSide.Left), "sac vide");
        }

        [Test]
        public void DiscardFromBag_RemovesOnlyBagItems()
        {
            var l = New();
            var a = TakeRifleMag(l);
            Assert.IsTrue(l.StoreInBag(HandSide.Left));
            var held = TakeRifleMag(l);
            Assert.IsTrue(l.TakeShell(HandSide.Right));
            Assert.IsTrue(l.StoreShellInBag(HandSide.Right));
            Assert.IsTrue(l.TakeShell(HandSide.Right));
            Assert.IsTrue(l.StoreShellInBag(HandSide.Right));
            l.DiscardFromBag(new[] { a.Id, held.Id }, 5);
            Assert.IsNull(l.Magazine(a.Id), "rangé : retiré");
            Assert.AreSame(held, l.InHand(HandSide.Left), "tenu : gardé");
            Assert.AreEqual(0, l.BagShells, "jamais sous zéro");
        }

        [Test]
        public void RefillAll_KeepsBag()
        {
            var l = New();
            var m = TakeRifleMag(l);
            m.Rounds = 3;
            Assert.IsTrue(l.StoreInBag(HandSide.Left));
            Assert.IsTrue(l.TakeShell(HandSide.Right));
            Assert.IsTrue(l.StoreShellInBag(HandSide.Right));
            l.RefillAll();
            Assert.AreEqual(MagLocation.Bag, l.Magazine(m.Id).Where);
            Assert.AreEqual(3, l.Magazine(m.Id).Rounds);
            Assert.AreEqual(1, l.BagShells);
        }

        [Test]
        public void FillChest_KeepsBag()
        {
            var l = New();
            var m = TakeRifleMag(l);
            Assert.IsTrue(l.StoreInBag(HandSide.Left));
            l.FillChest();
            Assert.AreEqual(MagLocation.Bag, l.Magazine(m.Id).Where);
        }

        [Test]
        public void Restore_CarriesBagShells()
        {
            var l = New();
            var mirror = new MagazineLedger(new AmmoSettings(), null);
            mirror.Restore(l.Magazines, l.Chambers, l.ChestShells, 0, 0, 4);
            Assert.AreEqual(4, mirror.BagShells);
        }
    }
}
