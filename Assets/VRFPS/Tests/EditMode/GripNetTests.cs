using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>État de prise diffusé aux autres joueurs : mains, et ancre de la main qui n'est pas sur la poignée.</summary>
    public class GripNetTests
    {
        static readonly Pose Anchor = new Pose(new Vector3(0.01f, -0.03f, -0.22f), Quaternion.Euler(3f, -12f, 40f));

        static GripNet RoundTrip(GripNet value)
        {
            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(value);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out GripNet back);
            return back;
        }

        [Test]
        public void From_Model_CarriesFreeHandAndAnchor()
        {
            var g = new GripModel();
            g.ForceGrip(HandSide.Right);
            g.TryGrab(HandSide.Left, 0.3f, 0.3f, 0f, Anchor);
            var net = GripNet.From(g);
            Assert.AreEqual(HandSide.Right, net.GripHand);
            Assert.IsNull(net.BarrelHand);
            Assert.AreEqual(HandSide.Left, net.FreeHand);
            Assert.AreEqual(HandSide.Left, net.SupportHand);
            Assert.IsTrue(net.Anchor.HasValue);
            Assert.Less(Vector3.Distance(Anchor.position, net.Anchor.Value.position), 1e-6f);
            Assert.Less(Quaternion.Angle(Anchor.rotation, net.Anchor.Value.rotation), 0.01f);
        }

        [Test]
        public void Serialize_RoundTrip_KeepsEverything()
        {
            var net = new GripNet(null, HandSide.Left, null, Anchor);
            var back = RoundTrip(net);
            Assert.AreEqual(net, back);
            Assert.AreEqual(HandSide.Left, back.BarrelHand);
            Assert.Less(Vector3.Distance(Anchor.position, back.Anchor.Value.position), 1e-6f);

            var plain = RoundTrip(new GripNet(HandSide.Right, HandSide.Left));
            Assert.IsNull(plain.Anchor);
            Assert.IsNull(plain.FreeHand);
            Assert.AreEqual(HandSide.Right, plain.GripHand);
        }

        [Test]
        public void Equality_SeesAnchorChanges()
        {
            var a = new GripNet(HandSide.Right, null, HandSide.Left, Anchor);
            var b = new GripNet(HandSide.Right, null, HandSide.Left, new Pose(Anchor.position + Vector3.up * 0.01f, Anchor.rotation));
            Assert.AreNotEqual(a, b);
            Assert.AreEqual(a, new GripNet(HandSide.Right, null, HandSide.Left, Anchor));
            Assert.AreNotEqual(a, new GripNet(HandSide.Right, null, HandSide.Left, null));
        }

        [Test]
        public void Holds_AnyPart()
        {
            var net = new GripNet(null, null, HandSide.Left, Anchor);
            Assert.IsTrue(net.Holds(HandSide.Left));
            Assert.IsFalse(net.Holds(HandSide.Right));
            Assert.IsTrue(new GripNet(HandSide.Right, null).Holds(HandSide.Right));
            Assert.IsFalse(GripNet.None.Holds(HandSide.Left));
        }

        [Test]
        public void HandsNet_TwoWeapons_RoundTrip()
        {
            var held = new HeldWeapons();
            var pistol = WeaponInventory.StarterItem(0, WeaponId.Pistol);
            var rifle = WeaponInventory.StarterItem(0, WeaponId.Rifle);
            held.TryTake(rifle, HandSide.Right, GripPart.Barrel, Pose.identity);
            held.TryTake(pistol, HandSide.Left, GripPart.Free, Anchor);
            var net = HandsNet.From(held);

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(net);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out HandsNet back);

            Assert.AreEqual(net, back);
            Assert.AreEqual(HandSide.Right, back.For(HandSide.Right).BarrelHand);
            Assert.AreEqual(HandSide.Left, back.For(HandSide.Left).FreeHand);
            Assert.AreEqual(Anchor.position, back.For(HandSide.Left).Anchor.Value.position);
            Assert.IsTrue(back.Holds(HandSide.Left));
            Assert.IsTrue(back.Holds(HandSide.Right));
            Assert.IsFalse(HandsNet.None.Holds(HandSide.Left));
            Assert.AreEqual(GripNet.None, HandsNet.None.For(HandSide.Right));
        }

        [Test]
        public void HandsNet_TwoHanded_UnderPrincipal()
        {
            var held = new HeldWeapons();
            var rifle = WeaponInventory.StarterItem(0, WeaponId.Rifle);
            held.TryTake(rifle, HandSide.Left, GripPart.Grip, Pose.identity);
            held.TryGrab(rifle, HandSide.Right, 1f, 0f, 1f, Pose.identity);
            var net = HandsNet.From(held);
            Assert.AreEqual(HandSide.Right, net.For(HandSide.Left).BarrelHand, "sous la main de la poignée");
            Assert.IsFalse(net.For(HandSide.Right).IsHeld);
            Assert.IsTrue(net.Holds(HandSide.Right));
            Assert.AreEqual(net.For(HandSide.Left), HandsNet.None.With(HandSide.Left, net.For(HandSide.Left)).For(HandSide.Left));
        }
    }
}
