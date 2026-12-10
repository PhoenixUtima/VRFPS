using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Core;
using VRFPS.Session;

namespace VRFPS.Combat
{
    /// <summary>
    /// Hôte : autant de bots que le menu en demande. Le terrain de marche est calculé d'après les collisions de la carte, la
    /// première fois qu'il en faut un.
    /// </summary>
    public class BotDirector : MonoBehaviour
    {
        public Bot Prefab;
        [Tooltip("Zone où les bots se promènent et apparaissent (m, monde).")]
        public Bounds Area = new Bounds(new Vector3(0f, 2f, 50f), new Vector3(21f, 12f, 80f));
        /// <summary>Pas plus près des autres à l'apparition (m), si possible.</summary>
        public const float SpawnClearance = 15f;

        static BotDirector s_current;
        readonly List<Bot> _bots = new List<Bot>();
        NavMeshDataInstance _ground;
        NavMeshData _data;

        void OnEnable() => s_current = this;

        void OnDisable()
        {
            if (s_current == this) s_current = null;
            if (_ground.valid) _ground.Remove();
            if (_data) Destroy(_data);
        }

        void Update()
        {
            var settings = SessionSettings.Current;
            if (!settings || !settings.IsSpawned || !settings.IsServer || !Prefab) return;
            _bots.RemoveAll(b => !b);
            int want = settings.Values.Get(SettingId.Bots);
            if (want > 0 && !_ground.valid) BuildGround();
            while (_bots.Count > want)
            {
                _bots[_bots.Count - 1].NetworkObject.Despawn();
                _bots.RemoveAt(_bots.Count - 1);
            }
            while (_bots.Count < want)
            {
                var spot = FreeSpot(null);
                var bot = Instantiate(Prefab, spot, Quaternion.identity);
                bot.ServerSetup(_bots.Count);
                bot.NetworkObject.Spawn();
                bot.ServerPlace(spot, Random.Range(0f, 360f));
                _bots.Add(bot);
            }
        }

        void BuildGround()
        {
            var around = new Bounds(Area.center, Area.size + new Vector3(4f, 0f, 4f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(around, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            // Les corps qui bougent ne font pas partie du terrain.
            sources.RemoveAll(s => s.component is CharacterController || (s.component is Collider c && c.attachedRigidbody));
            _data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, around, Vector3.zero, Quaternion.identity);
            _ground = NavMesh.AddNavMeshData(_data);
        }

        /// <summary>Un point au hasard où l'on peut marcher.</summary>
        public static Vector3 RandomPoint()
        {
            if (!s_current) return Vector3.zero;
            var a = s_current.Area;
            for (int i = 0; i < 20; i++)
            {
                var p = new Vector3(Random.Range(a.min.x, a.max.x), 0f, Random.Range(a.min.z, a.max.z));
                if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) return hit.position;
            }
            return a.center;
        }

        /// <summary>Un point libre, loin des joueurs et des autres bots.</summary>
        public static Vector3 FreeSpot(Bot self)
        {
            var best = RandomPoint();
            float bestDistance = -1f;
            for (int i = 0; i < 12 && bestDistance < SpawnClearance; i++)
            {
                var p = RandomPoint();
                float near = float.PositiveInfinity;
                foreach (var c in Ballistics.Combatants)
                    if (!ReferenceEquals(c, self)) near = Mathf.Min(near, Vector3.Distance(c.Eyes.position, p));
                if (near > bestDistance) { bestDistance = near; best = p; }
            }
            return best;
        }
    }
}
