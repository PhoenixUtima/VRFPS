using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Armes rangées sur le corps (dos gauche / droit, cuisse), visibles chez tous les joueurs d'après l'état partagé.
    /// Le repère du corps est déduit de la tête (cap avec zone morte). La hauteur des yeux au-dessus du sol (accroupi,
    /// assis) vient de <see cref="VRFPS.Player.BodyHeight"/> (mesurée chez le propriétaire, partagée), pour placer l'étui de cuisse.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class HolsterRig : NetworkBehaviour
    {
        /// <summary>Modèle de l'étui de cuisse, construit dans le repère du pistolet (le pistolet rangé s'y emboîte).</summary>
        public GameObject ThighHolster;

        Transform _thighHolster;
        /// <summary>Étui porté (null tant que le joueur n'est pas apparu ou sans modèle).</summary>
        public Transform ThighHolsterView => _thighHolster;

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        PlayerMagazines _mags;
        WeaponRig _rig;
        OpticMount _mount;
        float _bodyYaw;
        bool _yawReady;
        readonly HeadHeading _heading = new HeadHeading();
        float _yawTime;
        VRFPS.Player.BodyHeight _height;
        PlayerBody _body;

        /// <summary>
        /// Hauteur des yeux ramenée à un joueur de référence (debout = <see cref="HolsterLayout.StandingEyeHeight"/>) :
        /// le rapport à la hauteur debout du joueur (calibrée) dit s'il est accroupi. Lue sur <see cref="VRFPS.Player.BodyHeight"/>.
        /// </summary>
        public float EyeHeight => _height ? _height.EyeHeight : HolsterLayout.StandingEyeHeight;
        // Réglages personnels de la page Joueur (seules leurs valeurs comptent) : vus par tous, pour poser l'étui et le
        // plastron de chacun au bon endroit.
        readonly NetworkVariable<SessionSettingsNet> _personal = new NetworkVariable<SessionSettingsNet>(
            new SessionSettingsNet(SessionValues.Defaults), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Tête penchée de côté au clavier ou au doigt (cm, + à droite) : les autres voient le buste s'incliner au lieu d'un pas de côté.</summary>
        readonly NetworkVariable<sbyte> _asideNet = new NetworkVariable<sbyte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        float _aside;
        /// <summary>De combien la tête est penchée de côté (m, + à droite).</summary>
        public float Aside => _aside;

        /// <summary>Propriétaire : se penche de tant (m).</summary>
        public void LeanAside(float meters)
        {
            if (!IsSpawned || !IsOwner) return;
            _aside = meters;
            var cm = (sbyte)Mathf.RoundToInt(meters * 100f);
            if (cm != _asideNet.Value && (cm == 0 || Mathf.Abs(cm - _asideNet.Value) >= 3)) _asideNet.Value = cm;
        }

        /// <summary>En joue (clavier et doigt) : les autres voient la crosse se caler dans l'épaule. Au casque, les vraies mains et la vraie tête.</summary>
        readonly NetworkVariable<bool> _aimNet = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        float _aim;
        float AimSeconds => WeaponWeight.AimSeconds((_rig.ViewIn(HandSide.Right) ?? _rig.ViewIn(HandSide.Left)) is WeaponView v && v ? v.Id : WeaponId.Pistol);
        /// <summary>Crosse à l'épaule, 0 à 1.</summary>
        public float Shouldered => CheekWeld.Gun(_aim);

        /// <summary>Propriétaire : en joue à ce point, et s'il y monte ou en revient.</summary>
        public void Shoulder(float aim, bool up)
        {
            if (!IsSpawned || !IsOwner) return;
            _aim = aim;
            if (_aimNet.Value != up) _aimNet.Value = up;
        }

        /// <summary>Allongé (clavier et doigt) : on ne peut pas le deviner de la hauteur de la tête.</summary>
        readonly NetworkVariable<bool> _proneNet = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        float _prone, _slope, _crawled;
        Vector3 _proneAt;
        static readonly RaycastHit[] s_ground = new RaycastHit[8];
        /// <summary>Temps pour s'allonger ou se relever (s).</summary>
        public const float ProneSeconds = 0.55f;
        /// <summary>Corps couché : avancée du geste, pente du sol, distance rampée.</summary>
        public Lying Lying => _prone > 0f ? new Lying(Mathf.SmoothStep(0f, 1f, _prone), _slope, _crawled) : default;

        /// <summary>Propriétaire : s'allonge ou se relève.</summary>
        public void Lie(bool on)
        {
            if (IsSpawned && IsOwner && _proneNet.Value != on) _proneNet.Value = on;
        }

        void StepProne()
        {
            _prone = Mathf.MoveTowards(_prone, _proneNet.Value ? 1f : 0f, Time.deltaTime / ProneSeconds);
            if (_prone <= 0f) { _slope = _crawled = 0f; _proneAt = _avatar.Head.position; return; }
            var head = _avatar.Head.position;
            var moved = Vector3.ProjectOnPlane(head - _proneAt, Vector3.up);
            _proneAt = head;
            if (moved.magnitude < 0.5f) _crawled += Vector3.Dot(moved, BodyYaw * Vector3.forward) < -0.001f ? -moved.magnitude : moved.magnitude;
            float slope = _slope;
            if (GroundAt(head) is float here && GroundAt(head + BodyYaw * Vector3.back * LyingLength) is float there)
                slope = Mathf.Atan2(here - there, LyingLength) * Mathf.Rad2Deg;
            _slope = Mathf.Lerp(_slope, Mathf.Clamp(slope, -Lying.MaxSlope, Lying.MaxSlope), 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        const float LyingLength = 1.3f;

        /// <summary>Sol sous ce point : le décor seulement ; null : rien à cette hauteur.</summary>
        float? GroundAt(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.35f, Vector3.down, s_ground, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float? best = null;
            for (int i = 0; i < n; i++)
            {
                var c = s_ground[i].collider;
                if (c is CharacterController || (c.attachedRigidbody && !c.attachedRigidbody.isKinematic) || c.transform.IsChildOf(transform)) continue;
                if (!best.HasValue || s_ground[i].point.y > best.Value) best = s_ground[i].point.y;
            }
            return best;
        }

        /// <summary>Corps du joueur réglé au menu (main forte, place et sensibilité du plastron et de l'étui).</summary>
        public BodyFit Fit => BodyFit.From(_personal.Value.Values);
        /// <summary>Gaucher (réglage personnel du menu ≡) : étui de cuisse à gauche, vu ainsi par tous.</summary>
        public bool LeftHanded => Personal(SettingId.LeftHanded) != 0;

        /// <summary>Début des clés des préférences de la machine où les réglages personnels sont gardés d'une partie à l'autre.</summary>
        public const string SavedPrefsPrefix = "VRFPS.";
        /// <summary>Début utilisé (les tests en prennent un à eux, pour ne pas toucher aux réglages du joueur).</summary>
        public static string PrefsPrefix = SavedPrefsPrefix;
        public const string SavedHandednessKey = SavedPrefsPrefix + "LeftHanded";
        public static string HandednessKey => PrefKey(SettingId.LeftHanded);
        public static string PrefKey(SettingId id) => PrefsPrefix + id;

        /// <summary>Supprime les réglages personnels gardés (tests).</summary>
        public static void DeleteSavedPersonal()
        {
            for (int i = 0; i < SessionValues.Count; i++)
                if (SessionRules.IsPersonal((SettingId)i)) PlayerPrefs.DeleteKey(PrefKey((SettingId)i));
        }

        public int Personal(SettingId id) => _personal.Value.Values.Get(id);

        /// <summary>Propriétaire seulement ; gardé sur la machine pour les parties suivantes.</summary>
        public void SetPersonal(SettingId id, int value)
        {
            if (!IsSpawned || !IsOwner || !SessionRules.IsPersonal(id)) return;
            value = SessionRules.Clamp(id, value);
            if (Personal(id) != value) _personal.Value = new SessionSettingsNet(_personal.Value.Values.With(id, value));
            if (PlayerPrefs.GetInt(PrefKey(id), SessionRules.Default(id)) != value)
            {
                PlayerPrefs.SetInt(PrefKey(id), value);
                PlayerPrefs.Save();
            }
        }

        public void SetLeftHanded(bool on) => SetPersonal(SettingId.LeftHanded, on ? 1 : 0);

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _personal.Value = new SessionSettingsNet(SessionValues.FromRaw(id =>
                SessionRules.IsPersonal(id) ? PlayerPrefs.GetInt(PrefKey(id), SessionRules.Default(id)) : SessionRules.Default(id)));
        }

        /// <summary>
        /// Hauteur des yeux debout (m, 1,4–1,9), mesurée chez le propriétaire et vue par tous ; 0 tant qu'elle ne l'est
        /// pas : échelle du corps de l'avatar (<see cref="VRFPS.Player.BodyHeight.StandingHeight"/>).
        /// </summary>
        public float StandingHeight => _height ? _height.StandingHeight : 0f;

        /// <summary>Accroupissement : 1 debout, plus petit en se baissant.</summary>
        public float StandRatio => EyeHeight / HolsterLayout.StandingEyeHeight;

        struct Shown { public WeaponView View; public WeaponSlotNet Slot; }
        readonly Dictionary<ItemId, Shown> _shown = new Dictionary<ItemId, Shown>();
        readonly List<ItemId> _gone = new List<ItemId>();

        public Quaternion BodyYaw => Quaternion.Euler(0f, _bodyYaw, 0f);

        /// <summary>Cotes du corps de ce joueur (hauteur debout partagée ; de référence tant qu'elle n'est pas mesurée).</summary>
        public BodyDims Dims => StandingHeight > 0f ? BodyDims.Scale(StandingHeight) : BodyDims.Reference;

        /// <summary>Repères du plastron, de l'étui et de la cartouchière, attachés au corps de l'avatar.</summary>
        public BodyAnchors Anchors
        {
            get
            {
                UpdateYaw();
                var h = _avatar.Head;
                return BodySolver.Anchors(new Pose(h.position, h.rotation), BodyYaw, EyeHeight, Dims, Fit.ChestOffset, _body ? _body.ShoulderTurn : 0f, _aside, Lying, _body ? _body.Seat : default, _body ? _body.Feet.Gait : default);
            }
        }

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _mags = GetComponent<PlayerMagazines>();
            _rig = GetComponent<WeaponRig>();
            _mount = GetComponent<OpticMount>();
            _height = GetComponent<VRFPS.Player.BodyHeight>();
            _body = GetComponent<PlayerBody>();
        }

        /// <summary>Étui à portée de la paume, ou null.</summary>
        public WeaponLocation? HolsterAt(Vector3 palm)
        {
            var hips = Anchors.Hips;
            return HolsterLayout.HolsterAt(palm, _avatar.Head.position, BodyYaw, hips, Fit);
        }

        public Vector3 GrabPoint(WeaponLocation holster)
        {
            var hips = Anchors.Hips;
            return HolsterLayout.GrabPoint(holster, _avatar.Head.position, BodyYaw, hips, Fit);
        }

        /// <summary>Copie affichée de cet exemplaire s'il est dans un étui.</summary>
        public WeaponView ViewFor(ItemId item) => _shown.TryGetValue(item, out var s) ? s.View : null;
        /// <summary>Nombre d'armes affichées dans les étuis.</summary>
        public int ShownCount => _shown.Count;

        void UpdateYaw()
        {
            // Appelé plusieurs fois par image : le recalage du cap n'avance que du temps vraiment écoulé.
            float head = _heading.Update(_avatar.Head.rotation, Time.time - _yawTime);
            _yawTime = Time.time;
            _bodyYaw = _yawReady ? HolsterLayout.FollowYaw(_bodyYaw, head) : head;
            _yawReady = true;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head) return;
            if (!IsOwner) _aside = Mathf.MoveTowards(_aside, _asideNet.Value * 0.01f, 1.5f * Time.deltaTime);
            if (!IsOwner) _aim = Mathf.MoveTowards(_aim, _aimNet.Value ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, AimSeconds));
            StepProne();
            var anchors = Anchors;
            PoseThighHolster(anchors.Hips);
            var net = _loadout.Loadout.Value;
            // Copies d'exemplaires qui ne sont plus dans un étui (ou plus du tout dans l'état partagé).
            _gone.Clear();
            foreach (var kv in _shown)
                if (!net.TryFind(kv.Key, out var e) || !WeaponInventory.IsHolster(e.Location)) _gone.Add(kv.Key);
            foreach (var item in _gone)
            {
                if (_shown[item].View) Destroy(_shown[item].View.gameObject);
                _shown.Remove(item);
            }
            for (int i = 0; i < net.Count; i++)
            {
                var entry = net.Entry(i);
                var loc = entry.Location;
                if (!WeaponInventory.IsHolster(loc)) continue;
                var id = entry.Model;
                var slot = entry.Slot;
                _shown.TryGetValue(entry.Item, out var s);
                var prefab = (int)id < _rig.Prefabs.Length ? _rig.Prefabs[(int)id] : null;
                if (!prefab) continue;
                if (!s.View || !s.Slot.Equals(slot))
                {
                    if (s.View) Destroy(s.View.gameObject);
                    s = new Shown { View = WeaponDisplay.BuildCopy(prefab, _mount ? _mount.Prefabs : null, slot, transform, false), Slot = slot };
                    s.View.name = "Holstered " + prefab.name;
                    s.View.Item = entry.Item;
                    VRFPS.Shop.PlayerStyle.Dress(this, s.View);
                    _shown[entry.Item] = s;
                }
                var pose = HolsterLayout.WeaponPose(loc, prefab.GripPoint ? prefab.GripPoint.localPosition : Vector3.zero,
                    _avatar.Head.position, BodyYaw, anchors.Hips, Fit, anchors.Torso);
                s.View.transform.SetPositionAndRotation(pose.position, pose.rotation);
                var chamber = _mags ? _mags.Mirror.Chamber(entry.Item) : null;
                ActionAnimator.ShowAtRest(s.View, chamber); // culasse bloquée : en arrière, même rangée
                if (s.View.Magazine)
                {
                    s.View.ShowMagazine(_mags ? _mags.Mirror.InsertedType(entry.Item, id) : WeaponCatalog.Get(id).Ammo);
                    if (_mags) s.View.ShowRounds(_mags.Mirror.LoadedRounds(entry.Item));
                }
            }
        }

        /// <summary>L'étui reste sur la cuisse, pistolet rangé ou non.</summary>
        void PoseThighHolster(Pose hips)
        {
            if (!ThighHolster) return;
            if (!_thighHolster)
            {
                _thighHolster = Instantiate(ThighHolster, transform).transform;
                _thighHolster.name = "ThighHolster";
                foreach (var c in _thighHolster.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            var pistol = (int)WeaponId.Pistol < _rig.Prefabs.Length ? _rig.Prefabs[(int)WeaponId.Pistol] : null;
            var grip = pistol && pistol.GripPoint ? pistol.GripPoint.localPosition : Vector3.zero;
            var pose = HolsterLayout.WeaponPose(WeaponLocation.Thigh, grip, _avatar.Head.position, BodyYaw, hips, Fit);
            _thighHolster.SetPositionAndRotation(pose.position, pose.rotation);
        }

        public override void OnNetworkDespawn()
        {
            if (_thighHolster) Destroy(_thighHolster.gameObject);
            _thighHolster = null;
            foreach (var s in _shown.Values) if (s.View) Destroy(s.View.gameObject);
            _shown.Clear();
        }
    }
}
