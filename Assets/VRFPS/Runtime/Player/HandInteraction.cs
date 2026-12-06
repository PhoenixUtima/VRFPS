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
    /// optique montée (main libre), puis l'arme (poignée / canon au contact).
    /// X / Y ouvrent ou ferment les menus en rond (armes : à la main ; viseurs : au joystick gauche).
    /// Les tests appellent ces méthodes directement (entrées simulées).
    /// </summary>
    public class HandInteraction : NetworkBehaviour
    {
        PlayerInputs _inputs;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        RailMount _rail;
        WeaponWheel _weaponWheel;
        OpticWheel _opticWheel;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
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
            _rig.TryGrabWeapon(hand);
        }

        public void GripReleased(HandSide hand)
        {
            if (!IsOwner) return;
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
