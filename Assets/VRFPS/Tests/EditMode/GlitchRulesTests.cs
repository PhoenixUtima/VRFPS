using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class GlitchRulesTests
    {
        [Test]
        public void StrongerHit_LastsLonger_AlwaysShort()
        {
            float Last(float strong) { var g = new GlitchRules(); g.Kick(0f, strong); float t = 0f; while (g.At(t) > 0f) t += 0.005f; return t; }
            Assert.Less(Last(GlitchRules.Hit(0.1f)), Last(GlitchRules.Hit(0.6f)));
            Assert.LessOrEqual(Last(1f), 0.4f);
        }

        [Test]
        public void Burst_NeverStrobes()
        {
            var g = new GlitchRules();
            int strong = 0;
            bool was = false;
            for (int i = 0; i < 300; i++) // trois secondes sous le feu, dix balles par seconde
            {
                float now = i * 0.01f;
                if (i % 10 == 0) g.Kick(now, 0.8f);
                bool up = g.At(now) > GlitchRules.Weak + 0.01f;
                if (up && !was) strong++;
                was = up;
            }
            Assert.LessOrEqual(strong, 3);
        }

        [Test]
        public void FarBlast_ChangesNothing()
        {
            Assert.AreEqual(0f, GlitchRules.Blast(GlitchRules.BlastReach));
            Assert.Greater(GlitchRules.Blast(2f), 0.9f);
        }
    }
}
