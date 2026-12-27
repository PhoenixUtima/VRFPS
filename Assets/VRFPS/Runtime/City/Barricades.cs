using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Weapons;
using Random = UnityEngine.Random;

namespace VRFPS.Urban
{
    /// <summary>Planches d'une ouverture, partagées.</summary>
    public struct BoardNet : INetworkSerializeByMemcpy, IEquatable<BoardNet>
    {
        public ushort Index;
        public BoardSet Set;
        public bool Equals(BoardNet o) => Index == o.Index && Set.Equals(o.Set);
    }

    /// <summary>Collision d'une planche : dit laquelle.</summary>
    public sealed class BoardCollider : MonoBehaviour { public int Index, Slot; }

    /// <summary>
    /// Planches clouées aux portes et aux fenêtres de la ville. L'hôte tient leur état ; chaque machine les montre. Elles arrêtent les corps ; on
    /// voit et on tire entre elles, et une balle les traverse en les abîmant.
    /// </summary>
    public class Barricades : NetworkBehaviour
    {
        public static Barricades Current { get; private set; }

        readonly NetworkList<BoardNet> _boards = new NetworkList<BoardNet>();

        sealed class Shown
        {
            public BoardSet Set;
            public readonly Transform[] Planks = new Transform[BoardRules.Slots];
            /// <summary>Secousse en cours : 1 au coup, 0 au repos.</summary>
            public readonly float[] Jolt = new float[BoardRules.Slots];
        }

        readonly Dictionary<int, Shown> _shown = new Dictionary<int, Shown>();
        readonly Dictionary<int, Mesh> _planks = new Dictionary<int, Mesh>();
        readonly Dictionary<ulong, float> _struck = new Dictionary<ulong, float>();
        Material[] _paint;
        Transform _root;

        static bool Up => Current && Current._root && CityOpenings.Count > 0;

        void Awake() => Current = this;

        public override void OnNetworkSpawn()
        {
            Current = this;
            _boards.OnListChanged += OnChange;
        }

        public override void OnNetworkDespawn() => _boards.OnListChanged -= OnChange;

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var m in _planks.Values) if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            _planks.Clear();
            base.OnDestroy();
        }

        /// <summary>Nouvelle ville : quelques fenêtres clouées par l'hôte, et ce qui l'était avant l'arrivée de ce joueur.</summary>
        public void Raise(Transform city)
        {
            Current = this;
            _shown.Clear();
            _root = new GameObject("Planches").transform;
            _root.SetParent(city, false);
            if (!IsSpawned) return;
            if (IsServer && _boards.Count > 0) _boards.Clear();
            foreach (var b in _boards) Apply(b, false);
            if (IsServer) Nail();
        }

        /// <summary>Fenêtres déjà barricadées par ceux qui sont partis : une sur dix à peu près, jamais une porte.</summary>
        const float NailedShare = 0.10f;
        const int NailedMost = 36;

        void Nail()
        {
            int put = 0, count = CityOpenings.Count, from = count > 0 ? Random.Range(0, count) : 0;
            for (int k = 0; k < count && put < NailedMost; k++)
            {
                int i = (from + k) % count;
                var p = CityOpenings.Get(i);
                if (p.Kind != OpeningKind.Window || p.Bare || !BoardRules.Takes(p) || Random.value > NailedShare) continue;
                int skip = Random.value < 0.6f ? -1 : Random.Range(0, BoardRules.Slots); // souvent une planche manque
                var made = new BoardNet { Index = (ushort)i };
                for (int s = 0; s < BoardRules.Slots; s++) if (s != skip) made.Set[s] = (byte)Random.Range(40, BoardRules.Whole + 1);
                _boards.Add(made);
                put++;
            }
        }

        /// <summary>Hôte, nouvelle manche : tout est démonté, d'autres fenêtres sont clouées.</summary>
        public static void ServerRenew()
        {
            if (!Current || !Current.IsSpawned || !Current.IsServer) return;
            if (Current._boards.Count > 0) Current._boards.Clear();
            if (Up) Current.Nail();
        }

        // ---------- Questions ----------

        public static BoardSet At(int index) => Up && Current._shown.TryGetValue(index, out var s) ? s.Set : default;
        public static bool Blocks(int index) => !At(index).Empty;

        /// <summary>Milieu de cette planche (monde).</summary>
        public static Pose Place(int index, int slot, out Vector3 size)
        {
            var at = BoardRules.Slot(CityOpenings.Get(index), slot, out size);
            return new Pose(City.Center + at.position, at.rotation);
        }

        /// <summary>Ouverture à barricader la plus proche de ce regard, à portée ; −1 : aucune.</summary>
        public static int Facing(Vector3 eye, Vector3 forward, float feetY)
        {
            if (!Up) return -1;
            int best = -1;
            float near = float.PositiveInfinity;
            var from = eye - City.Center;
            var way = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if ((p.Foot - from).sqrMagnitude > 16f || !BoardRules.Takes(p)) continue;
                var at = p.Local(from);
                float foot = p.Foot.y + City.Center.y - feetY;
                if (foot < -0.5f || foot > 1.7f || Mathf.Abs(at.x) > p.Width * 0.5f + 0.5f || Mathf.Abs(at.z) > BoardRules.Near || Mathf.Abs(at.z) < 0.2f) continue;
                if (Vector3.Dot(way, p.Out) * -Mathf.Sign(at.z) < 0.7f || Mathf.Abs(at.z) >= near) continue;
                // Un battant fermé entre les deux : l'ouvrir d'abord.
                if (at.z < CityPassages.Plane(p.Kind) && CityOpenings.StateOf(i) == LeafState.Closed && !p.Bare) continue;
                near = Mathf.Abs(at.z);
                best = i;
            }
            return best;
        }

        /// <summary>Place libre près de cette planche tenue ; faux : aucune.</summary>
        public static bool FreeSlot(Vector3 plank, out int index, out int slot)
        {
            index = slot = -1;
            if (!Up) return false;
            float near = BoardRules.SnapReach;
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if ((p.Foot + City.Center - plank).sqrMagnitude > 9f || !BoardRules.Takes(p)) continue;
                var set = At(i);
                for (int s = 0; s < BoardRules.Slots; s++)
                {
                    if (set[s] > 0) continue;
                    float d = Vector3.Distance(Place(i, s, out _).position, plank);
                    if (d < near) { near = d; index = i; slot = s; }
                }
            }
            return index >= 0;
        }

        /// <summary>Planche que touche la tête du marteau ; faux : aucune.</summary>
        public static bool Touched(Vector3 head, float reach, out int index, out int slot)
        {
            index = slot = -1;
            if (!Up) return false;
            foreach (var s in Current._shown)
                for (int k = 0; k < BoardRules.Slots; k++)
                {
                    if (s.Value.Set[k] == 0) continue;
                    var at = Place(s.Key, k, out var size);
                    var local = Quaternion.Inverse(at.rotation) * (head - at.position);
                    var gap = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - size.x * 0.5f), Mathf.Max(0f, Mathf.Abs(local.y) - size.y * 0.5f), Mathf.Max(0f, Mathf.Abs(local.z) - size.z * 0.5f));
                    if (gap.magnitude > reach) continue;
                    index = s.Key;
                    slot = k;
                    return true;
                }
            return false;
        }

        /// <summary>Hôte : ouverture barrée devant quelqu'un qui marche par là ; −1 : le passage est libre.</summary>
        public static int InWay(Vector3 feet, Vector3 way)
        {
            if (!Up) return -1;
            foreach (var s in Current._shown)
                if (BoardRules.Stops(CityOpenings.Get(s.Key), s.Value.Set, feet - City.Center, way)) return s.Key;
            return -1;
        }

        /// <summary>Hôte : ce pas a sauté une ouverture barrée.</summary>
        public static bool Crossed(Vector3 was, Vector3 now, out float stop)
        {
            stop = 0f;
            if (!Up) return false;
            foreach (var s in Current._shown)
                if (BoardRules.Crossed(CityOpenings.Get(s.Key), s.Value.Set, was - City.Center, now - City.Center, out stop)) return true;
            return false;
        }

        // ---------- Joueurs ----------

        /// <summary>Joueur de cette machine : pose une planche ici.</summary>
        public static void Put(int index, int slot) { if (Up) Current.PutRpc((ushort)index, (byte)slot); }
        /// <summary>Joueur de cette machine : un coup de marteau sur celle-ci.</summary>
        public static void Strike(int index, int slot) { if (Up) Current.StrikeRpc((ushort)index, (byte)slot); }

        bool Reaches(ushort index, byte slot, ulong client, out NetworkObject player)
        {
            player = null;
            if (!Up || index >= CityOpenings.Count || slot >= BoardRules.Slots || !NetworkManager.ConnectedClients.TryGetValue(client, out var c) || !(player = c.PlayerObject)) return false;
            if (!BoardRules.Takes(CityOpenings.Get(index)) || player.GetComponent<PlayerHealth>().Out) return false;
            return (player.GetComponent<PlayerAvatar>().Head.position - Place(index, slot, out _).position).sqrMagnitude < BoardRules.ServerReach * BoardRules.ServerReach;
        }

        [Rpc(SendTo.Server)]
        void PutRpc(ushort index, byte slot, RpcParams rpc = default)
        {
            if (!Reaches(index, slot, rpc.Receive.SenderClientId, out var player) || At(index)[slot] > 0 || !player.GetComponent<PlayerBoards>().ServerSpend()) return;
            Set(index, slot, BoardRules.Fresh);
        }

        [Rpc(SendTo.Server)]
        void StrikeRpc(ushort index, byte slot, RpcParams rpc = default)
        {
            ulong who = rpc.Receive.SenderClientId;
            if (!Reaches(index, slot, who, out _) || At(index)[slot] == 0) return;
            if (_struck.TryGetValue(who, out float last) && Time.time < last + BoardRules.StrikeEvery * 0.7f) return;
            _struck[who] = Time.time;
            KnockRpc(index, slot);
            Set(index, slot, BoardRules.Struck(At(index)[slot]));
            Bot.Noise(null, Place(index, slot, out _).position, 18f); // un marteau s'entend
        }

        /// <summary>Le coup s'entend et se voit partout, même sur une planche déjà entière.</summary>
        [Rpc(SendTo.ClientsAndHost)]
        void KnockRpc(ushort index, byte slot)
        {
            if (!_shown.TryGetValue(index, out var s)) return;
            s.Jolt[slot] = 0.5f;
            Sfx.PlayPropagated(SoundId.ImpactDirt, Place(index, slot, out _).position, 0.9f);
        }

        // ---------- Hôte ----------

        void Set(int index, int slot, byte health)
        {
            for (int k = 0; k < _boards.Count; k++)
            {
                if (_boards[k].Index != index) continue;
                var b = _boards[k];
                if (b.Set[slot] == health) return;
                b.Set[slot] = health;
                _boards[k] = b;
                return;
            }
            if (health == 0) return;
            var made = new BoardNet { Index = (ushort)index };
            made.Set[slot] = health;
            _boards.Add(made);
        }

        /// <summary>Planche que cette collision représente ; faux : autre chose.</summary>
        public static bool Of(Collider c, out int board)
        {
            board = -1;
            if (!Up || !c || !c.TryGetComponent<BoardCollider>(out var b)) return false;
            board = b.Index * BoardRules.Slots + b.Slot;
            return true;
        }

        /// <summary>Hôte : une balle ou un éclat dans cette planche (<see cref="Of"/>).</summary>
        public static void ServerPierce(int board, float damage) => ServerHurt(board / BoardRules.Slots, board % BoardRules.Slots, damage * BoardRules.BulletShare);

        static void ServerHurt(int index, int slot, float damage)
        {
            byte had = At(index)[slot];
            if (had > 0) Current.Set(index, slot, BoardRules.Hurt(had, damage));
        }

        /// <summary>Hôte : un coup de pied dans la planche la plus basse encore là.</summary>
        public static void ServerKick(int index, float damage)
        {
            var set = At(index);
            for (int s = 0; s < BoardRules.Slots; s++) if (set[s] > 0) { ServerHurt(index, s, damage); return; }
        }

        /// <summary>Hôte : une explosion arrache les planches proches.</summary>
        public static void ServerBlast(Vector3 at, float reach)
        {
            if (!Up || !Current.IsServer) return;
            for (int k = Current._boards.Count - 1; k >= 0; k--)
            {
                int index = Current._boards[k].Index;
                for (int s = 0; s < BoardRules.Slots; s++)
                {
                    float far = Vector3.Distance(Place(index, s, out _).position, at);
                    if (far < reach) ServerHurt(index, s, 160f * (1f - far / reach));
                }
            }
        }

        // ---------- Montrer ----------

        void OnChange(NetworkListEvent<BoardNet> e)
        {
            if (!_root) return;
            if (e.Type == NetworkListEvent<BoardNet>.EventType.Clear)
            {
                foreach (var s in _shown.Values) foreach (var t in s.Planks) if (t) Destroy(t.gameObject);
                _shown.Clear();
            }
            else if (e.Type == NetworkListEvent<BoardNet>.EventType.Add || e.Type == NetworkListEvent<BoardNet>.EventType.Value) Apply(e.Value, true);
        }

        void Apply(in BoardNet net, bool live)
        {
            if (!Up || net.Index >= CityOpenings.Count) return;
            if (!_shown.TryGetValue(net.Index, out var s)) _shown[net.Index] = s = new Shown();
            for (int k = 0; k < BoardRules.Slots; k++)
            {
                byte was = s.Set[k], now = net.Set[k];
                if (was == now) continue;
                var at = Place(net.Index, k, out var size);
                if (now == 0)
                {
                    if (s.Planks[k]) Destroy(s.Planks[k].gameObject);
                    s.Planks[k] = null;
                    if (!live) continue;
                    Sfx.PlayPropagated(SoundId.WoodBreak, at.position);
                    if (FxManager.Instance) FxManager.Instance.Shatter(at.position, at.rotation, new Vector2(size.x, size.y), false);
                    continue;
                }
                if (!s.Planks[k]) s.Planks[k] = Build(net.Index, k, at, size);
                if (!live) continue;
                if (was == 0) Sfx.PlayPropagated(SoundId.DoorClose, at.position, 0.4f);
                else if (now < was) { s.Jolt[k] = 1f; Sfx.PlayPropagated(SoundId.WoodBreak, at.position, 0.35f); }
            }
            s.Set = net.Set;
        }

        Transform Build(int index, int slot, Pose at, Vector3 size)
        {
            var go = new GameObject("Planche");
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(at.position, at.rotation);
            go.AddComponent<BoxCollider>().size = size;
            var c = go.AddComponent<BoardCollider>();
            (c.Index, c.Slot) = (index, slot);
            var look = Plank(size.x, out var paint);
            var shown = new GameObject("Bois");
            shown.transform.SetParent(go.transform, false);
            // Un bois un peu différent d'une planche à l'autre.
            shown.transform.localRotation = Quaternion.Euler(0f, (index + slot) % 2 * 180f, 0f);
            shown.AddComponent<MeshFilter>().sharedMesh = look;
            shown.AddComponent<MeshRenderer>().sharedMaterials = paint;
            return go.transform;
        }

        /// <summary>Planche clouée aux deux bouts, à cette longueur ; ses matières sont celles de la ville.</summary>
        public Mesh Plank(float width, out Material[] paint)
        {
            int key = Mathf.RoundToInt(width * 50f);
            var mats = new List<CityMat>();
            if (!_planks.TryGetValue(key, out var mesh) && HeldModels.Find("Planche", out var board, out var wood))
            {
                // Planche de 1 m : on l'allonge entre les clous, qui gardent leur forme.
                _planks[key] = mesh = Instantiate(board);
                var at = mesh.vertices;
                float more = (key / 50f - 1f) * 0.5f;
                for (int i = 0; i < at.Length; i++) at[i].x += Mathf.Clamp(at[i].x / 0.42f, -1f, 1f) * more;
                mesh.vertices = at;
                mesh.RecalculateBounds();
                _paint = wood;
            }
            if (!mesh)
            {
                var all = new List<CityPiece> { new CityPiece(CityMat.Wood, Vector3.zero, new Vector3(key / 50f, 0.17f, 0.028f), solid: false) };
                foreach (int x in new[] { -1, 1 })
                    foreach (int y in new[] { -1, 1 })
                        foreach (int z in new[] { -1, 1 })
                            all.Add(new CityPiece(CityMat.Zinc, new Vector3(x * (key / 100f - 0.06f), y * 0.045f, z * 0.0155f), new Vector3(0.011f, 0.011f, 0.004f), solid: false));
                _planks[key] = mesh = CityMesher.Bake("Planche", all, mats);
                if (_paint == null) _paint = mats.ConvertAll(m => GetComponent<City>().Materials[(int)m]).ToArray();
            }
            paint = _paint;
            return mesh;
        }

        void Update()
        {
            foreach (var s in _shown.Values)
                for (int k = 0; k < BoardRules.Slots; k++)
                {
                    if (s.Jolt[k] <= 0f) continue;
                    s.Jolt[k] = Mathf.MoveTowards(s.Jolt[k], 0f, Time.deltaTime * 4f);
                    if (!s.Planks[k]) continue;
                    var look = s.Planks[k].GetChild(0);
                    var p = look.localPosition;
                    p.z = Mathf.Sin(s.Jolt[k] * 25f) * 0.02f * s.Jolt[k];
                    look.localPosition = p;
                }
        }
    }
}
