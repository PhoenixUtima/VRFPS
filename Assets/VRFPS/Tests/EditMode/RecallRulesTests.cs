using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>R2 : rappel d'une arme au sol depuis la tablette — créatif, plus de 10 m, la sienne, un étui libre.</summary>
    public class RecallRulesTests
    {
        [Test] public void Creative_Over10m_Own_True() => Assert.IsTrue(RecallRules.CanRecall(GameMode.Creative, 3, 3, 12f, true));
        [Test] public void Real_False() => Assert.IsFalse(RecallRules.CanRecall(GameMode.Real, 3, 3, 12f, true));
        [Test] public void Under10m_False() => Assert.IsFalse(RecallRules.CanRecall(GameMode.Creative, 3, 3, 9.5f, true));
        [Test] public void OtherCarrier_False() => Assert.IsFalse(RecallRules.CanRecall(GameMode.Creative, 4, 3, 12f, true));
        [Test] public void NoHolster_False() => Assert.IsFalse(RecallRules.CanRecall(GameMode.Creative, 3, 3, 12f, false));

        [Test]
        public void Server_AllowsOneMetreSlack()
        {
            Assert.IsTrue(RecallRules.ServerAccepts(GameMode.Creative, 3, 3, 9.5f), "écart de mesure entre machines");
            Assert.IsFalse(RecallRules.ServerAccepts(GameMode.Creative, 3, 3, 8.5f));
            Assert.IsFalse(RecallRules.ServerAccepts(GameMode.Creative, 4, 3, 20f));
            Assert.IsFalse(RecallRules.ServerAccepts(GameMode.Real, 3, 3, 20f));
        }
    }
}
