using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Répartit les appuis du propriétaire. Gâchette latérale, par priorité : panneau d'armes, panneau de viseurs,
    /// optique montée (main libre), puis l'arme (poignée / canon au contact). X / Y ouvrent ou ferment les panneaux.
    /// Les tests appellent ces méthodes directement (entrées simulées).
    /// </summary>
    public class HandInteraction : NetworkBehaviour
    {
        PlayerInputs _inputs;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        RailMount _rail;
        WeaponInventoryPanel _weaponPanel;
        OpticInventoryPanel _opticPanel;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
            _rail = GetComponent<RailMount>();
            _weaponPanel = GetComponent<WeaponInventoryPanel>();
            _opticPanel = GetComponent<OpticInventoryPanel>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (!_inputs) return;
            _inputs.GripPressed += GripPressed;
            _inputs.GripReleased += GripReleased;
            _inputs.WeaponPanelPressed += ToggleWeaponPanel;
            _inputs.OpticPanelPressed += ToggleOpticPanel;
        }

        public override void OnNetworkDespawn()
        {
            if (!_inputs) return;
            _inputs.GripPressed -= GripPressed;
            _inputs.GripReleased -= GripReleased;
            _inputs.WeaponPanelPressed -= ToggleWeaponPanel;
            _inputs.OpticPanelPressed -= ToggleOpticPanel;
        }

        public void GripPressed(HandSide hand)
        {
            if (!IsOwner) return;
            var palm = _avatar.Hand(hand).position;
            if (_weaponPanel.TryGrab(hand, palm)) return;
            if (_opticPanel.TryGrab(hand, palm)) return;
            if (_rail.TryGrabMounted(hand, palm)) return;
            _rig.TryGrabWeapon(hand);
        }

        public void GripReleased(HandSide hand)
        {
            if (!IsOwner) return;
            if (_rail.Release(hand)) return;
            _rig.ReleaseWeapon(hand);
        }

        public void ToggleWeaponPanel()
        {
            if (!IsOwner) return;
            _opticPanel.Close();
            _weaponPanel.Toggle();
        }

        public void ToggleOpticPanel()
        {
            if (!IsOwner) return;
            _weaponPanel.Close();
            _opticPanel.Toggle();
        }
    }
}
