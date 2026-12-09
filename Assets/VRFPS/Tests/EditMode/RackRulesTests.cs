using NUnit.Framework;
using System;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Râtelier : un exemplaire de plus tant que la limite par joueur n'est pas atteinte et qu'il reste une place.</summary>
    public class RackRulesTests
    {
        [Test] public void UnderLimit_True() => Assert.IsTrue(RackRules.CanTake(1, 2, true));
        [Test] public void AtLimit_False() => Assert.IsFalse(RackRules.CanTake(2, 2, true));
        [Test] public void CannotCarry_False() => Assert.IsFalse(RackRules.CanTake(0, 2, false));

        [Test]
        public void FirstFree_AboveStartersAndOptics()
        {
            Assert.Greater(ItemSerials.FirstFree, Enum.GetValues(typeof(WeaponId)).Length);
            Assert.Greater(ItemSerials.FirstFree, 16 + Enum.GetValues(typeof(Optic)).Length);
        }
    }
}
