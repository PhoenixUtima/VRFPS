using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>Y : viseurs rangés. Ceux qui ne vont pas sur l'arme en main sont grisés et ne s'attrapent pas.</summary>
    public class OpticInventoryPanel : MonoBehaviour
    {
        public Material HoloMaterial;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        OpticMount _mount;
        RailMount _rail;
        HoloPanel _panel;
        readonly List<Optic> _optics = new List<Optic>();

        public bool IsOpen => _panel && _panel.IsOpen;

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _mount = GetComponent<OpticMount>();
            _rail = GetComponent<RailMount>();
        }

        public bool IsGrabbable(Optic optic)
        {
            var inHand = _loadout.Inventory.InHand;
            return inHand.HasValue && _loadout.Optics.Contains(optic) && WeaponCatalog.IsCompatible(inHand.Value, optic);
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
            if (!_panel) _panel = HoloPanel.Create("OpticPanel", HoloMaterial);
            _optics.Clear();
            _optics.AddRange(_loadout.Optics.Stored);
            var slots = new List<HoloPanel.Slot>();
            foreach (var o in _optics)
            {
                var prefab = _mount && (int)o < _mount.Prefabs.Length ? _mount.Prefabs[(int)o] : null;
                bool ok = IsGrabbable(o);
                slots.Add(new HoloPanel.Slot
                {
                    Label = ok ? Name(o) : $"{Name(o)}\n<size=75%>incompatible</size>",
                    Icon = prefab ? prefab.gameObject : null,
                    IconScale = prefab && prefab.IsScope ? 0.25f : 0.9f,
                    IconRotation = Quaternion.Euler(0f, 90f, 0f),
                    Grabbable = ok,
                });
            }
            _panel.Open(_avatar.LeftHand.position, new Pose(_avatar.Head.position, _avatar.Head.rotation), slots);
        }

        public static string Name(Optic o) => o switch
        {
            Optic.RedDot => "Point rouge",
            Optic.Holo => "Holo",
            Optic.Scope4x => "Lunette x4",
            Optic.Scope8x => "Lunette x8",
            _ => "Aucun",
        };

        public Vector3 SlotPosition(Optic optic) => _panel.SlotPosition(_optics.IndexOf(optic));

        /// <summary>Gère l'appui s'il tombe sur un emplacement (même grisé : rien ne se passe, et rien d'autre n'est attrapé).</summary>
        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOpen) return false;
            int i = _panel.Nearest(palm);
            if (i < 0) return false;
            if (!_panel.IsGrabbable(i) || !IsGrabbable(_optics[i])) return true;
            _rail.BeginCarry(hand, _optics[i]);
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
