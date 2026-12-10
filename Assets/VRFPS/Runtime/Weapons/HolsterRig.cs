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
    /// assis) est mesurée chez le propriétaire dans son rig XR et partagée, pour placer l'étui de cuisse.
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
        Transform _xrOrigin;
        float _nextOriginSearch;
        float _standing;

        readonly NetworkVariable<float> _eyeHeight = new NetworkVariable<float>(HolsterLayout.StandingEyeHeight,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>
        /// Hauteur des yeux ramenée à un joueur de référence (debout = <see cref="HolsterLayout.StandingEyeHeight"/>) :
        /// le rapport à la hauteur debout du joueur (calibrée) dit s'il est accroupi. À partager avec l'avatar.
        /// </summary>
        public float EyeHeight => _eyeHeight.Value;
        // Réglages personnels de la page Joueur (seules leurs valeurs comptent) : vus par tous, pour poser l'étui et le
        // plastron de chacun au bon endroit.
        readonly NetworkVariable<SessionSettingsNet> _personal = new NetworkVariable<SessionSettingsNet>(
            new SessionSettingsNet(SessionValues.Defaults), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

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
        /// Hauteur des yeux debout mesurée chez le propriétaire (m, 1,4–1,9), 0 tant qu'elle ne l'est pas et chez les
        /// autres joueurs (non partagée) : échelle du corps de l'avatar.
        /// </summary>
        public float StandingHeight => _standing;

        /// <summary>Accroupissement : 1 debout, plus petit en se baissant.</summary>
        public float StandRatio => _eyeHeight.Value / HolsterLayout.StandingEyeHeight;

        struct Shown { public WeaponView View; public WeaponSlotNet Slot; }
        readonly Dictionary<ItemId, Shown> _shown = new Dictionary<ItemId, Shown>();
        readonly List<ItemId> _gone = new List<ItemId>();

        public Quaternion BodyYaw => Quaternion.Euler(0f, _bodyYaw, 0f);

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _mags = GetComponent<PlayerMagazines>();
            _rig = GetComponent<WeaponRig>();
            _mount = GetComponent<OpticMount>();
        }

        /// <summary>Étui à portée de la paume, ou null.</summary>
        public WeaponLocation? HolsterAt(Vector3 palm)
        {
            UpdateYaw();
            return HolsterLayout.HolsterAt(palm, _avatar.Head.position, BodyYaw, EyeHeight, Fit);
        }

        public Vector3 GrabPoint(WeaponLocation holster)
        {
            UpdateYaw();
            return HolsterLayout.GrabPoint(holster, _avatar.Head.position, BodyYaw, EyeHeight, Fit);
        }

        /// <summary>Copie affichée de cet exemplaire s'il est dans un étui.</summary>
        public WeaponView ViewFor(ItemId item) => _shown.TryGetValue(item, out var s) ? s.View : null;
        /// <summary>Nombre d'armes affichées dans les étuis.</summary>
        public int ShownCount => _shown.Count;

        void UpdateYaw()
        {
            float head = HolsterLayout.HeadYaw(_avatar.Head.rotation);
            _bodyYaw = _yawReady ? HolsterLayout.FollowYaw(_bodyYaw, head) : head;
            _yawReady = true;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head) return;
            UpdateYaw();
            MeasureEyeHeight();
            PoseThighHolster();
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
                    _shown[entry.Item] = s;
                }
                var pose = HolsterLayout.WeaponPose(loc, prefab.GripPoint ? prefab.GripPoint.localPosition : Vector3.zero,
                    _avatar.Head.position, BodyYaw, EyeHeight, Fit);
                s.View.transform.SetPositionAndRotation(pose.position, pose.rotation);
                var chamber = _mags ? _mags.Mirror.Chamber(entry.Item) : null;
                ActionAnimator.ShowAtRest(s.View, chamber); // culasse bloquée : en arrière, même rangée
                if (s.View.Magazine)
                {
                    bool inserted = chamber == null || !chamber.Inserted.IsNone;
                    if (s.View.Magazine.activeSelf != inserted) s.View.Magazine.SetActive(inserted);
                }
            }
        }

        /// <summary>
        /// Propriétaire : hauteur des yeux dans le rig XR (son origine est au sol), rapportée à sa hauteur debout (la
        /// plus haute observée, bornée 1,4–1,9 m), partagée au-delà de 2 cm.
        /// </summary>
        void MeasureEyeHeight()
        {
            if (!IsOwner) return;
            if (!_xrOrigin)
            {
                if (Time.unscaledTime < _nextOriginSearch) return;
                _nextOriginSearch = Time.unscaledTime + 1f;
                var loco = FindAnyObjectByType<VRFPS.Player.RigLocomotion>();
                if (!loco) return;
                _xrOrigin = loco.transform;
            }
            float h = _xrOrigin.InverseTransformPoint(_avatar.Head.position).y;
            _standing = Mathf.Clamp(Mathf.Max(_standing, h), 1.4f, 1.9f);
            float normalized = HolsterLayout.StandingEyeHeight * h / _standing;
            if (Mathf.Abs(normalized - _eyeHeight.Value) > 0.02f) _eyeHeight.Value = normalized;
        }

        /// <summary>L'étui reste sur la cuisse, pistolet rangé ou non.</summary>
        void PoseThighHolster()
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
            var pose = HolsterLayout.WeaponPose(WeaponLocation.Thigh, grip, _avatar.Head.position, BodyYaw, EyeHeight, Fit);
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
