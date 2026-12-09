using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>R4 : main derrière le bas du dos 3 s → le sac s'ouvre devant soi.</summary>
    public class BagGestureTests
    {
        static readonly Vector3 Head = new Vector3(1f, 1.6f, 2f);

        [Test]
        public void InZone_LowerBack_NotShoulderHolsterNorThigh()
        {
            var yaw = Quaternion.Euler(0f, 90f, 0f);
            Assert.IsTrue(BagLayout.InZone(Head + yaw * new Vector3(0f, -0.7f, -0.2f), Head, yaw), "bas du dos");
            Assert.IsTrue(BagLayout.InZone(Head + yaw * new Vector3(0.25f, -0.9f, -0.15f), Head, yaw), "fesse droite");
            Assert.IsFalse(BagLayout.InZone(Head + yaw * new Vector3(0f, -0.7f, 0.2f), Head, yaw), "devant le ventre");
            Assert.IsFalse(BagLayout.InZone(HolsterLayout.GrabPoint(WeaponLocation.BackRight, Head, yaw), Head, yaw), "étui du dos");
            Assert.IsFalse(BagLayout.InZone(HolsterLayout.GrabPoint(WeaponLocation.Thigh, Head, yaw), Head, yaw), "étui de cuisse");
            Assert.IsFalse(BagLayout.InZone(Head + yaw * new Vector3(0.5f, -0.7f, -0.2f), Head, yaw), "trop sur le côté");
        }

        [Test]
        public void BagPose_InFrontBelowEyes_TiltedTowardPlayer()
        {
            var yaw = Quaternion.Euler(0f, 90f, 0f);
            var pose = BagLayout.BagPose(Head, yaw);
            var local = Quaternion.Inverse(yaw) * (pose.position - Head);
            Assert.AreEqual(0f, local.x, 1e-4f);
            Assert.AreEqual(-0.5f, local.y, 1e-4f);
            Assert.AreEqual(0.45f, local.z, 1e-4f);
            var up = Quaternion.Inverse(yaw) * (pose.rotation * Vector3.up);
            Assert.Less(up.z, -0.6f, "le fond du sac regarde le joueur");
            Assert.Greater(up.y, 0.6f);
        }

        [Test]
        public void Gesture_FiresAfter3s_OnceUntilRearmed()
        {
            var g = new BagGesture();
            Assert.AreEqual(3f, BagGesture.HoldSeconds);
            for (int i = 0; i < 29; i++) Assert.IsFalse(g.Tick(true, 0.1f));
            Assert.AreEqual(29f / 30f, g.Progress, 1e-3f);
            Assert.IsTrue(g.Tick(true, 0.1f), "3 s");
            for (int i = 0; i < 40; i++) Assert.IsFalse(g.Tick(true, 0.1f), "une fois, tant qu'on ne sort pas de la zone");
            Assert.AreEqual(0f, g.Progress);
            Assert.IsFalse(g.Tick(false, 0.1f));
            for (int i = 0; i < 29; i++) g.Tick(true, 0.1f);
            Assert.IsTrue(g.Tick(true, 0.1f), "réarmé");
        }

        [Test]
        public void Gesture_LeavingResets()
        {
            var g = new BagGesture();
            for (int i = 0; i < 20; i++) g.Tick(true, 0.1f);
            Assert.IsFalse(g.Tick(false, 0.1f));
            Assert.AreEqual(0f, g.Progress);
            for (int i = 0; i < 29; i++) Assert.IsFalse(g.Tick(true, 0.1f));
            Assert.IsTrue(g.Tick(true, 0.1f));
        }

        [Test]
        public void Gesture_CustomDuration()
        {
            var g = new BagGesture();
            Assert.IsFalse(g.Tick(true, 0.1f, 0.2f));
            Assert.IsTrue(g.Tick(true, 0.1f, 0.2f));
        }
    }
}
