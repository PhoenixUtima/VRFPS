using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class StreetLampsTests
    {
        [Test]
        public void SameCity_SameLamps_SomeBroken([Values(1, 4, 9)] int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Dense);
            var a = StreetLamps.Of(plan);
            var b = StreetLamps.Of(new CityPlan(seed, CityStyle.Dense));
            CollectionAssert.AreEqual(a.Select(l => (l.Foot, l.State)).ToList(), b.Select(l => (l.Foot, l.State)).ToList());
            Assert.That(a.Count, Is.InRange(5, 255));
            Assert.Greater(a.Count(l => l.State == LampState.Works), a.Count / 3, "la plupart marchent");
            Assert.IsTrue(a.Any(l => l.State != LampState.Works), "pas toutes");
            var drawn = CityDetail.Streets(plan).Count(p => p.Part == CityPart.Lamp);
            Assert.AreEqual(drawn, a.Count, "une lumière par lampadaire");
            foreach (var l in a) Assert.IsTrue(plan.Streets.Any(s => Mathf.Abs((s.AlongX ? l.Bulb.z : l.Bulb.x) - s.At) < CityStreet.HalfRoad), "l'ampoule est au-dessus de la chaussée");
        }

        [Test]
        public void Bullet_NeedsToPassByTheBulb()
        {
            var bulb = new Vector3(0f, 5f, 10f);
            Assert.IsTrue(StreetLamps.Hit(bulb, Vector3.up * 5.1f, Vector3.forward, 50f));
            Assert.IsFalse(StreetLamps.Hit(bulb, Vector3.up * 5.1f, Vector3.forward, 8f), "arrêtée avant");
            Assert.IsFalse(StreetLamps.Hit(bulb, Vector3.up * 5.4f, Vector3.forward, 50f), "au-dessus");
        }

        [Test]
        public void Flicker_IsMostlyOn_AndSometimesOff()
        {
            var all = Enumerable.Range(0, 4000).Select(i => StreetLamps.Flicker(3, i * 0.05f)).ToList();
            Assert.That(all.Average(), Is.InRange(0.35f, 0.95f));
            Assert.IsTrue(all.Any(v => v < 0.2f) && all.Any(v => v > 0.9f));
        }
    }
}
