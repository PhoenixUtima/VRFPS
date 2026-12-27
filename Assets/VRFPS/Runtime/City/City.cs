using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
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
        [Tooltip("Herbe, rue goudronnée, trottoir, chemin de terre, touffes d'herbe, rocher.")]
        public Material[] GroundMaterials;
        [Tooltip("Arbres : TreeKind × CityPlan.TreeModels.")]
        public GameObject[] Trees;
        [Tooltip("Voitures puis camionnettes (CityDetail.CarModels, VanModels) ; leurs peintures ; tôle brûlée.")]
        public GameObject[] Cars;
        public Material[] CarPaints;
        public Material[] Burnt;
        [Tooltip("Meubles et mobilier de rue.")]
        public FurnitureModels Furnitures;
        [Tooltip("Pluie autour de la tête ; gouttes sur l'objectif.")]
        public Material RainLook;
        public Shader LensDrop;

        public static City Current { get; private set; }
        public CityPlan Plan { get; private set; }
        public CityFurnishing Furnishing { get; private set; }
        /// <summary>Tous les meubles de cette ville, à leur place d'origine.</summary>
        public CityFurniture Rooms { get; private set; }
        public IReadOnlyList<Poster> Posters { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>Une ville est demandée mais pas encore debout.</summary>
        public static bool Pending => Current && !Current.Ready && (Current.Seed != 0 || Current.Waiting);
        /// <summary>La partie se joue en ville et elle est prête.</summary>
        public static bool Playing => Current && Current.Ready;
        public int Seed => _seed.Value;
        bool Waiting => !IsSpawned && Wanted;

        /// <summary>Avant la graine : déjà arrivé quand la ville se construit.</summary>
        readonly NetworkVariable<byte> _weather = new NetworkVariable<byte>();
        public WeatherKind Weather => (WeatherKind)_weather.Value;
        readonly NetworkVariable<int> _seed = new NetworkVariable<int>();
        readonly NetworkVariable<uint> _print = new NetworkVariable<uint>();
        /// <summary>Cette partie passe par la salle de préparation : au stand d'abord, la ville au lancement, puis retour.</summary>
        readonly NetworkVariable<bool> _lobby = new NetworkVariable<bool>();
        readonly NetworkVariable<byte> _map = new NetworkVariable<byte>();
        /// <summary>Hôte : machines où cette ville est debout.</summary>
        readonly HashSet<ulong> _standing = new HashSet<ulong>();
        Coroutine _change;
        readonly List<Object> _owned = new List<Object>();
        Transform _root;

        /// <summary>La partie se prépare au stand (la ville peut encore finir de disparaître).</summary>
        public bool IsLobby => IsSpawned && _lobby.Value && Seed == 0;
        /// <summary>On est dans la salle de préparation.</summary>
        public static bool InLobby => Current && Current.IsLobby && !Current.Ready;
        /// <summary>Cette partie revient à la salle de préparation après chaque manche.</summary>
        public static bool FromLobby => Current && Current.IsSpawned && Current._lobby.Value;
        /// <summary>Carte choisie par l'hôte.</summary>
        public MatchMap LobbyMap => (MatchMap)_map.Value;

        /// <summary>Hôte : se préparer d'abord. Pas pour un combat libre tout seul : rien à y choisir, personne à attendre.</summary>
        static bool Prepares => DesktopMode.Launch.Lobby.HasValue
            || (SessionBootstrap.Request != null && (SessionSettings.Match.Mode != MatchMode.Free || SessionSettings.Match.Access != MatchAccess.Solo));

        static bool Wanted => SessionSettings.Match.Map != MatchMap.Range || DesktopMode.Launch.City.HasValue;

        void Awake() => Current = this;

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (IsServer && Wanted)
            {
                _lobby.Value = Prepares;
                _map.Value = (byte)SessionSettings.Match.Map;
                if (!Prepares) ServerSeed();
            }
            _seed.OnValueChanged += OnSeed;
            if (Seed != 0) _change = StartCoroutine(Raise(Seed));
        }

        public override void OnNetworkDespawn() => _seed.OnValueChanged -= OnSeed;

        static int NewSeed()
        {
            int asked = DesktopMode.Launch.City ?? 0;
            return asked != 0 ? asked : CityPlan.SeedOf(Random.Range(1, int.MaxValue), MatchRules.Style(SessionSettings.Match.Map));
        }

        // ---------- De la préparation à la ville, et retour ----------

        /// <summary>Hôte : tout le monde part en ville, une nouvelle à chaque fois.</summary>
        public void ServerLaunch()
        {
            if (!IsServer || !InLobby) return;
            _standing.Clear();
            _print.Value = 0;
            ServerSeed();
        }

        void ServerSeed()
        {
            int seed = NewSeed();
            int pick = DesktopMode.Launch.Weather;
            if (pick == 0 && SessionSettings.Current) pick = SessionSettings.Current.Values.Get(SettingId.Weather);
            _weather.Value = (byte)WeatherRules.Of(seed, pick);
            _seed.Value = seed;
        }

        /// <summary>Hôte : la manche est finie, retour au stand.</summary>
        public void ServerBack()
        {
            if (IsServer && _lobby.Value) _seed.Value = 0;
        }

        /// <summary>Hôte : la ville est debout chez ce joueur.</summary>
        public bool StandsFor(ulong client) => _standing.Contains(client);

        [Rpc(SendTo.Server)]
        void StandingRpc(int seed, RpcParams rpc = default)
        {
            if (seed == Seed) _standing.Add(rpc.Receive.SenderClientId);
        }

        void OnSeed(int before, int now)
        {
            if (before == now) return; // déjà vue à l'arrivée
            if (_change != null) StopCoroutine(_change);
            if (now == 0) { _change = StartCoroutine(GoBack()); return; }
            UI.LoadingScreen.Pass((MatchMap)((int)MatchMap.Clearing + (int)CityPlan.StyleOf(now)), Combat.MatchDirector.Current ? Combat.MatchDirector.Current.State.Mode : MatchMode.Free,
                () => !this || Ready);
            _change = StartCoroutine(Raise(now));
        }

        IEnumerator GoBack()
        {
            UI.LoadingScreen.Pass(null, MatchMode.Free, () => !this || !Ready);
            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) yield return null; // le noir d'abord
            Lower();
            SessionBootstrap.ToStand();
        }

        /// <summary>Fait disparaître la ville et rend le stand.</summary>
        void Lower()
        {
            if (_root) Destroy(_root.gameObject);
            _root = null;
            foreach (var o in _owned) Destroy(o);
            _owned.Clear();
            Plan = null;
            Ready = false;
            foreach (var go in _off) if (go) go.SetActive(true);
            _off.Clear();
            foreach (var (what, at) in _moved) if (what) what.SetPositionAndRotation(at.position, at.rotation);
            _moved.Clear();
            var time = TimeOfDay.Current;
            if (time)
            {
                time.Floodlights = _floodlights;
                time.Weather = WeatherKind.Clear;
                if (time.Probe && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) time.Probe.RenderProbe();
            }
            Physics.SyncTransforms();
        }

        // Ce que la ville a coupé ou déplacé au stand.
        GameObject _floodlights;
        readonly List<GameObject> _off = new List<GameObject>();
        readonly List<(Transform, Pose)> _moved = new List<(Transform, Pose)>();

        void TurnOff(GameObject go)
        {
            if (!go.activeSelf) return;
            go.SetActive(false);
            _off.Add(go);
        }

        void Moved(Transform t) { if (!_moved.Exists(m => m.Item1 == t)) _moved.Add((t, new Pose(t.position, t.rotation))); }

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
            if (Ready) Lower();
            var thinking = Task.Run(() => { var p = new CityPlan(seed); var r = CityFurniture.Of(p); return (plan: p, grass: CityGrass.Places(p), rooms: r, posters: CityPosters.Of(p, r)); });
            while (!thinking.IsCompleted) yield return null;
            var clock = Stopwatch.StartNew();
            for (var work = Build(thinking.Result.plan, thinking.Result.grass, thinking.Result.rooms, thinking.Result.posters); work.MoveNext();)
            {
                if (clock.Elapsed.TotalMilliseconds < SliceMs) continue;
                yield return null;
                clock.Restart();
            }
            HideStand();
            CityWeather.Raise(_root, Weather, seed, RainLook);
            Physics.SyncTransforms();
            Ready = true;
            SessionBootstrap.ToSpawn(); // dans la même image : le sol du stand n'est plus là
            StandingRpc(seed);
            Debug.Log($"[VRFPS] ville {seed} ({Plan.Style}) : {Plan.Buildings.Count} bâtiments, {Plan.Props.Count} débris, {Plan.Trees.Count} arbres, {Furnishing.Count} meubles, {Time.realtimeSinceStartup - asked:F1} s");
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
            var laid = CityFurniture.Of(plan);
            for (var work = Build(plan, CityGrass.Places(plan), laid, CityPosters.Of(plan, laid)); work.MoveNext();) { }
            Physics.SyncTransforms();
            Ready = true;
        }

        IEnumerator Build(CityPlan plan, List<Vector4> grass, CityFurniture rooms, List<Poster> posters)
        {
            Rooms = rooms;
            Plan = plan;
            ThinWalls.Clear();
            _root = new GameObject("Ville").transform;
            _root.gameObject.AddComponent<CloudShadows>();
            _root.SetParent(transform, false);
            _root.position = Center;
            var ground = new[] { GroundMaterials[0], GroundMaterials[plan.Paved ? 1 : 3], GroundMaterials[2], GroundMaterials[3], GroundMaterials[5] };
            if (WeatherRules.Rain(Weather) > 0f)
                for (int i = 0; i < ground.Length; i++) ground[i] = Wet(ground[i], i == 1 && plan.Paved || i == 2 ? 0.8f : 0.35f);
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
            if (TryGetComponent<CityOpenings>(out var glazier)) glazier.ForgetCars();
            for (int i = 0; i < plan.Props.Count; i++)
            {
                var p = plan.Props[i];
                var at = new Vector3(p.Ground.Center.x, p.Y, p.Ground.Center.y);
                var turn = CarShape.Turn(p);
                Put(p.Kind.ToString(), p.Pieces, at, turn, !CityDetail.Replaces(p.Kind));
                if (CarShape.Is(p.Kind)) Park(p, i, at, turn, glazier);
                else Dress(CityDetail.Of(p), at, turn);
                yield return null;
            }
            for (int i = 0; i < plan.Spawns.Count; i++) Put("Départ", CityShelter.Of(plan.Seed + i), plan.Spawns[i].Position, Quaternion.Euler(0f, plan.Spawns[i].Yaw, 0f));
            foreach (var b in plan.Bases) Put("Base", CityShelter.Base, b.Position, Quaternion.Euler(0f, b.Yaw, 0f));
            Put("Rues", CityDetail.Streets(plan), Vector3.zero, Quaternion.identity);
            yield return null;
            // Les barrages, par tranches : il y en a tout autour.
            var barriers = CityBarrier.Of(plan);
            for (int i = 0; i < barriers.Count; i += 120)
            {
                Put("Barrages", barriers.GetRange(i, Mathf.Min(120, barriers.Count - i)), Vector3.zero, Quaternion.identity);
                yield return null;
            }
            // Au-delà : des maisons qu'on ne fait que voir.
            mesher.FarOnly = true;
            foreach (var b in plan.Beyond.Buildings)
            {
                var turn = Quaternion.Euler(0f, b.Ground.Yaw, 0f);
                foreach (var piece in b.Pieces) if (!piece.Indoor) mesher.Add(piece, b.ToCity(Vector3.zero), turn);
                foreach (var piece in CityDetail.Of(b)) if (!piece.Indoor && !piece.Fine) mesher.Add(piece, b.ToCity(Vector3.zero), turn);
                Dress(CityPassages.Panels(b), Vector3.zero, Quaternion.identity);
                yield return null;
            }
            mesher.FarOnly = false;
            // Mobilier des rues, des murs et des toits : ses modèles se dessinent par lots (CityFurnishing) ; seules les vitres se fondent avec le reste.
            var looks = new Dictionary<(FurnitureKind, int), List<CityPiece>>();
            foreach (var f in rooms.Outdoors())
            {
                if (!looks.TryGetValue((f.Kind, f.Look), out var pieces)) looks[(f.Kind, f.Look)] = pieces = Furniture.Outdoors(f.Kind, f.Look).FindAll(q => !Furnitures || !Furnitures.Has(f.Kind) || (f.Kind == FurnitureKind.BusShelter && q.Mat == CityMat.Glass));
                if (pieces.Count == 0) continue;
                Dress(pieces, f.At, Quaternion.Euler(0f, f.Yaw, 0f));
                yield return null;
            }
            CityLights.Raise(plan, _root, rooms, posters);
            StreetWatch.Raise(plan, _root);
            StreetVoice.Raise(plan, _root);
            CassetteHunt.Raise(plan, rooms, _root);
            BirdLife.Raise(plan, _root);
            yield return null;
            if (TryGetComponent<CityOpenings>(out var openings)) foreach (var _ in openings.Raise(plan, _root)) yield return null;
            if (TryGetComponent<Barricades>(out var boards)) boards.Raise(_root);
            foreach (var _ in mesher.Build(_root, Materials, _owned)) yield return null;
            Posters = posters;
            foreach (var _ in PosterWalls.Raise(posters, _root, _owned, Materials[(int)CityMat.MetalGreen])) yield return null;
            var furniture = new GameObject("Mobilier");
            furniture.transform.SetParent(_root, false);
            Furnishing = furniture.AddComponent<CityFurnishing>();
            foreach (var _ in Furnishing.Raise(plan, rooms, Materials, Furnitures, _owned)) yield return null;
            if (TryGetComponent<FurnitureMover>(out var mover)) mover.Raise(Furnishing);
            _tufts = CityGrass.Cells(grass);
            foreach (var _ in CityGrass.Build(grass, _root, GroundMaterials[4], _owned)) yield return null;
            foreach (var t in plan.Trees)
            {
                Plant(t);
                yield return null;
            }
            foreach (var t in plan.Beyond.Trees)
            {
                Plant(t, false);
                yield return null;
            }
            Fence();
        }

        /// <summary>Le même sol, mouillé : plus sombre, et il renvoie le ciel.</summary>
        Material Wet(Material dry, float shine)
        {
            var m = new Material(dry) { name = dry.name + " (mouillé)" };
            _owned.Add(m);
            if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor") * 0.62f; c.a = 1f; m.SetColor("_BaseColor", c); }
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", shine);
            return m;
        }

        void Park(CityProp p, int number, Vector3 at, Quaternion turn, CityOpenings glazier)
        {
            var (model, paint) = CityDetail.CarLook(p);
            model += p.Kind == PropKind.Van ? CityDetail.CarModels : 0;
            var go = Instantiate(Cars[model], _root);
            int stage = paint < 0 ? 4 : CityDetail.CarStages[paint];
            go.transform.localPosition = at - turn * Vector3.up * (stage < 2 ? 0f : stage < 3 ? 0.03f : 0.055f); // pneus à plat : elle repose sur ses jantes
            go.transform.localRotation = turn;
            // Les vitres : dessinées à part, et une collision chacune qui n'arrête que les corps.
            var glass = CarShape.Glass(p);
            for (int k = 0; k < glass.Length; k++)
            {
                var look = go.transform.Find("Vitre " + k);
                var drawn = look ? look.GetComponent<MeshRenderer>() : null;
                if (drawn && (stage > 3 || stage == 3 && k > 0)) drawn.enabled = false; // brûlée : plus de vitres ; mangée : le pare-brise seul
                if (glass[k].size == Vector3.zero) continue;
                var body = new GameObject("Vitre") { layer = 2 };
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = glass[k].at;
                body.AddComponent<BoxCollider>().size = glass[k].size;
                var pane = body.AddComponent<CarPane>();
                pane.Index = number * CarShape.Panes + k;
                pane.Look = drawn && drawn.enabled ? drawn : null; // déjà partie : rien à briser, rien à remettre
                pane.Size = new Vector2(k < 2 ? glass[k].size.z : glass[k].size.x, glass[k].size.y);
                if (glazier) glazier.AddCar(pane);
            }
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name.StartsWith("Vitre")) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (paint < 0) mats[i] = Burnt[model];
                    else if (mats[i] == CarPaints[model * CityDetail.CarPaints]) mats[i] = CarPaints[model * CityDetail.CarPaints + paint];
                r.sharedMaterials = mats;
            }
        }

        void Plant(CityTree t, bool near = true)
        {
            var go = Instantiate(Trees[(int)t.Kind * CityPlan.TreeModels + t.Model], _root);
            go.transform.localPosition = t.Position;
            go.transform.localRotation = Quaternion.Euler(0f, t.Yaw, 0f);
            go.transform.localScale = Vector3.one * t.Scale;
            if (t.TrunkRadius <= 0f || !near) return;
            var trunk = go.AddComponent<CapsuleCollider>();
            trunk.radius = t.TrunkRadius / t.Scale;
            trunk.height = 6f;
            trunk.center = Vector3.up * 2.7f;
        }

        /// <summary>
        /// Murs invisibles le long des barrages : ni joueur ni arme lancée ne sort de la carte. Une balle et le regard passent (« Ignore Raycast »).
        /// </summary>
        void Fence()
        {
            var go = new GameObject("Limites");
            go.transform.SetParent(_root, false);
            for (int i = 0; i < CityEdge.Count; i++)
            {
                Vector2 a = Plan.Edge.At(i), b = Plan.Edge.At(i + 1), m = (a + b) * 0.5f;
                var wall = new GameObject("Mur") { layer = 2 };
                wall.transform.SetParent(go.transform, false);
                wall.transform.SetLocalPositionAndRotation(new Vector3(m.x, 45f, m.y), Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y)));
                wall.AddComponent<BoxCollider>().size = new Vector3(0.5f, 130f, Vector2.Distance(a, b) + 0.5f);
            }
        }

        bool[] _tufts;
        /// <summary>De l'herbe tout autour de ce point du sol : de quoi s'y cacher couché.</summary>
        public bool InGrass(Vector3 at) => _tufts != null && CityGrass.Thick(_tufts, at.x - Center.x, at.z - Center.z);

        /// <summary>Terrain de marche des bots : il s'arrête aux barrages, rien au-delà.</summary>
        public void CloseGround(List<UnityEngine.AI.NavMeshBuildSource> sources)
        {
            for (int i = 0; i < CityEdge.Count; i++)
            {
                Vector2 a = Plan.Edge.At(i), b = Plan.Edge.At(i + 1), m = (a + b) * 0.5f, way = m.normalized;
                const float deep = 110f;
                float width = Vector2.Distance(a, b) * (m.magnitude + deep) / m.magnitude + 1f;
                var at = m + way * (deep * 0.5f);
                sources.Add(new UnityEngine.AI.NavMeshBuildSource
                {
                    shape = UnityEngine.AI.NavMeshBuildSourceShape.ModifierBox, area = 1, size = new Vector3(width, 200f, deep),
                    transform = Matrix4x4.TRS(Center + new Vector3(at.x, 30f, at.y), Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)), Vector3.one),
                });
            }
        }

        /// <summary>Ce point du monde est à l'intérieur des barrages.</summary>
        public static bool Inside(Vector3 p, float margin = 0f) => !Current || Current.Plan == null || Current.Plan.Edge.Contains(new Vector2(p.x - Center.x, p.z - Center.z), margin);

        // ---------- Places de départ ----------

        /// <summary>Essais, seul dans la partie : « -chez 3 » commence dans le bâtiment n° 3, au bout de l'escalier. Null d'ordinaire.</summary>
        public Pose? Home
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(args, "-chez");
                if (i < 0 || i + 1 >= args.Length || !int.TryParse(args[i + 1], out int n) || !IsServer || NetworkManager.ConnectedClientsIds.Count > 1) return null;
                var b = Plan.Buildings[Mathf.Abs(n) % Plan.Buildings.Count];
                foreach (var r in b.Rooms())
                {
                    var toDoor = b.Ground.Yaw + 180f + (r.x > 0f ? 35f : -35f); // vers les pièces de devant
                    return new Pose(Center + b.ToCity(r), Quaternion.Euler(0f, toDoor, 0f));
                }
                return null;
            }
        }

        public Pose Spawn(int spot)
        {
            var s = Plan.Spawns[(spot % Plan.Spawns.Count + Plan.Spawns.Count) % Plan.Spawns.Count];
            return new Pose(Center + s.Position, Quaternion.Euler(0f, s.Yaw, 0f));
        }

        /// <summary>Base d'une équipe (0 ou 1) : son repère, au milieu de la plateforme.</summary>
        public Pose Base(int side) => new Pose(Center + Plan.Bases[side].Position, Quaternion.Euler(0f, Plan.Bases[side].Yaw, 0f));

        /// <summary>Place d'un joueur dans la base de son équipe.</summary>
        public Pose BasePlace(int side, int rank)
        {
            var home = Base(side);
            return new Pose(home.position + home.rotation * CityShelter.BasePlace(rank), home.rotation);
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
                Current.Moved(what);
                var p = home.position + home.rotation * at;
                what.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(p - home.position, Vector3.up)));
            }
            // Mode de jeu : tout se trouve en ville, l'abri est vide.
            if (Combat.MatchDirector.HasMode)
            {
                foreach (var r in WeaponRack.All.ToArray()) Current.TurnOff(r.gameObject);
                foreach (var l in OpticLocker.All.ToArray()) Current.TurnOff(l.gameObject);
                foreach (var m in MagazineRack.All.ToArray()) Current.TurnOff(m.gameObject);
                return;
            }
            foreach (var r in WeaponRack.All) if (r) Bring(r.transform, CityShelter.Rack);
            foreach (var l in OpticLocker.All) if (l) Bring(l.transform, l.Holds.Length > 0 && OpticRules.PlaceOf(l.Holds[0]) == MountPlace.Rail ? CityShelter.Locker : CityShelter.Accessories);
            foreach (var m in MagazineRack.All) if (m) Bring(m.transform, CityShelter.Magazines);
        }

        // ---------- Le stand s'efface ----------

        /// <summary>
        /// Le stand est coupé, sauf ce qui sert en ville : râtelier, casier, un bac à munitions (dédoublé dans chaque abri).
        /// </summary>
        void HideStand()
        {
            var scene = gameObject.scene;
            AmmoCrate kept = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "AmbientDust") TurnOff(root);
                if (root.name != "Decor" && root.name != "Range") continue;
                foreach (Transform part in root.transform)
                {
                    if (part.GetComponent<WeaponRack>() || part.GetComponent<OpticLocker>() || part.GetComponent<MagazineRack>()) continue;
                    if (!kept && part.TryGetComponent(out kept)) continue;
                    TurnOff(part.gameObject);
                }
            }
            var time = TimeOfDay.Current;
            if (time)
            {
                _floodlights = time.Floodlights;
                time.Floodlights = null; // ils éclairaient les cibles
                if (time.Probe)
                {
                    Moved(time.Probe.transform);
                    time.Probe.transform.position = Center + Vector3.up * (Plan.Terrain.Height(0f, 0f) + 25f);
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) time.Probe.RenderProbe();
                }
            }
            if (!kept) return;
            if (Combat.MatchDirector.HasMode) { TurnOff(kept.gameObject); return; }
            Moved(kept.transform);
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
