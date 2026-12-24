using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Range;
using VRFPS.Session;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace VRFPS.Urban
{
    /// <summary>
    /// Ville de la partie, dans la même scène que le stand. L'hôte tire une graine et la partage ; chaque machine construit la même ville, un
    /// peu à chaque image, puis efface le stand. Graine 0 : pas de ville, on joue au stand.
    /// </summary>
    public class City : NetworkBehaviour
    {
        /// <summary>Centre de la ville dans la scène : celui des collines.</summary>
        public static readonly Vector3 Center = new Vector3(0f, 0f, 100f);
        /// <summary>Travail par image pendant la construction (ms) : le casque suit toujours la tête.</summary>
        const float SliceMs = 9f;

        [Tooltip("Un matériau par CityMat, dans l'ordre.")]
        public Material[] Materials;
        [Tooltip("Herbe, rue goudronnée, trottoir, chemin de terre, touffes d'herbe.")]
        public Material[] GroundMaterials;
        [Tooltip("Arbres : TreeKind × CityPlan.TreeModels.")]
        public GameObject[] Trees;

        public static City Current { get; private set; }
        public CityPlan Plan { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>Une ville est demandée mais pas encore debout.</summary>
        public static bool Pending => Current && !Current.Ready && (Current.Seed != 0 || Current.Waiting);
        /// <summary>La partie se joue en ville et elle est prête.</summary>
        public static bool Playing => Current && Current.Ready;
        public int Seed => _seed.Value;
        bool Waiting => !IsSpawned && Wanted;

        readonly NetworkVariable<int> _seed = new NetworkVariable<int>();
        readonly NetworkVariable<uint> _print = new NetworkVariable<uint>();
        readonly List<Object> _owned = new List<Object>();
        Transform _root;

        static bool Wanted => SessionSettings.Match.Map != MatchMap.Range || DesktopMode.Launch.City.HasValue;

        void Awake() => Current = this;

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (IsServer && Wanted)
            {
                int asked = DesktopMode.Launch.City ?? 0;
                _seed.Value = asked != 0 ? asked : CityPlan.SeedOf(Random.Range(1, int.MaxValue), MatchRules.Style(SessionSettings.Match.Map));
            }
            if (Seed != 0) StartCoroutine(Raise(Seed));
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var o in _owned)
                if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
            base.OnDestroy();
        }

        IEnumerator Raise(int seed)
        {
            float asked = Time.realtimeSinceStartup;
            var thinking = Task.Run(() => { var p = new CityPlan(seed); return (plan: p, grass: CityGrass.Places(p)); });
            while (!thinking.IsCompleted) yield return null;
            var clock = Stopwatch.StartNew();
            for (var work = Build(thinking.Result.plan, thinking.Result.grass); work.MoveNext();)
            {
                if (clock.Elapsed.TotalMilliseconds < SliceMs) continue;
                yield return null;
                clock.Restart();
            }
            HideStand();
            Physics.SyncTransforms();
            Ready = true;
            Debug.Log($"[VRFPS] ville {seed} ({Plan.Style}) : {Plan.Buildings.Count} bâtiments, {Plan.Props.Count} débris, {Plan.Trees.Count} arbres, {Time.realtimeSinceStartup - asked:F1} s");
            var print = Plan.Print();
            if (IsServer) _print.Value = print;
            else
            {
                while (IsSpawned && _print.Value == 0) yield return null;
                if (_print.Value != print) Debug.LogError("[VRFPS] cette ville n'est pas celle de l'hôte");
            }
        }

        /// <summary>Toute la ville d'un coup (captures de l'éditeur, essais).</summary>
        public void BuildNow(CityPlan plan)
        {
            for (var work = Build(plan, CityGrass.Places(plan)); work.MoveNext();) { }
            Physics.SyncTransforms();
            Ready = true;
        }

        IEnumerator Build(CityPlan plan, List<Vector4> grass)
        {
            Plan = plan;
            _root = new GameObject("Ville").transform;
            _root.SetParent(transform, false);
            _root.position = Center;
            var ground = new[] { GroundMaterials[0], GroundMaterials[plan.Paved ? 1 : 3], GroundMaterials[2] };
            foreach (var _ in CityGround.Build(plan, _root, ground, _owned)) yield return null;

            var mesher = new CityMesher();
            void Dress(IReadOnlyList<CityPiece> pieces, Vector3 at, Quaternion turn)
            {
                for (int i = 0; i < pieces.Count; i++) mesher.Add(pieces[i], at, turn);
            }
            void Put(string name, IReadOnlyList<CityPiece> pieces, Vector3 at, Quaternion turn, bool shown = true)
            {
                if (shown) Dress(pieces, at, turn);
                CityMesher.Collide(name, _root, pieces, at, turn);
            }
            foreach (var b in plan.Buildings)
            {
                var turn = Quaternion.Euler(0f, b.Ground.Yaw, 0f);
                Put(b.Kind.ToString(), b.Pieces, b.ToCity(Vector3.zero), turn);
                yield return null;
                Dress(CityDetail.Of(b), b.ToCity(Vector3.zero), turn);
                yield return null;
            }
            foreach (var p in plan.Props)
            {
                var at = new Vector3(p.Ground.Center.x, p.Y, p.Ground.Center.y);
                var turn = Quaternion.FromToRotation(Vector3.up, p.Up) * Quaternion.Euler(0f, p.Ground.Yaw, 0f);
                Put(p.Kind.ToString(), p.Pieces, at, turn, !CityDetail.Replaces(p.Kind));
                Dress(CityDetail.Of(p), at, turn);
                yield return null;
            }
            for (int i = 0; i < plan.Spawns.Count; i++) Put("Départ", CityShelter.Of(plan.Seed + i), plan.Spawns[i].Position, Quaternion.Euler(0f, plan.Spawns[i].Yaw, 0f));
            Put("Rues", CityDetail.Streets(plan), Vector3.zero, Quaternion.identity);
            yield return null;
            foreach (var _ in mesher.Build(_root, Materials, _owned)) yield return null;
            foreach (var _ in CityGrass.Build(grass, _root, GroundMaterials[4], _owned)) yield return null;
            foreach (var t in plan.Trees)
            {
                Plant(t);
                yield return null;
            }
            foreach (var t in Horizon(plan.Seed)) Plant(t);
            Fence();
        }

        void Plant(CityTree t)
        {
            var go = Instantiate(Trees[(int)t.Kind * CityPlan.TreeModels + t.Model], _root);
            go.transform.localPosition = t.Position;
            go.transform.localRotation = Quaternion.Euler(0f, t.Yaw, 0f);
            go.transform.localScale = Vector3.one * t.Scale;
            if (t.TrunkRadius <= 0f) return;
            var trunk = go.AddComponent<CapsuleCollider>();
            trunk.radius = t.TrunkRadius / t.Scale;
            trunk.height = 6f;
            trunk.center = Vector3.up * 2.7f;
        }

        /// <summary>Quelques bois derrière le talus, vus des étages ; personne ne les approche.</summary>
        static IEnumerable<CityTree> Horizon(int seed)
        {
            var rng = new CityRandom(seed ^ 0x5bd1);
            for (int i = 0; i < 70; i++)
            {
                float turn = rng.Range(0f, 360f) * Mathf.Deg2Rad, far = rng.Range(225f, 330f);
                var at = new Vector3(Mathf.Cos(turn) * far, 0f, Mathf.Sin(turn) * far);
                at.y = -3.5f + 5f * CityTerrain.Noise(at.x, at.z, 130f, 5);
                yield return new CityTree(rng.Chance(0.6f) ? TreeKind.Pine : TreeKind.Poplar, i % CityPlan.TreeModels, at, rng.Range(0f, 360f), rng.Range(1f, 1.7f));
            }
        }

        /// <summary>Murs invisibles en haut du talus : rien ne sort de la carte, ni joueur ni arme lancée.</summary>
        void Fence()
        {
            const float h = CityTerrain.HalfSize - 1f;
            var go = new GameObject("Limites");
            go.transform.SetParent(_root, false);
            for (int s = -1; s <= 1; s += 2)
            {
                var x = go.AddComponent<BoxCollider>();
                x.center = new Vector3(s * h, 20f, 0f);
                x.size = new Vector3(1f, 80f, CityTerrain.Size);
                var z = go.AddComponent<BoxCollider>();
                z.center = new Vector3(0f, 20f, s * h);
                z.size = new Vector3(CityTerrain.Size, 80f, 1f);
            }
        }

        // ---------- Places de départ ----------

        public Pose Spawn(int spot)
        {
            var s = Plan.Spawns[(spot % Plan.Spawns.Count + Plan.Spawns.Count) % Plan.Spawns.Count];
            return new Pose(Center + s.Position, Quaternion.Euler(0f, s.Yaw, 0f));
        }

        /// <summary>Départ le plus loin de tous ces gens.</summary>
        public Pose FarthestSpawn(IReadOnlyList<Vector3> others)
        {
            int best = 0;
            float far = -1f;
            for (int i = 0; i < Plan.Spawns.Count; i++)
            {
                float near = 10000f;
                for (int o = 0; o < others.Count; o++) near = Mathf.Min(near, Vector3.Distance(others[o], Spawn(i).position));
                near += Random.Range(0f, 15f); // pas toujours le même coin
                if (near > far) { far = near; best = i; }
            }
            return Spawn(best);
        }

        /// <summary>Râtelier et casier de cette machine : ils suivent son joueur d'un abri de départ à l'autre.</summary>
        public static void Furnish(Pose home)
        {
            void Bring(Transform what, Vector3 at)
            {
                var p = home.position + home.rotation * at;
                what.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(p - home.position, Vector3.up)));
            }
            // Mode de jeu : tout se trouve en ville, l'abri est vide.
            if (Combat.MatchDirector.HasMode)
            {
                foreach (var r in WeaponRack.All.ToArray()) r.gameObject.SetActive(false);
                foreach (var l in OpticLocker.All.ToArray()) l.gameObject.SetActive(false);
                return;
            }
            foreach (var r in WeaponRack.All) if (r) Bring(r.transform, CityShelter.Rack);
            foreach (var l in OpticLocker.All) if (l) Bring(l.transform, CityShelter.Locker);
        }

        // ---------- Le stand s'efface ----------

        /// <summary>
        /// Le stand est coupé, sauf ce qui sert en ville : râtelier, casier, un bac à munitions (dédoublé dans chaque abri), les collines.
        /// </summary>
        void HideStand()
        {
            var scene = gameObject.scene;
            AmmoCrate kept = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "AmbientDust") root.SetActive(false);
                if (root.name != "Decor" && root.name != "Range") continue;
                foreach (Transform part in root.transform)
                {
                    if (part.name == "Hills" || part.GetComponent<WeaponRack>() || part.GetComponent<OpticLocker>()) continue;
                    if (!kept && part.TryGetComponent(out kept)) continue;
                    part.gameObject.SetActive(false);
                }
            }
            var time = TimeOfDay.Current;
            if (time)
            {
                time.Floodlights = null; // ils éclairaient les cibles
                if (time.Probe)
                {
                    time.Probe.transform.position = Center + Vector3.up * (Plan.Terrain.Height(0f, 0f) + 25f);
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) time.Probe.RenderProbe();
                }
            }
            if (!kept) return;
            if (Combat.MatchDirector.HasMode) { kept.gameObject.SetActive(false); return; }
            for (int i = 0; i < Plan.Spawns.Count; i++)
            {
                var spawn = Spawn(i);
                var at = new Pose(spawn.position + spawn.rotation * CityShelter.Crate, spawn.rotation);
                if (i == 0) kept.transform.SetPositionAndRotation(at.position, at.rotation);
                else kept.AddCopy(at);
            }
        }
    }
}
