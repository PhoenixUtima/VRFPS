using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>X : armes rangées. En attraper une la met dans cette main (par la poignée) ; l'arme tenue est rangée.</summary>
    public class WeaponInventoryPanel : MonoBehaviour
    {
        public Material HoloMaterial;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        HoloPanel _panel;
        readonly List<WeaponId> _ids = new List<WeaponId>();

        public bool IsOpen => _panel && _panel.IsOpen;

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Close()
        {
            if (_panel) _panel.Close();
        }

        void Open()
        {
            if (!_panel) _panel = HoloPanel.Create("WeaponPanel", HoloMaterial);
            _ids.Clear();
            _ids.AddRange(_loadout.Inventory.Stored);
            var slots = new List<HoloPanel.Slot>();
            foreach (var id in _ids)
            {
                var spec = WeaponCatalog.Get(id);
                var ammo = _loadout.Inventory.Get(id).Ammo;
                var prefab = _rig && (int)id < _rig.Prefabs.Length ? _rig.Prefabs[(int)id] : null;
                slots.Add(new HoloPanel.Slot
                {
                    Label = $"{spec.DisplayName}\n<size=80%>{ammo.Magazine}/{ammo.Reserve}</size>",
                    Icon = prefab ? prefab.gameObject : null,
                    IconScale = spec.LongGun ? 0.12f : 0.3f,
                    IconRotation = Quaternion.Euler(0f, 90f, 0f), // canon vers la droite
                    Grabbable = true,
                });
            }
            _panel.Open(_avatar.LeftHand.position, new Pose(_avatar.Head.position, _avatar.Head.rotation), slots);
        }

        public Vector3 SlotPosition(WeaponId id) => _panel.SlotPosition(_ids.IndexOf(id));

        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOpen) return false;
            int i = _panel.Nearest(palm);
            if (i < 0) return false;
            _loadout.Equip(_ids[i], hand);
            Close();
            return true;
        }

        void Update()
        {
            if (_panel && _avatar) _panel.AutoClose(_avatar.Head.position);
        }

        void OnDestroy()
        {
            if (_panel) Destroy(_panel.gameObject);
        }
    }
}
