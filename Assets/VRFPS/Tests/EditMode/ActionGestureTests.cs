using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Règles du geste de la culasse (course linéaire) : seul le pistolet se manœuvre à la main pour l'instant.</summary>
    public class ActionGestureTests
    {
        [Test]
        public void Rules_Pistol_4cmThen45mm()
        {
            Assert.AreEqual(0.040f, ActionRules.For(WeaponId.Pistol).Threshold, 1e-6f);
            Assert.AreEqual(0.045f, ActionRules.For(WeaponId.Pistol).MaxTravel, 1e-6f);
        }

        [Test]
        public void ByHand_PistolAndShotgun()
        {
            Assert.IsTrue(ActionRules.ByHand(WeaponId.Pistol));
            Assert.IsFalse(ActionRules.ByHand(WeaponId.Rifle));
            Assert.IsTrue(ActionRules.ByHand(WeaponId.Shotgun));
            Assert.IsFalse(ActionRules.ByHand(WeaponId.Sniper));
        }

        [Test]
        public void CyclesByHand_ShotgunOnly()
        {
            Assert.IsTrue(ActionRules.CyclesByHand(WeaponId.Shotgun));
            Assert.IsFalse(ActionRules.CyclesByHand(WeaponId.Pistol));
            Assert.IsFalse(ActionRules.CyclesByHand(WeaponId.Rifle));
        }

        [Test]
        public void ShortPull_NoOpenNoRack()
        {
            var s = new ActionStroke(ActionRules.For(WeaponId.Pistol));
            Assert.AreEqual(ActionEvent.None, s.Step(0.03f));
            Assert.IsTrue(s.PressCheck);
            Assert.AreEqual(ActionEvent.None, s.Step(0f));
            Assert.IsFalse(s.IsOpen);
        }

        [Test]
        public void FullPull_OpensOnce_ThenClosesOnReturn()
        {
            var s = new ActionStroke(ActionRules.For(WeaponId.Pistol));
            Assert.AreEqual(ActionEvent.Opened, s.Step(0.041f));
            Assert.AreEqual(ActionEvent.None, s.Step(0.045f));
            Assert.IsFalse(s.PressCheck);
            Assert.AreEqual(ActionEvent.None, s.Step(0.02f));
            Assert.AreEqual(ActionEvent.Closed, s.Step(0.004f));
            Assert.AreEqual(ActionEvent.None, s.Step(0f));
        }

        [Test]
        public void Travel_ClampedToMax()
        {
            var s = new ActionStroke(ActionRules.For(WeaponId.Pistol));
            s.Step(0.2f);
            Assert.AreEqual(0.045f, s.Travel, 1e-6f);
            s.Step(-0.1f);
            Assert.AreEqual(0f, s.Travel, 1e-6f);
        }
    }
}
