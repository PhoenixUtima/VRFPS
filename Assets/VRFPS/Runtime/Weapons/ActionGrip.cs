using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Propriétaire : la main libre attrape la glissière de l'arme tenue par l'autre main (zone
    /// <see cref="WeaponView.ActionZone"/>) et la fait reculer en tirant. Au seuil, la balle chambrée est éjectée ; au
    /// retour en place, l'hôte chambre (<see cref="PlayerMagazines.RequestRack"/>). Lâchée, ou si l'arme quitte la main,
    /// la glissière revient seule (ressort). Pistolet seul pour l'instant (<see cref="ActionRules.ByHand"/>).
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class ActionGrip : NetworkBehaviour
    {
        /// <summary>Temps du retour d'une course complète par le ressort.</summary>
        public const float SpringSeconds = 0.05f;

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        WeaponRig _rig;
        ChestRig _chest;
        PlayerMagazines _mags;
        ActionAnimator _anim;

        HandSide _hand;
        ItemId _item = ItemId.None;
        WeaponId _model;
        ActionStroke _stroke;
        Vector3 _palmAtGrab;
        float _base;
        bool _spring;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _rig = GetComponent<WeaponRig>();
            _chest = GetComponent<ChestRig>();
            _mags = GetComponent<PlayerMagazines>();
            _anim = GetComponent<ActionAnimator>();
        }

        static HandSide Other(HandSide hand) => hand == HandSide.Left ? HandSide.Right : HandSide.Left;

        bool HoldsWeapon(HandSide hand) => _loadout && _loadout.Grip.Value.Holds(hand);

        /// <summary>Cette main tient la glissière.</summary>
        public bool Holds(HandSide hand) => _stroke != null && !_spring && _hand == hand;

        /// <summary>La glissière de cette arme est hors de sa place (tirée ou en train de revenir) : la gâchette ne fait rien.</summary>
        public bool IsOpen(ItemId weapon) => _stroke != null && _item == weapon && _stroke.IsOpen;

        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || _stroke != null || !_rig || HoldsWeapon(hand) || !HoldsWeapon(Other(hand))) return false;
            if (_chest && _chest.Carries(hand)) return false;
            var v = _rig.Current;
            if (!v || v.Item.IsNone || !v.ActionMoving || !v.ActionZone || !ActionRules.ByHand(v.Id)) return false;
            if (WeaponView.SurfaceDistance(v.ActionZone, palm) > GripModel.ContactTolerance) return false;
            var rule = ActionRules.For(v.Id);
            _hand = hand;
            _item = v.Item;
            _model = v.Id;
            _stroke = new ActionStroke(rule);
            _palmAtGrab = palm;
            _spring = false;
            var c = _mags ? _mags.Mirror.Chamber(_item) : null;
            _base = c != null && c.BoltLocked ? rule.MaxTravel : 0f; // culasse bloquée : on la prend ouverte
            Handle(_stroke.Step(_base), v);
            if (_anim) _anim.SetManual(_item, _stroke.Travel, _stroke.IsOpen && !_stroke.PressCheck);
            Haptics.Pulse(hand, 0.2f, 0.02f);
            return true;
        }

        public bool Release(HandSide hand, Vector3 velocity)
        {
            if (!Holds(hand)) return false;
            _spring = true;
            return true;
        }

        void Update()
        {
            if (!IsOwner || _stroke == null) return;
            var v = _rig ? _rig.Current : null;
            if (!v || v.Item != _item || HoldsWeapon(_hand) || !HoldsWeapon(Other(_hand))) _spring = true; // rangée, lâchée
            float travel = _spring
                ? _stroke.Travel - ActionRules.For(_model).MaxTravel / SpringSeconds * Time.deltaTime
                : _base + Vector3.Dot(_avatar.Hand(_hand).position - _palmAtGrab, v.transform.TransformDirection(v.ActionAxis));
            Handle(_stroke.Step(travel), v);
            if (_spring && !_stroke.IsOpen)
            {
                _stroke = null;
                _item = ItemId.None;
                if (_anim) _anim.SetManual(ItemId.None, 0f);
                return;
            }
            if (_anim) _anim.SetManual(_item, _stroke.Travel, _stroke.IsOpen && !_stroke.PressCheck);
        }

        void Handle(ActionEvent e, WeaponView v)
        {
            if (e == ActionEvent.None) return;
            var pos = v ? v.transform.position : _avatar.Hand(_hand).position;
            if (e == ActionEvent.Opened)
            {
                var c = _mags ? _mags.Mirror.Chamber(_item) : null;
                if (c != null && c.Chambered && v && v.Item == _item && FxManager.Instance) FxManager.Instance.EjectRound(v, _model);
                Sfx.Play(SoundId.SlideRelease, pos, 0.35f);
                Haptics.Pulse(_hand, 0.4f, 0.03f);
                return;
            }
            if (_mags) _mags.RequestRack(_item);
            Sfx.Play(SoundId.SlideRelease, pos, 0.9f);
            Haptics.Pulse(_hand, 0.4f, 0.04f);
            Haptics.Pulse(Other(_hand), 0.4f, 0.04f);
        }
    }
}
