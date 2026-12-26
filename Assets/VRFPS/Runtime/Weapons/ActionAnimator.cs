using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Position de la culasse manœuvrée à la main, publiée par le propriétaire : course en millimètres (7 bits), et
    /// seuil franchi (bit 7 : la balle chambrée est déjà éjectée) ; levée du levier du verrou en degrés (E9).
    /// </summary>
    public struct ActionNet : INetworkSerializable, IEquatable<ActionNet>
    {
        const byte OpenedBit = 0x80;

        ItemId _weapon;
        byte _travelMm;
        byte _liftDeg;

        public ActionNet(ItemId weapon, float travel, bool opened = false, float lift = 0f)
        {
            _weapon = weapon;
            _travelMm = (byte)(Mathf.Clamp(Mathf.RoundToInt(travel * 1000f), 0, 127) | (opened ? OpenedBit : 0));
            _liftDeg = (byte)Mathf.Clamp(Mathf.RoundToInt(lift), 0, 255);
        }

        public ItemId Weapon => _weapon;
        public float Travel => (_travelMm & ~OpenedBit) / 1000f;
        public bool Opened => (_travelMm & OpenedBit) != 0;
        /// <summary>Levée du levier du verrou (degrés).</summary>
        public float Lift => _liftDeg;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            NetIds.Serialize(s, ref _weapon);
            s.SerializeValue(ref _travelMm);
            s.SerializeValue(ref _liftDeg);
        }

        public bool Equals(ActionNet o) => _weapon == o._weapon && _travelMm == o._travelMm && _liftDeg == o._liftDeg;
    }

    /// <summary>
    /// Pose de la pièce mobile de chaque arme tenue (glissière du pistolet), chez tous : tirée à la main (propriétaire :
    /// valeur locale, autres : <see cref="Manual"/>), sinon ouverte si la culasse est bloquée, sinon recul du dernier tir.
    /// Joue aussi chez les autres l'éjection d'une balle chambrée par une manœuvre.
    /// </summary>
    [DefaultExecutionOrder(113)] // après ActionGrip (111) et WeaponRig : la vue en main est posée
    public class ActionAnimator : NetworkBehaviour
    {
        public readonly NetworkVariable<ActionNet> Manual = new NetworkVariable<ActionNet>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        WeaponRig _rig;
        PlayerMagazines _mags;
        PlayerLoadout _loadout;
        WeaponFiring _firing;
        ItemId _localItem = ItemId.None;
        float _localTravel;
        bool _localOpened;
        float _localLift;
        /// <summary>Heure du dernier tir de chaque exemplaire (deux armes du même modèle reculent chacune de leurs tirs).</summary>
        readonly System.Collections.Generic.Dictionary<ItemId, float> _shotAt = new System.Collections.Generic.Dictionary<ItemId, float>();
        readonly System.Collections.Generic.List<ItemId> _stale = new System.Collections.Generic.List<ItemId>();

        /// <summary>Reculs joués par cette instance (tests).</summary>
        public int ShotsSeen { get; private set; }

        void Awake()
        {
            _rig = GetComponent<WeaponRig>();
            _mags = GetComponent<PlayerMagazines>();
            _loadout = GetComponent<PlayerLoadout>();
            _firing = GetComponent<WeaponFiring>();
        }

        public override void OnNetworkSpawn()
        {
            WeaponFiring.AnyShot += OnAnyShot;
            if (_firing) _firing.LocalShot += OnLocalShot;
            if (_mags) _mags.RackEjected += OnRackEjected;
        }

        public override void OnNetworkDespawn()
        {
            WeaponFiring.AnyShot -= OnAnyShot;
            if (_firing) _firing.LocalShot -= OnLocalShot;
            if (_mags) _mags.RackEjected -= OnRackEjected;
        }

        void OnLocalShot(ItemId item, WeaponId _) { if (IsOwner) Kick(item); }

        void OnAnyShot(WeaponFiring f, WeaponId id, Vector3 muzzle, Vector3 _)
        {
            if (f != _firing || IsOwner) return;
            var v = f.ViewFor(id, muzzle); // deux armes du même modèle : celle dont la bouche a tiré
            Kick(v ? v.Item : ItemId.None);
        }

        void Kick(ItemId item)
        {
            float now = Time.time;
            _stale.Clear();
            foreach (var kv in _shotAt) if (now - kv.Value > 1f) _stale.Add(kv.Key); // recul fini depuis longtemps
            foreach (var k in _stale) _shotAt.Remove(k);
            if (!item.IsNone) _shotAt[item] = now;
            ShotsSeen++;
        }

        /// <summary>Autres joueurs : la manœuvre du propriétaire a éjecté une balle chambrée.</summary>
        void OnRackEjected(ItemId weapon, bool spent)
        {
            var v = _rig ? _rig.Current : null;
            if (IsOwner || !v || v.Item != weapon || !FxManager.Instance) return;
            if (spent) FxManager.Instance.EjectSpent(v, v.Id);
            else FxManager.Instance.EjectRound(v, v.Id);
        }

        /// <summary>
        /// Propriétaire : la main tient la pièce à cette course (<see cref="ItemId.None"/> : lâchée) ; <paramref name="opened"/> :
        /// le seuil a été franchi (balle éjectée) ; <paramref name="lift"/> : levée du levier du verrou (degrés).
        /// </summary>
        public void SetManual(ItemId weapon, float travel, bool opened = false, float lift = 0f)
        {
            if (!IsOwner) return;
            _localItem = weapon;
            _localTravel = travel;
            _localOpened = opened;
            _localLift = weapon.IsNone ? 0f : lift;
            var n = new ActionNet(weapon, weapon.IsNone ? 0f : travel, opened && !weapon.IsNone, _localLift);
            if (IsSpawned && !Manual.Value.Equals(n)) Manual.Value = n;
        }

        /// <summary>Recul au tir : la glissière part en butée, y reste 0,02 s, puis revient en 0,05 s. Armes manœuvrables seulement.</summary>
        public static float RecoilTravel(WeaponId id, float sinceShot)
        {
            if (!ActionRules.ByHand(id) || ActionRules.CyclesByHand(id) || sinceShot < 0f) return 0f; // la pompe ne recule pas au tir
            float max = ActionRules.For(id).MaxTravel;
            if (sinceShot <= 0.02f) return max;
            if (sinceShot < 0.07f) return max * (1f - (sinceShot - 0.02f) / 0.05f);
            return 0f;
        }

        bool IsManual(WeaponView v) => IsOwner ? _localItem == v.Item : Manual.Value.Weapon == v.Item;

        /// <summary>
        /// Contrôle de chambre : glissière (ou pompe) entrouverte à la main sans avoir franchi le seuil, avec une balle
        /// chambrée ou une douille tirée (fusil à pompe : vue dans la fenêtre d'éjection). Aussi : balle posée à la main
        /// dans la chambre, culasse encore ouverte (2026-12-10).
        /// </summary>
        public bool ShowsChamberedRound(WeaponView v)
        {
            var c = _mags ? _mags.Mirror.Chamber(v.Item) : null;
            if (c != null && c.Chambered && c.BoltLocked) return true;
            if (!IsManual(v)) return false;
            bool opened = IsOwner ? _localOpened : Manual.Value.Opened;
            return !opened && c != null && (c.Chambered || c.Spent) && TravelOf(v) > ActionRules.HomeEpsilon;
        }

        /// <summary>Course affichée de la pièce mobile de cette vue.</summary>
        public float TravelOf(WeaponView v)
        {
            if (IsManual(v)) return IsOwner ? _localTravel : Manual.Value.Travel;
            var c = _mags ? _mags.Mirror.Chamber(v.Item) : null;
            if (c != null && c.BoltLocked) return ActionRules.For(v.Id).MaxTravel;
            return RecoilTravel(v.Id, _shotAt.TryGetValue(v.Item, out var at) ? Time.time - at : -1f);
        }

        /// <summary>Levée affichée du levier du verrou de cette vue (0 : rabaissé).</summary>
        public float LiftOf(WeaponView v)
        {
            if (!IsManual(v)) return 0f;
            return IsOwner ? _localLift : Manual.Value.Lift;
        }

        /// <summary>
        /// Pose la pièce mobile : poignée/glissière, levier du verrou, culasse vue dans la fenêtre (aussi pour les photos et
        /// les tests de maillage).
        /// </summary>
        public static void Place(WeaponView v, float handle, float travel, float lift)
        {
            v.ActionMoving.localPosition = v.ActionAxis * handle;
            if (v.TiltingBarrel)
            {
                var (back, deg) = BarrelTilt.Pose(travel);
                v.TiltingBarrel.localPosition = v.BarrelRest + v.ActionAxis * back;
                v.TiltingBarrel.localRotation = Quaternion.Euler(-deg, 0f, 0f); // arrière vers le bas, bouche un peu relevée
            }
            if (v.BoltLift) v.BoltLift.localRotation = Quaternion.Euler(0f, 0f, lift);
            if (v.EjectionBolt && v.EjectionBoltBody)
            {
                // Culasse de la fenêtre : translation de la course ; verrou du précision : tourne avec le levier autour de
                // l'axe du canon (cannelures et tenons suivent).
                var turn = Quaternion.identity;
                var axis = Vector3.zero;
                if (v.BoltLift)
                {
                    turn = Quaternion.Euler(0f, 0f, lift);
                    axis = v.EjectionBolt.InverseTransformPoint(v.BoltLift.position);
                    axis.z = 0f;
                }
                v.EjectionBoltBody.localRotation = turn;
                v.EjectionBoltBody.localPosition = axis - turn * axis + v.ActionAxis * Mathf.Max(0f, travel);
                if (v.ChamberRound)
                    v.ChamberRound.transform.localPosition = v.ChamberRoundRest - v.ActionAxis * EjectionPort.RoundShift(travel, v.EjectionPortLength);
            }
        }

        /// <summary>
        /// Copie immobile (au sol, à l'étui) : pièce mobile au repos, ou en arrière si la culasse est bloquée
        /// (le levier d'armement, lui, reste en avant). Retour casque 2026-12-10.
        /// </summary>
        public static void ShowAtRest(WeaponView v, ChamberState c)
        {
            if (!v || !v.ActionMoving) return;
            float travel = c != null && c.BoltLocked ? ActionRules.For(v.Id).MaxTravel : 0f;
            Place(v, v.HandleStaysForward ? 0f : travel, travel, 0f);
        }

        bool _opened;

        void LateUpdate()
        {
            if (!IsSpawned || !_rig) return;
            foreach (var v in _rig.Views) Animate(v);
            if (!_opened) return;
            _opened = false;
            _loadout.Publish();
        }

        /// <summary>Volet de la fenêtre : la culasse qui recule l'ouvre, à la main ou au tir ; le propriétaire le retient pour tous.</summary>
        void StepCover(WeaponView v, float travel)
        {
            bool known = _loadout && _loadout.Loadout.Value.TryFind(v.Item, out var e) && e.Slot.PortOpen;
            bool open = known || travel > 0.004f || _shotAt.ContainsKey(v.Item);
            v.Cover.Show(v.Item, open);
            if (!open || known || !IsOwner || !_loadout || !_loadout.Inventory.Contains(v.Item)) return;
            _loadout.Inventory.Get(v.Item).PortOpen = _opened = true; // publié une fois toutes les vues posées
        }

        void Animate(WeaponView v)
        {
            if (!v || !v.ActionMoving || v.Item.IsNone) return;
            if (v.Selector && _loadout && _loadout.Loadout.Value.TryFind(v.Item, out var entry)) v.Selector.Set(entry.Slot.Mode); // chez tous
            float travel = TravelOf(v);
            if (v.Cover) StepCover(v, travel);
            float handle = travel;
            if (v.HandleStaysForward)
            {
                // Levier d'armement : il ne suit que la main ; la culasse (fenêtre) suit aussi le recul et le blocage.
                handle = IsManual(v) ? (IsOwner ? _localTravel : Manual.Value.Travel) : 0f;
                var c = _mags ? _mags.Mirror.Chamber(v.Item) : null;
                if (c != null && c.BoltLocked) travel = Mathf.Max(travel, ActionRules.For(v.Id).MaxTravel);
            }
            Place(v, handle, travel, LiftOf(v));
            if (v.ChamberRound)
            {
                bool show = ShowsChamberedRound(v);
                if (v.ChamberRound.activeSelf != show) v.ChamberRound.SetActive(show);
            }
        }
    }
}
