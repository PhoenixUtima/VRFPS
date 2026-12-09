using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Verrou du fusil de précision (E9) : lever le levier, tirer, pousser, rabaisser ; tolérances.</summary>
    public class BoltThrowTests
    {
        static BoltThrow New() => new BoltThrow(ActionRules.For(WeaponId.Sniper));

        [Test]
        public void Rules_Sniper_60deg_Ejects6cm_Of9cm_Lift45_Locked15()
        {
            var r = ActionRules.For(WeaponId.Sniper);
            Assert.AreEqual(0.060f, r.Threshold, 1e-6f);
            Assert.AreEqual(0.090f, r.MaxTravel, 1e-6f);
            Assert.AreEqual(60f, r.LiftDeg, 1e-6f);
            Assert.AreEqual(45f, ActionRules.BoltLiftOk, 1e-6f);
            Assert.AreEqual(15f, ActionRules.LockedDeg, 1e-6f);
        }

        [Test]
        public void NewBolt_ClosedAtRest()
        {
            var b = New();
            Assert.IsFalse(b.IsOpen);
            Assert.AreEqual(0f, b.Angle);
            Assert.AreEqual(0f, b.Travel);
        }

        [Test]
        public void NotLifted_CannotPull_ButTriggerBlocked()
        {
            var b = New();
            Assert.AreEqual(ActionEvent.None, b.Step(30f, 0.05f));
            Assert.AreEqual(0f, b.Travel, "levier pas assez levé : le verrou ne recule pas");
            Assert.AreEqual(30f, b.Angle, 1e-4f);
            Assert.IsTrue(b.IsOpen, "levier entrouvert : pas de tir");
        }

        [Test]
        public void FullCycle_LiftPullPushLower()
        {
            var b = New();
            Assert.AreEqual(ActionEvent.Lifted, b.Step(50f, 0f));
            Assert.AreEqual(ActionEvent.None, b.Step(50f, 0.03f));
            Assert.IsTrue(b.PressCheck, "course courte : contrôle de chambre");
            Assert.AreEqual(ActionEvent.Opened, b.Step(55f, 0.07f));
            Assert.AreEqual(ActionEvent.None, b.Step(60f, 0.09f));
            Assert.AreEqual(ActionEvent.Closed, b.Step(60f, 0f), "poussé en place : chambre");
            Assert.IsTrue(b.IsOpen, "levier encore levé : pas de tir");
            Assert.AreEqual(ActionEvent.None, b.Step(30f, 0f));
            Assert.AreEqual(ActionEvent.Locked, b.Step(14f, 0f));
            Assert.IsFalse(b.IsOpen);
        }

        [Test]
        public void ShortPull_ThenBack_NoRack()
        {
            var b = New();
            b.Step(60f, 0f);
            b.Step(60f, 0.04f);
            Assert.AreEqual(ActionEvent.None, b.Step(60f, 0f), "contrôle de chambre : rien n'est chambré");
            Assert.AreEqual(ActionEvent.Locked, b.Step(0f, 0f));
        }

        [Test]
        public void BoltBack_HandleCannotDrop()
        {
            var b = New();
            b.Step(60f, 0f);
            b.Step(60f, 0.03f);
            b.Step(0f, 0.03f);
            Assert.AreEqual(ActionRules.BoltLiftOk, b.Angle, 1e-4f, "verrou reculé : le levier reste levé");
            Assert.IsTrue(b.IsOpen);
        }

        [Test]
        public void Clamped_ToLiftAndTravel()
        {
            var b = New();
            b.Step(90f, 0f);
            b.Step(90f, 0.2f);
            Assert.AreEqual(60f, b.Angle, 1e-4f);
            Assert.AreEqual(0.090f, b.Travel, 1e-6f);
            b.Step(-20f, -0.1f);
            Assert.AreEqual(0f, b.Travel);
            Assert.AreEqual(0f, b.Angle, 1e-4f);
        }

        [Test]
        public void FallsWhenReleased_OnlyAllForward()
        {
            var b = New();
            Assert.IsFalse(b.FallsWhenReleased, "fermé : rien à faire");
            b.Step(60f, 0f);
            Assert.IsTrue(b.FallsWhenReleased, "lâché tout en avant : il retombe");
            b.Step(60f, 0.03f);
            Assert.IsFalse(b.FallsWhenReleased, "lâché à mi-course : il reste ouvert");
            b.Step(60f, 0.09f);
            Assert.IsFalse(b.FallsWhenReleased, "lâché en arrière : il reste ouvert");
        }

        [Test]
        public void DoubleEvent_SameStep_SecondComesNext()
        {
            var b = New();
            b.Step(60f, 0f);
            b.Step(60f, 0.09f);
            Assert.AreEqual(ActionEvent.Closed, b.Step(0f, 0f), "poussé et rabaissé d'un coup : chambre d'abord");
            Assert.AreEqual(ActionEvent.Locked, b.Step(0f, 0f), "puis fermé");
        }
    }
}
