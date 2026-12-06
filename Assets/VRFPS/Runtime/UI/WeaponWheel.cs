using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>
    /// X : menu en rond des 4 armes, toujours à la même place (mémoire du geste).
    /// L'arme choisie va dans la main qui tient la poignée (sinon une main dont la gâchette latérale est serrée,
    /// sinon la droite) ; l'arme tenue est rangée.
    /// </summary>
    public class WeaponWheel : MonoBehaviour
    {
        public Material DiscMaterial;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        PlayerInputs _inputs;
        RadialMenu _menu;
        readonly List<WeaponId> _ids = new List<WeaponId>();

        public bool IsOpen => _menu && _menu.IsOpen;
        public RadialMenu Menu => _menu;
        public int Count => WeaponCatalog.All.Count;
        public int IndexOf(WeaponId id) { Fill(); return _ids.IndexOf(id); }

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
        }

        void Start() => _inputs = FindAnyObjectByType<PlayerInputs>();

        void Fill()
        {
            _ids.Clear();
            foreach (var spec in WeaponCatalog.All) _ids.Add(spec.Id);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Close()
        {
            if (_menu) _menu.Close();
        }

        void Open()
        {
            if (!_menu) _menu = RadialMenu.Create("WeaponWheel", DiscMaterial);
            Fill();
            var items = new List<RadialMenu.Item>();
            foreach (var id in _ids)
            {
                var spec = WeaponCatalog.Get(id);
                var ammo = _loadout.Inventory.Get(id).Ammo;
                bool inHand = _loadout.Inventory.InHand == id;
                var prefab = _rig && (int)id < _rig.Prefabs.Length ? _rig.Prefabs[(int)id] : null;
                items.Add(new RadialMenu.Item
                {
                    Label = spec.DisplayName,
                    Detail = inHand ? $"en main · {ammo.Magazine}/{ammo.Reserve}" : $"{ammo.Magazine}/{ammo.Reserve}",
                    Icon = prefab ? prefab.gameObject : null,
                    Enabled = true,
                    Current = inHand,
                });
            }
            _menu.Open(_avatar.GripFrame(HandSide.Left), _avatar.Head, items);
        }

        /// <summary>Joystick gauche (appelé chaque frame par Update ; les tests l'appellent directement).</summary>
        public void Step(Vector2 stick)
        {
            if (!IsOpen) return;
            var e = _menu.Step(stick);
            if (e.Kind != RadialEventKind.Confirm) return;
            var id = _ids[e.Index];
            if (_loadout.Inventory.InHand != id) _loadout.Equip(id, TargetHand());
            Close();
        }

        HandSide TargetHand()
        {
            if (_loadout.GripModel.GripHand.HasValue) return _loadout.GripModel.GripHand.Value;
            if (_inputs && _inputs.GripHeld(HandSide.Right)) return HandSide.Right;
            if (_inputs && _inputs.GripHeld(HandSide.Left)) return HandSide.Left;
            return HandSide.Right;
        }

        void Update()
        {
            if (IsOpen && _inputs) Step(_inputs.Move);
        }

        void OnDestroy()
        {
            if (_menu) Destroy(_menu.gameObject);
        }
    }
}
