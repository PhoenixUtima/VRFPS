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
    /// Grenades, fumigènes et molotovs d'un joueur, accrochés en haut du plastron et vus de tous. Une main les prend ; la gâchette de cette main, ou l'autre
    /// main refermée sur l'anneau, ôte la goupille (molotov : elle tient un briquet et allume le chiffon) ; la main qui s'ouvre lance. Goupille en place : elle retourne au plastron.
    /// L'hôte compte et fait partir ; chaque machine la fait voler (<see cref="ThrownGrenade"/>).
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class PlayerGrenades : NetworkBehaviour
    {
        const byte Pinless = 8;

        /// <summary>Portées : 4 bits par sorte, dans l'ordre de <see cref="GrenadeKind"/>.</summary>
        readonly NetworkVariable<uint> _stock = new NetworkVariable<uint>(1 | 1 << 4);
        /// <summary>Dans chaque main (4 bits par main) : 0 rien, sinon la sorte + 1 ; + 8 sans goupille.</summary>
        readonly NetworkVariable<byte> _hands = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        HolsterRig _holsters;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        RailMount _rail;
        PlayerHealth _health;
        HandInteraction _touch;
        PlayerInputs _inputs;
        Player.RigLocomotion _walk;

        /// <summary>Lancées, pas encore décomptées par l'hôte (propriétaire).</summary>
        readonly int[] _thrown = new int[GrenadeRules.Kinds];
        readonly float[] _thrownAt = new float[GrenadeRules.Kinds];
        readonly Transform[,] _shown = new Transform[GrenadeRules.Kinds, 2], _held = new Transform[2, GrenadeRules.Kinds];

        readonly Transform[] _lighters = new Transform[2];

        /// <summary>À l'écran, la vitesse que le bras donne au prochain lancer ; null : celle de la main.</summary>
        public Vector3? Toss { get; set; }

        /// <summary>Au stand, elles ne s'épuisent pas.</summary>
        public static bool Endless => !MatchDirector.Wanted;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _holsters = GetComponent<HolsterRig>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _rounds = GetComponent<LooseRounds>();
            _rail = GetComponent<RailMount>();
            _health = GetComponent<PlayerHealth>();
            _touch = GetComponent<HandInteraction>();
            if (!_touch) return;
            _touch.Register(GrabOrder.Pin, HandGrab.Of(TryPullPin));
            _touch.Register(GrabOrder.Grenade, HandGrab.Of(TryTake, (h, v) => Release(h, v)));
        }

        public override void OnNetworkSpawn()
        {
            _stock.OnValueChanged += Counted;
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (_inputs) _inputs.TriggerPressed += Trigger;
        }

        public override void OnNetworkDespawn()
        {
            _stock.OnValueChanged -= Counted;
            if (_inputs) _inputs.TriggerPressed -= Trigger;
        }

        static int Count(uint stock, GrenadeKind kind) => (int)(stock >> ((int)kind * 4) & 15);

        void Counted(uint before, uint now)
        {
            for (int k = 0; k < GrenadeRules.Kinds; k++) if (Count(now, (GrenadeKind)k) < Count(before, (GrenadeKind)k) && _thrown[k] > 0) _thrown[k]--;
        }

        void Trigger(HandSide hand) => PullPin(hand);

        // ---------- État ----------

        public GrenadeKind? InHand(HandSide hand) => (_hands.Value >> ((int)hand * 4) & 7) is int k && k > 0 ? (GrenadeKind)(k - 1) : (GrenadeKind?)null;
        public bool Holds(HandSide hand) => InHand(hand).HasValue;
        public bool Armed(HandSide hand) => (_hands.Value >> ((int)hand * 4) & Pinless) != 0;

        /// <summary>Encore au plastron.</summary>
        public int Left(GrenadeKind kind)
        {
            int n = Count(_stock.Value, kind) - (Endless ? 0 : _thrown[(int)kind]);
            foreach (var h in BothHands.Sides) if (InHand(h) == kind) n--;
            return Mathf.Max(0, n);
        }

        void Set(HandSide hand, int bits)
        {
            int shift = (int)hand * 4;
            _hands.Value = (byte)(_hands.Value & ~(15 << shift) | bits << shift);
        }

        /// <summary>Où elle est portée (monde).</summary>
        public Pose Place(GrenadeKind kind)
        {
            var chest = _holsters ? _holsters.Anchors.Chest : new Pose(_avatar.Head.position, Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f));
            return new Pose(chest.position + chest.rotation * GrenadeRules.Carried(kind, _holsters && _holsters.LeftHanded), chest.rotation);
        }

        // ---------- Mains (propriétaire) ----------

        bool Free(HandSide h) => !Holds(h) && _loadout.HandFree(h) && !(_chest && _chest.Carries(h)) && !(_shells && _shells.Holds(h)) && !(_rounds && _rounds.Holds(h)) && !(_rail && _rail.Busy(h));

        public bool TryTake(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !Free(hand) || (_health && _health.Out)) return false;
            int best = -1;
            float near = GrenadeRules.Reach;
            for (int k = 0; k < GrenadeRules.Kinds; k++)
                if (Left((GrenadeKind)k) > 0 && Vector3.Distance(palm, Place((GrenadeKind)k).position) is float far && far <= near) (best, near) = (k, far);
            if (best < 0) return false;
            Set(hand, best + 1);
            Haptics.Pulse(hand, 0.35f, 0.04f);
            ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.4f);
            return true;
        }

        /// <summary>L'autre main, refermée sur l'anneau.</summary>
        bool TryPullPin(HandSide hand, Vector3 palm)
        {
            var other = hand == HandSide.Left ? HandSide.Right : HandSide.Left;
            if (!Holds(other) || Armed(other) || Holds(hand)) return false;
            var frame = _avatar.GripFrame(other);
            return Vector3.Distance(palm, frame.position + frame.rotation * GrenadeModel.RingOf(InHand(other).Value)) <= GrenadeRules.PinReach && PullPin(other);
        }

        /// <summary>Ôte la goupille de la grenade tenue par cette main.</summary>
        public bool PullPin(HandSide hand)
        {
            if (!IsOwner || !Holds(hand) || Armed(hand)) return false;
            Set(hand, (int)InHand(hand).Value + 1 | Pinless);
            foreach (var h in BothHands.Sides) Haptics.Pulse(h, 0.3f, 0.03f);
            ManeuverSounds.Play(this, SoundId.OpticDetach, _avatar.Hand(hand).position, 0.8f); // le déclic d'une goupille, ou d'un briquet
            return true;
        }

        /// <summary>Elle retourne au plastron, goupille ôtée ou non : rien ne part (écran : rangée, ou geste interrompu).</summary>
        public void PutBack(HandSide hand)
        {
            if (IsOwner && IsSpawned && Holds(hand)) Set(hand, 0);
            Toss = null;
        }

        public bool Release(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !(InHand(hand) is GrenadeKind kind)) return false;
            bool armed = Armed(hand);
            Set(hand, 0);
            var toss = Toss;
            Toss = null;
            if (!armed || (_health && _health.Out)) return true; // goupille en place : elle retourne au plastron
            var at = _avatar.GripFrame(hand).position;
            var eye = _avatar.Head.position;
            if (!Ballistics.Clear(eye, at)) at = eye + (at - eye).normalized * 0.12f; // la main traverse un mur : pas la grenade
            if (!_walk) _walk = FindAnyObjectByType<Player.RigLocomotion>();
            var body = _walk ? _walk.Velocity : Vector3.zero;
            var speed = toss is Vector3 arm ? GrenadeRules.WithBody(arm, body) : GrenadeRules.HandThrow(palm, body);
            _thrown[(int)kind]++;
            _thrownAt[(int)kind] = Time.time;
            ThrownGrenade.Launch(kind, at, speed, _health);
            Haptics.Pulse(hand, 0.25f, 0.03f);
            ThrowRpc((byte)kind, at, speed);
            return true;
        }

        [Rpc(SendTo.Server)]
        void ThrowRpc(byte kind, Vector3 at, Vector3 speed)
        {
            var k = (GrenadeKind)kind;
            if (kind >= GrenadeRules.Kinds || Count(_stock.Value, k) <= 0 || (at - _avatar.Head.position).sqrMagnitude > 9f) return;
            if (!Endless) Stock(k, Count(_stock.Value, k) - 1);
            FlyRpc(kind, at, Vector3.ClampMagnitude(speed, GrenadeRules.Swiftest));
        }

        [Rpc(SendTo.ClientsAndHost)]
        void FlyRpc(byte kind, Vector3 at, Vector3 speed)
        {
            if (!IsOwner) ThrownGrenade.Launch((GrenadeKind)kind, at, speed, _health); // chez lui, elle vole déjà
        }

        // ---------- Hôte ----------

        void Stock(GrenadeKind kind, int count)
        {
            int shift = (int)kind * 4;
            _stock.Value = _stock.Value & ~(15u << shift) | (uint)Mathf.Clamp(count, 0, GrenadeRules.Most) << shift;
        }

        public void ServerStartKit() { for (int k = 0; k < GrenadeRules.Kinds; k++) Stock((GrenadeKind)k, GrenadeRules.Given((GrenadeKind)k)); }

        public bool HasRoom(GrenadeKind kind) => Count(_stock.Value, kind) < GrenadeRules.Most;

        public bool ServerGive(GrenadeKind kind)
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
            for (int k = 0; k < GrenadeRules.Kinds; k++)
            {
                var kind = (GrenadeKind)k;
                if (_thrown[k] > 0 && (Endless || Time.time - _thrownAt[k] > 2f)) _thrown[k] = 0; // refusée par l'hôte
                var place = Place(kind);
                int left = body ? Left(kind) : 0;
                for (int i = 0; i < 2; i++)
                {
                    // La seconde derrière la première, vers le côté.
                    float side = Mathf.Sign(GrenadeRules.Carried(kind, _holsters && _holsters.LeftHanded).x);
                    Show(ref _shown[k, i], kind, left > i, place.position + place.rotation * new Vector3(side * 0.058f * i, 0f, -0.018f * i), place.rotation * Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f), true);
                }
            }
            foreach (var h in BothHands.Sides)
            {
                var frame = _avatar.GripFrame(h);
                // Briquet : dans la main libre qui s'approche d'un chiffon encore éteint.
                var other = h == HandSide.Left ? HandSide.Right : HandSide.Left;
                bool strikes = body && InHand(other) == GrenadeKind.Molotov && !Armed(other) && Free(h) && Vector3.Distance(frame.position, _avatar.GripFrame(other).position) < 0.3f;
                if (strikes && !_lighters[(int)h]) _lighters[(int)h] = GrenadeModel.Lighter(transform);
                if (_lighters[(int)h])
                {
                    if (_lighters[(int)h].gameObject.activeSelf != strikes) _lighters[(int)h].gameObject.SetActive(strikes);
                    _lighters[(int)h].SetPositionAndRotation(frame.position, frame.rotation);
                }
                for (int k = 0; k < GrenadeRules.Kinds; k++) Show(ref _held[(int)h, k], (GrenadeKind)k, body && InHand(h) == (GrenadeKind)k, frame.position, frame.rotation, !Armed(h));
            }
        }

        void Show(ref Transform model, GrenadeKind kind, bool on, Vector3 at, Quaternion turn, bool pin)
        {
            if (!on) { if (model && model.gameObject.activeSelf) model.gameObject.SetActive(false); return; }
            if (!model) model = GrenadeModel.Build(kind, transform);
            if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
            model.SetPositionAndRotation(at, turn);
            var ring = model.Find(GrenadeModel.Pin).gameObject;
            if (ring.activeSelf != pin) ring.SetActive(pin);
            var flame = model.Find(GrenadeModel.Flame);
            if (flame && flame.gameObject.activeSelf == pin) flame.gameObject.SetActive(!pin);
        }
    }
}
