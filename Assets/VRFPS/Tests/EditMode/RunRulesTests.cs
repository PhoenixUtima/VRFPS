using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class RunRulesTests
    {
        static float Go(RunRules r, Vector2 stick, bool held = false, bool allowed = true, float seconds = 1f)
        {
            for (float t = 0f; t < seconds; t += 0.02f) r.Update(stick, false, held, allowed, RunRules.Walk, 0.02f);
            return r.Speed;
        }

        static void Press(RunRules r, Vector2 stick) => r.Update(stick, true, false, true, RunRules.Walk, 0.02f);

        [Test]
        public void Stick_PressRuns_PressAgainWalks()
        {
            var r = new RunRules();
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.up));
            Press(r, Vector2.up);
            Assert.AreEqual(RunRules.Run, Go(r, Vector2.up));
            Press(r, Vector2.up);
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.up));
        }

        [Test]
        public void Stick_Released_StopsTheRunForGood()
        {
            var r = new RunRules();
            Press(r, Vector2.up);
            Go(r, Vector2.up);
            Go(r, Vector2.zero, seconds: 0.1f);
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.up));
        }

        [Test]
        public void Stick_PressedJustBeforePushing_Runs()
        {
            var r = new RunRules();
            Press(r, new Vector2(0f, 0.3f));
            r.Update(Vector2.up, false, false, true, RunRules.Walk, 0.02f);
            Assert.IsTrue(r.Running);
        }

        [Test]
        public void Key_RunsWhileHeld()
        {
            var r = new RunRules();
            Assert.AreEqual(RunRules.Run, Go(r, Vector2.up, held: true));
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.up));
        }

        [Test]
        public void OnlyForward_DiagonalsIncluded()
        {
            var r = new RunRules();
            Assert.AreEqual(RunRules.Run, Go(r, new Vector2(1f, 1f).normalized, held: true));
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.right, held: true));
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.down, held: true));
        }

        [Test]
        public void AimingOrCrouched_Walks_ThenRunsAgain()
        {
            var r = new RunRules();
            Press(r, Vector2.up);
            Assert.AreEqual(RunRules.Walk, Go(r, Vector2.up, allowed: false));
            Assert.AreEqual(RunRules.Run, Go(r, Vector2.up));
        }

        [Test]
        public void Speed_ChangesQuickly_WithoutAJump()
        {
            var r = new RunRules();
            Press(r, Vector2.up);
            Assert.Less(r.Speed, 2.5f);
            Assert.AreEqual(RunRules.Run, Go(r, Vector2.up, seconds: 0.3f));
        }
    }
}
