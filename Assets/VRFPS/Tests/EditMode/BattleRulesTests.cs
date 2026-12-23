using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class BattleRulesTests
    {
        // ---------- Cercle ----------

        [Test]
        public void Circle_StartsAroundTheWholeMap_EndsAtNothing_InSixMinutes()
        {
            var c = new CircleSchedule(3, Vector2.zero);
            Assert.AreEqual(CircleSchedule.StartRadius, c.At(0f).Radius, 1e-3f);
            Assert.IsTrue(c.At(0f).Contains(new Vector2(149f, 149f)), "coin de la carte");
            Assert.AreEqual(350f, CircleSchedule.TotalSeconds, 1e-3f);
            Assert.AreEqual(0f, c.At(CircleSchedule.TotalSeconds).Radius, 1e-3f);
            Assert.AreEqual(0f, c.At(CircleSchedule.TotalSeconds + 100f).Radius, 1e-3f);
        }

        [Test]
        public void Circle_NeverLeavesThePreviousOne_AndNeverJumps([Values(1, 2, 3, 42)] int seed)
        {
            var c = new CircleSchedule(seed, new Vector2(1200f, 0f));
            var before = c.At(0f);
            for (float t = 0.5f; t <= CircleSchedule.TotalSeconds; t += 0.5f)
            {
                var now = c.At(t);
                Assert.LessOrEqual(Vector2.Distance(now.Center, before.Center) + now.Radius, before.Radius + 0.01f, $"à {t} s");
                Assert.LessOrEqual(before.Radius - now.Radius, 1f, $"au plus 2 m/s, à {t} s");
                before = now;
            }
        }

        [Test]
        public void Circle_WaitsThenShrinks_TowardsTheAnnouncedOne()
        {
            var c = new CircleSchedule(7, Vector2.zero);
            float wait = c.SecondsToMove(0f);
            Assert.Greater(wait, 10f);
            Assert.AreEqual(CircleSchedule.StartRadius, c.At(wait - 0.1f).Radius, 1e-3f);
            Assert.AreEqual(0f, c.SecondsToMove(wait + 1f));
            Assert.Less(c.At(wait + 5f).Radius, CircleSchedule.StartRadius);
            var announced = c.Next(0f);
            float end = 0f;
            while (c.At(end).Radius > announced.Radius + 1e-3f) end += 0.25f;
            Assert.Less(Vector2.Distance(announced.Center, c.At(end).Center), 0.01f);
        }

        [Test]
        public void Circle_SameSeedSameCircle_OtherSeedOtherCircle()
        {
            Assert.AreEqual(new CircleSchedule(5, Vector2.zero).At(200f).Center, new CircleSchedule(5, Vector2.zero).At(200f).Center);
            Assert.AreNotEqual(new CircleSchedule(5, Vector2.zero).At(200f).Center, new CircleSchedule(6, Vector2.zero).At(200f).Center);
        }

        [Test]
        public void Circle_HurtsMoreAndMore()
        {
            var c = new CircleSchedule(1, Vector2.zero);
            Assert.AreEqual(1f, c.DamagePerSecond(0f));
            Assert.AreEqual(10f, c.DamagePerSecond(CircleSchedule.TotalSeconds + 1f));
            for (float t = 1f; t < CircleSchedule.TotalSeconds; t++) Assert.GreaterOrEqual(c.DamagePerSecond(t), c.DamagePerSecond(t - 1f));
        }
    }
}
