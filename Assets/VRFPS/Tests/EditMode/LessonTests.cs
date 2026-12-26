using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class LessonTests
    {
        static void Pass(Lesson l, LessonSight s)
        {
            var step = l.Step;
            for (int i = 0; i < 40 && l.Step == step; i++) l.Update(s, 0.1f);
            Assert.AreEqual(step + 1, l.Step, "étape " + step);
        }

        static Lesson At(LessonStep step)
        {
            var l = new Lesson();
            while (l.Step < step) l.Skip();
            return l;
        }

        [Test]
        public void EachStep_WaitsForItsGesture()
        {
            var l = new Lesson();
            for (int i = 0; i < 50; i++) l.Update(new LessonSight { Walked = 1f }, 0.1f);
            Assert.AreEqual(LessonStep.Look, l.Step, "marcher ne suffit pas : regarder aussi");
            Pass(l, new LessonSight { Walked = 0.5f, Turned = 20f });
            for (int i = 0; i < 50; i++) l.Update(new LessonSight { Walked = 1f }, 0.1f);
            Assert.AreEqual(LessonStep.Run, l.Step);
            Pass(l, new LessonSight { Walked = 0.5f, Running = true });
            Pass(l, new LessonSight { Crouched = true });
            Pass(l, new LessonSight { Crouched = true, Prone = true });
            Pass(l, new LessonSight());
            Pass(l, new LessonSight { Lean = 1f });
            Pass(l, new LessonSight { Armed = true, Rounds = 31 });
        }

        [Test]
        public void Shoot_CountsAimedShots()
        {
            var l = At(LessonStep.Shoot);
            var s = new LessonSight { Armed = true, Rounds = 31 };
            l.Update(s, 0.1f);
            for (int i = 0; i < 5; i++) { s.Rounds--; l.Update(s, 0.1f); }
            Assert.IsFalse(l.Done, "sans viser");
            s.Aiming = true;
            for (int i = 0; i < 2; i++) { s.Rounds--; l.Update(s, 0.1f); }
            Assert.IsFalse(l.Done);
            s.Rounds--;
            l.Update(s, 0.1f);
            Assert.IsTrue(l.Done);
        }

        [Test]
        public void Reload_WhenTheRoundsComeBack_AndTheHandsAreFree()
        {
            var l = At(LessonStep.Reload);
            l.Update(new LessonSight { Armed = true, Rounds = 20 }, 0.1f);
            l.Update(new LessonSight { Armed = true, Rounds = 1, Reloading = true }, 0.1f);
            l.Update(new LessonSight { Armed = true, Rounds = 31, Reloading = true }, 0.1f);
            Assert.IsFalse(l.Done, "le geste n'est pas fini");
            l.Update(new LessonSight { Armed = true, Rounds = 31 }, 0.1f);
            Assert.IsTrue(l.Done);
        }

        [Test]
        public void WithoutAWeapon_AsksToTakeOneFirst()
        {
            var l = At(LessonStep.Shoot);
            l.Update(new LessonSight(), 0.1f);
            Assert.AreEqual(LessonStep.Take, l.Shown);
            l.Update(new LessonSight { Armed = true, Rounds = 5 }, 0.1f);
            Assert.AreEqual(LessonStep.Shoot, l.Shown);
        }

        [Test]
        public void Everything_CanBeSkipped_ThenItEnds()
        {
            var l = At(LessonStep.End);
            Assert.IsFalse(l.Over);
            for (int i = 0; i < 100; i++) l.Update(new LessonSight(), 0.1f);
            Assert.IsTrue(l.Over, "la dernière ligne s'efface seule");
            l = At(LessonStep.End);
            l.Skip();
            Assert.IsTrue(l.Over);
        }

        [Test]
        public void Home_OffersIt_NotInTheHeadset()
        {
            var m = new StartMenuModel();
            bool Has() { foreach (var i in m.Items) if (i.Action == StartAction.Training) return true; return false; }
            Assert.IsTrue(Has());
            m.InHeadset = true;
            m.ShowHome();
            Assert.IsFalse(Has());
        }
    }
}
