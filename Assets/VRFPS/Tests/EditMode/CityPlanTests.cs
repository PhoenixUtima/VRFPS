using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Villes tirées au sort : les règles tiennent sur beaucoup de graines et sur les quatre genres.</summary>
    public class CityPlanTests
    {
        static List<CityPlan> s_plans;

        static List<CityPlan> Plans
        {
            get
            {
                if (s_plans != null) return s_plans;
                s_plans = new List<CityPlan>();
                foreach (CityStyle style in System.Enum.GetValues(typeof(CityStyle)))
                    for (int seed = 1; seed <= 8; seed++) s_plans.Add(new CityPlan(seed * 7919, style));
                return s_plans;
            }
        }

        static string Name(CityPlan p) => p.Style + " " + p.Seed;

        [OneTimeTearDown]
        public void Forget() => s_plans = null;

        [Test]
        public void SameSeed_SameCity_OtherSeed_OtherCity()
        {
            Assert.AreEqual(new CityPlan(42).Print(), new CityPlan(42).Print());
            Assert.AreEqual(60, Enumerable.Range(1, 60).Select(s => new CityPlan(s).Print()).Distinct().Count());
        }

        [Test]
        public void SeedOf_GivesTheChosenStyle()
        {
            for (var map = MatchMap.Clearing; map <= MatchMap.Dense; map++)
                foreach (int from in new[] { 1, 500, int.MaxValue })
                    Assert.AreEqual(map.ToString(), new CityPlan(CityPlan.SeedOf(from, MatchRules.Style(map))).Style.ToString());
            Assert.IsNull(MatchRules.Style(MatchMap.AnyCity));
            Assert.AreEqual(42, CityPlan.SeedOf(42, null));
        }

        [Test]
        public void Seeds_GiveEveryStyle()
        {
            var styles = Enumerable.Range(1, 60).Select(s => new CityPlan(s).Style).GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
            foreach (CityStyle style in System.Enum.GetValues(typeof(CityStyle))) Assert.Greater(styles[style], 3, style.ToString());
        }

        [Test]
        public void Density_FromOneHouse_ToMoreThanSixty()
        {
            var counts = Enumerable.Range(1, 60).Select(s => new CityPlan(s)).ToList();
            Assert.LessOrEqual(counts.Min(p => p.Buildings.Count), 2);
            Assert.GreaterOrEqual(counts.Max(p => p.Buildings.Count), 60);
            Assert.IsTrue(counts.Any(p => p.Trees.Count == 0), "une ville sans arbre");
            Assert.IsTrue(counts.Any(p => p.Trees.Count > 150), "une ville sous les arbres");
            Assert.IsTrue(counts.Any(p => p.Buildings.Any(b => b.Storeys >= 6)), "un bâtiment haut");
        }

        [Test]
        public void Nothing_Overlaps()
        {
            foreach (var p in Plans)
            {
                for (int i = 0; i < p.Buildings.Count; i++)
                {
                    var b = p.Buildings[i].Ground;
                    for (int j = i + 1; j < p.Buildings.Count; j++)
                        Assert.GreaterOrEqual(b.Gap(p.Buildings[j].Ground), CityPlan.BuildingGap - 0.01f, Name(p));
                    foreach (var s in p.Shelters) Assert.Greater(b.Gap(s), 3f, Name(p) + " départ");
                    foreach (var o in p.Props) Assert.GreaterOrEqual(b.Gap(o.Ground), CityPlan.WallGap - 0.01f, Name(p) + " " + o.Kind);
                    foreach (var t in p.Trees) Assert.Greater(b.Distance(new Vector2(t.Position.x, t.Position.z)), 1.2f, Name(p) + " arbre");
                    foreach (var s in p.Streets)
                        Assert.Greater(s.Distance(b.Center), CityStreet.HalfRoad + (s.AlongX ? b.Extent.y : b.Extent.x), Name(p) + " rue");
                }
                for (int i = 0; i < p.Props.Count; i++)
                    for (int j = i + 1; j < p.Props.Count; j++)
                        Assert.GreaterOrEqual(p.Props[i].Ground.Gap(p.Props[j].Ground), CityPlan.PropGap - 0.01f, Name(p));
            }
        }

        [Test]
        public void Everything_IsInsideTheEdge()
        {
            foreach (var p in Plans)
                foreach (var f in p.Buildings.Select(b => b.Ground).Concat(p.Props.Select(o => o.Ground)).Concat(p.Shelters))
                    Assert.IsTrue(p.Edge.Contains(f, 1f), Name(p) + " en " + f.Center);
        }

        [Test]
        public void Ground_IsFlatUnderBuildings_AndWalkableEverywhere()
        {
            foreach (var p in Plans)
            {
                foreach (var b in p.Buildings)
                    for (float x = -1f; x <= 1f; x += 0.25f)
                        for (float z = -1f; z <= 1f; z += 0.25f)
                            Assert.AreEqual(b.FloorY - CityBuilding.FloorLift, p.Terrain.Height(b.Ground.ToWorld(new Vector2(x * b.Ground.Half.x, z * b.Ground.Half.y))), 0.02f, Name(p));
                float steepest = 0f, low = 1000f, high = -1000f;
                for (float x = -CityTerrain.Buildable; x < CityTerrain.Buildable; x += 1.5f)
                    for (float z = -CityTerrain.Buildable; z < CityTerrain.Buildable; z += 1.5f)
                    {
                        if (!p.Edge.Contains(new Vector2(x, z))) continue;
                        if (p.Terrain.Mountain != null && p.Terrain.Mountain.Contains(new Vector2(x, z), 8f)) continue; // la montagne a ses propres règles
                        steepest = Mathf.Max(steepest, Vector3.Angle(p.Terrain.Normal(x, z, 0.7f), Vector3.up));
                        low = Mathf.Min(low, p.Terrain.Height(x, z));
                        high = Mathf.Max(high, p.Terrain.Height(x, z));
                    }
                Assert.Less(steepest, 38f, Name(p) + " pente");
                Assert.Greater(high - low, 2.5f, Name(p) + " dénivelé");
                Assert.Less(high - low, 30f, Name(p) + " dénivelé");
            }
        }

        [Test]
        public void Mountain_HasARoad_ATrail_AndNothingBuiltOnIt()
        {
            Assert.That(Plans.Count(p => p.Terrain.Mountain != null), Is.InRange(8, 26), "parfois, pas toujours");
            foreach (CityStyle style in System.Enum.GetValues(typeof(CityStyle)))
                for (int seed = 3; seed < 6; seed++)
                {
                    var p = new CityPlan(seed * 104729, style, true);
                    var m = p.Terrain.Mountain;
                    Assert.Greater(p.Terrain.Height(m.Center) - p.Terrain.Height(m.Trail(CityMountain.Radius + 5f)), 38f, "haute");
                    float before = p.Terrain.Height(m.Road(0f));
                    for (float t = 0.01f; t <= 1f; t += 0.01f)
                    {
                        var at = m.Road(t);
                        Assert.IsTrue(p.Edge.Contains(at, 1f), "la route reste sur la carte");
                        float h = p.Terrain.Height(at), run = Vector2.Distance(m.Road(t - 0.01f), at);
                        Assert.Less(Mathf.Atan2(Mathf.Abs(h - before), run) * Mathf.Rad2Deg, 26f, $"route douce à {t}");
                        before = h;
                    }
                    for (float r = CityMountain.Radius; r > 3f; r -= 2f)
                        Assert.Less(Mathf.Atan2(Mathf.Abs(p.Terrain.Height(m.Trail(r)) - p.Terrain.Height(m.Trail(r - 2f))), 2f) * Mathf.Rad2Deg, 42f, $"sentier à {r}");
                    foreach (var b in p.Buildings) Assert.IsFalse(m.Contains(b.Ground.Center, b.Ground.Half.x), "rien de construit dessus");
                    foreach (var s in p.Shelters) Assert.IsFalse(m.Contains(s.Center, 2f));
                    foreach (var o in p.Props) Assert.IsFalse(m.OnPath(o.Ground.Center), "chemin libre");
                    foreach (var tree in p.Trees) Assert.IsFalse(m.OnPath(new Vector2(tree.Position.x, tree.Position.z)), "chemin libre");
                }
        }

        /// <summary>Pas un carré : une forme différente à chaque ville, assez grande, la montagne dedans.</summary>
        [Test]
        public void Edge_IsIrregular_AndHoldsTheMountain()
        {
            var shapes = new HashSet<string>();
            foreach (var p in Plans)
            {
                var far = p.Edge.Points.Select(q => q.magnitude).ToList();
                Assert.Greater(far.Min(), 95f, Name(p));
                Assert.Greater(far.Max() - far.Min(), 12f, Name(p) + " irrégulier");
                foreach (var q in p.Edge.Points) Assert.Less(Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)), CityTerrain.HalfSize, Name(p));
                Assert.IsTrue(p.Edge.Contains(Vector2.zero) && !p.Edge.Contains(new Vector2(CityTerrain.HalfSize, CityTerrain.HalfSize)));
                var m = p.Terrain.Mountain;
                if (m != null) for (float t = 0f; t <= 1f; t += 0.05f) Assert.IsTrue(p.Edge.Contains(m.Road(t), 1f), $"{Name(p)} route à {t}");
                shapes.Add(string.Join(",", p.Edge.Points.Select(q => q.ToString())));
            }
            Assert.GreaterOrEqual(shapes.Count, Plans.Select(p => p.Seed).Distinct().Count(), "une par graine");
        }

        /// <summary>Le barrage fait tout le tour, sans trou, et chaque rue a le sien.</summary>
        [Test]
        public void Barriers_GoAllAround()
        {
            foreach (var p in Plans.Where((_, i) => i % 4 == 0))
            {
                var solid = CityBarrier.Of(p).Where(q => q.Solid).Select(q => new Vector2(q.Center.x, q.Center.z)).ToList();
                for (int i = 0; i < CityEdge.Count; i++)
                    for (float t = 0f; t < 1f; t += 0.25f)
                    {
                        var at = Vector2.Lerp(p.Edge.At(i), p.Edge.At(i + 1), t);
                        Assert.IsTrue(solid.Any(q => Vector2.Distance(q, at) < 2.2f), $"{Name(p)} trou en {at}");
                    }
                Assert.Greater(CityBarrier.Kinds(p).Distinct().Count(), 3, Name(p) + " varié");
                if (p.Streets.Count > 0) CollectionAssert.Contains(CityBarrier.Kinds(p), CityBarrier.Kind.Road, Name(p));
            }
        }

        /// <summary>Les vitres d'une voiture laissent passer la balle ; la tôle, non ; la banquette où l'on pose une arme est libre.</summary>
        [Test]
        public void Car_IsOpenAtItsWindows_AndSolidBelow()
        {
            bool Hit(CityProp p, Vector3 from, Vector3 to)
            {
                foreach (var q in p.Pieces.Where(q => q.Solid))
                {
                    var back = Quaternion.Inverse(Quaternion.Euler(q.Euler));
                    if (new Bounds(Vector3.zero, q.Size).IntersectRay(new Ray(back * (from - q.Center), back * (to - from).normalized), out float d) && d < Vector3.Distance(from, to)) return true;
                }
                return false;
            }
            var cars = Plans.SelectMany(p => p.Props).Where(o => CarShape.Is(o.Kind)).ToList();
            Assert.IsTrue(cars.Any(c => c.Kind == PropKind.Car) && cars.Any(c => c.Kind == PropKind.Van));
            foreach (var c in cars)
            {
                float y = c.Kind == PropKind.Car ? 1.27f : 1.85f, x = c.Kind == PropKind.Car ? 0.15f : 1.1f;
                Assert.IsFalse(Hit(c, new Vector3(x, y, -3f), new Vector3(x, y, 3f)), c.Kind + " : à travers les deux vitres avant");
                Assert.IsTrue(Hit(c, new Vector3(x, 0.7f, -3f), new Vector3(x, 0.7f, 3f)), c.Kind + " : portière");
                if (CarShape.Seat(c) is Vector3 seat) Assert.IsFalse(Hit(c, seat + Vector3.up * 0.06f, seat + Vector3.up * 0.3f), c.Kind + " : banquette libre");
            }
        }

        [Test]
        public void Cover_IsNeverFar()
        {
            foreach (var p in Plans)
                for (float x = -CityTerrain.Buildable + 3f; x <= CityTerrain.Buildable - 3f; x += 5f)
                    for (float z = -CityTerrain.Buildable + 3f; z <= CityTerrain.Buildable - 3f; z += 5f)
                        if (p.Edge.Contains(new Vector2(x, z), 6f)) Assert.Less(p.CoverDistance(new Vector2(x, z)), CityPlan.CoverReach + 5f, $"{Name(p)} en {x}, {z}");
        }

        [Test]
        public void Spawns_AreEnough_AndFarApart()
        {
            foreach (var p in Plans)
            {
                Assert.AreEqual(CityPlan.SpawnCount, p.Spawns.Count);
                for (int i = 0; i < p.Spawns.Count; i++)
                    for (int j = i + 1; j < p.Spawns.Count; j++)
                        Assert.Greater(Vector3.Distance(p.Spawns[i].Position, p.Spawns[j].Position), 24f, Name(p)); // une ville très dense, avec sa montagne, a moins de place libre
            }
        }

        /// <summary>Drapeau du centre : même distance pour chaque abri. Bases : même distance du milieu, au large, et tout au plat.</summary>
        [Test]
        public void Starts_AreFair_BasesShared()
        {
            foreach (var p in Plans)
            {
                float Far(Vector3 a) => new Vector2(a.x - p.Middle.x, a.z - p.Middle.z).magnitude;
                var ring = p.Spawns.Take(CityPlan.RingCount).Select(s => Far(s.Position)).ToList();
                Assert.Less(ring.Max() - ring.Min(), 0.1f, Name(p) + " cercle");
                Assert.Greater(ring.Min(), 49f, Name(p));
                Assert.AreEqual(2, p.Bases.Count);
                Assert.AreEqual(Far(p.Bases[0].Position), Far(p.Bases[1].Position), 0.1f, Name(p) + " bases");
                Assert.Greater(Vector3.Distance(p.Bases[0].Position, p.Bases[1].Position), 115f, Name(p));
                foreach (var b in p.Buildings) Assert.Greater(b.Ground.Gap(p.MiddleGround), 3f, Name(p) + " milieu");
                foreach (var o in p.Props) Assert.Greater(o.Ground.Gap(p.MiddleGround), 1f, Name(p) + " milieu");
                Assert.Greater(p.Terrain.Normal(p.Middle.x, p.Middle.z, 1f).y, 0.99f, Name(p) + " à plat");
                Assert.AreEqual(p.Terrain.Height(p.Middle.x, p.Middle.z), p.Middle.y, 0.02f);
            }
            for (int seed = 1; seed <= 150; seed++) Assert.AreEqual(CityPlan.SpawnCount, new CityPlan(seed * 31).Spawns.Count, "toujours de la place");
        }

        [Test]
        public void Base_HoldsAWholeTeam()
        {
            var places = Enumerable.Range(0, CityShelter.BasePlaces).Select(CityShelter.BasePlace).ToList();
            Assert.GreaterOrEqual(places.Count, MatchRules.MaxPlaces);
            for (int i = 0; i < places.Count; i++)
            {
                Assert.Less(Mathf.Abs(places[i].x), CityShelter.BaseHalf.x - 0.7f);
                Assert.Less(Mathf.Abs(places[i].z), CityShelter.BaseHalf.y - 0.7f);
                for (int j = i + 1; j < places.Count; j++) Assert.Greater(Vector3.Distance(places[i], places[j]), 1.5f);
            }
        }

        [Test]
        public void Building_HasADoor_AndStairsToEveryFloor()
        {
            foreach (var b in Plans.SelectMany(p => p.Buildings))
            {
                // Le milieu de la case du milieu, devant : rien entre 0,1 et 2 m de haut.
                int cells = Mathf.RoundToInt(b.Ground.Half.x * 2f / CityBuilding.Cell);
                var door = new Vector3((cells / 2 + 0.5f - cells * 0.5f) * CityBuilding.Cell, 0f, -b.Ground.Half.y + 0.1f);
                foreach (var y in new[] { 0.1f, 1f, 2f })
                    Assert.IsFalse(b.Pieces.Any(q => q.Solid && q.Euler == Vector3.zero && new Bounds(q.Center, q.Size).Contains(door + Vector3.up * y)), b.Kind + " porte");
                int ramps = b.Pieces.Count(q => q.Euler.z != 0f), wanted = b.Storeys - 1 + (b.RoofAccess ? 1 : 0);
                Assert.AreEqual(wanted, ramps, b.Kind + " escaliers");
            }
        }
    }
}
