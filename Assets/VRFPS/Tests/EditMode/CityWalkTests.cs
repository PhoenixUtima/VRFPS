using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Ville debout dans la vraie scène : on va à pied de n'importe quel départ à chaque pièce de chaque étage.</summary>
    public class CityWalkTests
    {
        City _city;
        NavMeshDataInstance _ground;

        [SetUp]
        public void Open()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects()) if (root.name == "Range" || root.name == "Decor") root.SetActive(false);
            _city = Object.FindAnyObjectByType<City>();
            Assert.IsTrue(_city, "la ville est dans la scène");
        }

        [TearDown]
        public void Close()
        {
            if (_ground.valid) _ground.Remove();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void Scene_HasEveryMaterialAndTree()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(CityMat)).Length, _city.Materials.Length);
            Assert.AreEqual(System.Enum.GetValues(typeof(TreeKind)).Length * CityPlan.TreeModels, _city.Trees.Length);
            Assert.AreEqual(6, _city.GroundMaterials.Length);
            foreach (var o in _city.Materials.Cast<Object>().Concat(_city.Trees).Concat(_city.GroundMaterials)) Assert.IsTrue(o);
        }

        [TestCase(CityStyle.Hamlet, 11, true)]
        [TestCase(CityStyle.Town, 12, false)]
        [TestCase(CityStyle.Dense, 13, true)]
        public void EveryRoomAndEveryStart_IsReachedOnFoot(CityStyle style, int seed, bool mountain)
        {
            _city.BuildNow(new CityPlan(seed, style, mountain));
            var area = new Bounds(City.Center + Vector3.up * 24f, new Vector3(290f, 90f, 290f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(area, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(BotDirector.Moves);
            _city.CloseGround(sources);
            _ground = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(BotDirector.CitySettings(), sources, area, Vector3.zero, Quaternion.identity));

            Assert.IsTrue(NavMesh.SamplePosition(_city.Spawn(0).position, out var start, 1f, NavMesh.AllAreas), "départ 0");
            var path = new NavMeshPath();
            bool Reach(Vector3 to) => Between(start.position, to);
            bool Between(Vector3 from, Vector3 to) => NavMesh.SamplePosition(from, out var a, 0.6f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out var hit, 0.6f, NavMesh.AllAreas) && NavMesh.CalculatePath(a.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            for (int i = 1; i < CityPlan.SpawnCount; i++) Assert.IsTrue(Reach(_city.Spawn(i).position), "départ " + i);
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < CityShelter.BasePlaces; i++) Assert.IsTrue(Reach(_city.BasePlace(side, i).position), $"base {side}, place {i}");
            Assert.IsTrue(Reach(City.Center + _city.Plan.Middle), "milieu");
            if (mountain)
            {
                // La route d'un bout à l'autre, puis le sentier, chacun par lui-même.
                Vector3 On(Vector2 p) => City.Center + new Vector3(p.x, _city.Plan.Terrain.Height(p), p.y);
                var m = _city.Plan.Terrain.Mountain;
                Assert.IsTrue(Reach(On(m.Road(0f))), "pied de la route");
                for (float t = 0f; t < 1f; t += 0.1f) Assert.IsTrue(Between(On(m.Road(t)), On(m.Road(t + 0.1f))), "route à " + t);
                for (float r = CityMountain.Radius; r > 12f; r -= 10f) Assert.IsTrue(Between(On(m.Trail(r)), On(m.Trail(r - 10f))), "sentier à " + r);
                Assert.IsTrue(Reach(On(m.Center)), "sommet");
            }
            var closed = new List<string>();
            int rooms = 0;
            foreach (var b in _city.Plan.Buildings)
                foreach (var r in b.Rooms())
                {
                    rooms++;
                    // Étage par étage : d'un bout de la carte au 7e, le chemin est trop long pour une seule recherche.
                    var to = City.Center + b.ToCity(r);
                    if (r.y <= 0f ? !Reach(to) : !Between(to + Vector3.down * b.StoreyHeight, to)) closed.Add($"{b.Kind} {b.Ground.Half * 2f} ruine {b.Ruined}, toit {b.RoofAccess}, étages {b.Storeys}, à y = {r.y}");
                }
            Assert.IsEmpty(closed, $"{closed.Count} sur {rooms} :\n" + string.Join("\n", closed.Take(12)));
            // Derrière les barrages : on n'y va pas à pied, et un mur invisible tient partout.
            for (int i = 0; i < CityEdge.Count; i += 4)
            {
                Vector2 a = _city.Plan.Edge.At(i), b = _city.Plan.Edge.At(i + 1), mid = (a + b) * 0.5f, side = b - a;
                var out_ = new Vector2(side.y, -side.x).normalized;
                if (_city.Plan.Edge.Contains(mid + out_)) out_ = -out_;
                Vector3 Up(Vector2 p, float h) => City.Center + new Vector3(p.x, _city.Plan.Terrain.Height(p) + h, p.y);
                Assert.IsFalse(Reach(Up(mid + out_ * 3.5f, 0f)), "derrière le barrage " + i);
                foreach (float h in new[] { 1f, 4f }) Assert.IsTrue(Physics.Linecast(Up(mid - out_ * 4f, h), Up(mid + out_ * 4f, h), ~0, QueryTriggerInteraction.Ignore), $"mur {i} à {h} m");
            }
        }
    }
}
