using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace VRFPS.Urban
{
    /// <summary>Un objet à trouver, vu par tous.</summary>
    public struct LootNet : INetworkSerializeByMemcpy, IEquatable<LootNet>
    {
        public LootKind Kind;
        public byte What;
        public bool Taken;
        /// <summary>Tombé d'un combattant : posé par terre, sans caisse, il ne revient pas.</summary>
        public bool Loose;
        /// <summary>Parti avec sa caisse : l'armurerie de la survie, une fois la manche commencée.</summary>
        public bool Gone;
        /// <summary>Sur la banquette d'une voiture, sans caisse ; numéro du véhicule + 1.</summary>
        public byte Car;
        /// <summary>Posé sur un meuble, sans caisse.</summary>
        public bool Set;
        /// <summary>Balles du chargeur, ou cartouches qui restent dans la boîte.</summary>
        public byte Left;
        public bool Bare => Loose || Car > 0 || Set;
        public Vector3 At;
        public float Yaw;
        public LootItem Item => new LootItem(Kind, What);
        public bool Equals(LootNet o) => Kind == o.Kind && What == o.What && Taken == o.Taken && Loose == o.Loose && Gone == o.Gone && Car == o.Car && Set == o.Set && Left == o.Left && At == o.At && Yaw == o.Yaw;
    }

    /// <summary>
    /// Armes et objets à trouver en ville, posés sur des caisses. L'hôte choisit les places une fois le terrain de marche connu ; le premier qui
    /// prend un objet l'a. Une arme se prend comme au râtelier (exemplaire neuf), un viseur comme au casier ; les munitions vont au plastron.
    /// </summary>
    public class LootDirector : NetworkBehaviour
    {
        /// <summary>Hauteur d'une caisse, distance de prise autour de l'objet (m).</summary>
        public const float CrateHeight = 0.6f, GrabReach = 0.09f;
        const float ShowCrate = 90f, ShowItem = 40f, ServerReach = 3f;

        public static LootDirector Current { get; private set; }

        readonly NetworkList<LootNet> _items = new NetworkList<LootNet>();
        readonly List<float> _backAt = new List<float>();
        /// <summary>Objets d'abri (chargeurs de pistolet) : après les places libres.</summary>
        int _free;
        /// <summary>Places au sol pour ce que laissent les combattants : la plus ancienne ressert.</summary>
        const int LooseSpots = 40;
        const float LooseSeconds = 90f;
        int _firstLoose, _nextLoose;
        /// <summary>Armurerie de la survie : de là à là dans la liste ; milieu du cercle.</summary>
        int _armory, _armoryEnd;
        Vector3? _middle;
        bool _open;
        float _nextArmory;
        bool _placing;

        sealed class Look { public GameObject Crate, Item; public Bounds Bounds; public LootItem Of; public Vector3 At; public int Left; public List<GameObject> Rounds; }
        readonly List<Look> _looks = new List<Look>();
        readonly List<Object> _owned = new List<Object>();
        readonly Dictionary<int, float> _hidden = new Dictionary<int, float>();
        Material _red;
        CrateKit _kit;
        readonly Dictionary<AmmoType, Material> _strips = new Dictionary<AmmoType, Material>();
        readonly Dictionary<int, Mesh> _words = new Dictionary<int, Mesh>();
        Mesh _cube;
        Transform _root;
        float _nextLook;

        public NetworkList<LootNet> Items => _items;
        /// <summary>Hôte : tout est posé.</summary>
        public bool Placed { get; private set; }

        void Awake() => Current = this;

        public override void OnNetworkSpawn()
        {
            if (!Current || IsServer) Current = this;
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var o in _owned) Destroy(o);
            base.OnDestroy();
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (City.Current && City.Current.IsLobby) { Clear(); return; }
            if (!City.Playing) return;
            if (IsServer)
            {
                if (!Placed && !_placing && BotDirector.GroundReady) { _placing = true; StartCoroutine(PlaceAll()); }
                if (Placed) { Armory(); BringBack(); }
            }
            if (Time.time >= _nextLook) { _nextLook = Time.time + 0.25f; Show(); }
        }

        /// <summary>La ville a disparu : ses objets aussi.</summary>
        void Clear()
        {
            foreach (var l in _looks) if (l.Crate) Destroy(l.Crate);
            _looks.Clear();
            _hidden.Clear();
            if (!IsServer || (!Placed && !_placing && _items.Count == 0)) return;
            StopAllCoroutines();
            Placed = _placing = _open = false;
            _middle = null;
            _items.Clear();
            _backAt.Clear();
        }

        // ---------- Hôte : les places ----------

        IEnumerator PlaceAll()
        {
            var plan = City.Current.Plan;
            int floors = 0;
            foreach (var b in plan.Buildings) floors += b.Storeys;
            var spots = new List<(Vector3 at, float yaw, bool weapon)>();
            var arsenal = new List<Vector3>();
            if (Session.SessionSettings.Match.Mode == MatchMode.Survival) foreach (var _ in FindArmory(plan, arsenal)) yield return null;
            int weapons = LootRules.Weapons(floors), tries = 0;
            for (int n = 0; n < weapons + LootRules.Indoor && tries < 4000; tries++)
            {
                if (tries % 40 == 39) yield return null;
                if (!Inside(plan, out var at, out float yaw) || Crowded(spots, at, 2.2f)) continue;
                // Une arme sur les premières places, puis en alternance : partout des deux.
                spots.Add((at, yaw, n * weapons / (weapons + LootRules.Indoor) != (n + 1) * weapons / (weapons + LootRules.Indoor)));
                n++;
            }
            float half = CityTerrain.Buildable - 4f, cell = 2f * half / LootRules.Grid;
            for (int i = 0; i < LootRules.Grid * LootRules.Grid; i++)
            {
                yield return null;
                for (int t = 0; t < 70; t++)
                {
                    float x = -half + (i % LootRules.Grid + Random.value) * cell, z = -half + (i / LootRules.Grid + Random.value) * cell;
                    if (t >= 40) (x, z) = (Random.Range(-half, half), Random.Range(-half, half)); // case hors du contour : ailleurs
                    if (!plan.Edge.Contains(new Vector2(x, z), 2.5f)) continue;
                    var p = City.Center + new Vector3(x, plan.Terrain.Height(x, z), z);
                    float yaw = Random.Range(0f, 360f);
                    if (!Reachable(p, 1f, out var at) || Crowded(spots, at, 5f) || NearArmory(at) || !Room(at, Quaternion.Euler(0f, yaw, 0f), CrateKit.LongWide)) continue;
                    spots.Add((at, yaw, false));
                    break;
                }
            }
            if (!IsSpawned) yield break;
            _free = spots.Count;
            var arms = new List<LootNet>();
            foreach (var s in spots) arms.Add(new LootNet { At = Floor(s.at), Yaw = s.yaw, Kind = s.weapon ? LootKind.Weapon : LootKind.Magazine });
            Deal(arms);
            if (MatchDirector.Wanted)
                for (int i = 0; i < 2 * 4; i++) // le long du mur du fond de chaque base
                {
                    var home = City.Current.Base(i / 4);
                    arms.Add(new LootNet { At = home.position + home.rotation * new Vector3((i % 4 - 1.5f) * 2f, 0f, -3.5f), Yaw = home.rotation.eulerAngles.y,
                        Kind = LootKind.Magazine, What = (byte)AmmoType.Pistol9 });
                }
            if (MatchDirector.Wanted)
                for (int i = 0; i < plan.Spawns.Count; i++)
                {
                    var home = City.Current.Spawn(i);
                    arms.Add(new LootNet { At = home.position + home.rotation * new Vector3(-1.35f, 0f, -1.2f), Yaw = home.rotation.eulerAngles.y + 90f,
                        Kind = LootKind.Magazine, What = (byte)AmmoType.Pistol9 });
                }
            _armory = arms.Count;
            for (int i = 0; i < arsenal.Count; i++)
            {
                var item = LootRules.Armory[i % LootRules.Armory.Length];
                arms.Add(new LootNet { At = Floor(arsenal[i]), Yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(_middle.Value - arsenal[i], Vector3.up)).eulerAngles.y, Kind = item.Kind, What = item.What });
            }
            _armoryEnd = arms.Count;
            _open = _armoryEnd > _armory;
            InCars(plan, arms);
            OnFurniture(floors, arms);
            for (int i = 0; i < arms.Count; i++) arms[i] = Whole(arms[i]);
            _firstLoose = arms.Count;
            if (MatchDirector.Wanted && MatchModes.DropsAll(Session.SessionSettings.Match.Mode))
                for (int i = 0; i < LooseSpots; i++) arms.Add(new LootNet { Kind = LootKind.Magazine, Loose = true, Taken = true, At = City.Center + Vector3.down * 50f });
            foreach (var a in arms) { _items.Add(a); _backAt.Add(0f); }
            Placed = true;
            Debug.Log($"[VRFPS] objets : {_firstLoose} posés, dont {CountWeapons(arms)} armes");
        }

        // ---------- Survie : l'armurerie du centre ----------

        bool NearArmory(Vector3 p) => _middle.HasValue && (_middle.Value - p).sqrMagnitude < (LootRules.ArmoryRadius + 3f) * (LootRules.ArmoryRadius + 3f);

        /// <summary>Un cercle de caisses à ciel ouvert, le plus près possible du centre ; s'il manque de place partout, là où il en tient le plus.</summary>
        IEnumerable<bool> FindArmory(CityPlan plan, List<Vector3> best)
        {
            int want = LootRules.Armory.Length;
            var ring = new List<Vector3>();
            for (int i = 0; i < 260 && best.Count < want; i++)
            {
                if (i % 4 == 3) yield return true;
                var off = Random.insideUnitCircle * (6f + i * 0.35f);
                if (!plan.Edge.Contains(off, 12f) || plan.Terrain.Normal(off.x, off.y, 4f).y < 0.985f) continue;
                var middle = City.Center + new Vector3(off.x, plan.Terrain.Height(off), off.y);
                if (!Reachable(middle, 0.6f, out middle) || Physics.Raycast(middle + Vector3.up * 0.5f, Vector3.up, 60f)) continue;
                ring.Clear();
                for (int k = 0; k < want; k++)
                {
                    float a = 360f * k / want;
                    var p = middle + Quaternion.Euler(0f, a, 0f) * Vector3.forward * LootRules.ArmoryRadius;
                    p.y = City.Center.y + plan.Terrain.Height(p.x - City.Center.x, p.z - City.Center.z);
                    if (NavMesh.SamplePosition(p, out var hit, 0.4f, NavMesh.AllAreas) && !NavMesh.Raycast(middle, hit.position, out _, NavMesh.AllAreas) && Room(hit.position, Quaternion.Euler(0f, a + 180f, 0f), CrateKit.Wide(LootRules.Armory[ring.Count].Kind))) ring.Add(hit.position);
                }
                if (ring.Count <= best.Count) continue;
                best.Clear();
                best.AddRange(ring);
                _middle = middle;
            }
        }

        /// <summary>Survie : où ce joueur commence, au milieu des armes et tourné vers elles ; null : pas d'armurerie ouverte.</summary>
        public Pose? ArmoryPlace(int seat)
        {
            if (_armoryEnd <= _armory || !_middle.HasValue) return null;
            var turn = Quaternion.Euler(0f, seat * 137.5f, 0f); // chacun son angle, quel que soit leur nombre
            var p = _middle.Value + turn * Vector3.forward * (seat == 0 ? 0f : LootRules.ArmoryStand);
            if (NavMesh.SamplePosition(p, out var hit, 0.8f, NavMesh.AllAreas)) p = hit.position;
            return new Pose(p, turn);
        }

        /// <summary>Les armes du centre et leurs caisses s'en vont quand une vague commence, et reviennent entre deux vagues.</summary>
        void Armory()
        {
            if (_armoryEnd <= _armory || Time.time < _nextArmory) return;
            _nextArmory = Time.time + 0.25f;
            bool open = MatchDirector.ArmsOut || !MatchDirector.Active;
            if (open == _open && !open) return;
            _open = open;
            for (int i = _armory; i < _armoryEnd; i++)
            {
                var n = _items[i];
                if (n.Gone == !open || (open && Occupied(n.At))) continue; // jamais une caisse sous les pieds de quelqu'un
                n.Taken = n.Gone = !open;
                _items[i] = n;
            }
        }

        static bool Occupied(Vector3 p)
        {
            foreach (var c in Ballistics.Combatants) if (c.Alive && (new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z) - p).sqrMagnitude < 0.36f) return true;
            return false;
        }

        // ---------- Dans les voitures ----------

        /// <summary>Quelques banquettes portent une arme : on la voit par la vitre.</summary>
        static void InCars(CityPlan plan, List<LootNet> into)
        {
            var cars = new List<int>();
            for (int i = 0; i < plan.Props.Count && i < 250; i++)
                if (CarShape.Seat(plan.Props[i]).HasValue) cars.Add(i);
            var rng = new CityRandom(Random.Range(1, int.MaxValue));
            rng.Shuffle(cars);
            int count = Mathf.Min(LootRules.CarsMax, Mathf.CeilToInt(cars.Count * LootRules.CarShare));
            var arms = LootRules.WeaponDeck(count, rng);
            for (int k = 0; k < count; k++)
            {
                var p = plan.Props[cars[k]];
                var seat = CarShape.Seat(p).Value;
                seat.z *= rng.Pick(-1f, 1f); // plus près d'une portière que de l'autre
                into.Add(new LootNet { Kind = arms[k].Kind, What = arms[k].What, Car = (byte)(cars[k] + 1), Yaw = p.Ground.Yaw + 90f,
                    At = City.Center + new Vector3(p.Ground.Center.x, p.Y, p.Ground.Center.y) + CarShape.Turn(p) * seat });
            }
        }

        // ---------- Sur les meubles ----------

        /// <summary>Boîtes de cartouches, chargeurs entamés ou vides, laissés sur les tables, les lits, les bureaux : un seul par meuble.</summary>
        static void OnFurniture(int floors, List<LootNet> into)
        {
            var tops = new List<(Vector3 at, float yaw)>();
            var all = City.Current.Rooms;
            if (all == null) return;
            foreach (var building in all.Indoors)
                foreach (var f in building)
                    if (Furniture.Top(f.Kind) is Vector3 top) tops.Add((City.Center + f.At + Quaternion.Euler(0f, f.Yaw, 0f) * top, f.Yaw));
            var rng = new CityRandom(Random.Range(1, int.MaxValue));
            rng.Shuffle(tops);
            var what = LootRules.BoxDeck(LootRules.Boxes(floors), rng);
            what.AddRange(LootRules.LitterDeck(LootRules.Litter(floors), rng));
            for (int i = 0; i < what.Count && i < tops.Count; i++)
                into.Add(new LootNet { Kind = what[i].Kind, What = what[i].What, Set = true, At = tops[i].at, Yaw = tops[i].yaw + rng.Range(-35f, 35f) });
        }

        /// <summary>Remet dedans ce qu'il faut : boîte neuve, chargeur plein sur une caisse, entamé sur un meuble.</summary>
        static LootNet Whole(LootNet n)
        {
            if (n.Kind == LootKind.Rounds) n.Left = (byte)LootRules.BoxRounds((AmmoType)n.What);
            else if (n.Kind == LootKind.Magazine) n.Left = (byte)(n.Set ? LootRules.LeftIn((AmmoType)n.What, new CityRandom(Random.Range(1, int.MaxValue))) : WeaponCatalog.MagazineCapacity((AmmoType)n.What));
            return n;
        }

        static int CountWeapons(List<LootNet> items)
        {
            int n = 0;
            foreach (var i in items) if (i.Kind == LootKind.Weapon) n++;
            return n;
        }

        /// <summary>Distribue quoi mettre à chaque place : une place d'arme reste une place d'arme.</summary>
        void Deal(List<LootNet> list)
        {
            var rng = new CityRandom(Random.Range(1, int.MaxValue));
            int weapons = CountWeapons(list.GetRange(0, _free));
            List<LootItem> arms = LootRules.WeaponDeck(weapons, rng), others = LootRules.OtherDeck(_free - weapons, rng);
            int a = 0, o = 0;
            for (int i = 0; i < _free; i++)
            {
                var n = list[i];
                var item = n.Kind == LootKind.Weapon ? arms[a++] : others[o++];
                (n.Kind, n.What, n.Taken) = (item.Kind, item.What, false);
                list[i] = n;
            }
        }

        static bool Crowded(List<(Vector3 at, float yaw, bool weapon)> spots, Vector3 p, float apart)
        {
            foreach (var s in spots) if ((s.at - p).sqrMagnitude < apart * apart) return true;
            return false;
        }

        /// <summary>Un point où l'on marche, et où l'on peut venir à pied depuis un abri.</summary>
        static bool Reachable(Vector3 p, float near, out Vector3 at)
        {
            at = p;
            if (!NavMesh.SamplePosition(p, out var hit, near, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - p.y) > 0.5f) return false;
            at = hit.position;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(City.Current.Spawn(0).position, at, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>
        /// Le terrain de marche est approché : la caisse se pose sur le vrai sol, au plus bas de ses coins quand il penche (12 cm au plus).
        /// </summary>
        static Vector3 Floor(Vector3 p)
        {
            float? Under(float x, float z) => Physics.Raycast(new Vector3(p.x + x, p.y + 0.4f, p.z + z), Vector3.down, out var hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : (float?)null;
            if (!(Under(0f, 0f) is float middle)) return p;
            float low = middle;
            foreach (float x in new[] { -0.25f, 0.25f }) foreach (float z in new[] { -0.25f, 0.25f }) if (Under(x, z) is float y) low = Mathf.Min(low, y);
            p.y = Mathf.Max(low, middle - 0.12f);
            return p;
        }

        /// <summary>La caisse et une main tiennent là sans rien toucher.</summary>
        static bool Room(Vector3 at, Quaternion turn, float wide) =>
            !Physics.CheckBox(at + Vector3.up * 0.75f, new Vector3(wide * 0.5f, 0.6f, 0.23f), turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        /// <summary>Une place dans un bâtiment : sous un plafond, le dos au mur, sans gêner un passage.</summary>
        static bool Inside(CityPlan plan, out Vector3 at, out float yaw)
        {
            at = default;
            yaw = 0f;
            if (plan.Buildings.Count == 0) return false;
            var b = plan.Buildings[Random.Range(0, plan.Buildings.Count)];
            var h = b.Ground.Half;
            var p = City.Center + b.ToCity(new Vector3(Random.Range(-h.x, h.x) * 0.92f, Random.Range(0, b.Storeys) * b.StoreyHeight, Random.Range(-h.y, h.y) * 0.92f));
            if (!NavMesh.SamplePosition(p, out var hit, 0.5f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - p.y) > 0.3f) return false;
            if (!NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) || edge.distance > 2.5f) return false;
            var away = Vector3.ProjectOnPlane(edge.normal, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.5f) return false;
            var side = Vector3.Cross(Vector3.up, away);
            at = edge.position + away * 0.03f;
            // De la place devant et de chaque côté : ni porte, ni palier, ni couloir étroit.
            if (NavMesh.Raycast(at, at + away * 1.4f, out _, NavMesh.AllAreas) || NavMesh.Raycast(at, at + side * 0.7f, out _, NavMesh.AllAreas)
                || NavMesh.Raycast(at, at - side * 0.7f, out _, NavMesh.AllAreas)) return false;
            // Un vrai mur derrière (pas le vide), et un plafond.
            if (!Physics.Raycast(at + Vector3.up * 0.4f, -away, 0.8f) || !Physics.Raycast(at + Vector3.up * 0.8f, Vector3.up, 8f)) return false;
            yaw = Quaternion.LookRotation(away).eulerAngles.y;
            return Room(at, Quaternion.Euler(0f, yaw, 0f), CrateKit.LongWide) && Reachable(at, 0.3f, out at);
        }

        /// <summary>Nouvelle manche : tout est remis, autrement réparti.</summary>
        /// <summary>Hôte : places d'origine de ce qui est tombé d'un meuble.</summary>
        readonly Dictionary<int, Vector3> _onTop = new Dictionary<int, Vector3>();

        /// <summary>Hôte : ce meuble bouge ; ce qui était posé dessus tombe à côté et y reste, à prendre.</summary>
        public static void ServerSpill(Pose furniture, Bounds space)
        {
            var d = Current;
            if (!d || !d.IsSpawned || !d.IsServer) return;
            for (int i = 0; i < d._items.Count; i++)
            {
                var n = d._items[i];
                if (!n.Set || d._onTop.ContainsKey(i) || (n.At - furniture.position).sqrMagnitude > 9f) continue;
                var at = Quaternion.Inverse(furniture.rotation) * (n.At - furniture.position);
                if (Mathf.Abs(at.x - space.center.x) > space.extents.x || Mathf.Abs(at.z - space.center.z) > space.extents.z || at.y < 0.2f || at.y > space.max.y + 0.15f) continue;
                for (int k = 0; k < 16; k++)
                {
                    // Autour du meuble, là où rien n'est au-dessus du sol.
                    float turn = Random.Range(0f, 360f);
                    var way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                    var from = furniture.position + furniture.rotation * new Vector3(space.center.x, 0f, space.center.z) + Vector3.up * (space.max.y + 0.1f);
                    float far = Mathf.Max(space.extents.x, space.extents.z) + Random.Range(0.15f, 0.45f);
                    if (Physics.Raycast(from, way, far + 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(from + way * far, Vector3.down, out var floor, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Mathf.Abs(floor.point.y - furniture.position.y) > 0.12f) continue;
                    d._onTop[i] = n.At;
                    n.At = floor.point;
                    n.Yaw = turn;
                    d._items[i] = n;
                    break;
                }
            }
        }

        public void ServerRenew()
        {
            if (!Placed) return;
            var list = new List<LootNet>();
            foreach (var i in _items) list.Add(i);
            foreach (var top in _onTop)
            {
                var n = list[top.Key];
                n.At = top.Value;
                list[top.Key] = n;
            }
            _onTop.Clear();
            Deal(list);
            for (int i = 0; i < list.Count; i++)
            {
                var n = list[i];
                n.Taken = n.Loose;
                n.Gone = false;
                n = Whole(n);
                if (!_items[i].Equals(n)) _items[i] = n;
                _backAt[i] = 0f;
            }
            _open = _armoryEnd > _armory;
        }

        void BringBack()
        {
            if (Time.frameCount % 30 != 0) return;
            for (int i = _firstLoose; i < _items.Count; i++)
            {
                var n = _items[i];
                if (n.Taken || Time.time < _backAt[i]) continue;
                n.Taken = true;
                _items[i] = n;
            }
            if (SessionBattleRoyale) return;
            for (int i = 0; i < _firstLoose; i++)
            {
                var n = _items[i];
                if (!n.Taken || n.Gone || Time.time < _backAt[i] || (!InArmory(i) && SomeoneNear(n.At))) continue;
                n.Taken = false;
                n = Whole(n);
                _items[i] = n;
            }
        }

        bool InArmory(int i) => i >= _armory && i < _armoryEnd;

        // ---------- Ce que laisse un combattant ----------

        /// <summary>Hôte : il vient de tomber ; ses armes et ses munitions restent au sol autour de lui.</summary>
        public void ServerDrop(ICombatant who, Vector3 feet)
        {
            if (!Placed || _firstLoose >= _items.Count) return;
            var all = new List<LootItem>();
            var rounds = new List<int>();
            if (who is Bot bot)
            {
                all.Add(LootItem.Of(bot.Weapon));
                all.Add(LootItem.Of(WeaponCatalog.Get(bot.Weapon).Ammo));
            }
            else if (who is Component c && c.GetComponent<PlayerMagazines>() is PlayerMagazines mags && mags.Server != null)
            {
                foreach (var w in mags.Server.Chambers) if (!DroppedWeapon.Find(w.Weapon)) all.Add(LootItem.Of(w.Model));
                foreach (AmmoType a in Enum.GetValues(typeof(AmmoType)))
                    if (a != AmmoType.Shell12) for (int i = 0; i < mags.Server.PouchCount(a); i++)
                    {
                        while (rounds.Count < all.Count) rounds.Add(-1);
                        all.Add(LootItem.Of(a));
                        rounds.Add(mags.Server.PouchMags(a)[i].Rounds); // tel qu'il l'avait
                    }
                if (mags.Server.ChestShells >= LootRules.ShellsPerBox / 2) all.Add(LootItem.Of(AmmoType.Shell12));
                if (c.TryGetComponent<PlayerCare>(out var care))
                    for (int k = 0; k < CareRules.Kinds; k++) if (care.Left((CareKind)k) > 0) all.Add(LootItem.Of((CareKind)k));
                if (c.TryGetComponent<PlayerBoards>(out var boards) && boards.Left > 0) all.Add(LootItem.PlankPile);
            }
            float turn = Random.Range(0f, 360f);
            for (int k = 0; k < all.Count; k++)
            {
                var at = feet + Quaternion.Euler(0f, turn + 360f * k / all.Count, 0f) * Vector3.forward * (all.Count > 1 ? 0.65f : 0.3f);
                if (Ballistics.Scenery(feet + Vector3.up * 0.4f, (at - feet).normalized, 0.8f, out _)) at = feet; // pas dans un mur
                if (Ballistics.Scenery(at + Vector3.up * 0.8f, Vector3.down, 6f, out var ground)) at.y = ground.point.y;
                int slot = _firstLoose + _nextLoose++ % (_items.Count - _firstLoose);
                var left = Whole(new LootNet { Kind = all[k].Kind, What = all[k].What, Loose = true, At = at, Yaw = Random.Range(0f, 360f) });
                if (k < rounds.Count && rounds[k] >= 0) left.Left = (byte)rounds[k];
                _items[slot] = left;
                _backAt[slot] = Time.time + LooseSeconds;
            }
        }

        static bool SessionBattleRoyale => Session.SessionSettings.Match.Mode == MatchMode.BattleRoyale;

        static bool SomeoneNear(Vector3 p)
        {
            foreach (var c in Ballistics.Combatants)
                if (!c.IsBot && (c.Eyes.position - p).sqrMagnitude < LootRules.Alone * LootRules.Alone) return true;
            return false;
        }

        // ---------- Prendre ----------

        /// <summary>Points à viser au clavier : les objets proches encore là.</summary>
        public static IEnumerable<(Vector3 at, bool weapon)> Near(Vector3 eye)
        {
            if (!Current || !Current.IsSpawned) yield break;
            for (int i = 0; i < Current._looks.Count && i < Current._items.Count; i++)
                if (Current.CanSee(i) && (Current._looks[i].Bounds.center - eye).sqrMagnitude < 9f)
                    yield return (Current._looks[i].Bounds.center, Current._items[i].Kind == LootKind.Weapon);
        }

        /// <summary>Objets proches encore là, pour le regard : où va la main, la demi-longueur d'une arme (nulle pour le reste), et ce que c'est.</summary>
        public static IEnumerable<(Vector3 at, Vector3 half, LootItem item)> Seen(Vector3 eye)
        {
            if (!Current || !Current.IsSpawned) yield break;
            for (int i = 0; i < Current._looks.Count && i < Current._items.Count; i++)
            {
                if (!Current.CanSee(i)) continue;
                var look = Current._looks[i];
                if ((look.Bounds.center - eye).sqrMagnitude >= 9f) continue;
                var ext = look.Bounds.extents;
                var item = Current._items[i].Item;
                // Couchée dans la longueur de sa caisse (BuildItem).
                yield return (look.Bounds.center, item.Kind == LootKind.Weapon ? look.Item.transform.right * new Vector2(ext.x, ext.z).magnitude : Vector3.zero, item);
            }
        }

        /// <summary>Distance des yeux à une boîte où l'on peut en sortir des cartouches (m).</summary>
        public const float BoxReach = 1.6f;

        /// <summary>Cartouches de la boîte à portée de main de ces yeux, ou null.</summary>
        public static AmmoType? BoxNear(Vector3 eye) => BoxAt(eye, BoxReach) is int i && i >= 0 ? (AmmoType)Current._items[i].What : (AmmoType?)null;

        /// <summary>Boîte la plus proche de ce point, à moins de <paramref name="within"/> ; -1 : aucune.</summary>
        public static int BoxAt(Vector3 point, float within)
        {
            int best = -1;
            if (!Current || !Current.IsSpawned) return best;
            float near = within * within;
            for (int i = 0; i < Current._looks.Count && i < Current._items.Count; i++)
            {
                if (Current._items[i].Kind != LootKind.Rounds || !Current.CanSee(i)) continue;
                float far = (Current._looks[i].Bounds.center - point).sqrMagnitude;
                if (far < near) { near = far; best = i; }
            }
            return best;
        }

        /// <summary>Boîte affichée, et ce qu'il y reste ; null : partie ou vide.</summary>
        public static (Bounds bounds, AmmoType round, int left)? Box(int i) =>
            Current && Current.IsSpawned && i >= 0 && i < Current._items.Count && i < Current._looks.Count && Current._items[i].Kind == LootKind.Rounds && Current.CanSee(i)
                ? (Current._looks[i].Bounds, (AmmoType)Current._items[i].What, Current._items[i].Left) : ((Bounds, AmmoType, int)?)null;

        /// <summary>Hôte : la main de ce joueur sort une cartouche de la boîte.</summary>
        [Rpc(SendTo.Server)]
        void BoxRpc(ushort index, byte hand, RpcParams rpc = default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) || !client.PlayerObject || index >= _items.Count) return;
            var n = _items[index];
            if (n.Kind != LootKind.Rounds || n.Taken || n.Left == 0 || (client.PlayerObject.GetComponent<PlayerAvatar>().Head.position - n.At).sqrMagnitude > ServerReach * ServerReach) return;
            if (!client.PlayerObject.GetComponent<PlayerMagazines>().ServerBoxRound((HandSide)hand, (AmmoType)n.What)) return;
            n.Left--;
            n.Taken = n.Left == 0;
            _items[index] = n;
            if (n.Taken) _backAt[index] = Time.time + LootRules.BackAfter;
        }

        bool CanSee(int i) => !_items[i].Taken && _looks[i].Item && _looks[i].Item.activeInHierarchy;

        /// <summary>Propriétaire : la main se ferme ; prend l'objet qu'elle touche.</summary>
        public static bool TryTake(HandSide hand, Vector3 palm, PlayerLoadout loadout, RailMount rail, PlayerMagazines mags)
        {
            var d = Current;
            if (!d || !d.IsSpawned || !loadout || !loadout.HandFree(hand) || (rail && rail.Busy(hand))) return false;
            int best = -1;
            float near = GrabReach * GrabReach;
            for (int i = 0; i < d._looks.Count && i < d._items.Count; i++)
            {
                if (!d.CanSee(i)) continue;
                float far = d._looks[i].Bounds.SqrDistance(palm);
                if (far <= near) { near = far; best = i; }
            }
            if (best < 0) return false;
            var item = d._items[best].Item;
            if (item.Kind == LootKind.Rounds)
            {
                // Une seule cartouche ; la boîte reste.
                var loose = loadout.GetComponent<LooseRounds>();
                if (!loose || !loose.TakeFromBox(hand, (AmmoType)item.What, palm)) return false;
                d.BoxRpc((ushort)best, (byte)hand);
                return true;
            }
            uint made = 0;
            bool ok, toBag = false;
            // Plastron plein : le reste va dans le sac, tant qu'il y a la place.
            var bag = loadout.GetComponent<Player.PlayerBag>();
            int room = 0;
            switch (item.Kind)
            {
                case LootKind.Weapon:
                    ok = loadout.TakeFromRack((WeaponId)item.What, hand);
                    if (ok) made = loadout.Inventory.InHand(hand)?.Value ?? 0;
                    break;
                case LootKind.Optic:
                    ok = rail;
                    if (ok) rail.BeginCarry(hand, (Optic)item.What);
                    break;
                case LootKind.Shells:
                    if (bag) room = Mathf.Min(LootRules.ShellsPerBox, bag.Contents.FreeCells);
                    toBag = mags && mags.Mirror.ChestShells >= BandolierLayout.Capacity;
                    ok = mags && (!toBag || room > 0);
                    break;
                case LootKind.Grenade:
                    ok = loadout.TryGetComponent<PlayerGrenades>(out var pouch) && pouch.HasRoom((GrenadeKind)item.What);
                    break;
                case LootKind.Planks:
                    ok = loadout.TryGetComponent<PlayerBoards>(out var boards) && boards.HasRoom;
                    break;
                case LootKind.Care:
                    ok = loadout.TryGetComponent<PlayerCare>(out var care) && care.HasRoom((CareKind)item.What);
                    break;
                default:
                    room = bag && bag.RoomFor((AmmoType)item.What) ? 1 : 0;
                    toBag = mags && mags.Mirror.PouchCount((AmmoType)item.What) >= ChestLayout.PouchCapacity;
                    ok = mags && (!toBag || room > 0);
                    break;
            }
            Haptics.Pulse(hand, ok ? 0.35f : 0.1f, ok ? 0.04f : 0.02f);
            if (MatchDirector.Current) MatchDirector.Current.Tell(!ok ? item.Name + " : plus de place" : toBag ? item.Name + " : dans l'inventaire" : item.Name);
            if (!ok) return false;
            d._hidden[best] = Time.time + 1f; // le temps que l'hôte réponde
            d._looks[best].Item.SetActive(false);
            d.TakeRpc((ushort)best, made, (byte)room);
            return true;
        }

        [Rpc(SendTo.Server)]
        void TakeRpc(ushort index, uint made, byte bagRoom, RpcParams rpc = default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) || !client.PlayerObject) return;
            var loadout = client.PlayerObject.GetComponent<PlayerLoadout>();
            var avatar = client.PlayerObject.GetComponent<PlayerAvatar>();
            bool here = index < _items.Count && !_items[index].Taken && (avatar.Head.position - _items[index].At).sqrMagnitude < ServerReach * ServerReach;
            if (!here)
            {
                if (made != 0) loadout.ServerTakeBack(new ItemId(made)); // un autre l'a eue d'abord
                return;
            }
            var n = _items[index];
            var mags = client.PlayerObject.GetComponent<PlayerMagazines>();
            if (n.Kind == LootKind.Rounds) return;
            if (n.Kind == LootKind.Grenade && !client.PlayerObject.GetComponent<PlayerGrenades>().ServerGive((GrenadeKind)n.What)) return;
            if (n.Kind == LootKind.Care && !client.PlayerObject.GetComponent<PlayerCare>().ServerGive((CareKind)n.What)) return;
            if (n.Kind == LootKind.Planks && !client.PlayerObject.GetComponent<PlayerBoards>().ServerGive(BoardRules.Pile)) return;
            if (n.Kind == LootKind.Magazine && !mags.ServerGiveMag((AmmoType)n.What, bagRoom > 0, n.Left)) return;
            if (n.Kind == LootKind.Shells && !mags.ServerGiveShells(LootRules.ShellsPerBox, Mathf.Min(bagRoom, LootRules.ShellsPerBox))) return;
            n.Taken = true;
            _items[index] = n;
            _backAt[index] = Time.time + (InArmory(index) ? LootRules.ArmoryBack : LootRules.BackAfter);
            if (n.Car > 0) CityOpenings.ServerSmashCar(n.Car - 1, avatar.Head.position); // la main passe par la vitre
        }

        // ---------- Bots (hôte) ----------

        public bool Free(int index) => index >= 0 && index < _items.Count && !_items[index].Taken;
        public LootNet this[int index] => _items[index];

        /// <summary>Où se tenir pour prendre cet objet : devant sa caisse.</summary>
        public Vector3 Front(int index) => _items[index].Loose ? _items[index].At : _items[index].At + Quaternion.Euler(0f, _items[index].Yaw, 0f) * Vector3.forward * 0.75f;

        /// <summary>
        /// Arme que ce bot va chercher : la plus proche encore là, mieux qu'un pistolet, qu'aucun autre bot ne vise et qu'il n'a pas
        /// renoncé à atteindre ; -1 s'il n'y en a pas. Un étage compte plus que la même distance à plat.
        /// </summary>
        public int ServerWeaponFor(Bot bot, HashSet<int> given, float within)
        {
            if (!Placed) return -1;
            int best = -1;
            float least = within;
            for (int i = 0; i < _items.Count; i++)
            {
                var n = _items[i];
                if (n.Taken || n.Car > 0 || n.Kind != LootKind.Weapon || n.What == (byte)WeaponId.Pistol || given.Contains(i) || !MatchDirector.InsideCircle(n.At)) continue;
                var gap = n.At - bot.transform.position;
                float far = new Vector2(gap.x, gap.z).magnitude + Mathf.Abs(gap.y) * 3f;
                if (far >= least || Sought(i, bot)) continue;
                least = far;
                best = i;
            }
            return best;
        }

        static bool Sought(int index, Bot but)
        {
            foreach (var c in Ballistics.Combatants) if (c is Bot b && b != but && b.Alive && b.Seeking == index) return true;
            return false;
        }

        /// <summary>Le bot, devant la caisse, prend l'arme : elle n'y est plus pour personne.</summary>
        public bool ServerTakeFor(Bot bot, int index, out WeaponId weapon)
        {
            weapon = default;
            if (!Free(index) || _items[index].Kind != LootKind.Weapon || (bot.transform.position - _items[index].At).sqrMagnitude > ServerReach * ServerReach) return false;
            var n = _items[index];
            weapon = (WeaponId)n.What;
            n.Taken = true;
            _items[index] = n;
            _backAt[index] = Time.time + LootRules.BackAfter;
            return true;
        }

        // ---------- Affichage ----------

        void Prepare()
        {
            _root = new GameObject("Objets").transform;
            _root.SetParent(transform, false);
            Material Paint(Color c, int from)
            {
                var m = new Material(City.Current.Materials[from]);
                m.SetTexture("_BaseMap", null);
                m.SetTexture("_BumpMap", null);
                m.SetColor("_BaseColor", c);
                _owned.Add(m);
                return m;
            }
            _red = Paint(new Color(0.62f, 0.07f, 0.05f), (int)CityMat.MetalWhite);
            foreach (var round in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Shell12, AmmoType.Sniper308 }) _strips[round] = Paint(CrateKit.Tint(round), (int)CityMat.MetalWhite);
            _kit = Resources.Load<CrateKit>(CrateKit.ResourcePath);
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = probe.GetComponent<MeshFilter>().sharedMesh;
            Destroy(probe);
        }

        GameObject Box(string name, Material look, Vector3 center, Vector3 size, Transform parent, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        void Show()
        {
            var local = PlayerAvatar.Local;
            var eye = Camera.main;
            if (!local || !eye || _items.Count == 0) return;
            if (!_root) Prepare();
            var from = eye.transform.position;
            bool settled = _looks.Count == _items.Count;
            for (int i = 0; i < _items.Count; i++)
            {
                if (i == _looks.Count) _looks.Add(new Look());
                var look = _looks[i];
                var n = _items[i];
                float far = (n.At - from).sqrMagnitude;
                if (n.Gone)
                {
                    if (look.Crate) LootSink.Take(look.Crate, settled);
                    look.Crate = look.Item = null;
                    continue;
                }
                bool crate = far < ShowCrate * ShowCrate, item = far < ShowItem * ShowItem && !n.Taken && !(_hidden.TryGetValue(i, out float until) && Time.time < until);
                if (look.Crate && (look.Of.Kind != n.Kind || look.Of.What != n.What || look.At != n.At || (n.Kind == LootKind.Magazine && look.Left != n.Left)))
                {
                    Destroy(look.Crate);
                    look.Crate = look.Item = null;
                }
                if (crate && !look.Crate) Build(look, n);
                if (!look.Crate) continue;
                if (look.Crate.activeSelf != crate) look.Crate.SetActive(crate);
                if (item && !look.Item) BuildItem(look, n, local);
                if (look.Item && look.Item.activeSelf != item) look.Item.SetActive(item);
                if (item && look.Rounds != null)
                    for (int r = 0; r < look.Rounds.Count; r++) if (look.Rounds[r].activeSelf != r < n.Left) look.Rounds[r].SetActive(r < n.Left);
            }
        }

        void Build(Look look, LootNet n)
        {
            look.Of = n.Item;
            look.At = n.At;
            look.Left = n.Left;
            look.Rounds = null;
            look.Crate = new GameObject("Caisse " + n.Item.Name);
            look.Crate.transform.SetParent(_root, false);
            look.Crate.transform.SetPositionAndRotation(n.At, Quaternion.Euler(0f, n.Yaw, 0f));
            if (n.Bare) return;
            var half = Vector3.up * CrateHeight * 0.5f;
            bool wide = CrateKit.IsLong(n.Kind);
            var size = new Vector3(CrateKit.Wide(n.Kind), CrateHeight, CrateKit.Deep);
            void Shape(string name, Mesh mesh, Material look2, Vector3 at, bool shadow)
            {
                var part = new GameObject(name).transform;
                part.SetParent(look.Crate.transform, false);
                part.localPosition = at;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = part.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = look2;
                r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            Shape("Caisse", wide ? _kit.Long : _kit.Short, _kit.Look, Vector3.zero, true);
            float front = CrateKit.Deep * 0.5f, between = wide ? 0.74f : 0.33f;
            int word = CrateKit.WordOf(n.Item), key = word * 2 + (wide ? 1 : 0);
            if (!_words.TryGetValue(key, out var letters)) _owned.Add(_words[key] = letters = CrateKit.Word(word, between));
            Shape("Nom", letters, _kit.Words, new Vector3(0f, wide ? 0.47f : 0.48f, front + 0.002f), false);
            if (CrateKit.RoundOf(n.Item) is AmmoType round && _strips.TryGetValue(round == AmmoType.Smg9 ? AmmoType.Pistol9 : round, out var strip))
                Box("Calibre", strip, new Vector3(0f, 0.63f, front), new Vector3(between, 0.026f, 0.006f), look.Crate.transform, false);
            var solid = look.Crate.AddComponent<BoxCollider>();
            solid.center = half;
            solid.size = size;
            if (!IsServer) return;
            var block = look.Crate.AddComponent<NavMeshObstacle>();
            block.center = half;
            block.size = size;
        }

        void BuildItem(Look look, LootNet n, PlayerAvatar local)
        {
            var root = look.Item = new GameObject(n.Item.Name);
            root.transform.SetParent(look.Crate.transform, false);
            root.transform.localPosition = Vector3.up * (n.Bare ? 0.01f : CrateHeight);
            Transform body = null;
            switch (n.Kind)
            {
                case LootKind.Weapon:
                    var prefab = local.GetComponent<WeaponRig>().Prefabs[n.What];
                    body = WeaponDisplay.BuildCopy(prefab, null, default, root.transform, false).transform;
                    body.localRotation = Quaternion.Euler(0f, 90f, 90f); // couchée, dans la longueur
                    break;
                case LootKind.Optic:
                    var optic = local.GetComponent<OpticMount>().Prefabs[n.What];
                    if (optic) body = WeaponDisplay.BuildOpticCopy(optic, root.transform).transform;
                    if (body) body.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    break;
                case LootKind.Magazine:
                    var mag = local.GetComponent<ChestRig>().MagazinePrefabs[n.What];
                    if (mag)
                    {
                        var shown = Instantiate(mag, root.transform, false);
                        shown.ShowRounds(n.Left);
                        body = shown.transform;
                    }
                    if (body) body.localRotation = Quaternion.Euler(0f, 90f, 90f);
                    break;
                case LootKind.Rounds: body = OpenBox(look, (AmmoType)n.What, root.transform, local.GetComponent<LooseRounds>()); break;
                case LootKind.Care:
                    body = CareModel.Build((CareKind)n.What, root.transform);
                    if (n.What == (byte)CareKind.Plate) body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case LootKind.Planks: body = Pile(root.transform); break;
                case LootKind.Grenade: body = GrenadeModel.Build((GrenadeKind)n.What, root.transform); break;
                default: body = Box("Boîte", _red, Vector3.zero, new Vector3(0.17f, 0.07f, 0.12f), root.transform, false).transform; break;
            }
            if (!body) return;
            foreach (var c in body.GetComponentsInChildren<Collider>(true)) Destroy(c);
            // Posé : son point le plus bas sur la caisse, centré.
            look.Bounds = Measure(body);
            var goal = root.transform.position;
            body.position += new Vector3(goal.x - look.Bounds.center.x, goal.y - look.Bounds.min.y, goal.z - look.Bounds.center.z);
            look.Bounds = Measure(body);
            if (n.Loose) root.AddComponent<LootFall>();
        }

        /// <summary>Trois planches en tas, un peu de travers.</summary>
        static Transform Pile(Transform parent)
        {
            var body = new GameObject("Planches").transform;
            body.SetParent(parent, false);
            var mesh = Barricades.Current.Plank(1.38f, out var paint);
            for (int i = 0; i < BoardRules.Pile; i++)
            {
                var one = new GameObject("Planche").transform;
                one.SetParent(body, false);
                one.SetLocalPositionAndRotation(new Vector3(0.02f * (i - 1), i * 0.031f, 0f), Quaternion.Euler(90f, (i - 1) * 7f, 0f));
                one.localScale = new Vector3(0.6f, 0.75f, 1f);
                one.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                one.gameObject.AddComponent<MeshRenderer>().sharedMaterials = paint;
            }
            return body;
        }

        /// <summary>Petite boîte en carton ouverte, ses cartouches debout en rangs : autant qu'il en reste.</summary>
        Transform OpenBox(Look look, AmmoType round, Transform parent, LooseRounds loose)
        {
            var body = new GameObject("Boîte").transform;
            body.SetParent(parent, false);
            var model = loose && (int)round < loose.Rounds.Length ? loose.Rounds[(int)round] : null;
            int all = LootRules.BoxRounds(round), wide = all > 20 ? 6 : 4, deep = (all + wide - 1) / wide;
            float pitch = round == AmmoType.Pistol9 ? 0.0125f : round == AmmoType.Rifle556 ? 0.0125f : 0.0155f, tall = round == AmmoType.Pistol9 ? 0.026f : 0.045f;
            float x = wide * pitch * 0.5f + 0.003f, z = deep * pitch * 0.5f + 0.003f;
            var card = City.Current.Materials[(int)CityMat.Cardboard];
            Box("Fond", card, new Vector3(0f, 0.001f, 0f), new Vector3(2f * x, 0.002f, 2f * z), body, false);
            foreach (int e in new[] { -1, 1 })
            {
                Box("Côté", card, new Vector3(e * x, tall * 0.5f, 0f), new Vector3(0.002f, tall, 2f * z), body, false);
                Box("Bout", card, new Vector3(0f, tall * 0.5f, e * z), new Vector3(2f * x, tall, 0.002f), body, false);
            }
            var flap = Box("Rabat", card, new Vector3(0f, tall + 0.008f, -z - 0.012f), new Vector3(2f * x, 0.002f, 0.03f), body, false);
            flap.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            look.Rounds = new List<GameObject>();
            for (int i = 0; model && i < all; i++)
            {
                var one = new GameObject("Cartouche");
                one.transform.SetParent(body, false);
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var part = new GameObject(f.name);
                    part.transform.SetParent(one.transform, false);
                    part.transform.localPosition = model.transform.InverseTransformPoint(f.transform.position);
                    part.transform.localRotation = Quaternion.Inverse(model.transform.rotation) * f.transform.rotation;
                    part.transform.localScale = f.transform.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                    var r = part.AddComponent<MeshRenderer>();
                    r.sharedMaterials = f.GetComponent<MeshRenderer>().sharedMaterials;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                // Debout, la balle en l'air, le culot au fond.
                one.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                var size = Measure(one.transform);
                var foot = body.TransformPoint(new Vector3((i % wide - (wide - 1) * 0.5f) * pitch, 0.003f, (i / wide - (deep - 1) * 0.5f) * pitch));
                one.transform.position += new Vector3(foot.x - size.center.x, foot.y - size.min.y, foot.z - size.center.z);
                look.Rounds.Add(one);
            }
            return body;
        }

        static Bounds Measure(Transform body)
        {
            var all = new Bounds(body.position, Vector3.zero);
            bool any = false;
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (any) all.Encapsulate(r.bounds); else all = r.bounds;
                any = true;
            }
            return all;
        }
    }
}
