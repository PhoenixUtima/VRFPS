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
        public void ByHand_AllWeapons()
        {
            Assert.IsTrue(ActionRules.ByHand(WeaponId.Pistol));
            Assert.IsTrue(ActionRules.ByHand(WeaponId.Rifle), "levier d'armement (E10)");
            Assert.IsTrue(ActionRules.ByHand(WeaponId.Shotgun));
            Assert.IsTrue(ActionRules.ByHand(WeaponId.Sniper), "verrou (E9)");
        }

        [Test]
        public void CyclesByHand_ShotgunOnly()
        {
            Assert.IsTrue(ActionRules.CyclesByHand(WeaponId.Shotgun));
            Assert.IsFalse(ActionRules.CyclesByHand(WeaponId.Pistol));
            Assert.IsFalse(ActionRules.CyclesByHand(WeaponId.Rifle));
            Assert.IsTrue(ActionRules.CyclesByHand(WeaponId.Sniper), "verrou (E9)");
        }

        [Test]
        public void BoltCatch_PistolAndRifleOnly()
        {
            Assert.IsTrue(ActionRules.HasBoltCatch(WeaponId.Pistol));
            Assert.IsTrue(ActionRules.HasBoltCatch(WeaponId.Rifle));
            Assert.IsFalse(ActionRules.HasBoltCatch(WeaponId.Shotgun));
            Assert.IsFalse(ActionRules.HasBoltCatch(WeaponId.Sniper));
        }

        [Test]
        public void Rules_Rifle_Ejects4cm_Of7cm()
        {
            Assert.AreEqual(0.040f, ActionRules.For(WeaponId.Rifle).Threshold, 1e-6f);
            Assert.AreEqual(0.070f, ActionRules.For(WeaponId.Rifle).MaxTravel, 1e-6f);
            Assert.AreEqual(0f, ActionRules.For(WeaponId.Rifle).LiftDeg);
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

        [Test]
        public void PumpTravel_InsideDeadZone_IsZero() => Assert.AreEqual(0f, PumpTravel.From(0.40f, 0.392f, 0f, 0.085f));

        [Test]
        public void PumpTravel_PullBack_MinusDeadZone() => Assert.AreEqual(0.05f, PumpTravel.From(0.40f, 0.34f, 0f, 0.085f), 1e-5f);

        [Test]
        public void PumpTravel_ClampedAndKeepsBase()
        {
            Assert.AreEqual(0.085f, PumpTravel.From(0.40f, 0.20f, 0f, 0.085f), 1e-6f);
            Assert.AreEqual(0.03f, PumpTravel.From(0.40f, 0.40f, 0.03f, 0.085f), 1e-5f, "reprise : la pompe reste où on l'a laissée");
        }

        [Test]
        public void PumpTravel_ResumedOpen_PushesClosed_NoDeadZone()
        {
            Assert.AreEqual(0.01f, PumpTravel.From(0.40f, 0.42f, 0.03f, 0.085f), 1e-5f, "reprise ouverte : on la repousse");
            Assert.AreEqual(0f, PumpTravel.From(0.40f, 0.45f, 0.03f, 0.085f), 1e-6f, "jusqu'en place");
            Assert.AreEqual(0.035f, PumpTravel.From(0.40f, 0.395f, 0.03f, 0.085f), 1e-5f, "sans zone morte une fois ouverte");
        }
    }
}
