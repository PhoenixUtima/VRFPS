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
        public Vector3 At;
        public float Yaw;
        public LootItem Item => new LootItem(Kind, What);
        public bool Equals(LootNet o) => Kind == o.Kind && What == o.What && Taken == o.Taken && Loose == o.Loose && At == o.At && Yaw == o.Yaw;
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
        static readonly Vector3 CrateSize = new Vector3(0.62f, CrateHeight, 0.42f);

        public static LootDirector Current { get; private set; }

        readonly NetworkList<LootNet> _items = new NetworkList<LootNet>();
        readonly List<float> _backAt = new List<float>();
        /// <summary>Objets d'abri (chargeurs de pistolet) : après les places libres.</summary>
        int _free;
        /// <summary>Places au sol pour ce que laissent les combattants : la plus ancienne ressert.</summary>
        const int LooseSpots = 40;
        const float LooseSeconds = 90f;
        int _firstLoose, _nextLoose;
        bool _placing;

        sealed class Look { public GameObject Crate, Item; public Bounds Bounds; public LootItem Of; public Vector3 At; }
        readonly List<Look> _looks = new List<Look>();
        readonly List<Object> _owned = new List<Object>();
        readonly Dictionary<int, float> _hidden = new Dictionary<int, float>();
        Material _wood, _red, _yellow, _blue;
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
                if (Placed) BringBack();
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
            Placed = _placing = false;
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
                for (int t = 0; t < 40; t++)
                {
                    float x = -half + (i % LootRules.Grid + Random.value) * cell, z = -half + (i / LootRules.Grid + Random.value) * cell;
                    var p = City.Center + new Vector3(x, plan.Terrain.Height(x, z), z);
                    if (!Reachable(p, 1f, out var at) || Crowded(spots, at, 5f) || !Room(at, Quaternion.identity)) continue;
                    spots.Add((at, Random.Range(0f, 360f), false));
                    break;
                }
            }
            if (!IsSpawned) yield break;
            _free = spots.Count;
            var arms = new List<LootNet>();
            foreach (var s in spots) arms.Add(new LootNet { At = s.at, Yaw = s.yaw, Kind = s.weapon ? LootKind.Weapon : LootKind.Magazine });
            Deal(arms);
            if (MatchDirector.Wanted)
                for (int i = 0; i < plan.Spawns.Count; i++)
                {
                    var home = City.Current.Spawn(i);
                    arms.Add(new LootNet { At = home.position + home.rotation * new Vector3(-1.35f, 0f, -1.2f), Yaw = home.rotation.eulerAngles.y + 90f,
                        Kind = LootKind.Magazine, What = (byte)AmmoType.Pistol9 });
                }
            _firstLoose = arms.Count;
            if (MatchDirector.Wanted && MatchModes.DropsAll(Session.SessionSettings.Match.Mode))
                for (int i = 0; i < LooseSpots; i++) arms.Add(new LootNet { Kind = LootKind.Magazine, Loose = true, Taken = true, At = City.Center + Vector3.down * 50f });
            foreach (var a in arms) { _items.Add(a); _backAt.Add(0f); }
            Placed = true;
            Debug.Log($"[VRFPS] objets : {_firstLoose} posés, dont {CountWeapons(arms)} armes");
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

        /// <summary>La caisse et une main tiennent là sans rien toucher.</summary>
        static bool Room(Vector3 at, Quaternion turn) =>
            !Physics.CheckBox(at + Vector3.up * 0.75f, new Vector3(0.3f, 0.6f, 0.22f), turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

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
            return Room(at, Quaternion.Euler(0f, yaw, 0f)) && Reachable(at, 0.3f, out at);
        }

        /// <summary>Nouvelle manche : tout est remis, autrement réparti.</summary>
        public void ServerRenew()
        {
            if (!Placed) return;
            var list = new List<LootNet>();
            foreach (var i in _items) list.Add(i);
            Deal(list);
            for (int i = 0; i < list.Count; i++)
            {
                var n = list[i];
                n.Taken = n.Loose;
                if (!_items[i].Equals(n)) _items[i] = n;
                _backAt[i] = 0f;
            }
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
                if (!n.Taken || Time.time < _backAt[i] || SomeoneNear(n.At)) continue;
                n.Taken = false;
                _items[i] = n;
            }
        }

        // ---------- Ce que laisse un combattant ----------

        /// <summary>Hôte : il vient de tomber ; ses armes et ses munitions restent au sol autour de lui.</summary>
        public void ServerDrop(ICombatant who)
        {
            if (!Placed || _firstLoose >= _items.Count) return;
            var all = new List<LootItem>();
            if (who is Bot bot)
            {
                all.Add(LootItem.Of(bot.Weapon));
                all.Add(LootItem.Of(WeaponCatalog.Get(bot.Weapon).Ammo));
            }
            else if (who is Component c && c.GetComponent<PlayerMagazines>() is PlayerMagazines mags && mags.Server != null)
            {
                foreach (var w in mags.Server.Chambers) if (!DroppedWeapon.Find(w.Weapon)) all.Add(LootItem.Of(w.Model));
                foreach (AmmoType a in Enum.GetValues(typeof(AmmoType)))
                    if (a != AmmoType.Shell12) for (int i = mags.Server.PouchCount(a); i > 0; i--) all.Add(LootItem.Of(a));
                if (mags.Server.ChestShells >= LootRules.ShellsPerBox / 2) all.Add(LootItem.Of(AmmoType.Shell12));
            }
            float turn = Random.Range(0f, 360f);
            var feet = new Vector3(who.Eyes.position.x, who.FeetY, who.Eyes.position.z);
            for (int k = 0; k < all.Count; k++)
            {
                var at = feet + Quaternion.Euler(0f, turn + 360f * k / all.Count, 0f) * Vector3.forward * (all.Count > 1 ? 0.65f : 0.3f);
                if (Ballistics.Scenery(feet + Vector3.up * 0.4f, (at - feet).normalized, 0.8f, out _)) at = feet; // pas dans un mur
                if (Ballistics.Scenery(at + Vector3.up * 0.8f, Vector3.down, 6f, out var ground)) at.y = ground.point.y;
                int slot = _firstLoose + _nextLoose++ % (_items.Count - _firstLoose);
                _items[slot] = new LootNet { Kind = all[k].Kind, What = all[k].What, Loose = true, At = at, Yaw = Random.Range(0f, 360f) };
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
            uint made = 0;
            bool ok;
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
                case LootKind.Shells: ok = mags && mags.Mirror.ChestShells < BandolierLayout.Capacity; break;
                default: ok = mags && mags.Mirror.PouchCount((AmmoType)item.What) < ChestLayout.PouchCapacity; break;
            }
            Haptics.Pulse(hand, ok ? 0.35f : 0.1f, ok ? 0.04f : 0.02f);
            if (MatchDirector.Current) MatchDirector.Current.Tell(ok ? item.Name : item.Name + " : plus de place");
            if (!ok) return false;
            d._hidden[best] = Time.time + 1f; // le temps que l'hôte réponde
            d._looks[best].Item.SetActive(false);
            d.TakeRpc((ushort)best, made);
            return true;
        }

        [Rpc(SendTo.Server)]
        void TakeRpc(ushort index, uint made, RpcParams rpc = default)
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
            if (n.Kind == LootKind.Magazine && !mags.ServerGiveMag((AmmoType)n.What)) return;
            if (n.Kind == LootKind.Shells && !mags.ServerGiveShells(LootRules.ShellsPerBox)) return;
            n.Taken = true;
            _items[index] = n;
            _backAt[index] = Time.time + LootRules.BackAfter;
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
                if (n.Taken || n.Kind != LootKind.Weapon || n.What == (byte)WeaponId.Pistol || given.Contains(i) || !MatchDirector.InsideCircle(n.At)) continue;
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
            _wood = City.Current.Materials[(int)CityMat.Wood];
            _red = Paint(new Color(0.62f, 0.07f, 0.05f), (int)CityMat.MetalWhite);
            _yellow = Paint(new Color(0.78f, 0.55f, 0.05f), (int)CityMat.MetalWhite);
            _blue = Paint(new Color(0.06f, 0.25f, 0.62f), (int)CityMat.MetalWhite);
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
            for (int i = 0; i < _items.Count; i++)
            {
                if (i == _looks.Count) _looks.Add(new Look());
                var look = _looks[i];
                var n = _items[i];
                float far = (n.At - from).sqrMagnitude;
                bool crate = far < ShowCrate * ShowCrate, item = far < ShowItem * ShowItem && !n.Taken && !(_hidden.TryGetValue(i, out float until) && Time.time < until);
                if (look.Crate && (look.Of.Kind != n.Kind || look.Of.What != n.What || look.At != n.At))
                {
                    Destroy(look.Crate);
                    look.Crate = look.Item = null;
                }
                if (crate && !look.Crate) Build(look, n);
                if (!look.Crate) continue;
                if (look.Crate.activeSelf != crate) look.Crate.SetActive(crate);
                if (item && !look.Item) BuildItem(look, n, local);
                if (look.Item && look.Item.activeSelf != item) look.Item.SetActive(item);
            }
        }

        void Build(Look look, LootNet n)
        {
            look.Of = n.Item;
            look.At = n.At;
            look.Crate = new GameObject("Caisse " + n.Item.Name);
            look.Crate.transform.SetParent(_root, false);
            look.Crate.transform.SetPositionAndRotation(n.At, Quaternion.Euler(0f, n.Yaw, 0f));
            if (n.Loose) return;
            var half = Vector3.up * CrateHeight * 0.5f;
            Box("Bois", _wood, half, CrateSize, look.Crate.transform, true);
            var band = n.Kind == LootKind.Weapon ? _red : n.Kind == LootKind.Optic ? _blue : _yellow;
            Box("Bande", band, half + Vector3.up * 0.18f, new Vector3(CrateSize.x + 0.012f, 0.07f, CrateSize.z + 0.012f), look.Crate.transform, false);
            var solid = look.Crate.AddComponent<BoxCollider>();
            solid.center = half;
            solid.size = CrateSize;
            if (!IsServer) return;
            var block = look.Crate.AddComponent<NavMeshObstacle>();
            block.center = half;
            block.size = CrateSize;
        }

        void BuildItem(Look look, LootNet n, PlayerAvatar local)
        {
            var root = look.Item = new GameObject(n.Item.Name);
            root.transform.SetParent(look.Crate.transform, false);
            root.transform.localPosition = Vector3.up * (n.Loose ? 0.01f : CrateHeight);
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
                    if (mag) body = Instantiate(mag, root.transform, false).transform;
                    if (body) body.localRotation = Quaternion.Euler(0f, 90f, 90f);
                    break;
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
