using UnityEngine;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Répartit les appuis du propriétaire. Gâchette latérale : liste ordonnée des prises (<see cref="GrabChain"/>,
    /// priorités dans <see cref="GrabOrder"/>) ; chaque fonctionnalité y inscrit la sienne avec <see cref="Register"/>.
    /// Ici : viseur monté, poche du plastron, l'arme (poignée / canon / n'importe où), étuis, chargeur
    /// au sol, arme au sol, douilles.
    /// Y ouvre ou ferme le menu en rond des viseurs (choix au joystick gauche). X n'a plus d'action (armes au râtelier).
    /// Les tests appellent ces méthodes directement (entrées simulées).
    /// </summary>
    public class HandInteraction : NetworkBehaviour
    {
        PlayerInputs _inputs;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        RailMount _rail;
        PlayerLoadout _loadout;
        HolsterRig _holsters;
        CasingHands _casings;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        MagWellHands _wells;
        ActionGrip _action;
        GrabLog _log; // null, sauf « -journal-prises »
        readonly GrabChain _grabs = new GrabChain();
        readonly Vector3[] _lastPalm = new Vector3[2];
        readonly Vector3[] _palmVelocity = new Vector3[2];
        readonly bool[] _tracked = new bool[2];
        readonly bool[] _gripHeld = new bool[2];

        /// <summary>La gâchette latérale de cette main est pressée (propriétaire).</summary>
        public bool GripHeld(HandSide hand) => _gripHeld[(int)hand];

        /// <summary>Inscrit une prise de la gâchette latérale à sa priorité (<see cref="GrabOrder"/>).</summary>
        public void Register(int order, IHandGrab grab) => _grabs.Register(order, grab);

        /// <summary>Vitesse de la paume (m/s), lissée, chez le propriétaire.</summary>
        public Vector3 PalmVelocity(HandSide hand) => _palmVelocity[(int)hand];

        void Awake()
        {
            _casings = GetComponent<CasingHands>();
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _holsters = GetComponent<HolsterRig>();
            _rig = GetComponent<WeaponRig>();
            _rail = GetComponent<RailMount>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _rounds = GetComponent<LooseRounds>();
            _wells = GetComponent<MagWellHands>();
            _action = GetComponent<ActionGrip>();
            if (_action) Register(GrabOrder.Action, HandGrab.Of(_action.TryGrab, _action.Release));
            var bag = GetComponent<PlayerBag>();
            if (bag) Register(GrabOrder.Bag, HandGrab.Of(bag.TryGrab, bag.Release));
            if (_rail) Register(GrabOrder.MountedOptic, HandGrab.Of(_rail.TryGrabMounted, _rail.Release));
            if (_rig) Register(GrabOrder.WeaponGrip, HandGrab.Of((h, p) => _rig.TryGrabWeapon(h), (h, v) => _rig.ReleaseWeapon(h)));
            if (_wells) Register(GrabOrder.MagWell, HandGrab.Of(_wells.TryTakeOut)); // lâcher : ChestRig.Release
            if (_chest) Register(GrabOrder.Chest, HandGrab.Of(_chest.TryTake, (h, v) => _chest.Release(h, v)));
            if (_shells) Register(GrabOrder.Shells, HandGrab.Of(_shells.TryTake, (h, v) => _shells.Release(h, v)));
            Register(GrabOrder.Rack, HandGrab.Of(TryTakeFromRack));
            if (_chest) Register(GrabOrder.MagRack, HandGrab.Of(_chest.TryTakeFromRack));
            Register(GrabOrder.Locker, HandGrab.Of(TryTakeFromLocker));
            Register(GrabOrder.Loot, HandGrab.Of((h, p) => VRFPS.Urban.CassetteHunt.TryTake(h, p) || VRFPS.Urban.LootDirector.TryTake(h, p, _loadout, _rail, GetComponent<PlayerMagazines>())));
            Register(GrabOrder.Holster, HandGrab.Of(TryDraw));
            var drops = GetComponent<OpticDrops>();
            if (drops) Register(GrabOrder.DroppedOptic, HandGrab.Of(drops.TryPickUp));
            if (_chest) Register(GrabOrder.DroppedMag, HandGrab.Of(_chest.TryPickUp));
            Register(GrabOrder.DroppedWeapon, HandGrab.Of(TryPickUp));
            if (_rounds) Register(GrabOrder.LooseRound, HandGrab.Of(_rounds.TryGrab, (h, v) => _rounds.Release(h, v)));
            if (_casings) Register(GrabOrder.Casing, HandGrab.Of(_casings.TryGrab, (h, v) => _casings.Release(h)));
            Register(GrabOrder.Passage, HandGrab.Of((h, p) => VRFPS.Urban.CityOpenings.TryPush(h, p)));
            Register(GrabOrder.Furniture, HandGrab.Of((h, p) => _loadout.HandFree(h) && !(_rail && _rail.Busy(h)) && VRFPS.Urban.FurnitureMover.TryGrab(h, p), VRFPS.Urban.FurnitureMover.Release));
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !_avatar) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < 2; i++)
            {
                var hand = _avatar.Hand((HandSide)i);
                if (!hand) continue;
                var p = hand.position;
                if (_tracked[i] && dt > 1e-5f)
                    _palmVelocity[i] = Vector3.Lerp(_palmVelocity[i], (p - _lastPalm[i]) / dt, 0.5f);
                _lastPalm[i] = p;
                _tracked[i] = true;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (!_inputs) return;
            OpenLog(_inputs);
            _inputs.GripPressed += GripPressed;
            _inputs.GripReleased += GripReleased;
        }

        /// <summary>Ouvre le journal des prises s'il est demandé (<see cref="GrabLog"/>).</summary>
        public void OpenLog(PlayerInputs inputs) => _log = GrabLog.Attach(gameObject, inputs);

        public override void OnNetworkDespawn()
        {
            if (!_inputs) return;
            _inputs.GripPressed -= GripPressed;
            _inputs.GripReleased -= GripReleased;
        }

        public void GripPressed(HandSide hand)
        {
            if (!IsOwner) return;
            _gripHeld[(int)hand] = true;
            if (_log) _log.Before(hand);
            if ((_shells && _shells.Holds(hand))  // cartouche en main (E8) : la main ne prend rien d'autre
                || (_rounds && _rounds.Holds(hand))) // cartouche à l'unité en main (E11)
            {
                if (_log) _log.After(hand, null, "REFUS cartouche en main");
                return;
            }
            Physics.SyncTransforms(); // les zones de prise là où on voit l'arme, pas là où elle était au dernier pas de physique
            _grabs.TryGrab(hand, _avatar.Hand(hand).position);
            if (_log) _log.After(hand, _grabs.LastTaken);
        }

        /// <summary>Main par-dessus l'épaule ou à la cuisse : dégaine l'arme rangée là.</summary>
        bool TryDraw(HandSide hand, Vector3 palm)
        {
            var h = _holsters ? _holsters.HolsterAt(palm) : null;
            if (!h.HasValue || !_loadout.Draw(h.Value, hand)) return false;
            Haptics.Pulse(hand, 0.35f, 0.04f);
            return true;
        }

        /// <summary>Main libre fermée sur une case du casier : ce viseur tenu (stock sans fin, local).</summary>
        bool TryTakeFromLocker(HandSide hand, Vector3 palm)
        {
            var optic = VRFPS.Range.OpticLocker.AnySlotAt(palm, RackRules.GrabReach);
            if (!optic.HasValue || !_rail || _rail.Busy(hand) || !_loadout.HandFree(hand)) return false;
            _rail.BeginCarry(hand, optic.Value);
            return true;
        }

        /// <summary>Main fermée sur un emplacement du râtelier : un exemplaire neuf de ce modèle en main (si permis).</summary>
        bool TryTakeFromRack(HandSide hand, Vector3 palm)
        {
            var model = VRFPS.Range.WeaponRack.AnySlotAt(palm, RackRules.GrabReach);
            if (!model.HasValue || !_loadout.HandFree(hand)) return false;
            if (!_loadout.TakeFromRack(model.Value, hand))
            {
                Haptics.Pulse(hand, 0.1f, 0.02f); // refus : limite atteinte ou plus de place
                return false;
            }
            Haptics.Pulse(hand, 0.35f, 0.04f);
            return true;
        }

        /// <summary>
        /// Main au contact d'une de ses armes au sol : la ramasse par la poignée, sinon par le canon, sinon là où
        /// elle la touche (prise libre).
        /// </summary>
        bool TryPickUp(HandSide hand, Vector3 palm)
        {
            DroppedWeapon best = null;
            var part = GripPart.None;
            float bestD = GripModel.ContactTolerance;
            foreach (var w in DroppedWeapon.All)
            {
                if (!w || !w.IsSpawned || w.NetworkManager != NetworkManager) continue; // n'importe qui ramasse
                w.Distances(palm, out var g, out var b, out var body);
                if (g <= bestD) { best = w; bestD = g; part = GripPart.Grip; }
                else if (b <= bestD && b < g) { best = w; bestD = b; part = GripPart.Barrel; }
                else if (body <= bestD) { best = w; bestD = body; part = GripPart.Free; }
            }
            if (!best || !_loadout.PickUp(best, hand, part)) return false;
            Haptics.Pulse(hand, 0.3f, 0.03f);
            return true;
        }

        /// <summary>La main, toujours fermée, quitte ce qu'elle tenait (l'appui sous l'arme) pour emporter autre chose.</summary>
        public void LetGoToTake(HandSide hand) => _grabs.Release(hand, Vector3.zero);

        public void GripReleased(HandSide hand)
        {
            if (!IsOwner) return;
            _gripHeld[(int)hand] = false;
            _grabs.Release(hand, PalmVelocity(hand));
            if (_log) _log.Released(hand);
        }
    }
}
