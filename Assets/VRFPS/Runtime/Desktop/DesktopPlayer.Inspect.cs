using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Player;
using VRFPS.Sights;

namespace VRFPS.Desktop
{
    /// <summary>Arme regardée de près, souris libre : son viseur se glisse dehors (il va dans l'inventaire), un viseur de l'inventaire se glisse sur l'arme.</summary>
    public partial class DesktopPlayer
    {
        const float InspectSeconds = 0.22f;
        PlayerBag _bag;
        float _inspect;

        public bool Inspecting { get; private set; }

        public void Inspect()
        {
            if (Inspecting) { Inspecting = false; return; }
            if (!Ready || Busy || _frozen) return;
            if (!_view) { Say("Prends d'abord une arme en main"); return; }
            Inspecting = true;
        }

        /// <summary>De profil devant les yeux, le dessus un peu tourné vers soi. Rechargement : du côté du levier, ou dessous visible.</summary>
        Pose InspectPose()
        {
            var eye = Eye;
            bool other = Reloading && ActionRules.BoltAction(_view.Id);
            var rot = eye.rotation * Quaternion.Euler(Reloading ? -8f : -24f, 0f, 0f) * Quaternion.LookRotation(other ? Vector3.right : Vector3.left, Vector3.up);
            var grip = _view.GripPoint.localPosition;
            var middle = Vector3.Lerp(grip, _view.transform.InverseTransformPoint(_view.Muzzle.position), Reloading ? 0.2f : 0.35f);
            float away = WeaponCatalog.Get(_view.Id).LongGun ? 0.52f : 0.4f;
            return new Pose(eye.position + eye.rotation * new Vector3(0f, Reloading ? 0.05f : -0.03f, away) - rot * middle, rot);
        }

        // ---------- Souris ----------

        /// <summary>Viseurs rangés qui vont sur cette arme : lesquels, et combien.</summary>
        public List<(Optic optic, int count)> InspectChoices()
        {
            var all = new List<(Optic, int)>();
            if (!_view || !_bag) return all;
            foreach (var i in _bag.Contents.Items)
            {
                if (i.Kind != BagKind.Optic || !WeaponCatalog.IsCompatible(_view.Id, i.Optic)) continue;
                int k = all.FindIndex(a => a.Item1 == i.Optic);
                if (k < 0) all.Add((i.Optic, 1)); else all[k] = (i.Optic, all[k].Item2 + 1);
            }
            return all;
        }

        /// <summary>Case d'un viseur à l'écran (pixels, y vers le bas).</summary>
        public static Rect ChoiceRect(int index, int count, float width, float height)
        {
            float w = Mathf.Min(height * 0.24f, width * 0.9f / Mathf.Max(1, count)), h = height * 0.075f;
            return new Rect(width * 0.5f + (index - count * 0.5f) * w + 4f, height * 0.82f, w - 8f, h);
        }

        /// <summary>Viseur monté, à l'écran (pixels, y vers le bas) ; null sans viseur.</summary>
        public Rect? MountedRect()
        {
            var optic = _view && _optics ? _optics.OpticOn(_view.Item) : null;
            return optic ? ScreenRect(optic.transform, 8f) : null;
        }

        /// <summary>L'arme, à l'écran : un viseur lâché là s'y monte.</summary>
        public Rect? WeaponRect() => _view ? ScreenRect(_view.transform, 24f) : null;

        Rect? ScreenRect(Transform root, float margin)
        {
            var cam = Cam;
            if (!root || !cam) return null;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var b = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = cam.WorldToScreenPoint(r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                    if (p.z <= 0f) continue;
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
            }
            if (min.x > max.x) return null;
            return new Rect(min.x - margin, cam.pixelHeight - max.y - margin, max.x - min.x + 2f * margin, max.y - min.y + 2f * margin);
        }

        // ---------- Glisser ----------

        /// <summary>Viseur que la souris déplace, déjà compté dans l'inventaire ; null : aucun.</summary>
        public Optic? Dragged { get; private set; }
        /// <summary>Lâché ici, il se monterait sur l'arme.</summary>
        public bool OverWeapon { get; private set; }
        GameObject _draggedView;
        Vector3 _draggedCenter;
        bool _heldBefore;

        void StepInspect()
        {
            bool pressed = PointerHeld && !_heldBefore, released = !PointerHeld && _heldBefore;
            _heldBefore = PointerHeld;
            if (!Inspecting || !_view) { EndDrag(); return; }
            var cam = Cam;
            if (pressed && Dragged == null && _inspect >= 1f)
            {
                var choices = InspectChoices();
                for (int i = 0; i < choices.Count; i++)
                    if (ChoiceRect(i, choices.Count, cam.pixelWidth, cam.pixelHeight).Contains(Pointer)) { StartDrag(choices[i].optic); break; }
                var on = _loadout.Inventory.Get(_view.Item).Optic;
                if (Dragged == null && on != Optic.None && MountedRect() is Rect r && r.Contains(Pointer) && StowOptic()) StartDrag(on);
            }
            if (Dragged == null) return;
            OverWeapon = WeaponRect() is Rect gun && gun.Contains(Pointer);
            if (released)
            {
                var optic = Dragged.Value;
                bool mount = OverWeapon;
                EndDrag();
                if (mount) MountOptic(optic); else Sfx.Play2D(SoundId.WeaponRelease, 0.4f);
                return;
            }
            if (!_draggedView) return;
            // Près de l'arme, il se montre à sa place sur le rail ; ailleurs, sous la souris.
            var rail = OpticMount.RailLocalPosition(_view, WeaponCatalog.Get(_view.Id).RailDefault);
            var rot = _weapon.rotation;
            var at = OverWeapon ? _weapon.position + _rig.WallShift(_view) + rot * (rail + Vector3.up * 0.012f) : UnderPointer(rail) - rot * _draggedCenter;
            _draggedView.transform.SetPositionAndRotation(at, rot);
        }

        void StartDrag(Optic optic)
        {
            Dragged = optic;
            var prefab = (int)optic < _optics.Prefabs.Length ? _optics.Prefabs[(int)optic] : null;
            if (!prefab) return;
            _draggedView = Instantiate(prefab.gameObject);
            _draggedView.name = "Viseur glissé";
            foreach (var c in _draggedView.GetComponentsInChildren<Collider>()) Destroy(c);
            _draggedView.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds? all = null;
            foreach (var r in _draggedView.GetComponentsInChildren<MeshRenderer>())
            {
                if (all is Bounds b) { b.Encapsulate(r.bounds); all = b; } else all = r.bounds;
            }
            _draggedCenter = all?.center ?? Vector3.zero;
        }

        void EndDrag()
        {
            if (_draggedView) Destroy(_draggedView);
            _draggedView = null;
            Dragged = null;
            OverWeapon = false;
        }

        /// <summary>Le viseur de l'arme va dans l'inventaire.</summary>
        public bool StowOptic()
        {
            var state = _loadout.Inventory.Get(_view.Item);
            if (state.Optic == Optic.None) return true;
            if (!_bag.StoreOptic(state.Optic)) { Say("Inventaire plein"); return false; }
            OpticRules.Detach(state);
            _loadout.Publish();
            Sfx.Play(SoundId.OpticDetach, _view.transform.position);
            return true;
        }

        /// <summary>Un viseur de l'inventaire va sur l'arme ; celui qui y était prend sa place.</summary>
        public void MountOptic(Optic optic)
        {
            var state = _loadout.Inventory.Get(_view.Item);
            if (!WeaponCatalog.IsCompatible(state.Model, optic) || !_bag.TakeOptic(optic)) return;
            if (!StowOptic()) { _bag.StoreOptic(optic); return; }
            OpticRules.TryAttach(state, optic, WeaponCatalog.Get(state.Model).RailDefault);
            _loadout.Publish();
            Sfx.Play(SoundId.OpticAttach, _view.transform.position);
        }
    }
}
