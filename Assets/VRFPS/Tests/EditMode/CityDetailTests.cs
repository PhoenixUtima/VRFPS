using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CityDetailTests
    {
        [Test]
        public void Dressing_NeverChangesTheGame([Values(1, 4, 9)] int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Town);
            uint before = plan.Print();
            foreach (var b in plan.Buildings) Assert.IsFalse(CityDetail.Of(b).Any(p => p.Solid), "façades et pièces : rien qui arrête");
            foreach (var o in plan.Props) Assert.IsFalse(CityDetail.Of(o).Any(p => p.Solid));
            CityDetail.Streets(plan);
            Assert.AreEqual(before, plan.Print());
        }

        [Test]
        public void SameBuilding_SameDressing()
        {
            var a = CityDetail.Of(new CityPlan(5, CityStyle.Town).Buildings[0]);
            var b = CityDetail.Of(new CityPlan(5, CityStyle.Town).Buildings[0]);
            CollectionAssert.AreEqual(a.Select(p => (p.Mat, p.Center, p.Size)).ToList(), b.Select(p => (p.Mat, p.Center, p.Size)).ToList());
        }

        /// <summary>Un voile de crasse ne déborde pas de son mur, et chaque façade en porte.</summary>
        [Test]
        public void Grime_OnEveryFacade_InsideTheWalls([Values(1, 4, 9)] int seed)
        {
            foreach (var b in new CityPlan(seed, CityStyle.Town).Buildings)
            {
                var grime = CityDetail.Of(b).Where(p => p.Mat == CityMat.Grime).ToList();
                Assert.GreaterOrEqual(grime.Count, 4, b.Kind.ToString());
                foreach (var p in grime)
                {
                    Assert.IsTrue(p.Shape == CityShape.Stain || p.Shape == CityShape.Drip);
                    Assert.LessOrEqual(Mathf.Abs(p.Center.x) + p.Size.x * 0.5f, b.Ground.Half.x + 0.06f);
                    Assert.LessOrEqual(Mathf.Abs(p.Center.z) + p.Size.z * 0.5f, b.Ground.Half.y + 0.06f);
                }
            }
        }

        /// <summary>Une fenêtre ouverte reste un trou : rien d'opaque en travers, pour que ce qui se voit soit ce qui se tire.</summary>
        [Test]
        public void Openings_StayClear([Values(1, 4, 9)] int seed)
        {
            foreach (var b in new CityPlan(seed, CityStyle.Town).Buildings)
            {
                var dress = CityDetail.Of(b).Where(p => p.Mat != CityMat.Glass && p.Mat != CityMat.Dark && p.Euler == Vector3.zero
                    && p.Part != CityPart.Window && p.Part != CityPart.Doorway && p.Part != CityPart.Balcony).ToList(); // ceux-là entourent le trou (CityKitTests), et on tire entre les barreaux
                foreach (var o in b.Openings)
                {
                    bool lengthwise = o.Side < 2;
                    float out_ = (lengthwise ? b.Ground.Half.y : b.Ground.Half.x) * (o.Side == 0 || o.Side == 2 ? -1f : 1f);
                    var near = dress.Where(p => Mathf.Abs((lengthwise ? p.Center.z : p.Center.x) - out_) < 1f).ToList();
                    foreach (float s in new[] { -0.4f, 0f, 0.4f })
                        foreach (float t in new[] { 0.3f, 0.5f, 0.8f })
                        {
                            float y = Mathf.Lerp(o.Bottom, o.Top, t);
                            foreach (var p in near)
                            {
                                float along = lengthwise ? p.Center.x : p.Center.z, across = lengthwise ? p.Center.z : p.Center.x;
                                Vector2 size = lengthwise ? new Vector2(p.Size.x, p.Size.z) : new Vector2(p.Size.z, p.Size.x);
                                bool covers = Mathf.Abs(along - (o.At + s)) < size.x * 0.5f && Mathf.Abs(p.Center.y - y) < p.Size.y * 0.5f && Mathf.Abs(across - out_) < size.y * 0.5f + 0.3f;
                                if (covers) Assert.Fail($"{b.Kind} {o.Kind} bouché par {p.Mat} {p.Center} {p.Size}");
                            }
                        }
                }
            }
        }
    }
}
