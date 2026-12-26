using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Propriétaire : la main libre attrape la glissière de l'arme tenue par l'autre main (zone
    /// <see cref="WeaponView.ActionZone"/>) et la fait reculer en tirant. Au seuil, la balle chambrée est éjectée ; au
    /// retour en place, l'hôte chambre (<see cref="PlayerMagazines.RequestRack"/>). Lâchée, ou si l'arme quitte la main,
    /// la glissière revient seule (ressort). Pistolet seul pour l'instant (<see cref="ActionRules.ByHand"/>).
    /// Fusil à pompe (<see cref="ActionRules.CyclesByHand"/>, E8) : la main qui tient le canon est la pompe ; elle la
    /// fait reculer en se rapprochant de la main de tir (<see cref="PumpTravel"/>). Lâchée, la pompe reste où elle est ;
    /// si l'arme quitte la main, elle revient seule.
    /// Verrou du fusil de précision (<see cref="ActionRules.BoltAction"/>, E9) : la main libre attrape la boule, lève le
    /// levier en tournant autour de l'axe du canon, tire puis pousse le verrou et le rabaisse (<see cref="BoltThrow"/>).
    /// Lâché tout en avant, il retombe seul ; lâché reculé, il reste ; si l'arme quitte la main, il se referme seul.
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class ActionGrip : NetworkBehaviour
    {
        /// <summary>Temps du retour d'une course complète par le ressort.</summary>
        public const float SpringSeconds = 0.05f;
        /// <summary>Temps de chute du levier lâché tout en avant (de la levée complète à fermé).</summary>
        public const float BoltFallSeconds = 0.12f;
        /// <summary>Paume à moins de cette distance de l'axe du canon (m) à la prise : le verrou coulisse sans tourner.</summary>
        public const float BoltTurnRadius = 0.02f;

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
        /// <summary>Paume à la prise, dans le repère de l'arme : marcher ou tourner pendant le geste ne compte pas comme tirer.</summary>
        Vector3 _palmAtGrab;
        float _base;
        bool _spring;

        // Pompe de l'arme en main (fusil à pompe).
        ActionStroke _pump;
        ItemId _pumpItem = ItemId.None;
        WeaponId _pumpModel;
        HandSide? _pumpHand;
        float _pumpRef, _pumpBase;

        // Verrou de l'arme en main (fusil de précision) : il garde sa pose quand la main le lâche.
        BoltThrow _bolt;
        ItemId _boltItem = ItemId.None;
        WeaponId _boltModel;
        HandSide? _boltHand;
        Vector3 _boltPalm;
        float _boltAngleRef, _boltAngleBase, _boltTravelBase;
        /// <summary>Verrou tenu loin de l'axe (levier, boule) : la main le tourne ; sur le manchon, il ne fait que coulisser.</summary>
        bool _boltTurns;

        // Arrêtoir (B) : blocage demandé à l'hôte, la pièce tenue ne revient plus sous le seuil en attendant.
        float _caughtUntil = -1f;
        LooseRounds _loose;
        /// <summary>Balle éjectée à l'ouverture, déjà montrée ici : son numéro part avec la manœuvre (E11).</summary>
        ushort _ejectId;
        PlayerInputs _inputs;

        OpticMount _optics;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _rig = GetComponent<WeaponRig>();
            _chest = GetComponent<ChestRig>();
            _mags = GetComponent<PlayerMagazines>();
            _anim = GetComponent<ActionAnimator>();
            _loose = GetComponent<LooseRounds>();
            _optics = GetComponent<OpticMount>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (_inputs) _inputs.BoltCatchPressed += OnBoltCatchPressed;
        }

        public override void OnNetworkDespawn()
        {
            if (_inputs) _inputs.BoltCatchPressed -= OnBoltCatchPressed;
        }

        void OnBoltCatchPressed() => BoltCatch();

        static HandSide Other(HandSide hand) => hand == HandSide.Left ? HandSide.Right : HandSide.Left;

        bool HoldsWeapon(HandSide hand) => _loadout && _loadout.Hands.Value.Holds(hand);

        /// <summary>Cette main tient la glissière.</summary>
        public bool Holds(HandSide hand) => (_stroke != null && !_spring && _hand == hand) || _boltHand == hand;

        /// <summary>La glissière de cette arme est hors de sa place (tirée ou en train de revenir) : la gâchette ne fait rien.</summary>
        public bool IsOpen(ItemId weapon) =>
            (_stroke != null && _item == weapon && _stroke.IsOpen) || (_pump != null && _pumpItem == weapon && _pump.IsOpen)
            || (_bolt != null && _boltItem == weapon && _bolt.IsOpen);

        /// <summary>Verrou de cette arme tiré en arrière (fenêtre ouverte) : on peut y poser une balle à la main.</summary>
        public bool BoltOpenBack(ItemId weapon) => _bolt != null && _boltItem == weapon && _bolt.Ejected;

        /// <summary>Main qui tient la pompe (main du canon d'un fusil à pompe tenu à deux mains), null sinon.</summary>
        public HandSide? PumpHand => _pump != null ? _pumpHand : null;

        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || _stroke != null || !_rig || HoldsWeapon(hand) || !HoldsWeapon(Other(hand))) return false;
            if (_chest && _chest.Carries(hand)) return false;
            var v = _rig.Current;
            if (!v || v.Item.IsNone || !v.ActionMoving || !v.ActionZone || !ActionRules.ByHand(v.Id)) return false;
            float d = v.ActionDistance(palm);
            if (d > GripModel.ContactTolerance) return false;
            // Viseur monté plus près de la paume que la pièce mobile : c'est lui qu'on attrape (RailMount, ensuite).
            var optic = _optics ? _optics.Current : null;
            if (optic && RailMount.Distance(optic, palm) < d) return false;
            if (ActionRules.BoltAction(v.Id)) return GrabBolt(hand, palm, v);
            var rule = ActionRules.For(v.Id);
            _hand = hand;
            _item = v.Item;
            _model = v.Id;
            _stroke = new ActionStroke(rule);
            _palmAtGrab = v.transform.InverseTransformPoint(palm);
            _spring = false;
            var c = _mags ? _mags.Mirror.Chamber(_item) : null;
            // Culasse bloquée : on prend la glissière ouverte ; le levier d'armement, lui, est resté en avant.
            _base = c != null && c.BoltLocked && !v.HandleStaysForward ? rule.MaxTravel : 0f;
            Handle(_stroke.Step(_base), v, _item, _model, hand);
            if (_anim) _anim.SetManual(_item, _stroke.Travel, _stroke.IsOpen && !_stroke.PressCheck);
            Haptics.Pulse(hand, 0.2f, 0.02f);
            return true;
        }

        bool GrabBolt(HandSide hand, Vector3 palm, WeaponView v)
        {
            if (_boltHand.HasValue) return false;
            if (_bolt == null || _boltItem != v.Item)
            {
                _bolt = new BoltThrow(ActionRules.For(v.Id));
                _boltItem = v.Item;
                _boltModel = v.Id;
            }
            _boltHand = hand;
            _boltPalm = v.transform.InverseTransformPoint(palm);
            _boltAngleRef = HandAngle(v, palm);
            _boltTurns = HandRadius(v, palm) >= BoltTurnRadius;
            _boltAngleBase = _bolt.Angle;
            _boltTravelBase = _bolt.Travel;
            Haptics.Pulse(hand, 0.2f, 0.02f);
            return true;
        }

        /// <summary>Angle (degrés) de la paume autour de l'axe du canon, vu de l'arrière : 0 à droite, 90 en haut.</summary>
        static float HandAngle(WeaponView v, Vector3 palm)
        {
            var p = AroundAxis(v, palm);
            return Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
        }

        /// <summary>Distance (m) de la paume à l'axe du canon : trop près, l'angle n'a pas de sens.</summary>
        static float HandRadius(WeaponView v, Vector3 palm) => AroundAxis(v, palm).magnitude;

        static Vector2 AroundAxis(WeaponView v, Vector3 palm)
        {
            var pivot = v.BoltLift ? v.BoltLift.position : v.transform.position;
            var p = v.transform.InverseTransformPoint(palm) - v.transform.InverseTransformPoint(pivot);
            return new Vector2(p.x, p.y);
        }

        /// <summary>
        /// Propriétaire : B (arrêtoir, pistolet et fusil d'assaut). Glissière ou levier tenu au-delà du seuil : la
        /// culasse est bloquée ouverte ; culasse bloquée (rien en main) : elle est libérée. Vrai si l'un des deux.
        /// </summary>
        public bool BoltCatch()
        {
            if (!IsOwner || !IsSpawned || !_rig || !_mags) return false;
            // Chargeur en main droite : B fait tomber une cartouche (E11), pas d'arrêtoir.
            if (_chest && _chest.Carries(HandSide.Right)) return false;
            if (_loadout && _loadout.Held.BothHandsArmed) // deux armes : les mains sont prises, pas d'arrêtoir
            {
                Haptics.Pulse(HandSide.Right, 0.15f, 0.03f);
                return false;
            }
            var v = _rig.Current;
            var inHand = _loadout ? _loadout.SoleItem : null;
            if (!v || !inHand.HasValue || v.Item != inHand.Value || !ActionRules.HasBoltCatch(v.Id)) return false;
            var c = _mags.Mirror.Chamber(v.Item);
            if (c == null) return false;
            if (_stroke != null && !_spring && _item == v.Item && _stroke.Travel >= ActionRules.For(v.Id).Threshold)
            {
                _caughtUntil = Time.time + 1f;
                _mags.RequestLockOpen(v.Item, _ejectId);
                _ejectId = 0;
                ManeuverSounds.Play(this, SoundId.SlideRelease, v.transform.position, 0.3f);
                Haptics.Pulse(_hand, 0.3f, 0.02f);
                return true;
            }
            if (_stroke == null && c.BoltLocked)
            {
                _mags.RequestReleaseLock(v.Item);
                ManeuverSounds.Play(this, SoundId.SlideRelease, v.transform.position, 0.9f);
                var grip = _loadout.SoleGrip?.GripHand;
                if (grip.HasValue) Haptics.Pulse(grip.Value, 0.4f, 0.04f);
                return true;
            }
            return false;
        }

        public bool Release(HandSide hand, Vector3 velocity)
        {
            if (_boltHand == hand)
            {
                _boltHand = null;
                return true;
            }
            if (!Holds(hand)) return false;
            _spring = true;
            return true;
        }

        void Update()
        {
            if (!IsOwner) return;
            UpdatePump();
            UpdateBolt();
            if (_stroke == null) return;
            var v = _rig ? _rig.Current : null;
            if (!v || v.Item != _item || HoldsWeapon(_hand) || !HoldsWeapon(Other(_hand))) _spring = true; // rangée, lâchée
            float travel = _spring
                ? _stroke.Travel - ActionRules.For(_model).MaxTravel / SpringSeconds * Time.deltaTime
                : _base + Vector3.Dot(v.transform.InverseTransformPoint(_avatar.Hand(_hand).position) - _palmAtGrab, v.ActionAxis);
            if (_caughtUntil > Time.time)
            {
                var c = _mags ? _mags.Mirror.Chamber(_item) : null;
                if (c != null && c.BoltLocked)
                {
                    // L'hôte a bloqué la culasse : la main lâche la pièce, rien n'est chambré.
                    _caughtUntil = -1f;
                    _stroke = null;
                    _item = ItemId.None;
                    _spring = false;
                    if (_anim) _anim.SetManual(ItemId.None, 0f);
                    return;
                }
                travel = Mathf.Max(travel, ActionRules.For(_model).Threshold);
            }
            Handle(_stroke.Step(travel), v, _item, _model, _hand);
            if (_spring && !_stroke.IsOpen)
            {
                _stroke = null;
                _item = ItemId.None;
                if (_anim) _anim.SetManual(ItemId.None, 0f);
                return;
            }
            if (_anim) _anim.SetManual(_item, _stroke.Travel, _stroke.IsOpen && !_stroke.PressCheck);
        }

        void UpdatePump()
        {
            var v = _rig ? _rig.Current : null;
            var inHand = _loadout ? _loadout.SoleItem : null;
            bool held = v && v.ActionMoving && inHand.HasValue && v.Item == inHand.Value && ActionRules.CyclesByHand(v.Id)
                && !ActionRules.BoltAction(v.Id);
            if (_pump != null && (!held || v.Item != _pumpItem))
            {
                // Arme rangée, lâchée ou changée : la pompe revient seule (et chambre si elle avait été ouverte).
                float back = _pump.Travel - ActionRules.For(_pumpModel).MaxTravel / SpringSeconds * Time.deltaTime;
                Handle(_pump.Step(back), null, _pumpItem, _pumpModel, null);
                if (!_pump.IsOpen)
                {
                    _pump = null;
                    _pumpItem = ItemId.None;
                    _pumpHand = null;
                    if (_anim && _stroke == null) _anim.SetManual(ItemId.None, 0f);
                }
                return;
            }
            if (!held) return;
            var rule = ActionRules.For(v.Id);
            if (_pump == null)
            {
                _pump = new ActionStroke(rule);
                _pumpItem = v.Item;
                _pumpModel = v.Id;
                _pumpHand = null;
            }
            var grip = _loadout.SoleGrip;
            if (grip != null && grip.BarrelHand.HasValue && grip.GripHand.HasValue)
            {
                var barrel = grip.BarrelHand.Value;
                float spacing = Vector3.Dot(_avatar.Hand(barrel).position - _avatar.Hand(grip.GripHand.Value).position, v.transform.forward);
                if (_pumpHand != barrel)
                {
                    // Prise (ou reprise) de la pompe : référence prise là où sont les mains, la pompe reste où elle est.
                    _pumpHand = barrel;
                    _pumpRef = spacing;
                    _pumpBase = _pump.Travel;
                }
                Handle(_pump.Step(PumpTravel.From(_pumpRef, spacing, _pumpBase, rule.MaxTravel)), v, _pumpItem, _pumpModel, barrel);
            }
            else _pumpHand = null; // main du canon lâchée : la pompe garde sa course
            if (_anim) _anim.SetManual(_pumpItem, _pump.Travel, _pump.IsOpen && !_pump.PressCheck);
        }

        void UpdateBolt()
        {
            if (_bolt == null) return;
            var v = _rig ? _rig.Current : null;
            var inHand = _loadout ? _loadout.SoleItem : null;
            bool held = v && v.Item == _boltItem && inHand.HasValue && inHand.Value == _boltItem;
            var rule = ActionRules.For(_boltModel);
            if (!held)
            {
                // Arme rangée, lâchée ou changée : le verrou se referme seul (et chambre s'il avait été ouvert).
                _boltHand = null;
                float k = Time.deltaTime / SpringSeconds;
                Handle(_bolt.Step(_bolt.Angle - rule.LiftDeg * k, _bolt.Travel - rule.MaxTravel * k), null, _boltItem, _boltModel, null);
                if (!_bolt.IsOpen) EndBolt();
                return;
            }
            if (_boltHand.HasValue && (HoldsWeapon(_boltHand.Value) || !HoldsWeapon(Other(_boltHand.Value)))) _boltHand = null;
            if (_boltHand.HasValue)
            {
                var hand = _boltHand.Value;
                var palm = _avatar.Hand(hand).position;
                float angle = _boltTurns ? _boltAngleBase + Mathf.DeltaAngle(_boltAngleRef, HandAngle(v, palm)) : _boltAngleBase;
                float travel = _boltTravelBase + Vector3.Dot(v.transform.InverseTransformPoint(palm) - _boltPalm, v.ActionAxis);
                Handle(_bolt.Step(angle, travel), v, _boltItem, _boltModel, hand);
            }
            else if (_bolt.FallsWhenReleased)
                Handle(_bolt.Step(_bolt.Angle - rule.LiftDeg / BoltFallSeconds * Time.deltaTime, 0f), v, _boltItem, _boltModel, null);
            if (!_bolt.IsOpen && !_boltHand.HasValue)
            {
                EndBolt();
                return;
            }
            if (_anim) _anim.SetManual(_boltItem, _bolt.Travel, _bolt.Ejected && !_bolt.PressCheck, _bolt.Angle);
        }

        void EndBolt()
        {
            _bolt = null;
            _boltItem = ItemId.None;
            _boltHand = null;
            if (_anim && _stroke == null && _pump == null) _anim.SetManual(ItemId.None, 0f);
        }

        void Handle(ActionEvent e, WeaponView v, ItemId item, WeaponId model, HandSide? hand)
        {
            if (e == ActionEvent.None) return;
            var pos = v ? v.transform.position : transform.position;
            bool bolt = ActionRules.BoltAction(model);
            if (e == ActionEvent.Lifted || e == ActionEvent.Locked)
            {
                // Verrou : levée du levier (il se déverrouille) ou rabattement (il se verrouille).
                ManeuverSounds.Play(this, e == ActionEvent.Lifted ? SoundId.BoltOpen : SoundId.BoltClose, pos, 0.4f);
                if (hand.HasValue) Haptics.Pulse(hand.Value, 0.3f, 0.02f);
                return;
            }
            var sound = bolt ? (e == ActionEvent.Opened ? SoundId.BoltOpen : SoundId.BoltClose)
                : ActionRules.CyclesByHand(model) ? SoundId.PumpRack
                : (model.Family() == WeaponId.Rifle || model == WeaponId.Smg) && e == ActionEvent.Opened ? SoundId.ChargingHandle : SoundId.SlideRelease;
            if (e == ActionEvent.Opened)
            {
                var c = _mags ? _mags.Mirror.Chamber(item) : null;
                if (c != null && v && v.Item == item && FxManager.Instance)
                {
                    if (c.Chambered && !c.BoltLocked) // balle posée culasse bloquée : rien n'est extrait
                    {
                        ushort id = _loose ? _loose.EjectLive(v, model) : (ushort)0;
                        if (id != 0) _ejectId = id;
                        else FxManager.Instance.EjectRound(v, model);
                    }
                    else if (c.Spent) FxManager.Instance.EjectSpent(v, model);
                }
                ManeuverSounds.Play(this, sound, pos, 0.35f);
                if (hand.HasValue) Haptics.Pulse(hand.Value, 0.4f, 0.03f);
                return;
            }
            if (_mags) _mags.RequestRack(item, _ejectId);
            _ejectId = 0;
            ManeuverSounds.Play(this, sound, pos, 0.9f);
            if (hand.HasValue)
            {
                Haptics.Pulse(hand.Value, 0.4f, 0.04f);
                Haptics.Pulse(Other(hand.Value), 0.4f, 0.04f);
            }
        }
    }
}
