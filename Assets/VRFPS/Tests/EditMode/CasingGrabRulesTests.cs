using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Douilles attrapées : portée, pose dans la main, état diffusé aux autres joueurs.</summary>
    public class CasingGrabRulesTests
    {
        static readonly Pose Throw = new Pose(new Vector3(0.4f, 1.2f, -0.3f), Quaternion.Euler(10f, 70f, -25f));
        static readonly Vector3 Vel = new Vector3(1.5f, 2f, -0.5f), Ang = new Vector3(0f, 12f, 3f);

        static HeldCasingNet RoundTrip(HeldCasingNet value)
        {
            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(value);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out HeldCasingNet back);
            return back;
        }

        [Test]
        public void Reach_IsSevenCentimetres_AndHeldCasingSticksOutOfTheFist()
        {
            Assert.AreEqual(0.07f, FxRules.CasingGrabReach, 1e-6f);
            // Repère de prise : +Y = côté pouce. La douille dépasse du poing de ce côté pour rester visible.
            Assert.Greater(FxRules.HeldCasingPose.position.y, 0.015f);
            Assert.Less(FxRules.HeldCasingPose.position.magnitude, 0.05f, "dans la main");
        }

        [Test]
        public void Default_HoldsNothing_InEitherHand()
        {
            var net = default(HeldCasingNet);
            Assert.IsNull(net.Hand(HandSide.Left).Held);
            Assert.IsNull(net.Hand(HandSide.Right).Held);
        }

        [Test]
        public void With_SetsOneHand_LeavesTheOther()
        {
            var net = default(HeldCasingNet).With(HandSide.Right, CasingHandNet.Holding(WeaponId.Shotgun));
            Assert.AreEqual(WeaponId.Shotgun, net.Hand(HandSide.Right).Held);
            Assert.IsNull(net.Hand(HandSide.Left).Held);
            net = net.With(HandSide.Left, CasingHandNet.Holding(WeaponId.Pistol));
            Assert.AreEqual(WeaponId.Pistol, net.Hand(HandSide.Left).Held);
            Assert.AreEqual(WeaponId.Shotgun, net.Hand(HandSide.Right).Held);
        }

        [Test]
        public void Serialize_Held_RoundTrips()
        {
            var net = default(HeldCasingNet).With(HandSide.Left, CasingHandNet.Holding(WeaponId.Sniper));
            Assert.AreEqual(net, RoundTrip(net));
            Assert.AreEqual(WeaponId.Sniper, RoundTrip(net).Hand(HandSide.Left).Held);
        }

        [Test]
        public void Serialize_Thrown_CarriesPoseAndVelocity()
        {
            var net = default(HeldCasingNet).With(HandSide.Right, CasingHandNet.Thrown(Throw, Vel, Ang));
            var back = RoundTrip(net).Hand(HandSide.Right);
            Assert.IsNull(back.Held);
            Assert.Less(Vector3.Distance(Throw.position, back.ThrowPose.position), 1e-6f);
            Assert.Less(Quaternion.Angle(Throw.rotation, back.ThrowPose.rotation), 0.01f);
            Assert.Less(Vector3.Distance(Vel, back.Velocity), 1e-6f);
            Assert.Less(Vector3.Distance(Ang, back.Angular), 1e-6f);
        }

        [Test]
        public void Equality_IgnoresStaleThrowData_WhileHeld()
        {
            var a = CasingHandNet.Holding(WeaponId.Rifle);
            var b = CasingHandNet.Holding(WeaponId.Rifle);
            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, CasingHandNet.Holding(WeaponId.Pistol));
            Assert.AreNotEqual(CasingHandNet.Thrown(Throw, Vel, Ang), CasingHandNet.Thrown(Throw, Vel * 2f, Ang));
        }
    }
}
