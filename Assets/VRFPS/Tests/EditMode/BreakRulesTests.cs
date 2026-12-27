using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Casse de la caméra : vitre intacte jusqu'au sol, fendue au premier choc, cassée au second.</summary>
    public class BreakRulesTests
    {
        [Test]
        public void Glass_IsWhole_UntilTheGround_ThenCracks_ThenBreaks()
        {
            foreach (var b in BreakRules.All)
            {
                Assert.AreEqual(0f, BreakRules.FirstFront(b, BreakRules.FirstHit - 0.01f), b.Name);
                Assert.Greater(BreakRules.FirstFront(b, BreakRules.FirstHit), 0.02f, b.Name);
                Assert.AreEqual(0.02f + b.Reach, BreakRules.FirstFront(b, BreakRules.SecondHit), 1e-4f, "pas plus loin avant le second");
                Assert.AreEqual(0f, BreakRules.SecondFront(BreakRules.SecondHit - 0.01f));
                Assert.Greater(BreakRules.SecondFront(BreakRules.SecondHit + BreakRules.Spread), 1.3f, "toute la vitre");
            }
        }

        [Test]
        public void EachBreak_HasItsTwoPictures()
        {
            Assert.AreEqual(8, BreakRules.All.Length);
            foreach (var b in BreakRules.All)
                for (int k = 1; k <= 2; k++) Assert.IsNotNull(Resources.Load<Texture2D>($"VRFPS/Casses/Casse-{b.Name}-{k}"), b.Name);
        }

        [Test]
        public void NeverTheSameBreakTwice_AndAllComeUp()
        {
            var seen = new bool[BreakRules.All.Length];
            for (int last = -1; last < seen.Length; last++)
                for (float d = 0f; d <= 1f; d += 0.01f)
                {
                    int n = BreakRules.Next(last, d);
                    Assert.That(n, Is.InRange(0, seen.Length - 1));
                    Assert.AreNotEqual(last, n);
                    seen[n] = true;
                }
            CollectionAssert.DoesNotContain(seen, false);
        }

        [Test]
        public void Camera_LandsAtTheFirstHit_AndBouncesOnce()
        {
            Assert.AreEqual(0f, BreakRules.Drop(0f));
            Assert.AreEqual(1f, BreakRules.Drop(BreakRules.FirstHit), 1e-4f);
            Assert.AreEqual(1f, BreakRules.Bounce(BreakRules.FirstHit + BreakRules.Rebound * 0.5f), 1e-3f);
            Assert.AreEqual(0f, BreakRules.Bounce(BreakRules.SecondHit + 0.01f));
        }

        [Test]
        public void WholeDeath_FitsBeforeTheReturn() =>
            Assert.Less(BreakRules.Whole + DeathRules.CutHold + DeathRules.ReplayShort + 1f, DeathRules.Seconds - DeathRules.EndFade);
    }
}
