using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.UI;
using VRFPS.Weapons;
using Random = UnityEngine.Random;

namespace VRFPS.Urban
{
    /// <summary>Un meuble qui n'est plus à sa place.</summary>
    public struct MovedNet : INetworkSerializeByMemcpy, IEquatable<MovedNet>
    {
        public Vector3 At;
        public float Yaw;
        public ushort Index;
        public FurnitureTip Tip;
        /// <summary>Part de la chute faite, sur 200 : 200, à plat ; moins, penché contre ce qui l'a arrêté.</summary>
        public byte Rest;
        /// <summary>Ce qui était posé dessus a été soufflé.</summary>
        public bool Shed;
        public bool Equals(MovedNet o) => Index == o.Index && Tip == o.Tip && Rest == o.Rest && Shed == o.Shed && At == o.At && Yaw == o.Yaw;
    }

    /// <summary>
    /// Meubles poussés et renversés. Celui qui pousse déplace le meuble chez lui, contre les murs et les autres meubles de sa machine ; l'hôte
    /// partage. Au casque comme à l'écran ce sont des mains qui le tiennent : il les suit, à l'allure de son poids. Ne voyage que ce qui a bougé.
    /// </summary>
    public class FurnitureMover : NetworkBehaviour
    {
        const float PalmReach = 0.09f, Slack = 0.65f, ServerReach = 4.5f, SendEvery = 0.08f, FallSeconds = 0.45f, ShakeAfter = 0.12f;
        /// <summary>Vitesse de la main (m/s) au-delà de laquelle, tenu par le haut, le meuble bascule.</summary>
        const float FlickSpeed = 1.6f;
        const int MostThings = 80, MostThingsOnPhone = 20, MostOfOne = 26, MostOfOneOnPhone = 10;
        const float ThingsLast = 20f;

        public static FurnitureMover Current { get; private set; }

        readonly NetworkList<MovedNet> _moved = new NetworkList<MovedNet>();

        sealed class Piece
        {
            public int Index;
            public Furnished Of;
            public Transform Body, Model;
            public readonly List<Collider> Boxes = new List<Collider>();
            public NavMeshObstacle Block;
            public GameObject Full, Bare;
            public List<List<CityPiece>> Things;
            public FurnitureModels.Entry Made;
            public Pose Goal;
            public FurnitureTip Tip, Was;
            /// <summary>Bascule en cours : 0 à 1 ; 1 : finie.</summary>
            public float Fall = 1f;
            /// <summary>Part de la chute où il s'arrête (1 : à plat), et d'où il part.</summary>
            public float Rest = 1f, From;
            public bool Shed;
            public bool Leaning => Tip != FurnitureTip.Up && Rest < 1f;
            public float CheckAt;
            public AudioSource Scrape;
            public float Speed, HeardAt;
            public bool Mine;
        }

        readonly Dictionary<int, Piece> _pieces = new Dictionary<int, Piece>();
        CityFurnishing _all;

        static bool Up => Current && Current.IsSpawned && Current._all;

        void Awake() => Current = this;

        public override void OnNetworkSpawn()
        {
            Current = this;
            _moved.OnListChanged += OnChange;
        }

        public override void OnNetworkDespawn() => _moved.OnListChanged -= OnChange;

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            base.OnDestroy();
        }

        /// <summary>Nouvelle ville : tout est à sa place, sauf ce qui a déjà bougé avant l'arrivée de ce joueur.</summary>
        public void Raise(CityFurnishing all)
        {
            _hold[0] = _hold[1] = null;
            _pieces.Clear();
            _things.Clear();
            _spilled.Clear();
            _owner.Clear();
            _all = all;
            if (!IsSpawned) return;
            if (IsServer && _moved.Count > 0) _moved.Clear();
            foreach (var m in _moved) Apply(m, false);
        }

        /// <summary>Hôte, nouvelle manche : chaque meuble revient à sa place.</summary>
        public static void ServerRenew()
        {
            if (!Up || !Current.IsServer) return;
            Current._spilled.Clear();
            if (Current._moved.Count > 0) Current._moved.Clear();
        }

        /// <summary>Où est ce meuble maintenant (essais).</summary>
        public static (Pose at, FurnitureTip tip) Where(int index) =>
            Current._pieces.TryGetValue(index, out var p) ? (p.Goal, p.Tip) : (Current._all.Home(index), Current._all.Get(index).Tip);

        /// <summary>Part de sa chute : 1, à plat ; moins, il est resté penché.</summary>
        public static float RestOf(int index) => Current._pieces.TryGetValue(index, out var p) ? p.Rest : 1f;

        // ---------- État partagé ----------

        void OnChange(NetworkListEvent<MovedNet> e)
        {
            if (!_all) return;
            if (e.Type == NetworkListEvent<MovedNet>.EventType.Clear) { foreach (var p in _pieces.Values) PutBack(p); _pieces.Clear(); _hold[0] = _hold[1] = null; }
            else if (e.Type == NetworkListEvent<MovedNet>.EventType.Add || e.Type == NetworkListEvent<MovedNet>.EventType.Value) Apply(e.Value, true);
        }

        void PutBack(Piece p)
        {
            foreach (var c in p.Boxes) _all.Forget(c);
            if (p.Body) Destroy(p.Body.gameObject);
            _all.Lift(p.Index, false);
        }

        void Apply(in MovedNet m, bool live)
        {
            if (m.Index >= _all.Inside) return;
            var p = Take(m.Index);
            if (p.Mine) return; // je le tiens : c'est moi qui sais où il est
            Place(p, new Pose(m.At, Quaternion.Euler(0f, m.Yaw, 0f)), m.Tip, m.Rest / 200f, m.Shed, live);
            if (!live) p.Body.SetPositionAndRotation(p.Goal.position, p.Goal.rotation);
        }

        /// <summary>Ce meuble devient un objet à part, là où il est.</summary>
        Piece Take(int index)
        {
            if (_pieces.TryGetValue(index, out var p)) return p;
            var of = _all.Get(index);
            p = new Piece { Index = index, Of = of, Goal = _all.Home(index), Things = new List<List<CityPiece>>() };
            _all.Lift(index, true);
            p.Body = new GameObject("Meuble déplacé " + of.Kind).transform;
            p.Body.SetParent(_all.transform, false);
            p.Body.SetPositionAndRotation(p.Goal.position, p.Goal.rotation);
            p.Body.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            p.Model = new GameObject("Modèle").transform;
            p.Model.SetParent(p.Body, false);
            if (_all.ModelOf(of.Kind, of.Look, out var made))
            {
                p.Made = made;
                bool laden = made.Things != null && made.Things.Length > 0;
                p.Bare = CityMesher.Show("Nu", p.Model, laden ? made.Bare : made.Full, made.Look);
                if (laden) { p.Full = CityMesher.Show("Garni", p.Model, made.Full, made.Look); p.Bare.SetActive(false); }
            }
            else p.Bare = _all.Show("Nu", p.Model, FurnitureMoves.Split(of.Kind, of.Look, p.Things));
            if (p.Things.Count > 0)
            {
                p.Full = _all.Show("Garni", p.Model, Furniture.Model(of.Kind, of.Look));
                p.Bare.SetActive(false);
            }
            foreach (var part in Furniture.Solids(of.Kind))
            {
                var box = p.Model.gameObject.AddComponent<BoxCollider>();
                box.center = part.center;
                box.size = part.size;
                p.Boxes.Add(box);
                _all.Claim(box, index);
            }
            if (of.Tip != FurnitureTip.Up)
            {
                p.Tip = p.Was = of.Tip; // déjà par terre
                Lay(p);
            }
            if (IsServer)
            {
                p.Block = p.Body.gameObject.AddComponent<NavMeshObstacle>(); // les bots contournent, là où il est posé
                p.Block.carving = true;
                Shape(p);
            }
            return _pieces[index] = p;
        }

        void Shape(Piece p)
        {
            if (!p.Block) return;
            var space = FurnitureMoves.Space(p.Of.Kind, p.Tip, p.Rest);
            p.Block.center = space.center;
            p.Block.size = space.size;
        }

        void Place(Piece p, Pose at, FurnitureTip tip, float rest, bool shed, bool live)
        {
            p.Goal = at;
            p.Shed |= shed;
            if (tip == FurnitureTip.Up) rest = 1f;
            bool falls = tip != p.Tip || Mathf.Abs(rest - p.Rest) > 0.004f;
            if (falls)
            {
                // Relevé, il repart d'où il était ; penché dont l'appui s'en va, il finit sa chute.
                p.From = tip == FurnitureTip.Up || tip == p.Tip ? p.Rest : 0f;
                p.Was = p.Tip;
                p.Tip = tip;
                p.Rest = rest;
                p.Fall = live ? 0f : 1f;
                Shape(p);
                if (!live) Lay(p);
            }
            bool shaken = p.Shed || tip != FurnitureTip.Up || (!FurnitureMoves.Shelved(p.Of.Kind) && (at.position - _all.Home(p.Index).position).sqrMagnitude > ShakeAfter * ShakeAfter);
            if (!shaken || !p.Full) return;
            Destroy(p.Full);
            p.Full = null;
            p.Bare.SetActive(true);
            if (!live) return;
            Spill(p, p.Things.Count, i => FurnitureMoves.Around(p.Things[i]), (i, go, room) => _all.Show("Objet", go, p.Things[i].ConvertAll(q => new CityPiece(q.Mat, q.Center - room.center, q.Size, q.Euler, solid: false, shape: q.Shape))));
            if (p.Made.Things != null) Spill(p, p.Made.Things.Length, i => p.Made.Things[i].bounds, (i, go, room) => CityMesher.Show("Objet", go, p.Made.Things[i], p.Made.Look).transform.localPosition = -room.center);
        }

        void Lay(Piece p)
        {
            // Il se couche en accélérant ; relevé, il refait le chemin à l'envers.
            float k = p.Fall * p.Fall;
            var at = p.Tip != FurnitureTip.Up ? FurnitureMoves.Lying(p.Of.Kind, p.Tip, Mathf.Lerp(p.From, p.Rest, k)) : FurnitureMoves.Lying(p.Of.Kind, p.Was, p.From * (1f - k));
            p.Model.SetLocalPositionAndRotation(at.position, at.rotation);
        }

        // ---------- Ce qui tombe ----------

        readonly List<(GameObject go, float until)> _things = new List<(GameObject, float)>();

        /// <summary>Dernière explosion montrée ici : ce qui tombe tout près s'envole loin d'elle.</summary>
        static Vector3 s_boom;
        static float s_boomAt = -10f;
        public static void Boom(Vector3 at) => (s_boom, s_boomAt) = (at, Time.time);

        /// <summary>
        /// Tout ce qui était dessus s'en va : une partie tombe pour de vrai, quelques objets d'un rayon y restent coincés, le reste disparaît dessous.
        /// Soufflé de près, une partie part en morceaux.
        /// </summary>
        void Spill(Piece p, int count, System.Func<int, Bounds> room, System.Action<int, Transform, Bounds> show)
        {
            int most = Application.isMobilePlatform ? MostOfOneOnPhone : MostOfOne, step = Mathf.Max(1, Mathf.CeilToInt(count / (float)most)), burst = 0;
            bool blown = Time.time - s_boomAt < 1.5f, shelved = FurnitureMoves.Shelved(p.Of.Kind);
            for (int i = 0; i < count; i++)
            {
                var r = room(i);
                if (shelved && i % 11 == 5)
                {
                    var stays = new GameObject("Resté").transform;
                    stays.SetParent(p.Model, false);
                    stays.localPosition = r.center;
                    show(i, stays, r);
                    continue;
                }
                if (i % step != 0) continue;
                var at = p.Bare.transform.TransformPoint(r.center);
                if (blown && burst < 5 && (at - s_boom).sqrMagnitude < 5f && Random.value < 0.5f)
                {
                    burst++;
                    if (Fx.FxManager.Instance) Fx.FxManager.Instance.Shatter(at, Random.rotationUniform, new Vector2(0.2f, 0.2f), burst % 2 == 0, 0.25f);
                    continue;
                }
                Drop(p, r, go => show(i, go, r), blown);
            }
        }

        /// <summary>Un objet posé dessus tombe : décor, chaque machine a les siens. Il ne gêne ni les corps, ni les balles, ni le regard.</summary>
        void Drop(Piece p, Bounds room, System.Action<Transform> show, bool blown)
        {
            int most = Application.isMobilePlatform ? MostThingsOnPhone : MostThings;
            while (_things.Count >= most) { Destroy(_things[0].go); _things.RemoveAt(0); }
            var go = new GameObject("Tombé") { layer = 2 };
            go.transform.SetParent(_all.transform, false);
            var body = p.Bare.transform;
            go.transform.SetPositionAndRotation(body.TransformPoint(room.center), body.rotation);
            show(go.transform);
            var box = go.AddComponent<BoxCollider>();
            box.size = Vector3.Max(room.size, Vector3.one * 0.02f);
            foreach (var c in p.Boxes) if (p.Tip != FurnitureTip.Up) Physics.IgnoreCollision(box, c);
            if (Walker) Physics.IgnoreCollision(box, Walker);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            var side = p.Tip == FurnitureTip.Up ? Random.insideUnitSphere : p.Goal.rotation * (p.Tip == FurnitureTip.Front ? Vector3.forward : p.Tip == FurnitureTip.Back ? Vector3.back : p.Tip == FurnitureTip.Right ? Vector3.right : Vector3.left);
            side.y = 0f;
            rb.linearVelocity = side.normalized * Random.Range(0.9f, 1.8f) + Vector3.up * Random.Range(0.4f, 1f);
            rb.angularVelocity = Random.insideUnitSphere * 5f;
            var away = go.transform.position - s_boom;
            if (blown && away.sqrMagnitude < 25f)
            {
                rb.linearVelocity = away.normalized * (Random.Range(3.5f, 6.5f) / (0.6f + away.magnitude * 0.5f)) + Vector3.up * Random.Range(0.8f, 2.2f);
                rb.angularVelocity = Random.insideUnitSphere * 14f;
            }
            _things.Add((go, Time.time + ThingsLast + Random.Range(0f, 3f)));
        }

        /// <summary>Objets tombés encore là (essais).</summary>
        public static int Fallen => Current ? Current._things.Count : 0;

        // ---------- Tenir et pousser ----------

        sealed class Hold { public Piece Piece; public Vector3 Point; public Quaternion Hand; public float Yaw; }
        readonly Hold[] _hold = new Hold[2];
        RigLocomotion _legs;
        CharacterController _walker;
        CharacterController Walker => _walker ? _walker : _walker = Legs ? Legs.GetComponent<CharacterController>() : null;
        RigLocomotion Legs => _legs ? _legs : _legs = FindAnyObjectByType<RigLocomotion>();
        float _sentAt;

        public static bool Holds(HandSide hand) => Current && Current._hold[(int)hand] != null;

        static readonly Collider[] s_near = new Collider[32];
        static readonly RaycastHit[] s_seen = new RaycastHit[32];

        /// <summary>Meuble déplaçable au milieu du regard, à portée ; −1 : aucun.</summary>
        public static int Aimed(Vector3 eye, Vector3 direction, float reach, out Vector3 point)
        {
            point = default;
            if (!Up || !Ballistics.Scenery(eye, direction, reach, out var hit) || !Current._all.Find(hit.collider, out var kind, out int index) || index < 0 || !FurnitureMoves.Movable(kind)) return -1;
            point = hit.point;
            return index;
        }

        /// <summary>La main se ferme sur un meuble : il la suivra.</summary>
        public static bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!Up || !PlayerAvatar.Local) return false;
            var c = Current;
            int n = Physics.OverlapSphereNonAlloc(palm, PalmReach, s_near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            float near = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (!c._all.Find(s_near[i], out var kind, out int index) || index < 0 || !FurnitureMoves.Movable(kind)) continue;
                float far = (s_near[i].ClosestPoint(palm) - palm).sqrMagnitude;
                if (far < near) { near = far; best = index; }
            }
            if (best < 0) return false;
            var p = c.Take(best);
            if (p.Fall < 1f) return false;
            c._hold[(int)hand] = new Hold { Piece = p, Point = p.Body.InverseTransformPoint(palm) };
            c.Rebase(p);
            c.Mine(p, true);
            Haptics.Pulse(hand, 0.25f, 0.03f);
            return true;
        }

        public static bool Release(HandSide hand, Vector3 velocity)
        {
            if (!Current || !(Current._hold[(int)hand] is Hold h)) return false;
            Current._hold[(int)hand] = null;
            Current.Rebase(h.Piece);
            if (Current.OtherHand(h.Piece, null) == null) Current.LetGo(h.Piece);
            return true;
        }

        Hold OtherHand(Piece p, Hold than)
        {
            foreach (var h in _hold) if (h != null && h != than && h.Piece == p) return h;
            return null;
        }

        /// <summary>Une main de plus ou de moins : l'orientation repart d'ici.</summary>
        void Rebase(Piece p)
        {
            for (int i = 0; i < 2; i++)
            {
                if (!(_hold[i] is Hold h) || h.Piece != p) continue;
                var hand = PlayerAvatar.Local.Hand((HandSide)i);
                h.Hand = hand.rotation;
                h.Yaw = p.Body.eulerAngles.y;
                h.Point = p.Body.InverseTransformPoint(hand.position);
            }
        }

        void Mine(Piece p, bool mine)
        {
            p.Mine = mine;
            if (Walker) foreach (var c in p.Boxes) Physics.IgnoreCollision(Walker, c, mine);
            if (Legs) Legs.Strain = Vector3.zero;
        }

        void LetGo(Piece p)
        {
            Mine(p, false);
            Send(p);
        }

        void Send(Piece p)
        {
            _sentAt = Time.time;
            if ((p.Goal.position - _all.Home(p.Index).position).sqrMagnitude < 1e-5f && p.Tip == _all.Get(p.Index).Tip && Mathf.Abs(Mathf.DeltaAngle(p.Goal.rotation.eulerAngles.y, _all.Get(p.Index).Yaw)) < 0.1f && !Shared(p.Index)) return;
            MoveRpc(Net(p));
        }

        static MovedNet Net(Piece p) => new MovedNet { Index = (ushort)p.Index, At = p.Goal.position, Yaw = p.Goal.rotation.eulerAngles.y, Tip = p.Tip, Rest = (byte)Mathf.RoundToInt(p.Rest * 200f), Shed = p.Shed };

        bool Shared(int index)
        {
            foreach (var m in _moved) if (m.Index == index) return true;
            return false;
        }

        /// <summary>Hôte : qui pousse ce meuble, et jusqu'à quand il est à lui.</summary>
        readonly HashSet<int> _spilled = new HashSet<int>();
        readonly Dictionary<int, (ulong who, float until)> _owner = new Dictionary<int, (ulong, float)>();

        [Rpc(SendTo.Server)]
        void MoveRpc(MovedNet m, RpcParams rpc = default)
        {
            ulong who = rpc.Receive.SenderClientId;
            if (!_all || m.Index >= _all.Inside || !NetworkManager.ConnectedClients.TryGetValue(who, out var client) || !client.PlayerObject) return;
            var kind = _all.Get(m.Index).Kind;
            if (!FurnitureMoves.Movable(kind) || (m.Tip != FurnitureTip.Up && !FurnitureMoves.Tips(kind))) return;
            if (!(Vector3.Distance(client.PlayerObject.GetComponent<PlayerAvatar>().Head.position, m.At) < ServerReach)) return;
            if (_owner.TryGetValue(m.Index, out var o) && o.who != who && Time.time < o.until) return;
            _owner[m.Index] = (who, Time.time + 0.5f);
            Share(m);
        }

        /// <summary>Hôte : chez tout le monde, où que ce soit.</summary>
        void Share(MovedNet m)
        {
            var kind = _all.Get(m.Index).Kind;
            var home = _all.Home(m.Index);
            if ((m.Tip != FurnitureTip.Up || (m.At - home.position).sqrMagnitude > ShakeAfter * ShakeAfter) && _spilled.Add(m.Index)) LootDirector.ServerSpill(home, FurnitureMoves.Space(kind, Current._all.Get(m.Index).Tip));
            for (int k = 0; k < _moved.Count; k++)
                if (_moved[k].Index == m.Index) { if (!_moved[k].Equals(m)) _moved[k] = m; return; }
            _moved.Add(m);
        }

        readonly List<(Piece, float)> _settled = new List<(Piece, float)>();

        void LateUpdate()
        {
            if (!Up) return;
            float dt = Time.deltaTime;
            for (int i = _things.Count - 1; i >= 0; i--)
                if (Time.time > _things[i].until) { Destroy(_things[i].go); _things.RemoveAt(i); }
            var first = _hold[0] ?? _hold[1];
            if (first != null) Push(first.Piece, dt);
            if (_hold[0] != null && _hold[1] != null && _hold[0].Piece != _hold[1].Piece) Push(_hold[1].Piece, dt);
            foreach (var p in _pieces.Values) Step(p, dt);
            foreach (var (p, rest) in _settled) { Place(p, p.Goal, p.Tip, rest, false, true); Share(Net(p)); }
            _settled.Clear();
        }

        /// <summary>Le meuble suit les mains à l'horizontale, à l'allure de son poids, et s'arrête contre ce qu'il touche.</summary>
        void Push(Piece p, float dt)
        {
            var me = PlayerAvatar.Local;
            if (!me || p.Fall < 1f) return;
            Vector3 gap = Vector3.zero, first = default, palm = default;
            int hands = 0;
            float yaw = p.Goal.rotation.eulerAngles.y;
            for (int i = 0; i < 2; i++)
            {
                if (!(_hold[i] is Hold h) || h.Piece != p) continue;
                var hand = me.Hand((HandSide)i);
                var grip = p.Goal.position + p.Goal.rotation * h.Point;
                gap += hand.position - grip;
                if (hands++ == 0)
                {
                    first = grip;
                    palm = hand.position;
                    yaw = h.Yaw + Twist(hand.rotation * Quaternion.Inverse(h.Hand));
                }
                else
                {
                    Vector3 held = grip - first, wanted = hand.position - palm;
                    held.y = wanted.y = 0f;
                    if (held.magnitude > 0.15f && wanted.magnitude > 0.1f) yaw = p.Goal.rotation.eulerAngles.y + Vector3.SignedAngle(held, wanted, Vector3.up);
                }
            }
            gap /= hands;
            gap.y = 0f;
            float pace = p.Leaning ? 0f : FurnitureMoves.Pace(p.Of.Kind); // calé contre quelque chose : il faut d'abord le relever
            var before = p.Goal;
            // Tourner d'abord, autour de la prise ; puis glisser, le long du mur s'il le faut.
            float turn = Mathf.MoveTowardsAngle(0f, Mathf.DeltaAngle(before.rotation.eulerAngles.y, yaw), pace * 75f * dt);
            var at = p.Goal;
            if (Mathf.Abs(turn) > 0.05f)
            {
                var about = hands == 2 ? first + (palm - first) * 0f : first;
                var spin = Quaternion.Euler(0f, turn, 0f);
                var next = new Pose(about + spin * (at.position - about), spin * at.rotation);
                if (Free(p, next, p.Tip, 1f, false)) at = next;
            }
            var step = Vector3.ClampMagnitude(gap, pace * dt);
            if (step.sqrMagnitude > 1e-8f)
            {
                var right = at.rotation * Vector3.right;
                var along = right * Vector3.Dot(step, right);
                foreach (var s in new[] { step, along, step - along })
                {
                    if (s.sqrMagnitude < 1e-8f) continue;
                    var next = new Pose(at.position + s, at.rotation);
                    if (!Free(p, next, p.Tip, 1f, false)) continue;
                    at = next;
                    gap -= s;
                    break;
                }
            }
            if (Legs) Legs.Strain = gap;
            if (at.position != before.position || at.rotation != before.rotation) Place(p, at, p.Tip, p.Rest, false, true);
            if (Time.time - _sentAt > SendEvery) Send(p);
            for (int i = 0; i < 2; i++)
            {
                if (!(_hold[i] is Hold h) || h.Piece != p) continue;
                if (gap.magnitude > Slack) { Release((HandSide)i, Vector3.zero); Haptics.Pulse((HandSide)i, 0.1f, 0.02f); continue; } // il est coincé, la main s'en va
                Flick(p, h, (HandSide)i);
            }
        }

        /// <summary>Casque : le haut du meuble tiré ou poussé d'un coup sec, il bascule. À l'écran, c'est un appui court.</summary>
        void Flick(Piece p, Hold h, HandSide hand)
        {
            if (HudEye.Centered || h.Point.y < Furniture.Size(p.Of.Kind).y * 0.55f || p.Tip != FurnitureTip.Up) return;
            var speed = PlayerAvatar.Local.GetComponent<HandInteraction>().PalmVelocity(hand) - (Walker ? Walker.velocity : Vector3.zero);
            speed.y = 0f;
            if (speed.magnitude > FlickSpeed && Tip(p.Index, speed)) Haptics.Pulse(hand, 0.6f, 0.06f);
        }

        /// <summary>Rotation autour de la verticale, seule.</summary>
        static float Twist(Quaternion q) => Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg);

        /// <summary>Renverse ce meuble dans ce sens (ou, déjà couché, le relève). Faux : pas la place, ou il ne se couche pas.</summary>
        public static bool Tip(int index, Vector3 toward) => Tip(index, toward, false);

        /// <param name="host">Demandé par l'hôte (explosion) : partagé sans passer par la main d'un joueur.</param>
        static bool Tip(int index, Vector3 toward, bool host)
        {
            if (!Up) return false;
            var c = Current;
            var kind = c._all.Get(index).Kind;
            if (!FurnitureMoves.Tips(kind)) return false;
            var p = c.Take(index);
            if (p.Fall < 1f) return false;
            FurnitureTip? to = null;
            float rest = 1f;
            if (p.Tip != FurnitureTip.Up) { if (c.Free(p, p.Goal, FurnitureTip.Up, 1f, true)) to = FurnitureTip.Up; }
            else
                foreach (var side in FurnitureMoves.Falls(kind, Quaternion.Inverse(p.Goal.rotation) * toward))
                    if ((rest = c.Settle(p, side, 0f)) > 0f) { to = side; break; }
            if (to == null) return false;
            for (int i = 0; i < 2; i++) if (c._hold[i] != null && c._hold[i].Piece == p) c._hold[i] = null;
            c.Mine(p, false);
            c.Place(p, p.Goal, to.Value, rest, false, true);
            if (host) c.Share(Net(p)); else c.Send(p);
            return true;
        }

        /// <summary>Jusqu'où il tombe de ce côté : 1, à plat ; moins, penché contre ce qui l'arrête ; 0, il ne tombe pas (pas la place, ou quelqu'un dessous).</summary>
        float Settle(Piece p, FurnitureTip side, float from)
        {
            if (Free(p, p.Goal, side, 1f, true)) return 1f;
            if (_onSomeone || !FurnitureMoves.Leans(p.Of.Kind)) return 0f;
            float last = 0f;
            for (float part = Mathf.Max(from, FurnitureMoves.LeanStep); part < 1f; part += FurnitureMoves.LeanStep)
            {
                if (!Free(p, p.Goal, side, part, true)) { if (_onSomeone) return 0f; break; }
                last = part;
            }
            return last >= FurnitureMoves.LeanFrom ? last : 0f;
        }

        /// <summary>Hôte : une explosion renverse les meubles debout autour d'elle, sauf derrière un mur.</summary>
        public static void ServerBlast(Vector3 at, float reach)
        {
            if (!Up) return;
            for (int i = 0, tipped = 0, swept = 0; i < Current._all.Inside && tipped < 6; i++)
            {
                var kind = Current._all.Get(i).Kind;
                if (!FurnitureMoves.Tips(kind) || (Current._all.Home(i).position - at).sqrMagnitude > 400f) continue;
                var (pose, tip) = Where(i);
                var way = pose.position + Vector3.up * 0.5f - at;
                if (tip != FurnitureTip.Up || way.magnitude > reach) continue;
                if (Ballistics.Scenery(at, way.normalized, way.magnitude, out var hit) && !(Current._all.Find(hit.collider, out _, out int first) && first == i)) continue;
                if (Tip(i, Vector3.ProjectOnPlane(way, Vector3.up), true)) { tipped++; continue; }
                // Il tient debout, contre son mur : ce qu'il porte est soufflé.
                if (!FurnitureMoves.Laden(kind) || swept++ >= 6) continue;
                var p = Current.Take(i);
                if (p.Shed) continue;
                Current.Place(p, p.Goal, p.Tip, p.Rest, true, true);
                Current.Share(Net(p));
            }
        }

        // ---------- Où il tient ----------

        /// <summary>
        /// Rien dans cette place, et un sol dessous. Ce qu'il touche déjà ne compte pas (dos au mur, meuble voisin). <paramref name="bodies"/> :
        /// moi compris.
        /// </summary>
        bool Free(Piece p, Pose at, FurnitureTip tip, float fall, bool bodies)
        {
            const float thin = 0.03f;
            _onSomeone = false;
            var lie = FurnitureMoves.Lying(p.Of.Kind, tip, fall);
            foreach (var part in Furniture.Solids(p.Of.Kind))
            {
                var turn = at.rotation * lie.rotation;
                var middle = at.position + at.rotation * (lie.position + lie.rotation * part.center) + Vector3.up * thin;
                var half = Vector3.Max(part.extents - Vector3.one * thin, Vector3.one * 0.01f);
                int n = Physics.OverlapBoxNonAlloc(middle, half, s_near, turn, Physics.DefaultRaycastLayers | 1 << 2, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = s_near[i];
                    if (p.Boxes.Contains(c) || c is CharacterController || (c.attachedRigidbody && !c.attachedRigidbody.isKinematic)) continue;
                    if (PlayerAvatar.Local && c.transform.IsChildOf(PlayerAvatar.Local.transform)) continue;
                    if (!Touching(p, c)) return false;
                }
                foreach (var who in Ballistics.Combatants)
                {
                    if (!who.Alive || (!bodies && ReferenceEquals(who, Me))) continue;
                    var feet = new Vector3(who.Eyes.position.x, who.FeetY + 0.1f, who.Eyes.position.z);
                    for (float y = 0f; y < 1.5f; y += 0.35f)
                    {
                        var near = Quaternion.Inverse(turn) * (feet + Vector3.up * y - middle);
                        if (Mathf.Abs(near.x) < half.x + 0.2f && Mathf.Abs(near.y) < half.y + 0.05f && Mathf.Abs(near.z) < half.z + 0.2f) { _onSomeone = true; return false; }
                    }
                }
            }
            // Le sol, au milieu et aux coins : ni dans l'escalier, ni par-dessus un bord.
            var space = FurnitureMoves.Space(p.Of.Kind, tip, fall);
            for (int i = 0; i < 5; i++)
            {
                var side = i == 4 ? Vector3.zero : new Vector3((i & 1) * 2 - 1, 0f, (i & 2) - 1) * 0.8f;
                var foot = at.position + at.rotation * new Vector3(space.center.x + side.x * space.extents.x, 0f, space.center.z + side.z * space.extents.z);
                bool floor = false;
                int n = Physics.RaycastNonAlloc(foot + Vector3.up * 0.3f, Vector3.down, s_seen, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n && !floor; k++) floor = !(s_seen[k].collider is CharacterController) && !p.Boxes.Contains(s_seen[k].collider);
                if (!floor) return false;
            }
            return true;
        }

        /// <summary>Le dernier <see cref="Free"/> a buté sur quelqu'un.</summary>
        bool _onSomeone;

        static ICombatant Me => PlayerAvatar.Local ? PlayerAvatar.Local.GetComponent<PlayerHealth>() : null;

        /// <summary>Déjà en contact là où il est posé maintenant.</summary>
        static bool Touching(Piece p, Collider c)
        {
            foreach (var box in p.Boxes)
                if (Physics.ComputePenetration(box, box.transform.position, box.transform.rotation, c, c.transform.position, c.transform.rotation, out _, out float deep) && deep > 0.031f) return true;
            return false;
        }

        // ---------- Chaque image ----------

        void Step(Piece p, float dt)
        {
            var from = p.Body.position;
            if (p.Mine) p.Body.SetPositionAndRotation(p.Goal.position, p.Goal.rotation);
            else if (from != p.Goal.position || p.Body.rotation != p.Goal.rotation)
            {
                float k = 1f - Mathf.Exp(-14f * dt);
                bool there = (from - p.Goal.position).sqrMagnitude < 1e-6f && Quaternion.Angle(p.Body.rotation, p.Goal.rotation) < 0.1f;
                p.Body.SetPositionAndRotation(there ? p.Goal.position : Vector3.Lerp(from, p.Goal.position, k), there ? p.Goal.rotation : Quaternion.Slerp(p.Body.rotation, p.Goal.rotation, k));
            }
            if (p.Fall < 1f)
            {
                p.Fall = Mathf.Min(1f, p.Fall + dt / FallSeconds);
                Lay(p);
                if (p.Fall >= 1f && p.Tip != FurnitureTip.Up) Thud(p);
            }
            else if (IsServer && p.Leaning && !p.Mine && Time.time > p.CheckAt)
            {
                // Ce qui le retenait a bougé : il finit de tomber.
                p.CheckAt = Time.time + 0.7f;
                float rest = Settle(p, p.Tip, p.Rest);
                if (rest > p.Rest + FurnitureMoves.LeanStep * 1.5f) _settled.Add((p, rest));
            }
            float speed = dt > 0f ? (p.Body.position - from).magnitude / dt : 0f;
            p.Speed = Mathf.Lerp(p.Speed, speed, 1f - Mathf.Exp(-10f * dt));
            Sound(p);
            if (!IsServer || p.Speed < 0.25f || Time.time < p.HeardAt) return;
            p.HeardAt = Time.time + 0.8f;
            Heard(p, 0.2f);
        }

        static void Heard(Piece p, float loud) { foreach (var c in Ballistics.Combatants) if (c is Bot b) b.ServerHears(p.Body.position, loud); }

        void Thud(Piece p)
        {
            bool steel = FurnitureMoves.Steel(p.Of.Kind);
            Sfx.PlayPropagated(steel ? SoundId.TargetFall : SoundId.DoorClose, p.Model.TransformPoint(Vector3.up * 0.5f), Mathf.Lerp(1f, 0.6f, FurnitureMoves.Pace(p.Of.Kind) / 1.9f));
            if (IsServer) Heard(p, 0.35f);
        }

        static AudioClip s_scrape;

        /// <summary>Pieds qui raclent le sol : un bruit sourd fait ici, qui accroche par à-coups.</summary>
        static AudioClip Scrape()
        {
            if (s_scrape) return s_scrape;
            const int rate = 22050, n = rate * 2;
            var data = new float[n];
            var rng = new CityRandom(77);
            float low = 0f, mid = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, noise = rng.Range(-1f, 1f);
                low += (noise - low) * 0.045f;
                mid += (noise - mid) * 0.22f;
                // Périodes entières sur deux secondes : la boucle ne claque pas.
                float grip = 0.62f + 0.26f * Mathf.Sin(2f * Mathf.PI * 6.5f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 17f * t + 1f);
                float edge = Mathf.Clamp01(Mathf.Min(t, 2f - t) * 60f);
                data[i] = (low * 1.9f + (mid - low) * 0.55f) * grip * edge;
            }
            s_scrape = AudioClip.Create("Raclement", n, 1, rate, false);
            s_scrape.SetData(data, 0);
            return s_scrape;
        }

        static void Sound(Piece p)
        {
            float loud = Mathf.Clamp01(p.Speed / 0.8f);
            if (!p.Scrape)
            {
                if (loud < 0.1f) return;
                p.Scrape = p.Body.gameObject.AddComponent<AudioSource>();
                p.Scrape.clip = Scrape();
                p.Scrape.loop = true;
                p.Scrape.spatialBlend = 1f;
                p.Scrape.rolloffMode = AudioRolloffMode.Logarithmic;
                p.Scrape.minDistance = 1.2f;
                p.Scrape.maxDistance = 30f;
                p.Scrape.dopplerLevel = 0f;
                p.Scrape.pitch = Mathf.Lerp(0.75f, 1.35f, FurnitureMoves.Pace(p.Of.Kind) / 1.9f);
            }
            if (loud > 0.05f != p.Scrape.isPlaying) { if (p.Scrape.isPlaying) p.Scrape.Stop(); else p.Scrape.Play(); }
            p.Scrape.volume = loud * 0.75f;
        }
    }
}
