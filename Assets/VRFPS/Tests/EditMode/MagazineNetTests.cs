using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Chargeurs et chambres diffusés à tous : aller-retour réseau, égalité, miroir reconstruit.</summary>
    public class MagazineNetTests
    {
        static ItemId W(WeaponId model) => MagazineLedgerTests.W(model);

        static T RoundTrip<T>(T value) where T : unmanaged, INetworkSerializable
        {
            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(value);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out T back);
            return back;
        }

        [Test]
        public void MagazineNet_RoundTrip()
        {
            var m = new MagazineState(ItemId.Make(2, ItemCreator.Host, 7), AmmoType.Rifle556, 12)
                { Where = MagLocation.InWeapon, Weapon = ItemId.Make(2, ItemCreator.Owner, 2) };
            var back = RoundTrip(MagazineNet.From(m)).ToState();
            Assert.AreEqual(m.Id, back.Id);
            Assert.AreEqual(AmmoType.Rifle556, back.Type);
            Assert.AreEqual(12, back.Rounds);
            Assert.AreEqual(30, back.Capacity);
            Assert.AreEqual(MagLocation.InWeapon, back.Where);
            Assert.AreEqual(m.Weapon, back.Weapon);
        }

        [Test]
        public void MagazineNet_RoundTrip_ChestSlot()
        {
            var m = new MagazineState(ItemId.Make(2, ItemCreator.Host, 8), AmmoType.Sniper308, 5) { Where = MagLocation.Chest, Slot = 4 };
            var back = RoundTrip(MagazineNet.From(m)).ToState();
            Assert.AreEqual(MagLocation.Chest, back.Where);
            Assert.AreEqual(4, back.Slot);
            Assert.IsTrue(back.Weapon.IsNone);
        }

        [Test]
        public void ChamberNet_RoundTrip_Flags()
        {
            var c = new ChamberState(ItemId.Make(2, ItemCreator.Owner, 1), WeaponId.Pistol)
                { Inserted = ItemId.Make(2, ItemCreator.Host, 3), Chambered = false, BoltLocked = true };
            var back = RoundTrip(ChamberNet.From(c)).ToState();
            Assert.AreEqual(c.Weapon, back.Weapon);
            Assert.AreEqual(WeaponId.Pistol, back.Model);
            Assert.IsFalse(back.Chambered);
            Assert.IsTrue(back.BoltLocked);
            Assert.AreEqual(c.Inserted, back.Inserted);
        }

        [Test]
        public void ChamberNet_RoundTrip_Tube()
        {
            var c = new ChamberState(ItemId.Make(2, ItemCreator.Owner, 3), WeaponId.Shotgun) { TubeRounds = 6, Chambered = true };
            var back = RoundTrip(ChamberNet.From(c)).ToState();
            Assert.AreEqual(6, back.TubeRounds);
            Assert.IsTrue(back.Chambered);
            Assert.IsFalse(back.BoltLocked);
            Assert.IsFalse(back.Spent);
        }

        [Test]
        public void ChamberNet_RoundTrip_Spent()
        {
            var c = new ChamberState(ItemId.Make(2, ItemCreator.Owner, 3), WeaponId.Shotgun) { TubeRounds = 7, Spent = true };
            var back = RoundTrip(ChamberNet.From(c)).ToState();
            Assert.IsTrue(back.Spent);
            Assert.IsFalse(back.Chambered);
        }

        [Test]
        public void Equality_SeesRoundsAndFlags()
        {
            var a = MagazineNet.From(new MagazineState(ItemId.Make(1, ItemCreator.Host, 1), AmmoType.Pistol9, 5));
            var b = MagazineNet.From(new MagazineState(ItemId.Make(1, ItemCreator.Host, 1), AmmoType.Pistol9, 4));
            Assert.AreNotEqual(a, b);
            var c1 = new ChamberState(W(WeaponId.Rifle), WeaponId.Rifle) { Chambered = true };
            var c2 = new ChamberState(W(WeaponId.Rifle), WeaponId.Rifle) { Chambered = false };
            Assert.AreNotEqual(ChamberNet.From(c1), ChamberNet.From(c2));
        }

        [Test]
        public void Restore_MirrorsLedger()
        {
            var l = MagazineLedgerTests.New();
            l.ConsumeShot(W(WeaponId.Rifle));
            var mirror = new MagazineLedger(new AmmoSettings(), null);
            mirror.Restore(l.Magazines.Select(m => MagazineNet.From(m).ToState()), l.Chambers.Select(c => ChamberNet.From(c).ToState()), l.ChestShells);
            Assert.AreEqual(28, mirror.LoadedRounds(W(WeaponId.Rifle)));
            Assert.AreEqual(90, mirror.ChestRounds(AmmoType.Rifle556));
            Assert.AreEqual(8, mirror.ChestRounds(AmmoType.Shell12));
            Assert.IsTrue(mirror.ConsumeShot(W(WeaponId.Rifle)), "le miroir prédit les tirs");
        }
    }
}
