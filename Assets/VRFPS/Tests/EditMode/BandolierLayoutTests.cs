using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class BandolierLayoutTests
    {
        static readonly Vector3 Head = new Vector3(0f, 1.65f, 0f);

        static Vector3 Local(Pose p) => p.position - Head;

        [Test]
        public void RightHanded_BeltOnTheLeftHip_LeftHanded_OnTheRight()
        {
            var right = BandolierLayout.Pose(Head, Quaternion.identity, HolsterLayout.StandingEyeHeight, BodyFit.Default);
            Assert.Less(Local(right).x, 0f, "droitier : hanche gauche");
            Assert.AreEqual(-0.18f, Local(right).x, 1e-4f);
            Assert.AreEqual(0.05f, Local(right).z, 1e-4f, "un peu devant");
            Assert.AreEqual(-BandolierLayout.HipDrop, Local(right).y, 1e-4f, "à la hanche debout");
            var left = BandolierLayout.Pose(Head, Quaternion.identity, HolsterLayout.StandingEyeHeight,
                BodyFit.From(SessionValues.Defaults.With(SettingId.LeftHanded, 1)));
            Assert.Greater(Local(left).x, 0f, "gaucher : hanche droite");
        }

        [Test]
        public void FollowsBodyYaw_AndRaiseSetting()
        {
            var yaw = Quaternion.Euler(0f, 90f, 0f);
            var p = BandolierLayout.Pose(Head, yaw, HolsterLayout.StandingEyeHeight, BodyFit.Default);
            Assert.AreEqual(0.18f, Local(p).z, 1e-4f, "corps tourné vers +x : la gauche est vers +z");
            Assert.Less(Quaternion.Angle(yaw, p.rotation), 0.01f);
            var up = BodyFit.From(SessionValues.Defaults.With(SettingId.BeltHeight, SessionRules.Default(SettingId.BeltHeight) + 2));
            Assert.AreEqual(-BandolierLayout.HipDrop + 0.04f, Local(BandolierLayout.Pose(Head, Quaternion.identity, 1.65f, up)).y, 1e-4f);
        }

        [Test]
        public void Crouched_DropsLessUnderTheEyes()
        {
            float standing = Local(BandolierLayout.Pose(Head, Quaternion.identity, 1.65f, BodyFit.Default)).y;
            float crouched = Local(BandolierLayout.Pose(Head, Quaternion.identity, 1.0f, BodyFit.Default)).y;
            Assert.Greater(crouched, standing);
        }

        [Test]
        public void InReach_DefaultTwelveCentimetres()
        {
            var belt = BandolierLayout.Pose(Head, Quaternion.identity, 1.65f, BodyFit.Default);
            Assert.IsTrue(BandolierLayout.InReach(belt.position + Vector3.forward * 0.11f, belt, BodyFit.Default));
            Assert.IsFalse(BandolierLayout.InReach(belt.position + Vector3.forward * 0.13f, belt, BodyFit.Default));
        }

        [Test]
        public void Shown_RealCountsShells_CreativeAlwaysFull()
        {
            Assert.AreEqual(8, BandolierLayout.Shown(12, GameMode.Real));
            Assert.AreEqual(3, BandolierLayout.Shown(3, GameMode.Real));
            Assert.AreEqual(0, BandolierLayout.Shown(0, GameMode.Real));
            Assert.AreEqual(8, BandolierLayout.Shown(0, GameMode.Creative));
        }
    }
}
