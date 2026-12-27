using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class StreetPlacesTests
    {
        static IEnumerable<CityPlan> Cities() { for (int i = 1; i <= 8; i++) yield return new CityPlan(i * 37, i % 2 == 0 ? CityStyle.Town : CityStyle.Dense); }
        static List<Furnished> Of(CityFurniture f, FurnitureKind kind, int look = -1) => new List<Furnished>(f.Streets).FindAll(x => x.Kind == kind && (look < 0 || x.Look == look));
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        [Test]
        public void Bollards_StandAroundPaintedCrossings_AllAlike()
        {
            int seen = 0;
            foreach (var plan in Cities())
            {
                var crossings = StreetPlaces.Crossings(plan);
                int look = -1;
                foreach (var b in Of(CityFurniture.Of(plan), FurnitureKind.Bollard))
                {
                    seen++;
                    if (look < 0) look = b.Look;
                    Assert.AreEqual(look, b.Look);
                    Assert.IsTrue(crossings.Exists(c => c.Marked && (Flat(b.At) - c.Street.Point(c.Mid, 0f)).magnitude < 3.6f), $"potelet sans passage {plan.Seed} {b.At}");
                }
            }
            Assert.Greater(seen, 40);
        }

        [Test]
        public void Parking_HasPlacesCarsAndItsSign_NeverElsewhere()
        {
            int zones = 0, signs = 0;
            foreach (var plan in Cities())
            {
                zones += plan.Parkings.Count;
                foreach (var p in plan.Parkings)
                {
                    int cars = 0;
                    foreach (var o in plan.Props) if (p.Ground.Gap(o.Ground) <= 0f) { Assert.AreEqual(PropKind.Car, o.Kind); cars++; }
                    Assert.That(cars, Is.InRange(1, CityParking.Places));
                }
                foreach (var s in Of(CityFurniture.Of(plan), FurnitureKind.StreetSign, 1))
                {
                    signs++;
                    bool by = false;
                    foreach (var p in plan.Parkings) by |= p.Ground.Distance(Flat(s.At)) < 1f;
                    Assert.IsTrue(by, "« P » sans parking");
                }
            }
            Assert.Greater(zones, 6);
            Assert.Greater(signs, zones / 2);
        }

        [Test]
        public void Crossroads_OneStreetYields_OtherPasses()
        {
            foreach (var plan in Cities())
            {
                var all = StreetPlaces.Crossings(plan);
                foreach (var a in all) foreach (var b in all) if (a.Street.AlongX != b.Street.AlongX) Assert.AreNotEqual(a.Yields, b.Yields);
                var f = CityFurniture.Of(plan);
                foreach (var s in Of(f, FurnitureKind.StopSign)) Assert.IsTrue(all.Exists(c => c.Yields && c.Stop && (Flat(s.At) - c.Street.Point(c.Line, c.Right * CityStreet.HalfRoad)).magnitude < 1f));
                foreach (var s in Of(f, FurnitureKind.RoadSign, 0)) Assert.IsTrue(all.Exists(c => c.Marked && (Flat(s.At) - c.Street.Point(c.Mid, 0f)).magnitude < 6f));
            }
        }
    }
}
