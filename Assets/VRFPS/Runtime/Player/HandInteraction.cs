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
    /// Répartit les appuis du propriétaire. Gâchette latérale, par priorité : menu des armes (case à portée),
    /// optique montée (main libre), puis l'arme (poignée / canon / n'importe où au contact).
    /// X / Y ouvrent ou ferment les menus en rond (armes : à la main ; viseurs : au joystick gauche).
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
        WeaponWheel _weaponWheel;
        OpticWheel _opticWheel;
        CasingHands _casings;

        void Awake()
        {
            _casings = GetComponent<CasingHands>();
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _holsters = GetComponent<HolsterRig>();
            _rig = GetComponent<WeaponRig>();
            _rail = GetComponent<RailMount>();
            _weaponWheel = GetComponent<WeaponWheel>();
            _opticWheel = GetComponent<OpticWheel>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (!_inputs) return;
            _inputs.GripPressed += GripPressed;
            _inputs.GripReleased += GripReleased;
            _inputs.WeaponPanelPressed += ToggleWeaponWheel;
            _inputs.OpticPanelPressed += ToggleOpticWheel;
        }

        public override void OnNetworkDespawn()
        {
            if (!_inputs) return;
            _inputs.GripPressed -= GripPressed;
            _inputs.GripReleased -= GripReleased;
            _inputs.WeaponPanelPressed -= ToggleWeaponWheel;
            _inputs.OpticPanelPressed -= ToggleOpticWheel;
        }

        public void GripPressed(HandSide hand)
        {
            if (!IsOwner) return;
            var palm = _avatar.Hand(hand).position;
            if (_weaponWheel.TryGrab(hand, palm)) return;
            if (_rail.TryGrabMounted(hand, palm)) return;
            if (_rig.TryGrabWeapon(hand)) return;
            if (TryDraw(hand, palm)) return;
            if (TryPickUp(hand, palm)) return;
            if (_casings) _casings.TryGrab(hand, palm); // douille : en dernier
        }

        /// <summary>Main par-dessus l'épaule ou à la cuisse : dégaine l'arme rangée là.</summary>
        bool TryDraw(HandSide hand, Vector3 palm)
        {
            var h = _holsters ? _holsters.HolsterAt(palm) : null;
            if (!h.HasValue || !_loadout.Draw(h.Value, hand)) return false;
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
                if (!w || w.OwnerPlayer != OwnerClientId) continue;
                w.Distances(palm, out var g, out var b, out var body);
                if (g <= bestD) { best = w; bestD = g; part = GripPart.Grip; }
                else if (b <= bestD && b < g) { best = w; bestD = b; part = GripPart.Barrel; }
                else if (body <= bestD) { best = w; bestD = body; part = GripPart.Free; }
            }
            if (!best || !_loadout.PickUp(best, hand, part)) return false;
            Haptics.Pulse(hand, 0.3f, 0.03f);
            return true;
        }

        public void GripReleased(HandSide hand)
        {
            if (!IsOwner) return;
            if (_casings && _casings.Release(hand)) return;
            if (_rail.Release(hand)) return;
            _rig.ReleaseWeapon(hand);
        }

        public void ToggleWeaponWheel()
        {
            if (!IsOwner) return;
            _opticWheel.Close();
            _weaponWheel.Toggle();
        }

        public void ToggleOpticWheel()
        {
            if (!IsOwner) return;
            _weaponWheel.Close();
            _opticWheel.Toggle();
        }
    }
}
