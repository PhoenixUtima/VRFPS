using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CityPostersTests
    {
        static readonly int[] Sprayed = { 5, 6, 12, 18, 38, 39, 52, 53, 54 };

        [TestCase(5)]
        [TestCase(11)]
        [TestCase(23)]
        public void Posters_AreTheSameForAll_NeverTwiceNearby_SprayOnlyOnAPoster(int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Dense);
            var rooms = CityFurniture.Of(plan);
            var all = CityPosters.Of(plan, rooms);
            CollectionAssert.AreEqual(all, CityPosters.Of(new CityPlan(seed, CityStyle.Dense), rooms));
            Assert.That(all.Count, Is.InRange(60, 1500));
            Assert.Greater(all.Select(p => p.Number).Distinct().Count(), 30, "variées");
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (all[i].Number == all[j].Number) Assert.Greater(Vector3.Distance(all[i].At, all[j].At), 20f, "affiche " + all[i].Number);
            foreach (var p in all)
            {
                bool spray = Sprayed.Contains(p.Number);
                Assert.AreEqual(spray, p.Layer == 2, "affiche " + p.Number);
                if (spray) Assert.IsTrue(all.Any(q => q.Layer < 2 && Vector3.Distance(p.At, q.At) < 0.4f), "bombée sur une affiche");
            }
        }

        [TestCase(5)]
        [TestCase(11)]
        public void SomeOfficialPosters_HaveALamp_NeverTheOthers(int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Dense);
            var all = CityPosters.Of(plan, CityFurniture.Of(plan));
            var lit = all.Where(p => p.Lamp).ToList();
            Assert.Greater(lit.Count, 5);
            Assert.Less(lit.Count, all.Count(p => CityPosters.Official(p.Number)), "pas toutes");
            foreach (var p in lit)
            {
                Assert.IsTrue(CityPosters.Official(p.Number) && p.Layer == 0, "affiche " + p.Number);
                Assert.IsFalse(p.Number == 8 || Sprayed.Contains(p.Number));
                Assert.IsFalse(lit.Any(q => !q.Equals(p) && Vector3.Distance(p.At, q.At) < CityPosters.LampsApart));
            }
            TestContext.WriteLine($"{lit.Count} lampes, {all.Count} affiches");
        }

        [Test]
        public void ShopPosters_AreByAShop()
        {
            var plan = new CityPlan(5, CityStyle.Dense);
            foreach (var p in CityPosters.Of(plan, CityFurniture.Of(plan)))
                if (new[] { 7, 9, 11, 44, 55 }.Contains(p.Number))
                    Assert.IsTrue(plan.Buildings.Any(b => CityFurniture.IsShop(b, true) && b.Ground.Distance(new Vector2(p.At.x, p.At.z)) < 0.5f), "affiche " + p.Number);
        }
    }
}
