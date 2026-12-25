using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Core;
using VRFPS.Session;
using VRFPS.Urban;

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
        AsyncOperation _baking;
        readonly List<Vector3> _rooms = new List<Vector3>();

        public static bool GroundReady => s_current && s_current._ground.valid && s_current._baking == null;
        /// <summary>Le terrain de marche est calculé et tous les bots demandés sont là.</summary>
        public static bool Ready => GroundReady && s_current._bots.Count == SessionSettings.CurrentValues.Get(SettingId.Bots);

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
            if (City.Current && City.Current.IsLobby) { Clear(); return; } // les bots attendent la partie
            if (City.Pending) return; // le terrain n'est pas encore là
            if ((want > 0 || City.Playing) && !_ground.valid) BuildGround();
            if (_baking != null)
            {
                if (!_baking.isDone) return;
                _baking = null;
            }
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

        /// <summary>Salle de préparation : ni bots, ni terrain de la ville d'avant.</summary>
        void Clear()
        {
            foreach (var b in _bots) b.NetworkObject.Despawn();
            _bots.Clear();
            if (_baking != null && !_baking.isDone) return;
            _baking = null;
            if (!_ground.valid) return;
            _ground.Remove();
            _ground = default;
            if (_data) Destroy(_data);
            _rooms.Clear();
        }

        /// <summary>Corps et portes : ils bougent, ils ne font pas partie du terrain (un bot pousse la porte).</summary>
        public static bool Moves(NavMeshBuildSource s) => s.component is CharacterController || (s.component is Collider c && (c.attachedRigidbody || c.GetComponent<PassageCollider>()));

        void BuildGround()
        {
            bool city = City.Playing;
            if (city)
            {
                Area = new Bounds(City.Center + Vector3.up * 24f, new Vector3(CityTerrain.Buildable * 2f, 90f, CityTerrain.Buildable * 2f));
                foreach (var b in City.Current.Plan.Buildings)
                    foreach (var room in b.Rooms()) _rooms.Add(City.Center + b.ToCity(room));
            }
            var around = new Bounds(Area.center, Area.size + new Vector3(4f, 0f, 4f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(around, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(Moves);
            if (!city)
            {
                _data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, around, Vector3.zero, Quaternion.identity);
                _ground = NavMesh.AddNavMeshData(_data);
                return;
            }
            City.Current.CloseGround(sources);
            // 300 m et des étages : calculé en arrière-plan pendant que la partie tourne.
            _data = new NavMeshData(0);
            _ground = NavMesh.AddNavMeshData(_data);
            _baking = NavMeshBuilder.UpdateNavMeshDataAsync(_data, CitySettings(), sources, around);
        }

        /// <summary>Marcheur plus étroit qu'au stand : il passe les portes de 1,4 m et les escaliers de 1,5 m.</summary>
        public static NavMeshBuildSettings CitySettings()
        {
            var s = NavMesh.GetSettingsByIndex(0);
            s.agentRadius = 0.35f;
            s.agentHeight = 1.8f;
            s.agentClimb = 0.35f;
            s.agentSlope = 44f;
            s.overrideVoxelSize = true;
            s.voxelSize = 0.15f;
            s.overrideTileSize = true;
            s.tileSize = 192;
            s.minRegionArea = 1f;
            return s;
        }

        /// <summary>En ville : souvent près d'un adversaire (sinon, à 300 m, personne ne se croise), parfois dans une pièce, sinon n'importe où.</summary>
        Vector3 CityPoint()
        {
            var plan = City.Current.Plan;
            for (int i = 0; i < 20; i++)
            {
                float r = Random.value;
                Vector3 p;
                if (r < 0.45f && Ballistics.Combatants.Count > 1)
                {
                    var off = Random.insideUnitCircle * 25f;
                    p = Ballistics.Combatants[Random.Range(0, Ballistics.Combatants.Count)].Eyes.position + new Vector3(off.x, 0f, off.y);
                }
                else if (r < 0.7f && _rooms.Count > 0) p = _rooms[Random.Range(0, _rooms.Count)];
                else p = Area.center + new Vector3(Random.Range(-Area.extents.x, Area.extents.x), 0f, Random.Range(-Area.extents.z, Area.extents.z));
                if (r < 0.45f || r >= 0.7f) p.y = City.Center.y + plan.Terrain.Height(p.x - City.Center.x, p.z - City.Center.z);
                if (City.Inside(p, 2f) && MatchDirector.Allows(p) && NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) return hit.position;
            }
            return City.Current.Spawn(Random.Range(0, plan.Spawns.Count)).position;
        }

        /// <summary>Un point au hasard où l'on peut marcher.</summary>
        public static Vector3 RandomPoint()
        {
            if (!s_current) return Vector3.zero;
            if (City.Playing) return s_current.CityPoint();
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
