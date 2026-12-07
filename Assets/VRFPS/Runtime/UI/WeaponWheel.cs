using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>
    /// X : menu en rond des 4 armes, toujours à la même place (mémoire du geste). Il apparaît à 25 cm devant la main
    /// gauche, tourné vers le joueur, et reste fixe : on y attrape une arme à la gâchette latérale, avec l'une ou
    /// l'autre main, et elle va dans cette main (l'arme tenue est rangée). La case survolée par une main s'éclaire.
    /// Le joystick gauche reste au déplacement ; le menu se ferme si l'on s'en éloigne.
    /// </summary>
    public class WeaponWheel : MonoBehaviour
    {
        public const float Distance = 0.25f;
        public const float Lift = 0.05f;
        public const float WheelRadius = 0.13f;
        public const float SlotSize = 0.1f;
        public const float IconSize = 0.095f;
        public const float SlotReach = 0.07f;
        public const float AutoCloseDistance = 1.5f;

        public Material DiscMaterial;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        RadialMenu _menu;
        Vector3 _openHead;
        readonly List<ItemId> _ids = new List<ItemId>();

        public bool IsOpen => _menu && _menu.IsOpen;
        public RadialMenu Menu => _menu;
        /// <summary>Une case par arme de l'inventaire, dans son ordre (celui du catalogue : mêmes places).</summary>
        public int Count => _loadout.Inventory.All.Count;
        public int IndexOf(ItemId item) { Fill(); return _ids.IndexOf(item); }
        public Vector3 SlotPosition(ItemId item) => _menu.SlotPosition(IndexOf(item));

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
        }

        void Fill()
        {
            _ids.Clear();
            _ids.AddRange(_loadout.Inventory.All);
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
            foreach (var item in _ids)
            {
                var state = _loadout.Inventory.Get(item);
                var id = state.Model;
                var spec = WeaponCatalog.Get(id);
                var ammo = state.Ammo;
                var loc = _loadout.Inventory.Location(item);
                bool inHand = loc == WeaponLocation.Hand;
                bool dropped = loc == WeaponLocation.Dropped;
                var prefab = _rig && (int)id < _rig.Prefabs.Length ? _rig.Prefabs[(int)id] : null;
                items.Add(new RadialMenu.Item
                {
                    Label = spec.DisplayName,
                    Detail = $"{Where(loc)} · {ammo.Magazine}/{ammo.Reserve}",
                    Icon = prefab ? prefab.gameObject : null,
                    Enabled = !inHand && !dropped,
                    Current = inHand,
                });
            }

            var head = _avatar.Head;
            var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            var pos = _avatar.Hand(HandSide.Left).position + fwd.normalized * Distance + Vector3.up * Lift;
            var face = Vector3.ProjectOnPlane(pos - head.position, Vector3.up);
            var rot = Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face : fwd, Vector3.up);
            _openHead = head.position;
            _menu.OpenAt(new Pose(pos, rot), head, items, WheelRadius, SlotSize, IconSize);
        }

        public static string Where(WeaponLocation loc) => loc switch
        {
            WeaponLocation.Hand => "en main",
            WeaponLocation.BackLeft => "dos gauche",
            WeaponLocation.BackRight => "dos droit",
            WeaponLocation.Thigh => "cuisse",
            WeaponLocation.Dropped => "au sol",
            _ => "réserve",
        };

        /// <summary>Gâchette latérale : prend l'arme de la case à portée de la paume. Vrai si l'appui est consommé.</summary>
        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOpen) return false;
            int i = _menu.Nearest(palm, SlotReach);
            if (i < 0) return false;
            var item = _ids[i];
            var loc = _loadout.Inventory.Location(item);
            if (loc == WeaponLocation.Hand || loc == WeaponLocation.Dropped) { _menu.Deny(); Haptics.Pulse(hand, 0.15f, 0.04f); return true; }
            if (!_loadout.Equip(item, hand)) { _menu.Deny(); return true; }
            _menu.Flash(i);
            Haptics.Pulse(hand, 0.35f, 0.04f);
            Close();
            return true;
        }

        void Update()
        {
            if (!IsOpen) return;
            if (Vector3.Distance(_avatar.Head.position, _openHead) > AutoCloseDistance) { Close(); return; }
            int best = -1;
            HandSide bestSide = HandSide.Left;
            float bestD = float.MaxValue;
            foreach (var side in new[] { HandSide.Left, HandSide.Right })
            {
                var p = _avatar.Hand(side).position;
                int i = _menu.Nearest(p, SlotReach);
                if (i < 0) continue;
                float d = Vector3.Distance(_menu.SlotPosition(i), p);
                if (d < bestD) { best = i; bestD = d; bestSide = side; }
            }
            if (best >= 0 && best != _menu.Highlighted) Haptics.Pulse(bestSide, 0.1f, 0.015f);
            _menu.SetHover(best);
        }

        void OnDestroy()
        {
            if (_menu) Destroy(_menu.gameObject);
        }
    }
}
