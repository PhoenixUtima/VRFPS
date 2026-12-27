using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;
using Object = UnityEngine.Object;

namespace VRFPS.Urban
{
    /// <summary>Une ouverture qui n'est plus comme au début de la partie.</summary>
    public struct PassageNet : INetworkSerializeByMemcpy, IEquatable<PassageNet>
    {
        public ushort Index;
        public LeafState State;
        /// <summary>Vitres brisées d'une fenêtre.</summary>
        public byte Lost;
        public bool Equals(PassageNet o) => Index == o.Index && State == o.State && Lost == o.Lost;
    }

    /// <summary>Collision d'un battant fermé : dit de quelle ouverture il s'agit.</summary>
    public sealed class PassageCollider : MonoBehaviour { public int Index; }

    /// <summary>Vitre d'une voiture garée. Elle arrête un corps, même brisée : on passe la main, pas plus.</summary>
    public sealed class CarPane : MonoBehaviour
    {
        /// <summary>Numéro du véhicule dans le plan × nombre de vitres + place de celle-ci.</summary>
        public int Index;
        public Renderer Look;
        public Vector2 Size;
    }

    /// <summary>
    /// Portes, fenêtres et portails de la ville : on les ouvre, on les ferme, on les casse. L'hôte décide et ne partage que ce qui a changé ; les
    /// battants sont dessinés par lots. Une vitre fermée arrête un corps, pas le regard ni une balle (couche « Ignore Raycast ») ; une porte cache.
    /// </summary>
    public class CityOpenings : NetworkBehaviour
    {
        const int GlassLayer = 2;
        const float SwingSeconds = 0.4f, Far = 75f, FarOnPhone = 45f, ServerReach = 4.5f, BotReach = 1.5f, PalmReach = 0.16f, PunchSpeed = 2.6f;

        public static CityOpenings Current { get; private set; }

        readonly NetworkList<PassageNet> _changes = new NetworkList<PassageNet>();
        /// <summary>Vitres de voiture brisées.</summary>
        readonly NetworkList<ushort> _carGlass = new NetworkList<ushort>();
        /// <summary>Ampoules cassées des lampadaires ; caméras de surveillance cassées, à partir de <see cref="FirstWatcher"/>.</summary>
        readonly NetworkList<ushort> _bulbs = new NetworkList<ushort>();
        readonly Dictionary<int, CarPane> _panes = new Dictionary<int, CarPane>();

        /// <summary>Un modèle de battant, et toutes ses copies à dessiner.</summary>
        sealed class Look
        {
            /// <summary>Le modèle de près, et le simple : de loin, et pour l'ombre.</summary>
            public Mesh Mesh, Plain;
            public Material[] Mats, PlainMats;
            public bool Shadow;
            /// <summary>Près du joueur ; plus loin ; et ceux qui ont une ombre : une ombre de plus, c'est tout redessiner pour chaque zone d'ombre.</summary>
            public readonly List<Matrix4x4> Near = new List<Matrix4x4>(), Distant = new List<Matrix4x4>(), Shadows = new List<Matrix4x4>();
        }

        /// <summary>Un battant a une ombre jusque-là (m). Plus loin que <see cref="Beside"/>, il n'est dessiné que devant l'œil (cosinus d'un angle plus large que toute vue).</summary>
        const float ShadowReach = 25f, Close = 14f, Beside = 4f, Behind = 0.2f;

        List<CityPassage> _all = new List<CityPassage>();
        LeafState[] _state = Array.Empty<LeafState>();
        byte[] _lost = Array.Empty<byte>();
        /// <summary>Ouverture des battants, de 0 (fermé) à 1.</summary>
        float[] _swing = Array.Empty<float>();
        PassageCollider[] _colliders = Array.Empty<PassageCollider>();
        readonly List<int> _moving = new List<int>(), _doors = new List<int>();
        readonly Dictionary<int, float> _damage = new Dictionary<int, float>();
        readonly Dictionary<(OpeningKind, Shape, CityMat, int, int), Look> _looks = new Dictionary<(OpeningKind, Shape, CityMat, int, int), Look>();
        /// <summary>Ce qui est dessiné : entier ; sans sa vitre ; arraché ; les morceaux au sol. Une fenêtre n'a qu'une poignée, dedans : l'autre battant est « aveugle ».</summary>
        enum Shape : byte { Whole, Bare, Torn, Splinters, Blind, BlindBare }
        Transform _root;
        Matrix4x4[] _batch = new Matrix4x4[256];
        float _nextGather, _nextBots;

        static bool Up => Current && Current._root;
        public static int Count => Up ? Current._all.Count : 0;
        public static CityPassage Get(int i) => Current._all[i];
        public static LeafState StateOf(int i) => Current._state[i];
        /// <summary>Vitres brisées de cette fenêtre.</summary>
        public static byte LostOf(int i) => Current._lost[i];
        static Vector3 World(Vector3 city) => City.Center + city;

        void Awake() => Current = this;

        public override void OnNetworkSpawn()
        {
            Current = this;
            _changes.OnListChanged += OnChange;
            _carGlass.OnListChanged += OnCarGlass;
            _bulbs.OnListChanged += OnBulb;
        }

        public override void OnNetworkDespawn()
        {
            _changes.OnListChanged -= OnChange;
            _carGlass.OnListChanged -= OnCarGlass;
            _bulbs.OnListChanged -= OnBulb;
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var l in _looks.Values)
                foreach (var m in new[] { l.Mesh, l.Plain })
                    if (m) if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            _looks.Clear();
            base.OnDestroy();
        }

        // ---------- Montage ----------

        /// <summary>Pose les battants de cette ville, par tranches ; ils disparaissent avec elle.</summary>
        public IEnumerable<bool> Raise(CityPlan plan, Transform city)
        {
            Current = this;
            if (IsSpawned && IsServer && _changes.Count > 0) _changes.Clear();
            if (IsSpawned && IsServer && _carGlass.Count > 0) _carGlass.Clear();
            if (IsSpawned && IsServer && _bulbs.Count > 0) _bulbs.Clear();
            _repairs.Clear();
            if (IsSpawned) foreach (var i in _bulbs) Broken(i, false);
            _all = CityPassages.Of(plan);
            _state = new LeafState[_all.Count];
            _lost = new byte[_all.Count];
            _swing = new float[_all.Count];
            _colliders = new PassageCollider[_all.Count];
            _moving.Clear();
            _doors.Clear();
            _damage.Clear();
            var root = new GameObject("Portes et fenêtres").transform;
            root.SetParent(city, false);
            for (int i = 0; i < _all.Count; i++)
            {
                var p = _all[i];
                _state[i] = p.Start;
                _lost[i] = p.Lost;
                if (p.Bare) continue;
                if (p.Kind != OpeningKind.Window) _doors.Add(i);
                var go = new GameObject(p.Kind.ToString()) { layer = p.Kind == OpeningKind.Window ? GlassLayer : 0 };
                go.transform.SetParent(root, false);
                go.transform.SetLocalPositionAndRotation(p.At(0f, p.Height * 0.5f, CityPassages.Plane(p.Kind)), p.Turn);
                go.AddComponent<BoxCollider>().size = new Vector3(p.Width, p.Height, 0.06f);
                (_colliders[i] = go.AddComponent<PassageCollider>()).Index = i;
                if (i % 40 == 39) yield return true;
            }
            _root = root;
            if (IsSpawned) foreach (var i in _carGlass) Clear(i, false);
            if (IsSpawned) foreach (var c in _changes) if (c.Index < _state.Length) (_state[c.Index], _lost[c.Index]) = (c.State, c.Lost);
            for (int i = 0; i < _all.Count; i++) Settle(i);
            _nextGather = 0f;
            if (!Application.isPlaying) Freeze();
        }

        /// <summary>L'état est atteint : la collision le suit.</summary>
        void Settle(int i)
        {
            _swing[i] = _state[i] == LeafState.Open ? 1f : 0f;
            if (_colliders[i]) _colliders[i].gameObject.SetActive(_state[i] == LeafState.Closed);
        }

        /// <summary>Éditeur (films, captures) : de vrais objets, dans leur état de départ.</summary>
        void Freeze()
        {
            Gather(Vector3.zero, float.PositiveInfinity);
            foreach (var l in _looks.Values)
                foreach (var at in new[] { l.Near, l.Distant }) foreach (var m in at) CityMesher.Show("Battant", _root, l.Mesh, l.Mats).transform.SetPositionAndRotation(m.GetPosition(), m.rotation); // les captures s'approchent
        }

        // ---------- État partagé ----------

        void OnChange(NetworkListEvent<PassageNet> e)
        {
            if (e.Type == NetworkListEvent<PassageNet>.EventType.Add || e.Type == NetworkListEvent<PassageNet>.EventType.Value) Apply(e.Value.Index, e.Value.State, e.Value.Lost);
        }

        void Apply(int i, LeafState now, byte lost)
        {
            if (!_root || i >= _state.Length) return;
            Shed(i, lost);
            if (_state[i] == now) return;
            var before = _state[i];
            _state[i] = now;
            var p = _all[i];
            var middle = World(p.At(0f, p.Height * 0.5f, CityPassages.Plane(p.Kind)));
            if (now == LeafState.Broken)
            {
                _moving.Remove(i);
                Settle(i);
                Sfx.PlayPropagated(SoundId.WoodBreak, middle);
                if (FxManager.Instance) FxManager.Instance.Shatter(middle, p.Turn, new Vector2(p.Width, p.Height), false);
            }
            else
            {
                if (now == LeafState.Open && _colliders[i]) _colliders[i].gameObject.SetActive(false); // on passe tout de suite
                if (!_moving.Contains(i)) _moving.Add(i);
                Sfx.PlayPropagated(p.Kind == OpeningKind.Gate ? SoundId.TargetFall : now == LeafState.Open ? SoundId.DoorOpen : SoundId.DoorClose, middle, p.Kind == OpeningKind.Window ? 0.6f : 1f);
            }
            if (before != now) _nextGather = 0f;
        }

        /// <summary>Les vitres qui viennent de céder volent en éclats, chacune à sa place.</summary>
        void Shed(int i, byte lost)
        {
            int fallen = lost & ~_lost[i];
            if (_lost[i] != lost) _nextGather = 0f;
            _lost[i] = lost;
            if (fallen == 0) return;
            var p = _all[i];
            float side = fallen == CityPassages.BothPanes ? 0f : fallen == CityPassages.LeftPane ? -0.25f : 0.25f;
            var at = World(p.At(side * p.Width, p.Height * 0.5f, CityPassages.Plane(p.Kind)));
            Sfx.PlayPropagated(SoundId.GlassBreak, at);
            if (FxManager.Instance) FxManager.Instance.Shatter(at, p.Turn, new Vector2(side == 0f ? p.Width : p.Width * 0.5f, p.Height), true);
        }

        /// <summary>Hôte : change cette ouverture chez tout le monde.</summary>
        public static void ServerSet(int i, LeafState now)
        {
            var c = Current;
            if (!Up || !c.IsServer || c._all[i].Bare || c._state[i] == now || c._state[i] == LeafState.Broken) return;
            if (now == LeafState.Broken && !CityPassages.Breaks(c._all[i].Kind)) return;
            c.Share(new PassageNet { Index = (ushort)i, State = now, Lost = now == LeafState.Broken && c._all[i].Kind == OpeningKind.Window ? CityPassages.BothPanes : c._lost[i] });
        }

        void Share(PassageNet net)
        {
            for (int k = 0; k < _changes.Count; k++)
                if (_changes[k].Index == net.Index) { _changes[k] = net; return; }
            _changes.Add(net);
        }

        /// <summary>Hôte : ces vitres d'une fenêtre fermée cèdent ; le châssis reste. Vrai s'il en restait une.</summary>
        static bool ServerBreakPanes(int i, byte panes)
        {
            var c = Current;
            if (!Up || !c.IsServer || c._all[i].Bare || c._all[i].Kind != OpeningKind.Window || c._state[i] != LeafState.Closed || (panes & ~c._lost[i]) == 0) return false;
            c.Share(new PassageNet { Index = (ushort)i, State = c._state[i], Lost = (byte)(c._lost[i] | panes) });
            return true;
        }

        static void ServerSmashPane(int i, Vector3 at)
        {
            if (!ServerBreakPanes(i, CityPassages.PaneAt(Current._all[i].Local(at - City.Center).x))) return;
            foreach (var c in Ballistics.Combatants) if (c is Bot b) b.ServerHears(at, 0.3f);
        }

        /// <summary>Hôte : une explosion toute proche souffle ses vitres, ou sa porte.</summary>
        public static void ServerBlow(int i)
        {
            if (Current._all[i].Kind == OpeningKind.Window) ServerBreakPanes(i, CityPassages.BothPanes);
            else ServerSet(i, LeafState.Broken);
        }

        static void ServerSmash(int i, Vector3 at)
        {
            if (Current._state[i] == LeafState.Broken) return;
            ServerSet(i, LeafState.Broken);
            foreach (var c in Ballistics.Combatants) if (c is Bot b) b.ServerHears(at, 0.3f);
        }

        /// <summary>Nouvelle manche dans la même ville : tout est réparé.</summary>
        public static void ServerRenew()
        {
            var c = Current;
            if (!Up || !c.IsServer) return;
            c._damage.Clear();
            c._repairs.Clear();
            if (c._carGlass.Count > 0) c._carGlass.Clear();
            if (c._bulbs.Count > 0) c._bulbs.Clear();
            for (int k = 0; k < c._changes.Count; k++)
            {
                var n = c._changes[k];
                var p = c._all[n.Index];
                if (n.State == p.Start && n.Lost == p.Lost) continue;
                (n.State, n.Lost) = (p.Start, p.Lost);
                c._changes[k] = n;
            }
        }

        [Rpc(SendTo.Server)]
        void AskRpc(ushort i, LeafState now, RpcParams rpc = default)
        {
            if (!_root || i >= _all.Count || !NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) || !client.PlayerObject) return;
            var head = client.PlayerObject.GetComponent<PlayerAvatar>().Head.position;
            var p = _all[i];
            var middle = World(p.At(0f, p.Height * 0.5f, -0.1f));
            if ((head - middle).sqrMagnitude > ServerReach * ServerReach) return;
            if (now == LeafState.Broken)
            {
                // Quelqu'un passe au travers : tout cède, et la vitre qui restait le coupe un peu.
                if (p.Kind != OpeningKind.Window || _state[i] != LeafState.Closed) return;
                bool cuts = _lost[i] != CityPassages.BothPanes;
                ServerSmash(i, middle);
                if (cuts && client.PlayerObject.TryGetComponent<PlayerHealth>(out var health) && health.Alive) health.ServerHit(VaultRules.Cut, middle);
                return;
            }
            if (Latched(i, head)) return;
            if (now == LeafState.Closed && Occupied(p)) return; // jamais sur quelqu'un
            ServerSet(i, now);
        }

        static bool Occupied(in CityPassage p)
        {
            foreach (var c in Ballistics.Combatants)
            {
                if (!c.Alive) continue;
                var at = p.Local(new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z) - City.Center);
                if (Mathf.Abs(at.x) < p.Width * 0.5f + 0.25f && Mathf.Abs(at.z - CityPassages.Plane(p.Kind)) < 0.4f && at.y < p.Height && at.y > -p.Sill - 0.6f) return true;
            }
            return false;
        }

        /// <summary>Joueur de cette machine : ouvre ou ferme. Faux si elle est cassée.</summary>
        public static bool Toggle(int i)
        {
            if (!Up || Current._all[i].Bare || Current._state[i] == LeafState.Broken) return false;
            Current.AskRpc((ushort)i, Current._state[i] == LeafState.Closed ? LeafState.Open : LeafState.Closed);
            return true;
        }

        /// <summary>Fenêtre fermée : sa poignée est dedans, on ne l'ouvre pas depuis la rue.</summary>
        static bool Latched(int i, Vector3 eye)
        {
            var p = Current._all[i];
            return p.Kind == OpeningKind.Window && Current._state[i] == LeafState.Closed && p.Local(eye - City.Center).z > CityPassages.Plane(p.Kind);
        }

        static void Smash(int i) => Current.AskRpc((ushort)i, LeafState.Broken);

        /// <summary>Casque : le poing brise cette vitre.</summary>
        [Rpc(SendTo.Server)]
        void AskPaneRpc(ushort i, Vector3 at, RpcParams rpc = default)
        {
            if (!_root || i >= _all.Count || !NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) || !client.PlayerObject) return;
            if ((client.PlayerObject.GetComponent<PlayerAvatar>().Head.position - at).sqrMagnitude < ServerReach * ServerReach) ServerSmashPane(i, at);
        }

        // ---------- Balles (hôte) ----------

        /// <summary>Battant de bois fermé que cette collision représente ; −1 : autre chose.</summary>
        public static int WoodAt(Collider c) => Up && c && c.TryGetComponent<PassageCollider>(out var p) && Current._all[p.Index].Kind == OpeningKind.Door ? p.Index : -1;

        /// <summary>Hôte : une balle traverse cette porte ; assez de balles, et elle cède.</summary>
        public static void ServerPierce(int i, float damage, Vector3 at)
        {
            var c = Current;
            c._damage.TryGetValue(i, out float had);
            c._damage[i] = had += damage;
            if (had >= CityPassages.DoorHealth) ServerSmash(i, at);
        }

        static readonly RaycastHit[] s_panes = new RaycastHit[24];

        /// <summary>Hôte : les vitres sur le trajet volent en éclats.</summary>
        public static void ServerShootGlass(Vector3 from, Vector3 direction, float reach)
        {
            if (!Up || !Current.IsServer) return;
            int n = Physics.RaycastNonAlloc(from, direction, s_panes, reach, 1 << GlassLayer, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
            {
                if (s_panes[k].collider.TryGetComponent<PassageCollider>(out var p)) ServerSmashPane(p.Index, s_panes[k].point);
                else if (s_panes[k].collider.TryGetComponent<CarPane>(out var pane)) ServerSmash(pane);
            }
        }

        // ---------- Lampadaires ----------

        const int FirstWatcher = 1000, FirstCabinet = 2000, FirstSpeaker = 3000;
        readonly List<(int what, float until)> _repairs = new List<(int, float)>();

        public static void ServerBreakLamp(int lamp) => ServerBreak(lamp, World(CityLights.Get(lamp).Bulb));
        public static void ServerBreakWatcher(int i) => ServerBreak(FirstWatcher + i, StreetWatch.HeadOf(i));

        public static void ServerBreakSpeaker(int i, Vector3 at) => ServerBreak(FirstSpeaker + i, at);

        /// <summary>Hôte : ces haut-parleurs passent ce message, chez tous.</summary>
        public static void ServerSay(int speaker, int line) { if (Up && Current.IsServer) Current.SayRpc((byte)speaker, (byte)line); }

        [Rpc(SendTo.ClientsAndHost)]
        void SayRpc(byte speaker, byte line) { if (StreetVoice.Current) StreetVoice.Current.Say(speaker, line); }

        /// <summary>Hôte : cette volée d'oiseaux part de ce côté (degrés), ou en revient, chez tous.</summary>
        public static void ServerBirds(int flock, float way, bool steep, bool back) { if (Up && Current.IsServer) Current.BirdsRpc((byte)flock, (short)Mathf.RoundToInt(Mathf.Repeat(way, 360f)), steep, back); }

        [Rpc(SendTo.ClientsAndHost)]
        void BirdsRpc(byte flock, short way, bool steep, bool back) { if (BirdLife.Current) BirdLife.Current.Fly(flock, way, steep, back); }

        /// <summary>Hôte : cette armoire électrique est détruite ; le courant revient plus tard.</summary>
        public static void ServerCutPower(int i)
        {
            if (!Up || !Current.IsServer) return;
            ServerBreak(FirstCabinet + i, CityLights.Cabinet(i));
            Current._repairs.Add((FirstCabinet + i, Time.time + PowerGrid.Out));
        }

        /// <summary>Hôte : tout de suite (essais).</summary>
        public static void ServerRepairNow() { for (int k = 0; k < Current._repairs.Count; k++) Current._repairs[k] = (Current._repairs[k].what, 0f); }

        void Repair()
        {
            for (int k = _repairs.Count - 1; k >= 0; k--)
            {
                if (Time.time < _repairs[k].until) continue;
                _bulbs.Remove((ushort)_repairs[k].what);
                _repairs.RemoveAt(k);
            }
        }

        static void ServerBreak(int what, Vector3 at)
        {
            if (!Up || !Current.IsServer || Current._bulbs.Contains((ushort)what)) return;
            Current._bulbs.Add((ushort)what);
            foreach (var c in Ballistics.Combatants) if (c is Bot b) b.ServerHears(at, 0.3f);
        }

        void OnBulb(NetworkListEvent<ushort> e)
        {
            if (e.Type == NetworkListEvent<ushort>.EventType.Add) Broken(e.Value, true);
            if (e.Type == NetworkListEvent<ushort>.EventType.Remove || e.Type == NetworkListEvent<ushort>.EventType.RemoveAt)
                if (e.Value >= FirstCabinet && e.Value < FirstSpeaker && CityLights.Current) CityLights.Current.Switch(e.Value - FirstCabinet, true, true);
            if (e.Type != NetworkListEvent<ushort>.EventType.Clear) return;
            if (CityLights.Current) CityLights.Current.Restore();
            if (StreetWatch.Current) StreetWatch.Current.Restore();
            if (StreetVoice.Current) StreetVoice.Current.Restore();
            if (BirdLife.Current) BirdLife.Current.Restore();
        }

        static void Broken(int what, bool loud)
        {
            if (what >= FirstSpeaker) { if (StreetVoice.Current) StreetVoice.Current.Break(what - FirstSpeaker, loud); }
            else if (what >= FirstCabinet) { if (CityLights.Current) CityLights.Current.Switch(what - FirstCabinet, false, loud); }
            else if (what >= FirstWatcher) { if (StreetWatch.Current) StreetWatch.Current.Break(what - FirstWatcher, loud); }
            else if (CityLights.Current) CityLights.Current.Break(what, loud);
        }

        // ---------- Vitres des voitures ----------

        /// <summary>Oublie les vitres de la ville d'avant.</summary>
        public void ForgetCars() => _panes.Clear();

        public void AddCar(CarPane pane) => _panes[pane.Index] = pane;

        static void ServerSmash(CarPane pane)
        {
            if (!pane.Look || !pane.Look.enabled || Current._carGlass.Contains((ushort)pane.Index)) return;
            Current._carGlass.Add((ushort)pane.Index);
            foreach (var c in Ballistics.Combatants) if (c is Bot b) b.ServerHears(pane.transform.position, 0.3f);
        }

        /// <summary>Hôte : ce joueur prend quelque chose dans cette voiture ; la vitre de côté la plus proche de lui se brise.</summary>
        public static void ServerSmashCar(int car, Vector3 from)
        {
            if (!Up || !Current.IsServer) return;
            CarPane near = null;
            for (int k = 2; k < CarShape.Panes; k++)
                if (Current._panes.TryGetValue(car * CarShape.Panes + k, out var p) && p && (!near || (p.transform.position - from).sqrMagnitude < (near.transform.position - from).sqrMagnitude)) near = p;
            if (near) ServerSmash(near);
        }

        void OnCarGlass(NetworkListEvent<ushort> e)
        {
            if (e.Type == NetworkListEvent<ushort>.EventType.Clear) { foreach (var p in _panes.Values) if (p && p.Look) p.Look.enabled = true; }
            else if (e.Type == NetworkListEvent<ushort>.EventType.Add) Clear(e.Value, true);
        }

        void Clear(int index, bool loud)
        {
            if (!_panes.TryGetValue(index, out var p) || !p || !p.Look) return;
            p.Look.enabled = false;
            if (!loud) return;
            Sfx.PlayPropagated(SoundId.GlassBreak, p.transform.position);
            bool across = index % CarShape.Panes < 2; // devant et derrière : en travers de la voiture
            if (FxManager.Instance) FxManager.Instance.Shatter(p.transform.position, p.transform.rotation * Quaternion.Euler(0f, across ? 90f : 0f, 0f), p.Size, true);
        }

        // ---------- Viser, toucher ----------

        /// <summary>
        /// Ouverture au milieu du regard, à portée de main ; −1 : aucune. <paramref name="leaf"/> : on regarde le battant lui-même (pas le vide d'une
        /// ouverture libre) ; <paramref name="point"/> : où poser la main.
        /// </summary>
        public static int Aimed(Vector3 eye, Vector3 direction, float reach, out Vector3 point, out bool leaf)
        {
            point = default;
            leaf = false;
            if (!Up) return -1;
            int best = -1;
            var from = eye - City.Center;
            for (int i = 0; i < Current._all.Count; i++)
            {
                var p = Current._all[i];
                if (p.Bare || Current._state[i] == LeafState.Broken || (p.Foot - from).sqrMagnitude > 25f || Latched(i, eye)) continue;
                Vector3 o = p.Local(from), d = Quaternion.Inverse(p.Turn) * direction;
                bool open = Current._state[i] == LeafState.Open;
                float half = p.Width * 0.5f;
                void Consider(float t, bool own)
                {
                    if (t <= 0.05f || t >= reach) return;
                    reach = t;
                    best = i;
                }
                float plane = CityPassages.Plane(p.Kind);
                if (Mathf.Abs(d.z) > 1e-4f)
                {
                    float t = (plane - o.z) / d.z;
                    var at = o + d * t;
                    bool tall = at.y > 0f && at.y < p.Height;
                    float x = at.x;
                    // Porte ouverte : ses battants sont plaqués dedans, de chaque côté ; portail ouvert : garé à côté.
                    bool parked = open && tall && (p.Kind == OpeningKind.Door ? o.z < plane && Mathf.Abs(x) > half && Mathf.Abs(x) < p.Width
                        : p.Kind == OpeningKind.Gate && o.z > plane && x * p.Slide > half && x * p.Slide < half + p.Width);
                    if (tall && (Mathf.Abs(x) < half || parked) && t > 0.05f && t < reach) { leaf = !open || parked; Consider(t, leaf); }
                }
                if (open && p.Kind == OpeningKind.Window && Mathf.Abs(d.x) > 1e-4f)
                    foreach (float side in new[] { -half + 0.05f, half - 0.05f })
                    {
                        float t = (side - o.x) / d.x;
                        var at = o + d * t;
                        if (at.y > 0f && at.y < p.Height && at.z < plane && at.z > plane - half && t > 0.05f && t < reach) { leaf = true; Consider(t, true); }
                    }
            }
            if (best < 0) return -1;
            point = eye + direction * reach;
            // Pas à travers un mur : le battant fermé d'une porte, lui, ne compte pas.
            if (Ballistics.Scenery(eye, direction, reach - 0.12f, out _)) return -1;
            return best;
        }

        /// <summary>Casque : la main se ferme sur un battant, il s'ouvre ou se ferme.</summary>
        public static bool TryPush(HandSide hand, Vector3 palm)
        {
            if (!Up) return false;
            for (int i = 0; i < Current._all.Count; i++)
                if (Touches(i, palm, PalmReach) && !(PlayerAvatar.Local && Latched(i, PlayerAvatar.Local.Head.position)) && Toggle(i)) { Haptics.Pulse(hand, 0.35f, 0.05f); return true; }
            return false;
        }

        static bool Touches(int i, Vector3 palm, float reach)
        {
            var p = Current._all[i];
            var state = Current._state[i];
            if (p.Bare || state == LeafState.Broken || (p.Foot + City.Center - palm).sqrMagnitude > 25f) return false;
            var at = p.Local(palm - City.Center);
            if (at.y < -reach || at.y > p.Height + reach) return false;
            float half = p.Width * 0.5f, off = Mathf.Abs(at.z - CityPassages.Plane(p.Kind)), x = Mathf.Abs(at.x);
            if (state == LeafState.Closed) return off < reach && x < half;
            switch (p.Kind)
            {
                case OpeningKind.Window: return Mathf.Abs(x - half) < reach && at.z < 0f && at.z > CityPassages.Plane(p.Kind) - half - 0.05f;
                case OpeningKind.Door: return off < reach && x > half - 0.05f && x < p.Width;
                default: return off < reach && at.x * p.Slide > half && at.x * p.Slide < half + p.Width;
            }
        }

        /// <summary>Casque : un coup de poing dans une vitre fermée la brise.</summary>
        void Punch()
        {
            if (VRFPS.UI.HudEye.Centered || !PlayerAvatar.Local) return;
            var hands = PlayerAvatar.Local.GetComponent<HandInteraction>();
            foreach (var side in BothHands.Sides)
            {
                var hand = PlayerAvatar.Local.Hand(side);
                if (!hand || hands.PalmVelocity(side).sqrMagnitude < PunchSpeed * PunchSpeed) continue;
                for (int i = 0; i < _all.Count; i++)
                    if (_all[i].Kind == OpeningKind.Window && _state[i] == LeafState.Closed && (CityPassages.PaneAt(_all[i].Local(hand.position - City.Center).x) & _lost[i]) == 0 && Touches(i, hand.position, 0.1f)) { AskPaneRpc((ushort)i, hand.position); Haptics.Pulse(side, 0.8f, 0.08f); }
            }
        }

        // ---------- Franchir ----------

        /// <summary>Passage d'une fenêtre, prêt à partir.</summary>
        public struct Vault
        {
            public float Hold;
            internal int Index;
            internal Vector3 From, To;
            internal float Rise;
            public Vector3 At(float t) => VaultRules.Path(From, To, Rise, Mathf.Clamp01(t));
            public void Begin()
            {
                if (StateOf(Index) == LeafState.Closed) Smash(Index);
                Sfx.Play(SoundId.WeaponRelease, From + Vector3.up);
            }
        }

        /// <summary>Une fenêtre à franchir dans cette direction, avec de la place derrière.</summary>
        public static bool CanVault(Vector3 feet, Vector3 toward, float head, out Vault vault)
        {
            vault = default;
            if (!Up) return false;
            for (int i = 0; i < Current._all.Count; i++)
            {
                var p = Current._all[i];
                if (p.Kind != OpeningKind.Window || Barricades.Blocks(i) || (World(p.Foot) - feet).sqrMagnitude > 9f || !VaultRules.Aims(p, feet - City.Center, toward, out var landing)) continue;
                float sill = World(p.Foot).y;
                var to = World(landing);
                if (!Ballistics.Scenery(new Vector3(to.x, sill + 0.3f, to.z), Vector3.down, 80f, out var ground) || ground.point.y - feet.y > 0.6f) return false;
                to.y = Mathf.Max(feet.y, ground.point.y) + 0.02f;
                if (Physics.CheckCapsule(to + Vector3.up * 0.4f, to + Vector3.up * Mathf.Max(0.5f, Mathf.Min(head, 1.6f)), 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                vault = new Vault { Index = i, From = feet, To = to, Rise = VaultRules.Rise(p, sill - feet.y, head), Hold = VaultRules.Hold(sill - ground.point.y) };
                return true;
            }
            return false;
        }

        // ---------- Chaque image ----------

        void Update()
        {
            if (!IsSpawned) return;
            if (!_root)
            {
                if (IsServer && _changes.Count > 0 && City.Current && City.Current.Seed == 0) _changes.Clear();
                return;
            }
            if (IsServer) Repair();
            if (IsServer && Time.time >= _nextBots) { _nextBots = Time.time + 0.12f; LetBotsThrough(); }
            Punch();
            for (int k = _moving.Count - 1; k >= 0; k--)
            {
                int i = _moving[k];
                float goal = _state[i] == LeafState.Open ? 1f : 0f;
                _swing[i] = Mathf.MoveTowards(_swing[i], goal, Time.deltaTime / (_all[i].Kind == OpeningKind.Gate ? 2.5f * SwingSeconds : SwingSeconds));
                _nextGather = 0f;
                if (_swing[i] != goal) continue;
                _moving.RemoveAt(k);
                Settle(i);
            }
            Draw();
        }

        /// <summary>Hôte : un bot qui marche vers une porte fermée la pousse.</summary>
        void LetBotsThrough()
        {
            foreach (var c in Ballistics.Combatants)
            {
                if (!(c is Bot bot) || !bot.Alive || !bot.TryGetComponent<NavMeshAgent>(out var agent) || !agent.enabled || !agent.hasPath) continue;
                var at = bot.transform.position;
                var way = agent.desiredVelocity;
                foreach (int i in _doors)
                {
                    if (_state[i] != LeafState.Closed) continue;
                    var gap = World(_all[i].Foot) - at;
                    if (Mathf.Abs(gap.y) > 1f) continue;
                    gap.y = 0f;
                    if (gap.sqrMagnitude < BotReach * BotReach && Vector3.Dot(gap, way) > 0f) ServerSet(i, LeafState.Open);
                }
            }
        }

        void Draw()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (Time.time >= _nextGather)
            {
                _nextGather = Time.time + 0.3f;
                var eye = Camera.main;
                if (!eye) return;
                Gather(eye.transform.position, Application.isMobilePlatform ? FarOnPhone : Far);
            }
            var view = Camera.main;
            if (!view) return;
            Vector3 from = view.transform.position, way = view.transform.forward;
            foreach (var l in _looks.Values)
            {
                Batch(l.Mesh, l.Mats, l.Near, from, way, false);
                Batch(l.Plain, l.PlainMats, l.Distant, from, way, false);
                Batch(l.Plain, l.PlainMats, l.Shadows, from, way, true);
            }
        }

        void Batch(Mesh mesh, Material[] mats, List<Matrix4x4> at, Vector3 from, Vector3 way, bool shadow)
        {
            if (at.Count == 0) return;
            if (_batch.Length < at.Count) _batch = new Matrix4x4[Mathf.NextPowerOfTwo(at.Count)];
            int n = 0;
            for (int i = 0; i < at.Count; i++)
            {
                var m = at[i];
                if (!shadow) // une ombre peut venir de derrière : celui-là reste
                {
                    float x = m.m03 - from.x, y = m.m13 - from.y, z = m.m23 - from.z, far = Mathf.Sqrt(x * x + y * y + z * z);
                    if (far > Beside && x * way.x + y * way.y + z * way.z < Behind * far) continue;
                }
                _batch[n++] = m;
            }
            if (n == 0) return;
            {
                for (int s = 0; s < mats.Length; s++)
                {
                    var how = new RenderParams(mats[s])
                    {
                        worldBounds = new Bounds(City.Center, new Vector3(400f, 200f, 400f)), receiveShadows = true, lightProbeUsage = LightProbeUsage.BlendProbes,
                        reflectionProbeUsage = ReflectionProbeUsage.BlendProbes, shadowCastingMode = shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off,
                    };
                    for (int first = 0; first < n; first += 500) Graphics.RenderMeshInstanced(how, mesh, s, _batch, Mathf.Min(500, n - first), first);
                }
            }
        }

        /// <summary>Range chaque battant proche avec ses semblables. Portes et portails, qui cachent, se voient de partout.</summary>
        void Gather(Vector3 eye, float far)
        {
            foreach (var l in _looks.Values) { l.Near.Clear(); l.Distant.Clear(); l.Shadows.Clear(); }
            for (int i = 0; i < _all.Count; i++)
            {
                var p = _all[i];
                if (p.Bare || (p.Kind == OpeningKind.Window && (World(p.Foot) - eye).sqrMagnitude > far * far)) continue;
                bool torn = _state[i] == LeafState.Broken, window = p.Kind == OpeningKind.Window;
                Shape Leaf(byte pane, Shape whole, Shape bare) => torn ? Shape.Torn : window && (_lost[i] & pane) != 0 ? bare : whole;
                var look = LookOf(p, Leaf(CityPassages.LeftPane, Shape.Whole, Shape.Bare));
                float away = (World(p.Foot) - eye).sqrMagnitude;
                var at = away < Close * Close ? look.Near : look.Distant;
                bool shadow = look.Shadow && away < ShadowReach * ShadowReach;
                float s = Mathf.SmoothStep(0f, 1f, _swing[i]), plane = CityPassages.Plane(p.Kind), half = p.Width * 0.5f;
                if (p.Kind == OpeningKind.Gate)
                {
                    var slid = Matrix4x4.TRS(World(p.At(p.Slide * s * (p.Width + 0.155f), 0f, plane)), p.Turn, Vector3.one);
                    at.Add(slid);
                    if (shadow) look.Shadows.Add(slid);
                    continue;
                }
                float edge = p.Kind == OpeningKind.Window ? half - 0.05f : half, turn = s * (p.Kind == OpeningKind.Window ? 88f : 178f);
                at.Add(Matrix4x4.TRS(World(p.At(-edge, 0f, plane)), p.Turn * Quaternion.Euler(0f, turn, 0f), Vector3.one));
                var other = Matrix4x4.TRS(World(p.At(edge, 0f, plane)), p.Turn * Quaternion.Euler(0f, 180f - turn, 0f), Vector3.one);
                if (window)
                {
                    var second = LookOf(p, Leaf(CityPassages.RightPane, Shape.Blind, Shape.BlindBare));
                    (at == look.Near ? second.Near : second.Distant).Add(other);
                    if (torn) LookOf(p, Shape.Splinters).Distant.Add(Matrix4x4.TRS(World(p.At(0f, -p.Sill, -0.75f)), p.Turn, Vector3.one));
                    continue;
                }
                at.Add(other);
                if (!shadow) continue;
                look.Shadows.Add(at[at.Count - 2]);
                look.Shadows.Add(at[at.Count - 1]);
            }
        }

        // ---------- Modèles ----------

        Look LookOf(in CityPassage p, Shape shape)
        {
            bool broken = shape != Shape.Whole && shape != Shape.Blind;
            var key = (p.Kind, shape, p.Mat, Mathf.RoundToInt(p.Width * 100f), Mathf.RoundToInt(p.Height * 100f));
            if (_looks.TryGetValue(key, out var l)) return l;
            var mats = new List<CityMat>();
            var pieces = p.Kind == OpeningKind.Gate ? LeafShapes.Gate(p.Width, p.Height, p.Mat) : p.Kind == OpeningKind.Door
                ? broken ? LeafShapes.BrokenDoor(p.Width * 0.5f, p.Height, p.Mat) : LeafShapes.Door(p.Width * 0.5f, p.Height, p.Mat)
                : shape == Shape.Torn ? LeafShapes.TornSash(p.Width * 0.5f - 0.05f, p.Height, p.Mat) : shape == Shape.Splinters ? LeafShapes.Splinters(p.Width, p.Height, p.Mat)
                : LeafShapes.Window(p.Width * 0.5f - 0.05f, p.Height, p.Mat, broken, shape <= Shape.Bare);
            bool pane = p.Kind == OpeningKind.Window && shape != Shape.Torn && shape != Shape.Splinters;
            var mesh = CityMesher.Bake($"Battant {p.Kind}{(broken ? " cassé" : "")}", pieces, mats);
            if (broken && pane) mats.Add(LeafShapes.Shards(mesh, p.Width * 0.5f - 0.05f, p.Height));
            var all = GetComponent<City>().Materials;
            l = new Look { Mesh = mesh, Mats = mats.ConvertAll(m => all[(int)m]).ToArray(), Shadow = p.Kind != OpeningKind.Window };
            (l.Plain, l.PlainMats) = (l.Mesh, l.Mats);
            if (pane || (p.Kind == OpeningKind.Door && !broken))
            {
                var few = new List<CityMat>();
                l.Plain = CityMesher.Bake($"Battant {p.Kind} de loin", LeafShapes.Plain(p.Kind, p.Kind == OpeningKind.Window ? p.Width * 0.5f - 0.05f : p.Width * 0.5f, p.Height, p.Mat, broken), few);
                l.PlainMats = few.ConvertAll(m => all[(int)m]).ToArray();
            }
            return _looks[key] = l;
        }
    }
}
