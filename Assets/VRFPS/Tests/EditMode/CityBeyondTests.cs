using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CityBeyondTests
    {
        static readonly int[] Seeds = { 5, 12, 77, 1204 };

        [Test]
        public void Fields_NeverUnderAHouse_NorOnARoad_NorInsideTheMap([ValueSource(nameof(Seeds))] int seed)
        {
            foreach (CityStyle style in System.Enum.GetValues(typeof(CityStyle)))
            {
                var plan = new CityPlan(seed, style);
                Assert.Greater(plan.Beyond.Parcels.Count, 5, style.ToString());
                foreach (var p in plan.Beyond.Parcels)
                {
                    foreach (var b in plan.Beyond.Buildings) Assert.Greater(b.Ground.Gap(p.Ground), 2f);
                    foreach (var g in plan.Beyond.Gardens) Assert.Greater(g.Gap(p.Ground), 1f);
                    foreach (var b in plan.Buildings) Assert.Greater(b.Ground.Gap(p.Ground), 2f);
                    for (int k = 0; k < 25; k++)
                    {
                        var at = p.Ground.ToWorld(new Vector2((k % 5 / 2f - 1f) * p.Ground.Half.x, (k / 5 / 2f - 1f) * p.Ground.Half.y));
                        Assert.IsFalse(plan.Edge.Contains(at));
                        foreach (var s in plan.Streets) Assert.Greater(s.Distance(at), CityStreet.HalfRoad);
                    }
                }
            }
        }

        [Test]
        public void Houses_StandNearAStreet_MostWithTheirOwnPath([ValueSource(nameof(Seeds))] int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Town);
            foreach (var b in plan.Beyond.Buildings)
            {
                float street = float.PositiveInfinity;
                foreach (var s in plan.Streets) street = Mathf.Min(street, s.Distance(b.Ground.Center));
                Assert.Less(street, CityBeyond.HouseFromStreet);
            }
            Assert.Greater(plan.Beyond.Buildings.Count, 4);
            Assert.Greater(plan.Beyond.Drives.Count * 2, plan.Beyond.Buildings.Count);
        }

        [Test]
        public void RoadBarrier_BarsRestOnTheirFeet([ValueSource(nameof(Seeds))] int seed)
        {
            var all = CityBarrier.Of(new CityPlan(seed, CityStyle.Town));
            int bars = 0;
            foreach (var bar in all)
            {
                if (bar.Mat != CityMat.PaintRed || Mathf.Abs(bar.Size.y - 0.16f) > 0.01f) continue;
                bars++;
                float low = bar.Center.y - bar.Size.y * 0.5f;
                Assert.IsTrue(all.Exists(f => f.Mat == CityMat.Dark && Mathf.Abs(f.Size.x - 0.06f) < 0.01f && (new Vector2(f.Center.x - bar.Center.x, f.Center.z - bar.Center.z)).magnitude < 0.8f
                    && f.Center.y + f.Size.y * 0.5f > low && f.Center.y - f.Size.y * 0.5f < low - 0.12f), "barre sans pied");
            }
            Assert.Greater(bars, 0);
        }
    }
}
