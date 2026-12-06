using NUnit.Framework;
using TMPro;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class RangeRulesTests
    {
        [TestCase(10f, 1)]
        [TestCase(25f, 2)]
        [TestCase(50f, 3)]
        [TestCase(100f, 5)]
        [TestCase(200f, 10)]
        public void Points_ByDistance(float distance, int points) =>
            Assert.AreEqual(points, RangeRules.PointsFor(distance));

        [Test]
        public void MovingOffset_StaysWithinAmplitude_AndMovesAtSpeed()
        {
            for (float t = 0f; t < 20f; t += 0.07f)
                Assert.LessOrEqual(System.Math.Abs(RangeRules.MovingOffset(t)), RangeRules.MovingAmplitude + 1e-4f);
            Assert.AreEqual(-RangeRules.MovingAmplitude, RangeRules.MovingOffset(0f), 1e-4f);
            Assert.AreEqual(-RangeRules.MovingAmplitude + 3f, RangeRules.MovingOffset(1f), 1e-4f); // 3 m/s
        }

        [Test]
        public void TmpEssentials_AreImported() =>
            Assert.IsNotNull(TMP_Settings.defaultFontAsset, "lancer ProjectSetup.Configure (import TMP Essentials)");
    }
}
