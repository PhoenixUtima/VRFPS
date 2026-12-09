using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Cartouchière du fusil à pompe (E8), visible chez tous d'après le miroir des munitions : bande à huit passants sur
    /// la hanche côté main faible (<see cref="BandolierLayout"/>), cartouches restantes, et la cartouche tenue par chaque
    /// main. Chez le propriétaire : prendre une cartouche à la main (affichée tout de suite, l'hôte confirme), la glisser
    /// dans la fenêtre de chargement du fusil à pompe tenu par l'autre main (entrée automatique à
    /// <see cref="BandolierLayout.LoadReach"/>), ou la relâcher : rendue près de la bande, perdue ailleurs.
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class ShellBandolier : NetworkBehaviour
    {
        /// <summary>Prise affichée sans confirmation de l'hôte au-delà de ce délai : abandonnée (refus).</summary>
        public const float PendingTimeout = 0.5f;
        /// <summary>Cartouche relâchée ou chargée encore tenue dans le miroir au-delà de ce délai : réaffichée.</summary>
        public const float ReleaseTimeout = 1f;

        /// <summary>Bande (origine au centre) ; enfants « Loop0..7 » : la cartouche de chaque passant.</summary>
        public GameObject Belt;
        /// <summary>Cartouche tenue en main (origine au centre, axe sur z).</summary>
        public GameObject Shell;

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerMagazines _mags;
        PlayerLoadout _loadout;
        WeaponRig _rig;
        ChestRig _chest;

        readonly bool[] _pending = new bool[2];
        readonly float[] _pendingSince = new float[2];
        readonly bool[] _released = new bool[2];
        readonly float[] _releasedAt = new float[2];
        readonly GameObject[] _handShells = new GameObject[2];
        Transform _belt;
        readonly Transform[] _loops = new Transform[BandolierLayout.Capacity];

        /// <summary>Bande posée sur la hanche (tests).</summary>
        public Transform BeltView => _belt;

        /// <summary>Cartouche affichée dans cette main (tests), ou null.</summary>
        public GameObject HandShell(HandSide hand) => _handShells[(int)hand];

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            _mags = GetComponent<PlayerMagazines>();
            _loose = GetComponent<LooseRounds>();
            _loadout = GetComponent<PlayerLoadout>();
            _rig = GetComponent<WeaponRig>();
            _chest = GetComponent<ChestRig>();
        }

        public override void OnNetworkSpawn()
        {
        }

        public override void OnNetworkDespawn()
        {
            if (_belt) Destroy(_belt.gameObject);
            _belt = null;
            for (int i = 0; i < 2; i++) if (_handShells[i]) Destroy(_handShells[i]);
        }

        static HandSide Other(HandSide hand) => hand == HandSide.Left ? HandSide.Right : HandSide.Left;

        bool Creative => _mags && _mags.Mirror.Settings.Mode == GameMode.Creative;

        BodyFit Fit => _holsters ? _holsters.Fit : BodyFit.Default;

        Pose BeltPose()
        {
            var yaw = _holsters ? _holsters.BodyYaw : Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f);
            float eye = _holsters ? _holsters.EyeHeight : HolsterLayout.StandingEyeHeight;
            return BandolierLayout.Pose(_avatar.Head.position, yaw, eye > 0.01f ? eye : HolsterLayout.StandingEyeHeight, Fit);
        }

        LooseRounds _loose;

        bool HandHoldsWeapon(HandSide hand) => _loadout && _loadout.Hands.Value.Holds(hand);

        /// <summary>
        /// Cette main tient une cartouche, telle qu'affichée : celle du miroir (sauf si elle vient d'être relâchée ou
        /// chargée), sinon la prise en attente (propriétaire).
        /// </summary>
        public bool Holds(HandSide hand)
        {
            if (!_mags) return false;
            int i = (int)hand;
            if (_pending[i]) return true;
            return _mags.Mirror.ShellInHand(hand) && !(_released[i] && Time.time - _releasedAt[i] < ReleaseTimeout);
        }

        int PendingTakes => (_pending[0] && !_pickedPending[0] && !_mags.Mirror.ShellInHand(HandSide.Left) ? 1 : 0)
            + (_pending[1] && !_pickedPending[1] && !_mags.Mirror.ShellInHand(HandSide.Right) ? 1 : 0);

        /// <summary>Propriétaire : la main prend une cartouche à la bande. Refusé si elle tient l'arme, un chargeur, une cartouche.</summary>
        public bool TryTake(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !_mags || !_avatar.Head || HandHoldsWeapon(hand) || Holds(hand)) return false;
            if (_chest && _chest.Carries(hand)) return false;
            if (!BandolierLayout.InReach(palm, BeltPose(), Fit)) return false;
            if (!Creative && _mags.Mirror.ChestShells - PendingTakes <= 0) return false;
            int i = (int)hand;
            _pending[i] = true;
            _pendingSince[i] = Time.time;
            _released[i] = false;
            _pickedPending[i] = false;
            _mags.RequestTakeShell(hand);
            ShowInHand(hand);
            Haptics.Pulse(hand, 0.3f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.4f);
            return true;
        }

        /// <summary>
        /// Propriétaire : la main vient de ramasser au sol une cartouche (éjectée par la pompe) ; elle est montrée tenue
        /// en attendant l'hôte, comme une prise sur la bande (sans en retirer).
        /// </summary>
        public void HoldPicked(HandSide hand)
        {
            int i = (int)hand;
            _pending[i] = true;
            _pendingSince[i] = Time.time;
            _released[i] = false;
            _pickedPending[i] = true;
            ShowInHand(hand);
        }

        /// <summary>Prise en attente venue du sol : elle ne se compte pas dans les cartouches retirées de la bande.</summary>
        readonly bool[] _pickedPending = new bool[2];

        /// <summary>Propriétaire : la main relâche sa cartouche ; près de la bande, rendue, sinon elle tombe (ramassable).</summary>
        public bool Release(HandSide hand, Vector3 velocity)
        {
            if (!IsOwner || !_mags || !Holds(hand)) return false;
            int i = (int)hand;
            var palm = _avatar.Hand(hand) ? _avatar.Hand(hand).position : transform.position;
            bool onBelt = _avatar.Head && BandolierLayout.InReach(palm, BeltPose(), Fit);
            var held = _handShells[i] && _handShells[i].activeSelf ? _handShells[i].transform : null;
            var from = held ? held.position : palm;
            // Hors de la bande : elle tombe, ramassable (montrée tout de suite, numéro passé à l'hôte).
            ushort id = !onBelt && _loose ? _loose.DropShown(AmmoType.Shell12, from, held ? held.rotation : Quaternion.identity, velocity) : (ushort)0;
            _mags.RequestReleaseShell(hand, onBelt, id, from, velocity);
            Forget(hand);
            Haptics.Pulse(hand, 0.2f, 0.02f);
            ManeuverSounds.Play(this, SoundId.WeaponRelease, palm, 0.4f);
            return true;
        }

        /// <summary>
        /// Propriétaire (R4) : la main lâche sa cartouche ailleurs que par <see cref="Release"/> (rangée dans le sac) :
        /// elle disparaît tout de suite, sans message à l'hôte (l'appelant envoie le sien).
        /// </summary>
        public void HandOff(HandSide hand)
        {
            if (IsOwner && Holds(hand)) Forget(hand);
        }

        /// <summary>La cartouche de cette main n'est plus affichée en attendant que l'hôte la retire du miroir.</summary>
        void Forget(HandSide hand)
        {
            int i = (int)hand;
            _pending[i] = _pickedPending[i] = false;
            _released[i] = true;
            _releasedAt[i] = Time.time;
            if (_handShells[i]) _handShells[i].SetActive(false);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head || !_mags) return;
            if (IsOwner) UpdateOwner();
            PoseBelt();
            foreach (HandSide hand in new[] { HandSide.Left, HandSide.Right })
            {
                if (Holds(hand)) ShowInHand(hand);
                else if (_handShells[(int)hand]) _handShells[(int)hand].SetActive(false);
            }
        }

        /// <summary>Propriétaire : prises confirmées ou abandonnées, relâchers confirmés, entrée auto dans le tube.</summary>
        void UpdateOwner()
        {
            for (int i = 0; i < 2; i++)
            {
                var hand = (HandSide)i;
                bool inMirror = _mags.Mirror.ShellInHand(hand);
                if (_pending[i] && (inMirror || Time.time - _pendingSince[i] > PendingTimeout)) _pending[i] = _pickedPending[i] = false;
                if (_released[i] && (!inMirror || Time.time - _releasedAt[i] >= ReleaseTimeout)) _released[i] = false;
                if (Holds(hand)) TryLoad(hand);
            }
        }

        /// <summary>
        /// Cartouche tenue près de la fenêtre de chargement du fusil à pompe que tient l'autre main, tube pas plein :
        /// elle entre (l'hôte confirme), la main est vide.
        /// </summary>
        void TryLoad(HandSide hand)
        {
            var v = _rig ? _rig.Current : null;
            if (!v || !v.LoadingPort || v.Item.IsNone || !HandHoldsWeapon(Other(hand)) || HandHoldsWeapon(hand)) return;
            if (WeaponCatalog.Get(v.Id).Feed != FeedKind.TubeShells) return;
            var palm = _avatar.Hand(hand);
            if (!palm || Vector3.Distance(palm.position, v.LoadingPort.position) > BandolierLayout.LoadReach) return;
            var c = _mags.Mirror.Chamber(v.Item);
            if (c == null || c.TubeRounds >= MagazineLedger.TubeCapacity(v.Id)) return;
            _mags.RequestLoadShell(v.Item, hand);
            Forget(hand);
            ManeuverSounds.Play(this, SoundId.ShellInsert, v.LoadingPort.position, 0.8f);
            Haptics.Pulse(hand, 0.35f, 0.03f);
            Haptics.Pulse(Other(hand), 0.25f, 0.03f);
        }

        void PoseBelt()
        {
            if (!Belt) return;
            if (!_belt)
            {
                _belt = Instantiate(Belt, transform).transform;
                _belt.name = "Bandolier";
                StripColliders(_belt.gameObject);
                int n = 0;
                foreach (Transform t in _belt)
                    if (t.name.StartsWith("Loop") && n < _loops.Length) _loops[n++] = t;
            }
            var pose = BeltPose();
            _belt.SetPositionAndRotation(pose.position, pose.rotation);
            int shells = IsOwner && !Creative ? _mags.Mirror.ChestShells - PendingTakes : _mags.Mirror.ChestShells;
            int shown = BandolierLayout.Shown(shells, _mags.Mirror.Settings.Mode);
            for (int i = 0; i < _loops.Length; i++)
                if (_loops[i] && _loops[i].gameObject.activeSelf != (i < shown)) _loops[i].gameObject.SetActive(i < shown);
        }

        void ShowInHand(HandSide hand)
        {
            int i = (int)hand;
            if (!Shell) return;
            if (!_handShells[i])
            {
                _handShells[i] = Instantiate(Shell, transform);
                _handShells[i].name = "HeldShell " + hand;
                StripColliders(_handShells[i]);
            }
            var frame = _avatar.GripFrame(hand);
            _handShells[i].SetActive(true);
            _handShells[i].transform.SetPositionAndRotation(frame.position, frame.rotation);
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }
    }
}
