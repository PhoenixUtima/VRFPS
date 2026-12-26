using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// E4, puits de chargeur de l'arme tenue. Chez le propriétaire : la main libre saisit le chargeur engagé (zone
    /// <see cref="WeaponView.MagZone"/>) et le sort si l'arme est en SÉCU ou si le chargeur est vide ; un chargeur
    /// compatible tenu près de l'entrée allume le puits, et s'emboîte tout seul à moins de
    /// <see cref="MagWellLayout.InsertReach"/> et <see cref="MagWellLayout.InsertAngleDeg"/>. Affiché tout de suite,
    /// l'hôte confirme. Chez tous : le chargeur de l'arme en main n'est visible que s'il est engagé.
    /// </summary>
    [DefaultExecutionOrder(112)] // après ChestRig : le chargeur tenu est déjà posé dans la main
    public class MagWellHands : NetworkBehaviour
    {
        PlayerAvatar _avatar;
        ChestRig _chest;
        PlayerMagazines _mags;
        PlayerLoadout _loadout;
        WeaponRig _rig;

        /// <summary>Retrait ou insertion envoyé à l'hôte, affiché en attendant le miroir.</summary>
        ItemId _predItem = ItemId.None;
        bool _predInserted;
        AmmoType _predType;
        float _predAt;

        /// <summary>
        /// Chargeur que cette main vient de sortir : encore dans le puits, il ne s'y réemboîte qu'après en être sorti
        /// au-delà de <see cref="MagWellLayout.GlowReach"/>.
        /// </summary>
        readonly bool[] _mustLeave = new bool[2];

        /// <summary>Puits de l'arme en main allumé (propriétaire).</summary>
        public bool IsWellLit { get; private set; }

        ShellBandolier _shells;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _chest = GetComponent<ChestRig>();
            _mags = GetComponent<PlayerMagazines>();
            _loadout = GetComponent<PlayerLoadout>();
            _rig = GetComponent<WeaponRig>();
            _shells = GetComponent<ShellBandolier>();
        }

        static HandSide Other(HandSide hand) => hand == HandSide.Left ? HandSide.Right : HandSide.Left;

        bool Holds(HandSide hand) => _loadout && _loadout.Hands.Value.Holds(hand);

        /// <summary>Un chargeur est engagé dans cette arme : prédiction du propriétaire, sinon miroir (arme inconnue : oui).</summary>
        public bool IsInserted(ItemId item)
        {
            var c = _mags ? _mags.Mirror.Chamber(item) : null;
            bool mirror = c == null || !c.Inserted.IsNone;
            if (IsOwner && _predItem == item)
            {
                if (mirror == _predInserted || Time.time - _predAt >= ChestRig.ReleaseTimeout) _predItem = ItemId.None;
                else return _predInserted;
            }
            return mirror;
        }

        void Predict(ItemId item, bool inserted)
        {
            _predItem = item;
            _predInserted = inserted;
            _predAt = Time.time;
        }

        /// <summary>Arme tenue par l'autre main et sa vue, si elle a un puits.</summary>
        WeaponView WeaponForOtherHand(HandSide hand)
        {
            if (!_rig || Holds(hand) || !Holds(Other(hand))) return null;
            var v = _rig.Current;
            return v && v.MagWell && !v.Item.IsNone ? v : null;
        }

        /// <summary>
        /// Propriétaire : la main saisit le chargeur engagé dans l'arme de l'autre main et le sort. Refusé si elle tient
        /// l'arme ou un chargeur, hors de la zone ou sans chargeur engagé. Encore garni et hors SÉCU : au casque, la main d'appui se pose souvent
        /// là ; il faut un geste net, serrer puis tirer d'un coup vers le bas (<see cref="StepTug"/>).
        /// </summary>
        public bool TryTakeOut(HandSide hand, Vector3 palm) => (!OnDemand || Wanted) && TakeOut(hand, palm, Wanted);

        bool TakeOut(HandSide hand, Vector3 palm, bool sure)
        {
            if (!IsOwner || !IsSpawned || !_mags || !_chest || _chest.Carries(hand)) return false;
            if (_shells && _shells.Holds(hand)) return false; // cartouche en main (E8)
            var view = WeaponForOtherHand(hand);
            if (!view || !view.MagZone || (!_tugging && !Wanted && WeaponView.SurfaceDistance(view.MagZone, palm) > GripModel.ContactTolerance)) return false;
            var item = view.Item;
            if (!IsInserted(item)) return false;
            var chamber = _mags.Mirror.Chamber(item);
            if (chamber == null) return false;
            MagazineState mag = null;
            foreach (var m in _mags.Mirror.Magazines) if (m.Id == chamber.Inserted) mag = m;
            if (mag == null) return false;
            bool safe = _loadout.Inventory.Contains(item) && _loadout.Inventory.Get(item).Mode == FireMode.Safe;
            if (mag.Rounds > 0 && !safe && !sure) { _tug[(int)hand] = item; _tugFrom[(int)hand] = palm - view.transform.position; return false; }
            _chest.ShowInHand(hand, mag, palm);
            _mags.RequestTakeFromWeapon(item, hand);
            Predict(item, false);
            _mustLeave[(int)hand] = true;
            view.ShowMagazine(null);
            Haptics.Pulse(hand, 0.3f, 0.03f);
            ManeuverSounds.Play(this, MagOut(view.Id), palm, 0.8f);
            return true;
        }

        /// <summary>Écran et doigt : le chargeur ne sort que par le geste du rechargement (<see cref="Wanted"/>), jamais par la main d'appui.</summary>
        public bool OnDemand, Wanted;
        /// <summary>Écran et doigt : on regarde le chargeur sorti ; passer près du puits ne le remet pas.</summary>
        public bool Shut;
        readonly ItemId[] _tug = new ItemId[2];
        readonly Vector3[] _tugFrom = new Vector3[2];
        bool _tugging;

        /// <summary>Main fermée sur un chargeur garni : tirée d'un coup sec vers le bas du puits, elle le sort et lâche l'appui.</summary>
        void StepTug(HandSide hand)
        {
            int i = (int)hand;
            if (_tug[i].IsNone) return;
            var view = Holds(Other(hand)) && _rig ? _rig.Current : null; // cette main peut être déjà à l'appui sous l'arme
            if (!_hands) _hands = GetComponent<VRFPS.Player.HandInteraction>();
            if (!_hands || !_hands.GripHeld(hand) || !view || view.Item != _tug[i]) { _tug[i] = ItemId.None; return; }
            var palm = _avatar.Hand(hand).position;
            var down = -view.MagWell.up;
            float moved = Vector3.Dot(palm - view.transform.position - _tugFrom[i], down);
            float speed = Vector3.Dot(_hands.PalmVelocity(hand) - _hands.PalmVelocity(Other(hand)), down);
            if (!MagWellLayout.Tugged(moved, speed)) return;
            _tug[i] = ItemId.None;
            _hands.LetGoToTake(hand);
            _tugging = true;
            TakeOut(hand, palm, true);
            _tugging = false;
        }

        VRFPS.Player.HandInteraction _hands;

        void LateUpdate()
        {
            if (!IsSpawned || !_mags || !_rig) return;
            var view = _rig.Current;
            if (IsOwner) { StepTug(HandSide.Left); StepTug(HandSide.Right); UpdateWell(view); }
            if (view && view.Magazine && !view.Item.IsNone)
            {
                if (!IsInserted(view.Item)) view.ShowMagazine(null);
                else view.ShowMagazine(_mags.Mirror.InsertedType(view.Item, view.Id) ?? (_predItem == view.Item ? _predType : WeaponCatalog.Get(view.Id).Ammo));
                view.ShowRounds(_mags.Mirror.LoadedRounds(view.Item));
            }
        }

        /// <summary>Propriétaire : surbrillance du puits, et emboîtement du chargeur tenu assez près et assez droit.</summary>
        void UpdateWell(WeaponView view)
        {
            bool lit = false;
            for (int i = 0; i < 2 && _chest && !Shut; i++)
            {
                var hand = (HandSide)i;
                var w = WeaponForOtherHand(hand);
                if (!w || w != view || IsInserted(w.Item)) continue;
                var held = _chest.HandMagView(hand);
                if (!held) _mustLeave[i] = false;
                if (!held || !WeaponCatalog.Accepts(w.Id, held.Type)) continue;
                var top = held.transform.position;
                if (_mustLeave[i])
                {
                    if (MagWellLayout.Glows(top, w.MagWell.position)) continue;
                    _mustLeave[i] = false;
                }
                if (MagWellLayout.CanSeat(top, held.transform.up, w.MagWell.position, w.MagWell.up))
                {
                    if (!(_chest.HandOff(hand) is MagazineState seated)) continue;
                    _predType = seated.Type;
                    _mags.RequestInsert(w.Item, hand);
                    Predict(w.Item, true);
                    lit = false;
                    Haptics.Pulse(hand, 0.4f, 0.05f);
                    Haptics.Pulse(Other(hand), 0.4f, 0.05f);
                    ManeuverSounds.Play(this, MagIn(w.Id), w.MagWell.position, 0.8f);
                    break;
                }
                if (MagWellLayout.Glows(top, w.MagWell.position)) lit = true;
            }
            IsWellLit = lit;
            if (view && view.MagWellGlow && view.MagWellGlow.activeSelf != lit) view.MagWellGlow.SetActive(lit);
        }

        static SoundId MagOut(WeaponId id) => id switch
        {
            WeaponId.Pistol => SoundId.MagOutPistol,
            WeaponId.Smg => SoundId.MagOutPistol,
            WeaponId.Sniper => SoundId.MagOutSniper,
            _ => SoundId.MagOutRifle,
        };

        static SoundId MagIn(WeaponId id) => id switch
        {
            WeaponId.Pistol => SoundId.MagInPistol,
            WeaponId.Smg => SoundId.MagInPistol,
            WeaponId.Sniper => SoundId.MagInSniper,
            _ => SoundId.MagInRifle,
        };
    }
}
