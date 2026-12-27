using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class HeatMarksTests
    {
        [Test]
        public void Left_StartsFull_OnlyFalls_EndsAtNothing()
        {
            Assert.AreEqual(0.16f, HeatMarks.Left(0.16f, 0f, 40f), 1e-6f);
            float before = 1f;
            for (float t = 0f; t <= 40f; t += 0.5f)
            {
                float now = HeatMarks.Left(0.16f, t, 40f);
                Assert.Less(now, before);
                before = now;
            }
            Assert.AreEqual(0f, HeatMarks.Left(0.16f, 40f, 40f));
            Assert.AreEqual(0f, HeatMarks.Left(0.16f, -1f, 40f), "pas encore née");
        }

        [Test]
        public void Step_LiesOnTheFloor_AheadOfTheAnkle()
        {
            var m = new HeatMarks();
            m.Step(new Vector3(2f, 1.08f, 3f), new Vector3(2f, 1f, 3f), Vector3.up, 90f, 1f, 10f, false);
            Assert.AreEqual(1, m.Count);
            Assert.AreEqual(1f, m[0].At.y, 1e-4f, "au sol, pas à la cheville");
            Assert.AreEqual(2f + HeatMarks.SoleAhead, m[0].At.x, 1e-4f);
            Assert.AreEqual(3f, m[0].At.z, 1e-4f);
            var (side, ahead) = HeatMarks.Axes(m[0]);
            Assert.AreEqual(HeatMarks.SoleSize.y * 0.5f, ahead.x, 1e-4f, "tournée comme la botte");
            Assert.AreEqual(HeatMarks.SoleSize.x * 0.5f, side.magnitude, 1e-4f);
        }

        [Test]
        public void Axes_StayFlat_OnSlopesAndWalls()
        {
            var m = new HeatMarks();
            foreach (var n in new[] { Vector3.up, new Vector3(0.3f, 1f, -0.2f).normalized, Vector3.forward, Vector3.back, Vector3.right })
            {
                m.Impact(Vector3.zero, n, 0f, false);
                var (side, ahead) = HeatMarks.Axes(m[m.Count - 1]);
                Assert.AreEqual(0f, Vector3.Dot(side, n), 1e-5f);
                Assert.AreEqual(0f, Vector3.Dot(ahead, n), 1e-5f);
                Assert.AreEqual(HeatMarks.ImpactSize * 0.5f, ahead.magnitude, 1e-4f, n.ToString());
                Assert.AreEqual(HeatMarks.ImpactSize * 0.5f, side.magnitude, 1e-4f, n.ToString());
            }
        }

        [Test]
        public void Rain_CoolsFaster_AndNothingIsLeftAfterTheLongest()
        {
            var m = new HeatMarks();
            m.Step(Vector3.zero, Vector3.zero, Vector3.up, 0f, 1f, 0f, true);
            Assert.IsTrue(m.Any(HeatMarks.StepLife * HeatMarks.RainLife - 0.1f));
            Assert.IsFalse(m.Any(HeatMarks.StepLife * HeatMarks.RainLife));
        }

        [Test]
        public void Full_ReplacesTheOldest()
        {
            var m = new HeatMarks();
            for (int i = 0; i <= HeatMarks.Max; i++) m.Impact(Vector3.right * i, Vector3.up, i, false);
            Assert.AreEqual(HeatMarks.Max, m.Count);
            Assert.AreEqual(HeatMarks.Max, m[0].Born, "la plus vieille est partie");
            Assert.AreEqual(1f, m[1].Born);
            int v = m.Version;
            m.Clear();
            Assert.AreEqual(0, m.Count);
            Assert.AreNotEqual(v, m.Version);
        }
    }
}
