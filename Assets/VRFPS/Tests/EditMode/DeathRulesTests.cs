using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class DeathRulesTests
    {
        [Test]
        public void Dark_HidesTheCut_ThenShowsTheFall_ThenHidesTheReturn()
        {
            Assert.AreEqual(1f, DeathRules.Dark(0f));
            Assert.AreEqual(0f, DeathRules.Dark(0.5f), 1e-3f);
            Assert.AreEqual(0f, DeathRules.Dark(DeathRules.Seconds - DeathRules.EndFade - 0.01f), 1e-3f);
            Assert.AreEqual(1f, DeathRules.Dark(DeathRules.Seconds), 1e-3f);
            Assert.AreEqual(1f, DeathRules.Dark(DeathRules.Seconds + 3f), "retour en retard : encore noir");
        }

        [Test]
        public void View_SeesTheBodyAndTheShooterBeyond()
        {
            var from = new Vector3(0f, 1.5f, 80f);
            var at = DeathRules.ViewPoint(Vector3.zero, from, (_, _, length) => length);
            Assert.AreEqual(DeathRules.Height, at.y, 0.01f);
            Assert.AreEqual(DeathRules.Distance, new Vector2(at.x, at.z).magnitude, 0.01f);
            Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(-at, Vector3.up), Vector3.ProjectOnPlane(from - at, Vector3.up)), 40f);
        }

        [Test]
        public void View_WallBehind_LooksFromElsewhere()
        {
            var at = DeathRules.ViewPoint(Vector3.zero, new Vector3(0f, 1.5f, 80f), (_, way, length) => way.z < 0f ? 0.5f : length);
            Assert.GreaterOrEqual(at.z, 0f);
        }
    }
}
