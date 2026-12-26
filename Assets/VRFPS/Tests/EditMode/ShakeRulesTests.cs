using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class ShakeRulesTests
    {
        [Test]
        public void Strong_Near_Nothing_Far()
        {
            Assert.AreEqual(1f, ShakeRules.Strength(2f, 14f, 190f));
            Assert.AreEqual(0f, ShakeRules.Strength(190f, 14f, 190f));
            Assert.Greater(ShakeRules.Strength(40f, 14f, 190f), 3f * ShakeRules.Strength(130f, 14f, 190f));
        }

        [Test]
        public void Waits_ForTheBlast_ThenDiesOut()
        {
            Assert.AreEqual(0f, ShakeRules.Fade(-0.1f, 2f));
            Assert.AreEqual(1f, ShakeRules.Fade(0f, 2f));
            Assert.AreEqual(0f, ShakeRules.Fade(2f, 2f));
        }

        [Test]
        public void Angles_Bounded_Smooth_AndStill_WhenNothingShakes()
        {
            Assert.AreEqual(Vector3.zero, ShakeRules.Angles(0f, 3f));
            float most = 0f;
            for (float t = 0f; t < 6f; t += 1f / 60f)
            {
                var a = ShakeRules.Angles(1f, t);
                most = Mathf.Max(most, a.magnitude);
                Assert.LessOrEqual(Mathf.Abs(a.x), ShakeRules.Most.x * 1.1f);
                Assert.Less((ShakeRules.Angles(1f, t + 1f / 60f) - a).magnitude, 2.2f, "pas de saut d'une image à l'autre");
            }
            Assert.Greater(most, 1f);
        }
    }
}
