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
        readonly List<WeaponId> _ids = new List<WeaponId>();

        public bool IsOpen => _menu && _menu.IsOpen;
        public RadialMenu Menu => _menu;
        public int Count => WeaponCatalog.All.Count;
        public int IndexOf(WeaponId id) { Fill(); return _ids.IndexOf(id); }
        public Vector3 SlotPosition(WeaponId id) => _menu.SlotPosition(IndexOf(id));

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
        }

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
                    Enabled = !inHand,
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

        /// <summary>Gâchette latérale : prend l'arme de la case à portée de la paume. Vrai si l'appui est consommé.</summary>
        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOpen) return false;
            int i = _menu.Nearest(palm, SlotReach);
            if (i < 0) return false;
            var id = _ids[i];
            if (_loadout.Inventory.InHand == id) { _menu.Deny(); return true; }
            if (!_loadout.Equip(id, hand)) { _menu.Deny(); return true; }
            _menu.Flash(i);
            Close();
            return true;
        }

        void Update()
        {
            if (!IsOpen) return;
            if (Vector3.Distance(_avatar.Head.position, _openHead) > AutoCloseDistance) { Close(); return; }
            int best = -1;
            float bestD = float.MaxValue;
            foreach (var side in new[] { HandSide.Left, HandSide.Right })
            {
                var p = _avatar.Hand(side).position;
                int i = _menu.Nearest(p, SlotReach);
                if (i < 0) continue;
                float d = Vector3.Distance(_menu.SlotPosition(i), p);
                if (d < bestD) { best = i; bestD = d; }
            }
            _menu.SetHover(best);
        }

        void OnDestroy()
        {
            if (_menu) Destroy(_menu.gameObject);
        }
    }
}
