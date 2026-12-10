using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class BattleRulesTests
    {
        // ---------- Cercle ----------

        [Test]
        public void Circle_StartsAroundTheWholeMap_EndsAtNothing_InFiveMinutes()
        {
            var c = new CircleSchedule(3, Vector2.zero);
            Assert.AreEqual(CircleSchedule.StartRadius, c.At(0f).Radius, 1e-3f);
            Assert.IsTrue(c.At(0f).Contains(new Vector2(75f, 75f)), "coin de la carte");
            Assert.AreEqual(300f, CircleSchedule.TotalSeconds, 1e-3f);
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

        // ---------- Manche ----------

        [Test]
        public void Round_PreparesThenPlaysThenAnnouncesThenStartsAgain()
        {
            var r = new BattleRound();
            Assert.AreEqual(BattlePhase.Off, r.Phase);
            r.Start(100f);
            Assert.AreEqual(BattlePhase.Prepare, r.Phase);
            Assert.AreEqual(1, r.Number);
            Assert.IsFalse(r.Tick(105f, 5, 0));
            Assert.IsTrue(r.Tick(100f + BattleRound.PrepareSeconds, 5, 0));
            Assert.AreEqual(BattlePhase.Play, r.Phase);
            Assert.IsFalse(r.Tick(150f, 2, 3));
            Assert.IsTrue(r.Tick(160f, 1, 3));
            Assert.AreEqual(BattlePhase.Over, r.Phase);
            Assert.AreEqual(3, r.Winner);
            Assert.IsFalse(r.Tick(161f, 1, 3));
            Assert.IsTrue(r.Tick(160f + BattleRound.OverSeconds, 1, 3));
            Assert.AreEqual(BattlePhase.Prepare, r.Phase);
            Assert.AreEqual(2, r.Number);
        }

        [Test]
        public void Round_AllOutTogether_NoWinner()
        {
            var r = new BattleRound();
            r.Start(0f);
            r.Tick(BattleRound.PrepareSeconds, 2, 0);
            r.Tick(20f, 0, -1);
            Assert.AreEqual(BattlePhase.Over, r.Phase);
            Assert.AreEqual(-1, r.Winner);
        }

        [Test]
        public void Round_AloneIsNotARound()
        {
            var r = new BattleRound();
            r.Start(0f);
            Assert.IsFalse(r.Tick(BattleRound.PrepareSeconds + 1f, 1, 0));
            Assert.AreEqual(BattlePhase.Prepare, r.Phase);
        }

        [Test]
        public void Round_Stop()
        {
            var r = new BattleRound();
            r.Start(0f);
            r.Stop();
            Assert.AreEqual(BattlePhase.Off, r.Phase);
            Assert.IsFalse(r.Tick(50f, 5, 0));
        }

        [TestCase(0, 1, 4)]
        [TestCase(0, 2, 3)]
        [TestCase(0, 6, 0)]
        [TestCase(2, 1, 2)]
        [TestCase(4, 3, 4)]
        public void Bots_FillUpToFive_UnlessChosen(int setting, int players, int bots) =>
            Assert.AreEqual(bots, BattleRound.BotCount(setting, players));
    }
}
