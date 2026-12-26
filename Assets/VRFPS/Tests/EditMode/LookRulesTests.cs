using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class LookRulesTests
    {
        [Test]
        public void Up_StopsSoftly_SameInOneGestureOrMany()
        {
            float one = LookRules.Pitch(0f, 80f, false), many = 0f;
            for (int i = 0; i < 80; i++) many = LookRules.Pitch(many, 1f, false);
            Assert.AreEqual(one, many, 0.05f);
            Assert.That(one, Is.InRange(-LookRules.UpStanding, -62f));
            Assert.AreEqual(-30f, LookRules.Pitch(0f, 30f, false), 1e-4f, "libre avant");
        }

        [Test]
        public void Down_Free_ToTheFeet_AndBackAtOnce()
        {
            Assert.AreEqual(LookRules.Down, LookRules.Pitch(0f, -200f, false));
            Assert.AreEqual(-59f, LookRules.Pitch(-69f, -10f, false), 1e-4f);
        }

        [Test]
        public void LyingDown_AlreadyTooHigh_NeverJumps() => Assert.AreEqual(-60f, LookRules.Pitch(-60f, 5f, true));
    }
}
