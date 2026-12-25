using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Player;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Cartouches à l'unité (E11). Chez le propriétaire : chargeur en main droite + B, la cartouche du dessus tombe
    /// (tout de suite, l'hôte confirme) ; la main libre ramasse une cartouche tombée (gâchette latérale) ; tenue, elle
    /// est chambrée dès qu'elle approche la fenêtre d'éjection d'une arme sans chargeur tenue par l'autre main, ou rendue
    /// dès qu'elle approche le haut d'un chargeur tenu par l'autre main ; lâchée ailleurs, elle retombe. Partout : les
    /// cartouches tombées (objets locaux numérotés par le propriétaire) et celle tenue par chaque main, d'après le miroir.
    /// Seul le propriétaire les ramasse ; elles n'expirent pas et disparaissent au remplissage des munitions.
    /// </summary>
    [DefaultExecutionOrder(112)]
    public class LooseRounds : NetworkBehaviour
    {
        public const float PendingTimeout = 0.5f;
        public const float ReleaseTimeout = 1f;
        /// <summary>Portée de ramassage autour d'une cartouche tombée (m).</summary>
        public const float PickReach = 0.07f;
        /// <summary>Distance paume - fenêtre d'éjection où la cartouche est chambrée (m).</summary>
        public const float ChamberReach = 0.06f;
        /// <summary>Distance paume - haut du chargeur tenu où la cartouche y retourne (m).</summary>
        public const float ReturnReach = 0.07f;

        /// <summary>Cartouche physique par munition (index = AmmoType), axe sur z.</summary>
        public GameObject[] Rounds = new GameObject[4];

        PlayerAvatar _avatar;
        PlayerMagazines _mags;
        PlayerLoadout _loadout;
        WeaponRig _rig;
        ChestRig _chest;
        ShellBandolier _shells;
        PlayerInputs _inputs;
        ActionGrip _action;

        readonly Dictionary<ushort, (GameObject go, AmmoType type)> _ground = new Dictionary<ushort, (GameObject, AmmoType)>();
        ushort _nextId = 1;
        readonly bool[] _pending = new bool[2];
        readonly float[] _pendingSince = new float[2];
        readonly AmmoType[] _pendingType = new AmmoType[2];
        readonly bool[] _released = new bool[2];
        readonly float[] _releasedAt = new float[2];
        readonly GameObject[] _handRounds = new GameObject[2];
        readonly AmmoType[] _handTypes = new AmmoType[2];
        /// <summary>Retour au chargeur permis : faux tant qu'une cartouche ramassée près du chargeur ne s'en est pas éloignée.</summary>
        readonly bool[] _returnArmed = { true, true };
        /// <summary>
        /// Propriétaire : cartouches sorties par B que l'hôte n'a pas encore confirmées, pour ce chargeur en main
        /// (<paramref name="mirrorRounds"/> = ses balles au miroir) : le haut du chargeur baisse sans attendre.
        /// </summary>
        public int PendingStrips(HandSide hand, int mirrorRounds)
        {
            if (hand != HandSide.Right || _strips == 0 || Time.time - _stripAt > PendingTimeout) return 0;
            return Mathf.Max(0, _strips - Mathf.Max(0, _stripBase - mirrorRounds));
        }

        int _strips, _stripBase;
        float _stripAt;

        /// <summary>Nombre de cartouches tombées visibles ici.</summary>
        public int GroundCount
        {
            get
            {
                Prune();
                return _ground.Count;
            }
        }

        /// <summary>Dernière cartouche tombée (tests), ou null.</summary>
        public GameObject LastFallen { get; private set; }

        /// <summary>Cartouche affichée dans cette main (tests), ou null.</summary>
        public GameObject HandRound(HandSide hand) => _handRounds[(int)hand];

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _mags = GetComponent<PlayerMagazines>();
            _loadout = GetComponent<PlayerLoadout>();
            _rig = GetComponent<WeaponRig>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _action = GetComponent<ActionGrip>();
        }

        public override void OnNetworkSpawn()
        {
            if (_mags)
            {
                _mags.RoundFell += OnRoundFell;
                _mags.RoundPicked += OnRoundPicked;
                _mags.RoundsCleared += ClearGround;
                _mags.RoundEjected += OnRoundEjected;
            }
            if (IsOwner)
            {
                _inputs = FindAnyObjectByType<PlayerInputs>();
                if (_inputs) _inputs.BoltCatchPressed += OnBoltCatchPressed;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_mags)
            {
                _mags.RoundFell -= OnRoundFell;
                _mags.RoundPicked -= OnRoundPicked;
                _mags.RoundsCleared -= ClearGround;
                _mags.RoundEjected -= OnRoundEjected;
            }
            if (_inputs) _inputs.BoltCatchPressed -= OnBoltCatchPressed;
            ClearGround();
            for (int i = 0; i < 2; i++) if (_handRounds[i]) Destroy(_handRounds[i]);
        }

        void OnBoltCatchPressed() => Strip();

        static HandSide Other(HandSide hand) => hand == HandSide.Left ? HandSide.Right : HandSide.Left;

        bool HandHoldsWeapon(HandSide hand) => _loadout && _loadout.Hands.Value.Holds(hand);

        AmmoType? MirrorRound(HandSide hand) => _mags ? _mags.Mirror.RoundInHand(hand) : null;

        /// <summary>Cette main tient une cartouche à l'unité, telle qu'affichée (miroir, sauf relâchée récemment ; ou prise en attente).</summary>
        public bool Holds(HandSide hand) => HeldType(hand).HasValue;

        AmmoType? HeldType(HandSide hand)
        {
            int i = (int)hand;
            if (_pending[i]) return _pendingType[i];
            var t = MirrorRound(hand);
            if (t.HasValue && _released[i] && Time.time - _releasedAt[i] < ReleaseTimeout) return null;
            return t;
        }

        /// <summary>Propriétaire, bouton B : la cartouche du dessus du chargeur tenu en main droite tombe.</summary>
        public bool Strip()
        {
            const HandSide hand = HandSide.Right;
            if (!IsOwner || !IsSpawned || !_mags || !_chest || !_chest.Carries(hand)) return false;
            var m = _mags.Mirror.InHand(hand);
            if (m == null) return false;
            int pending = PendingStrips(hand, m.Rounds);
            int shown = m.Rounds - pending; // balles affichées : celles du miroir moins les sorties pas encore confirmées
            if (shown <= 0) return false;
            var view = _chest.HandMagView(hand);
            Vector3 pos = view ? view.transform.position : _avatar.Hand(hand).position;
            Quaternion rot = view ? view.transform.rotation * Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            if (view)
            {
                var top = view.TopRounds != null && view.TopRounds.Length == 2 ? view.TopRounds[MagazineTop.TopSide(shown)] : null;
                if (top && top.activeInHierarchy) { pos = top.transform.position; rot = top.transform.rotation; }
            }
            var up = view ? view.transform.up : Vector3.up;
            var vel = up * 0.35f;
            if (pending == 0) { _stripBase = m.Rounds; _strips = 0; }
            _strips++;
            _stripAt = Time.time;
            ushort id = NextId();
            Spawn(id, WeaponCatalog.RoundOf(m.Type), pos, rot, vel);
            _mags.RequestStripRound(hand, id, pos, vel);
            Haptics.Pulse(hand, 0.2f, 0.02f);
            ManeuverSounds.Play(this, SoundId.SlideRelease, pos, 0.25f);
            return true;
        }

        /// <summary>Propriétaire : la main libre ramasse la cartouche tombée la plus proche (à <see cref="PickReach"/>).</summary>
        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !_mags || HandHoldsWeapon(hand) || Holds(hand)) return false;
            if (_chest && _chest.Carries(hand)) return false;
            if (_shells && _shells.Holds(hand)) return false;
            Prune();
            ushort best = 0;
            float bestD = PickReach;
            bool found = false;
            foreach (var kv in _ground)
            {
                float d = Vector3.Distance(palm, kv.Value.go.transform.position);
                if (d <= bestD) { bestD = d; best = kv.Key; found = true; }
            }
            if (!found) return false;
            var (go, type) = _ground[best];
            if (type == AmmoType.Shell12 && !_shells) return false;
            _ground.Remove(best);
            Destroy(go);
            if (type == AmmoType.Shell12)
            {
                // Cartouche de chasse : tenue comme celle de la cartouchière (entrée dans le tube, retour sur la bande).
                _shells.HoldPicked(hand);
                _mags.RequestPickRound(hand, type, best);
                Haptics.Pulse(hand, 0.3f, 0.03f);
                ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.3f);
                return true;
            }
            int i = (int)hand;
            _pending[i] = true;
            _pendingSince[i] = Time.time;
            _pendingType[i] = type;
            _released[i] = false;
            _returnArmed[i] = false;
            _mags.RequestPickRound(hand, type, best);
            ShowInHand(hand, type);
            Haptics.Pulse(hand, 0.3f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.3f);
            return true;
        }

        /// <summary>Propriétaire : la main sort une cartouche d'une boîte (le reste de la demande à l'hôte vient de la boîte). Faux : main prise.</summary>
        public bool TakeFromBox(HandSide hand, AmmoType type, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !_mags || HandHoldsWeapon(hand) || Holds(hand) || (_chest && _chest.Carries(hand)) || (_shells && _shells.Holds(hand))) return false;
            int i = (int)hand;
            _pending[i] = true;
            _pendingSince[i] = Time.time;
            _pendingType[i] = type;
            _released[i] = false;
            _returnArmed[i] = true; // le chargeur est dans l'autre main, loin de la boîte ou non : elle peut y entrer
            ShowInHand(hand, type);
            Haptics.Pulse(hand, 0.3f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.3f);
            return true;
        }

        /// <summary>Propriétaire : la main lâche sa cartouche, qui retombe (ramassable).</summary>
        public bool Release(HandSide hand, Vector3 velocity)
        {
            if (!IsOwner || !_mags) return false;
            var t = HeldType(hand);
            if (!t.HasValue) return false;
            int i = (int)hand;
            var palm = _avatar.Hand(hand) ? _avatar.Hand(hand).position : transform.position;
            var held = _handRounds[i] && _handRounds[i].activeSelf ? _handRounds[i].transform : null;
            var pos = held ? held.position : palm;
            var rot = held ? held.rotation : Quaternion.identity;
            ushort id = NextId();
            Spawn(id, t.Value, pos, rot, velocity);
            _mags.RequestDropRound(hand, id, pos, velocity);
            Forget(hand);
            Haptics.Pulse(hand, 0.2f, 0.02f);
            return true;
        }

        /// <summary>Propriétaire : une cartouche lâchée ailleurs (cartouchière) tombe tout de suite ; rend son numéro pour l'hôte.</summary>
        public ushort DropShown(AmmoType type, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (!IsOwner || !Prefab(type)) return 0;
            ushort id = NextId();
            Spawn(id, type, position, rotation, velocity);
            return id;
        }

        /// <summary>Numéros du propriétaire, sous ceux de l'hôte (<see cref="PlayerMagazines.HostEjectIds"/>).</summary>
        ushort NextId()
        {
            if (_nextId == 0 || _nextId >= PlayerMagazines.HostEjectIds) _nextId = 1;
            return _nextId++;
        }

        /// <summary>
        /// Propriétaire : la balle chambrée de cette arme est éjectée par une manœuvre (E11) : elle sort par la fenêtre
        /// et devient une cartouche tombée, tout de suite (pompe comprise). Rend son numéro (à passer à l'hôte), 0 sans
        /// modèle : l'appelant montre alors l'effet habituel.
        /// </summary>
        public ushort EjectLive(WeaponView view, WeaponId model)
        {
            if (!IsOwner || !view) return 0;
            var spec = WeaponCatalog.Get(model);
            var round = WeaponCatalog.RoundOf(spec.Ammo);
            if (!Prefab(round)) return 0;
            ushort id = NextId();
            SpawnAtPort(id, round, view, model);
            return id;
        }

        void SpawnAtPort(ushort id, AmmoType type, WeaponView view, WeaponId model)
        {
            var e = FxRules.Ejection(model);
            var wt = view.transform;
            var pos = wt.TransformPoint(e.Port);
            var vel = wt.TransformDirection(FxRules.EjectVelocity(e, Random.value, Random.value, Random.value));
            var rot = wt.rotation * Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(-8f, 8f), Random.Range(0f, 360f));
            Spawn(id, type, pos, rot, vel);
        }

        /// <summary>Partout : l'hôte annonce une balle éjectée ; montrée à la fenêtre de l'arme si elle ne l'est pas déjà.</summary>
        void OnRoundEjected(ItemId weapon, ushort id, AmmoType type)
        {
            if (_ground.ContainsKey(id)) return;
            var v = _rig ? _rig.Current : null;
            if (v && v.Item == weapon) SpawnAtPort(id, type, v, v.Id);
            else if (_avatar && _avatar.RightHand) Spawn(id, type, _avatar.RightHand.position, Random.rotation, Vector3.zero);
        }

        void Forget(HandSide hand)
        {
            int i = (int)hand;
            _pending[i] = false;
            _released[i] = true;
            _releasedAt[i] = Time.time;
            if (_handRounds[i]) _handRounds[i].SetActive(false);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !_mags) return;
            if (IsOwner) UpdateOwner();
            foreach (HandSide hand in BothHands.Sides)
            {
                var t = HeldType(hand);
                if (t.HasValue) ShowInHand(hand, t.Value);
                else if (_handRounds[(int)hand]) _handRounds[(int)hand].SetActive(false);
            }
        }

        void UpdateOwner()
        {
            for (int i = 0; i < 2; i++)
            {
                var hand = (HandSide)i;
                bool inMirror = MirrorRound(hand).HasValue;
                if (_pending[i] && (inMirror || Time.time - _pendingSince[i] > PendingTimeout)) _pending[i] = false;
                if (_released[i] && (!inMirror || Time.time - _releasedAt[i] >= ReleaseTimeout)) _released[i] = false;
                var t = HeldType(hand);
                if (t.HasValue && !TryChamber(hand, t.Value)) TryReturn(hand, t.Value);
            }
        }

        /// <summary>
        /// Près de la fenêtre d'éjection de l'arme de l'autre main, sans chargeur, chambre vide, bonne munition, culasse
        /// ouverte (bloquée en arrière, ou verrou tiré) : posée dans la chambre ; la culasse reste ouverte, à relâcher
        /// avant de tirer (demande 2026-12-10).
        /// </summary>
        bool TryChamber(HandSide hand, AmmoType type)
        {
            var v = _rig ? _rig.Current : null;
            if (!v || !v.ChamberPort || v.Item.IsNone || !HandHoldsWeapon(Other(hand)) || HandHoldsWeapon(hand)) return false;
            var spec = WeaponCatalog.Get(v.Id);
            if (spec.Feed == FeedKind.TubeShells || WeaponCatalog.RoundOf(spec.Ammo) != type) return false;
            var palm = _avatar.Hand(hand);
            if (!palm || Vector3.Distance(palm.position, v.ChamberPort.position) > ChamberReach) return false;
            var c = _mags.Mirror.Chamber(v.Item);
            if (c == null || !c.Inserted.IsNone || c.Chambered) return false;
            bool open = ActionRules.HasBoltCatch(v.Id) ? c.BoltLocked : _action && _action.BoltOpenBack(v.Item);
            if (!open) return false;
            _mags.RequestChamberRound(v.Item, hand);
            Forget(hand);
            ManeuverSounds.Play(this, SoundId.CasingBrass, v.ChamberPort.position, 0.4f);
            Haptics.Pulse(hand, 0.35f, 0.03f);
            Haptics.Pulse(Other(hand), 0.3f, 0.04f);
            return true;
        }

        /// <summary>Près du haut du chargeur tenu par l'autre main, même munition, pas plein : elle y retourne.</summary>
        bool TryReturn(HandSide hand, AmmoType type)
        {
            var magHand = Other(hand);
            if (!_chest || !_chest.Carries(magHand))
            {
                _returnArmed[(int)hand] = true;
                return false;
            }
            var m = _mags.Mirror.InHand(magHand);
            var view = _chest.HandMagView(magHand);
            if (m == null || !view || WeaponCatalog.RoundOf(m.Type) != type || m.Rounds >= m.Capacity) return false;
            var palm = _avatar.Hand(hand);
            if (!palm) return false;
            if (Vector3.Distance(palm.position, view.transform.position) > ReturnReach)
            {
                _returnArmed[(int)hand] = true;
                return false;
            }
            if (!_returnArmed[(int)hand]) return false;
            _mags.RequestReturnRound(hand, magHand);
            Forget(hand);
            ManeuverSounds.Play(this, SoundId.ShellInsert, view.transform.position, 0.5f);
            Haptics.Pulse(hand, 0.3f, 0.03f);
            Haptics.Pulse(magHand, 0.2f, 0.03f);
            return true;
        }

        void ShowInHand(HandSide hand, AmmoType type)
        {
            int i = (int)hand;
            if (_handRounds[i] && _handTypes[i] != type)
            {
                Destroy(_handRounds[i]);
                _handRounds[i] = null;
            }
            if (!_handRounds[i])
            {
                var prefab = Prefab(type);
                if (!prefab) return;
                _handRounds[i] = Instantiate(prefab, transform);
                _handRounds[i].name = "HeldRound " + hand;
                _handTypes[i] = type;
                foreach (var c in _handRounds[i].GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var rb in _handRounds[i].GetComponentsInChildren<Rigidbody>(true))
                {
                    rb.isKinematic = true;
                    rb.detectCollisions = false;
                }
            }
            var frame = _avatar.GripFrame(hand);
            _handRounds[i].SetActive(true);
            _handRounds[i].transform.SetPositionAndRotation(frame.position, frame.rotation);
        }

        GameObject Prefab(AmmoType type)
        {
            int k = (int)type;
            return Rounds != null && k >= 0 && k < Rounds.Length ? Rounds[k] : null;
        }

        void Spawn(ushort id, AmmoType type, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (_ground.ContainsKey(id)) return; // déjà montrée chez le propriétaire
            var prefab = Prefab(type);
            if (!prefab) return;
            var go = Instantiate(prefab, position, rotation);
            go.name = "LooseRound " + type + " #" + id;
            go.SetActive(true);
            var rb = go.GetComponent<Rigidbody>();
            if (rb)
            {
                rb.isKinematic = false;
                rb.linearVelocity = velocity;
                rb.angularVelocity = Random.insideUnitSphere * 6f;
            }
            IgnoreShooter(go);
            _ground[id] = (go, type);
            LastFallen = go;
        }

        CharacterController _body;

        /// <summary>Comme les douilles : la cartouche ne heurte ni le corps du joueur local ni l'avatar de son propriétaire.</summary>
        void IgnoreShooter(GameObject round)
        {
            var mine = round.GetComponent<Collider>();
            if (!mine) return;
            if (!_body) _body = FindAnyObjectByType<CharacterController>();
            if (_body) Physics.IgnoreCollision(mine, _body);
            foreach (var c in GetComponentsInChildren<Collider>()) if (!c.isTrigger) Physics.IgnoreCollision(mine, c);
        }

        void OnRoundFell(ushort id, AmmoType type, Vector3 position, Vector3 velocity) =>
            Spawn(id, type, position, Quaternion.LookRotation(Random.onUnitSphere), velocity);

        void OnRoundPicked(ushort id)
        {
            if (!_ground.TryGetValue(id, out var r)) return;
            _ground.Remove(id);
            if (r.go) Destroy(r.go);
        }

        void ClearGround()
        {
            foreach (var r in _ground.Values) if (r.go) Destroy(r.go);
            _ground.Clear();
            LastFallen = null;
        }

        readonly List<ushort> _dead = new List<ushort>();

        void Prune()
        {
            _dead.Clear();
            foreach (var kv in _ground) if (!kv.Value.go) _dead.Add(kv.Key);
            foreach (var k in _dead) _ground.Remove(k);
        }
    }
}
