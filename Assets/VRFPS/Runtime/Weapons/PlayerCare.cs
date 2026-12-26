using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Bandages et plaques d'un joueur, portés à la hanche et vus de tous. Une main en prend un et le tient en place : le bandage contre l'autre
    /// avant-bras, la plaque contre la poitrine. Lâché avant la fin, il retourne à la hanche. L'hôte compte et soigne.
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class PlayerCare : NetworkBehaviour
    {
        /// <summary>Portés : bandages sur 4 bits, plaques sur 4.</summary>
        readonly NetworkVariable<byte> _stock = new NetworkVariable<byte>((byte)(CareRules.AtStart(CareKind.Bandage) | CareRules.AtStart(CareKind.Plate) << 4));
        /// <summary>Dans chaque main (2 bits par main) : 0 rien, 1 bandage, 2 plaque.</summary>
        readonly NetworkVariable<byte> _hands = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        HolsterRig _holsters;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        RailMount _rail;
        PlayerGrenades _grenades;
        PlayerHealth _health;
        PlayerBoards _boards;

        readonly float[] _held = new float[2];
        readonly float[] _pulseAt = new float[2];
        /// <summary>Posés, pas encore décomptés par l'hôte (propriétaire).</summary>
        readonly int[] _used = new int[CareRules.Kinds];
        readonly float[] _usedAt = new float[CareRules.Kinds];
        readonly Transform[,] _shown = new Transform[CareRules.Kinds, 4];
        readonly Transform[,] _inHand = new Transform[2, CareRules.Kinds];

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _holsters = GetComponent<HolsterRig>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _rounds = GetComponent<LooseRounds>();
            _rail = GetComponent<RailMount>();
            _grenades = GetComponent<PlayerGrenades>();
            _health = GetComponent<PlayerHealth>();
            _boards = GetComponent<PlayerBoards>();
            if (TryGetComponent<HandInteraction>(out var touch)) touch.Register(GrabOrder.Care, HandGrab.Of(TryTake, (h, _) => Release(h)));
        }

        public override void OnNetworkSpawn() => _stock.OnValueChanged += Counted;
        public override void OnNetworkDespawn() => _stock.OnValueChanged -= Counted;

        static int Count(byte stock, CareKind kind) => stock >> ((int)kind * 4) & 15;

        void Counted(byte before, byte now)
        {
            for (int k = 0; k < CareRules.Kinds; k++) if (Count(now, (CareKind)k) < Count(before, (CareKind)k) && _used[k] > 0) _used[k]--;
        }

        // ---------- État ----------

        public CareKind? InHand(HandSide hand) => (_hands.Value >> ((int)hand * 2) & 3) is int k && k > 0 ? (CareKind)(k - 1) : (CareKind?)null;
        public bool Holds(HandSide hand) => InHand(hand).HasValue;

        /// <summary>Encore à la hanche.</summary>
        public int Left(CareKind kind)
        {
            int n = Count(_stock.Value, kind) - (PlayerGrenades.Endless ? 0 : _used[(int)kind]);
            foreach (var h in BothHands.Sides) if (InHand(h) == kind) n--;
            return Mathf.Max(0, n);
        }

        public bool Useful(CareKind kind) => _health && CareRules.Useful(kind, _health.Health, _health.Armor);

        /// <summary>Avancée de la pose en cours, 0 à 1.</summary>
        public float Share
        {
            get
            {
                float most = 0f;
                foreach (var h in BothHands.Sides) if (InHand(h) is CareKind k) most = Mathf.Max(most, _held[(int)h] / CareRules.Seconds(k));
                return Mathf.Clamp01(most);
            }
        }

        void Set(HandSide hand, int bits)
        {
            int shift = (int)hand * 2;
            _hands.Value = (byte)(_hands.Value & ~(3 << shift) | bits << shift);
            _held[(int)hand] = 0f;
        }

        Pose Body => _holsters ? _holsters.Anchors.Chest : new Pose(_avatar.Head.position, Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f));

        /// <summary>Où il est porté (monde).</summary>
        public Pose Place(CareKind kind)
        {
            var body = Body;
            return new Pose(body.position + body.rotation * CareRules.Carried(kind, _holsters && _holsters.LeftHanded), body.rotation);
        }

        /// <summary>Où cette main doit le tenir (monde).</summary>
        public Vector3 Target(CareKind kind, HandSide hand)
        {
            if (kind == CareKind.Plate) { var body = Body; return body.position + body.rotation * CareRules.Chest; }
            var other = _avatar.Hand(hand == HandSide.Left ? HandSide.Right : HandSide.Left);
            return other.position - other.forward * CareRules.ForearmBack;
        }

        // ---------- Mains (propriétaire) ----------

        bool Free(HandSide h) => !Holds(h) && _loadout.HandFree(h) && !(_chest && _chest.Carries(h)) && !(_shells && _shells.Holds(h)) && !(_rounds && _rounds.Holds(h))
            && !(_rail && _rail.Busy(h)) && !(_grenades && _grenades.Holds(h)) && !(_boards && _boards.Holds(h));

        public bool TryTake(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !Free(hand) || (_health && _health.Out)) return false;
            for (int k = 0; k < CareRules.Kinds; k++)
            {
                var kind = (CareKind)k;
                if (Left(kind) <= 0 || Vector3.Distance(palm, Place(kind).position) > CareRules.Reach) continue;
                Set(hand, k + 1);
                Haptics.Pulse(hand, 0.35f, 0.04f);
                ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.4f);
                return true;
            }
            return false;
        }

        public bool Release(HandSide hand)
        {
            if (!IsOwner || !Holds(hand)) return false;
            Set(hand, 0);
            return true;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            foreach (var h in BothHands.Sides)
            {
                int i = (int)h;
                if (!(InHand(h) is CareKind kind)) continue;
                if (_health && _health.Out) { Set(h, 0); continue; }
                var palm = _avatar.Hand(h).position;
                if (!Useful(kind) || Vector3.Distance(palm, Target(kind, h)) > CareRules.PoseReach) { _held[i] = 0f; continue; }
                if (_held[i] <= 0f) ManeuverSounds.Play(this, kind == CareKind.Bandage ? SoundId.WeaponRelease : SoundId.WeaponGrab, palm, 0.5f);
                _held[i] += Time.deltaTime;
                if (Time.time >= _pulseAt[i])
                {
                    _pulseAt[i] = Time.time + 0.35f;
                    Haptics.Pulse(h, 0.15f + 0.25f * Share, 0.05f);
                }
                if (_held[i] < CareRules.Seconds(kind)) continue;
                _used[(int)kind]++;
                _usedAt[(int)kind] = Time.time;
                Set(h, 0);
                Haptics.Pulse(h, 0.6f, 0.08f);
                ManeuverSounds.Play(this, kind == CareKind.Bandage ? SoundId.WeaponGrab : SoundId.OpticAttach, palm, 0.8f);
                UseRpc((byte)kind);
            }
        }

        [Rpc(SendTo.Server)]
        void UseRpc(byte kind)
        {
            var k = (CareKind)kind;
            if (kind >= CareRules.Kinds || Count(_stock.Value, k) <= 0 || !_health.ServerCare(k) || PlayerGrenades.Endless) return;
            Stock(k, Count(_stock.Value, k) - 1);
        }

        // ---------- Hôte ----------

        void Stock(CareKind kind, int count)
        {
            int shift = (int)kind * 4;
            _stock.Value = (byte)(_stock.Value & ~(15 << shift) | Mathf.Clamp(count, 0, CareRules.Most(kind)) << shift);
        }

        public void ServerStartKit() { for (int k = 0; k < CareRules.Kinds; k++) Stock((CareKind)k, CareRules.AtStart((CareKind)k)); }

        /// <summary>Retour en gardant ses affaires : au moins un bandage.</summary>
        public void ServerSpare() { if (Count(_stock.Value, CareKind.Bandage) == 0) Stock(CareKind.Bandage, 1); }

        public bool HasRoom(CareKind kind) => Count(_stock.Value, kind) < CareRules.Most(kind);

        public bool ServerGive(CareKind kind)
        {
            if (!HasRoom(kind)) return false;
            Stock(kind, Count(_stock.Value, kind) + 1);
            return true;
        }

        // ---------- Affichage ----------

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head) return;
            bool body = !(_health && _health.Out);
            for (int k = 0; k < CareRules.Kinds; k++)
            {
                var kind = (CareKind)k;
                if (_used[k] > 0 && (PlayerGrenades.Endless || Time.time - _usedAt[k] > 2f)) _used[k] = 0; // refusé par l'hôte
                var place = Place(kind);
                // À plat contre la hanche.
                float side = Mathf.Sign(CareRules.Carried(kind, _holsters && _holsters.LeftHanded).x);
                // Autant d'objets que ce qu'il porte : aucun nombre n'est écrit à l'écran, on regarde sur soi.
                int left = body ? Left(kind) : 0;
                for (int i = 0; i < CareRules.Most(kind); i++)
                    Show(ref _shown[k, i], kind, i < left, place.position + place.rotation * CareRules.Beside(kind, i, side), place.rotation * Quaternion.Euler(0f, 90f * side, 0f));
            }
            foreach (var h in BothHands.Sides)
            {
                var frame = _avatar.GripFrame(h);
                for (int k = 0; k < CareRules.Kinds; k++)
                    Show(ref _inHand[(int)h, k], (CareKind)k, body && InHand(h) == (CareKind)k, frame.position, frame.rotation * Quaternion.Euler(0f, h == HandSide.Left ? 90f : -90f, 0f));
            }
        }

        void Show(ref Transform model, CareKind kind, bool on, Vector3 at, Quaternion turn)
        {
            if (!on) { if (model && model.gameObject.activeSelf) model.gameObject.SetActive(false); return; }
            if (!model) model = CareModel.Build(kind, transform);
            if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
            model.SetPositionAndRotation(at, turn);
        }
    }
}
