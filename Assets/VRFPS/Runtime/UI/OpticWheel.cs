using System;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>
    /// Y : menu en rond des viseurs pour l'arme en main : Mire (aucun viseur), point rouge, holo, lunettes ×4 et ×8.
    /// Choisir un viseur le monte directement sur le rail (position par défaut) et range le précédent.
    /// Grisés : incompatibles, ou montés sur une autre arme.
    /// </summary>
    public class OpticWheel : MonoBehaviour
    {
        public Material DiscMaterial;

        /// <summary>Viseur monté ou retiré par le menu (pour le son).</summary>
        public static event Action<OpticWheel, Optic> AnyOpticChanged;

        static readonly Optic[] Order = { Optic.None, Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.Scope8x, Optic.NightVision, Optic.Thermal };

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        OpticMount _mount;
        PlayerInputs _inputs;
        RadialMenu _menu;

        public bool IsOpen => _menu && _menu.IsOpen;
        public RadialMenu Menu => _menu;
        public int Count => Order.Length;
        public static int IndexOf(Optic o) => Array.IndexOf(Order, o);

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _mount = GetComponent<OpticMount>();
        }

        void Start() => _inputs = FindAnyObjectByType<PlayerInputs>();

        /// <summary>Le viseur peut être monté sur l'arme en main (ou Mire, s'il y a une arme en main).</summary>
        public bool IsSelectable(Optic o)
        {
            var inHand = _loadout.Inventory.InHand;
            if (!inHand.HasValue) return false;
            var state = _loadout.Inventory.Get(inHand.Value);
            if (o == Optic.None || o == state.Optic) return true;
            return _loadout.Optics.Contains(o) && WeaponCatalog.IsCompatible(state.Model, o);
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
            if (!_menu) _menu = RadialMenu.Create("OpticWheel", DiscMaterial);
            var inHand = _loadout.Inventory.InHand;
            var mounted = inHand.HasValue ? _loadout.Inventory.Get(inHand.Value).Optic : Optic.None;
            var model = _loadout.Inventory.InHandModel;
            var items = new List<RadialMenu.Item>();
            foreach (var o in Order)
            {
                var prefab = o != Optic.None && _mount && (int)o < _mount.Prefabs.Length ? _mount.Prefabs[(int)o] : null;
                items.Add(new RadialMenu.Item
                {
                    Label = Name(o),
                    Detail = Detail(o, model, mounted),
                    Icon = prefab ? prefab.gameObject : null,
                    Enabled = IsSelectable(o),
                    Current = inHand.HasValue && o == mounted,
                });
            }
            _menu.Open(_avatar.GripFrame(HandSide.Left), _avatar.Head, items);
        }

        string Detail(Optic o, WeaponId? inHand, Optic mounted)
        {
            if (!inHand.HasValue) return "aucune arme en main";
            if (o == mounted) return o == Optic.None ? "actuel" : "monté";
            if (o == Optic.None) return "organes de visée";
            if (!WeaponCatalog.IsCompatible(inHand.Value, o)) return "incompatible";
            if (!_loadout.Optics.Contains(o))
            {
                foreach (var item in _loadout.Inventory.All)
                {
                    var other = _loadout.Inventory.Get(item);
                    if (other.Optic == o) return "sur " + WeaponCatalog.Get(other.Model).DisplayName;
                }
            }
            return "disponible";
        }

        public static string Name(Optic o) => o switch
        {
            Optic.RedDot => "Point rouge",
            Optic.Holo => "Holo",
            Optic.Scope4x => "Lunette ×4",
            Optic.Scope8x => "Lunette ×8",
            Optic.NightVision => "Vision nocturne",
            Optic.Thermal => "Thermique",
            _ => "Mire",
        };

        /// <summary>Joystick gauche (appelé chaque frame par Update ; les tests l'appellent directement).</summary>
        public void Step(Vector2 stick)
        {
            if (!IsOpen) return;
            var e = _menu.Step(stick);
            if (e.Kind == RadialEventKind.Hover) Haptics.Pulse(HandSide.Left, 0.08f, 0.012f);
            if (e.Kind == RadialEventKind.Denied) Haptics.Pulse(HandSide.Left, 0.15f, 0.04f);
            if (e.Kind != RadialEventKind.Confirm) return;
            Haptics.Pulse(HandSide.Left, 0.3f, 0.03f);
            Apply(Order[e.Index]);
            Close();
        }

        void Apply(Optic o)
        {
            var inHand = _loadout.Inventory.InHand;
            if (!inHand.HasValue) return;
            var state = _loadout.Inventory.Get(inHand.Value);
            if (state.Optic == o) return;
            bool changed = o == Optic.None
                ? _loadout.Optics.Detach(state)
                : _loadout.Optics.TryAttach(state, o, WeaponCatalog.Get(state.Model).RailDefault);
            if (!changed) return;
            _loadout.Publish();
            AnyOpticChanged?.Invoke(this, o);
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
