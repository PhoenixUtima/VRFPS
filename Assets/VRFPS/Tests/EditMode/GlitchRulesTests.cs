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
            Assert.Less(Last(0.4f), Last(0.8f));
            Assert.LessOrEqual(Last(1f), 0.4f);
        }

        [Test]
        public void SmallHits_DoNothing_UntilTheyAddUp()
        {
            var g = new GlitchRules();
            g.Hit(0f, 0.2f);
            Assert.AreEqual(0f, g.At(0.01f), "un petit coup");
            g.Hit(10f, 0.2f); g.Hit(10.3f, 0.2f);
            Assert.AreEqual(0f, g.At(10.31f), "deux");
            g.Hit(10.6f, 0.2f);
            Assert.Greater(g.At(10.61f), 0.3f, "le troisième de suite");
            g.Hit(12f, 0.6f);
            Assert.AreEqual(0f, g.At(12.01f), "elle vient de sauter");
            g.Kick(12.5f, 1f, true);
            Assert.Greater(g.At(12.51f), 0.9f, "la mort, toujours");
            var big = new GlitchRules();
            big.Hit(0f, 0.4f);
            Assert.Greater(big.At(0.01f), 0.3f, "un gros coup");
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
                bool up = g.At(now) > 0.01f;
                if (up && !was) strong++;
                was = up;
            }
            Assert.AreEqual(1, strong);
        }

        [Test]
        public void FarBlast_ChangesNothing()
        {
            Assert.AreEqual(0f, GlitchRules.Blast(GlitchRules.BlastReach));
            Assert.Greater(GlitchRules.Blast(2f), 0.9f);
        }

        [Test]
        public void DownedMessage_CracklesTwice_AndIsStillBetween()
        {
            const float whole = 2.2f;
            Assert.Greater(GlitchRules.Crackle(GlitchRules.CrackleSeconds * 0.5f, whole), 0.9f);
            Assert.AreEqual(0f, GlitchRules.Crackle(1.1f, whole));
            Assert.Greater(GlitchRules.Crackle(whole - GlitchRules.CrackleSeconds * 0.5f, whole), 0.9f);
            Assert.AreEqual(0f, GlitchRules.Crackle(whole, whole));
            Assert.IsFalse(GlitchRules.Between(0.02f, whole), "le premier le fait apparaître");
            Assert.IsTrue(GlitchRules.Between(1.1f, whole));
            Assert.IsFalse(GlitchRules.Between(whole - 0.02f, whole), "le second le fait disparaître");
            Assert.Less(GlitchRules.CrackleImage, 0.2f, "on continue à viser");
        }
    }
}
