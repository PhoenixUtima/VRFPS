using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class StreetBirdsTests
    {
        [Test]
        public void SameFlocksForAll_OutOfWalls_FarApart([Values(1561293967, 7, 42, 2026)] int seed)
        {
            var plan = new CityPlan(seed);
            var a = StreetBirds.Of(plan);
            var b = StreetBirds.Of(new CityPlan(seed));
            Assert.That(a.Count, Is.InRange(5, StreetBirds.Most));
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].At, b[i].At);
                Assert.AreEqual(a[i].Birds.Count, b[i].Birds.Count);
                Assert.That(a[i].Birds.Count, Is.InRange(3, 9));
                for (int j = i + 1; j < a.Count; j++) Assert.Greater((a[i].At - a[j].At).magnitude, 15f);
                if (a[i].OnRoof) continue;
                Assert.IsTrue(plan.Edge.Contains(a[i].At));
                foreach (var one in a[i].Birds) foreach (var house in plan.Buildings) Assert.Greater(house.Ground.Distance(one.at), 0f, "pas dans un mur");
            }
        }

        [Test]
        public void Flight_StartsWhereItSits_Climbs_GoesTheRightWay()
        {
            for (int k = 0; k < 9; k++)
            {
                Assert.Less(StreetBirds.Path(0f, 90f, k, false).magnitude, 0.01f);
                float high = 0f;
                for (float t = 0.05f; t < StreetBirds.Flight; t += 0.05f)
                {
                    var p = StreetBirds.Path(t, 90f, k, false);
                    Assert.Less((p - StreetBirds.Path(t - 0.05f, 90f, k, false)).magnitude, 0.7f, "sans saut");
                    Assert.GreaterOrEqual(p.y, high);
                    high = p.y;
                }
                var far = StreetBirds.Path(3f, 90f, k, false);
                Assert.Greater(far.x, 8f);
                Assert.Greater(StreetBirds.Path(3f, 90f, k, true).y, far.y, "entre des murs, plus droit");
            }
        }

        [Test]
        public void ARunnerScaresThemFromFarther()
        {
            Assert.Greater(StreetBirds.Fright(5f), StreetBirds.Fright(2f));
            Assert.Greater(StreetBirds.Fright(2f), StreetBirds.Fright(0.5f));
        }
    }
}
