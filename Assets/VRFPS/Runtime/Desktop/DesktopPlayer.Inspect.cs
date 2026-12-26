using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Player;
using VRFPS.Sights;

namespace VRFPS.Desktop
{
    /// <summary>Arme inclinée dans la main, souris libre : son viseur se glisse dehors (il va dans l'inventaire), un viseur de l'inventaire se glisse sur l'arme.</summary>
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

        // ---------- Arme inclinée ----------

        /// <summary>Poignée par rapport aux yeux (x du côté de la main) : l'arme reste dans la main, à sa droite, jamais devant le visage.</summary>
        static readonly Vector3 TiltedLong = new Vector3(0.17f, -0.13f, 0.44f), TiltedShort = new Vector3(0.11f, -0.08f, 0.42f), Lowered = new Vector3(0.30f, -0.32f, 0.36f);
        /// <summary>Canon vers la main libre et un peu levé (degrés) : elle voit le flanc et le puits du chargeur.</summary>
        const float TiltYaw = 48f, TiltPitch = 18f;
        /// <summary>Roulis : dessous vers la main libre (chargeur), dessus vers soi (viseur, culasse ; davantage pour un verrou, de l'autre côté).</summary>
        const float CantMagazine = -14f, CantOptic = 14f, CantAction = 24f, CantBolt = 52f;
        /// <summary>Culasse d'une arme longue : elle avance vers le milieu de l'image, son arrière sort du bord.</summary>
        static readonly Vector3 ActionShift = new Vector3(-0.12f, 0.02f, 0.05f);
        float _cant, _shift;

        void StepCant(float dt)
        {
            float wanted = !Reloading ? CantOptic : Step != ReloadStep.Action ? CantMagazine : _view && ActionRules.BoltAction(_view.Id) ? CantBolt : CantAction;
            _cant = _inspect <= 0f ? wanted : Mathf.MoveTowards(_cant, wanted, 220f * dt);
            _shift = Mathf.MoveTowards(_shift, Reloading && Step == ReloadStep.Action && _view && WeaponCatalog.Get(_view.Id).LongGun ? 1f : 0f, 5f * dt);
        }

        /// <summary>L'arme s'incline dans la main (viseur, rechargement), comme on le fait en vrai ; inventaire ouvert, elle s'abaisse.</summary>
        Pose TiltedPose()
        {
            var eye = Eye;
            float s = GunHand == HandSide.Right ? 1f : -1f;
            var at = Bagging ? Lowered : WeaponCatalog.Get(_view.Id).LongGun ? TiltedLong : TiltedShort;
            if (!Bagging) at += ActionShift * Mathf.SmoothStep(0f, 1f, _shift);
            at.x *= s;
            var rot = eye.rotation * (Bagging ? Quaternion.Euler(30f, -20f * s, 0f) : Quaternion.Euler(-TiltPitch, -TiltYaw * s, _cant * s));
            return new Pose(eye.position + eye.rotation * at - rot * _view.GripPoint.localPosition, rot);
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

        /// <summary>Silencieux vissé, à l'écran ; null sans.</summary>
        public Rect? MufflerRect() => _view && _view.Suppressor ? ScreenRect(_view.Suppressor.transform, 8f) : null;

        /// <summary>Lampe ou laser, à l'écran ; null sans.</summary>
        public Rect? SideRect() => _view && _view.Side ? ScreenRect(_view.Side.transform, 8f) : null;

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
                if (Dragged == null && MufflerRect() is Rect m && m.Contains(Pointer) && StowOptic(Optic.Suppressor)) StartDrag(Optic.Suppressor);
                if (Dragged == null && SideRect() is Rect l && l.Contains(Pointer) && _view.Side.Type is Optic side && StowOptic(side)) StartDrag(side);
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
            var place = OpticRules.PlaceOf(Dragged.Value);
            var pose = _view.MountPose(Dragged.Value, WeaponCatalog.Get(_view.Id).RailDefault);
            var rot = _weapon.rotation * pose.rotation;
            var off = place == MountPlace.Muzzle ? Vector3.forward : place == MountPlace.Side ? Vector3.right : Vector3.up;
            var at = OverWeapon ? _weapon.position + _rig.WallShift(_view) + _weapon.rotation * pose.position + rot * off * 0.012f : UnderPointer(pose.position) - rot * _draggedCenter;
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

        /// <summary>Le viseur de l'arme (ou ce qui occupe la place de cet accessoire) va dans l'inventaire.</summary>
        public bool StowOptic(Optic which = Optic.None)
        {
            var state = _loadout.Inventory.Get(_view.Item);
            var place = OpticRules.PlaceOf(which);
            var on = OpticRules.On(state, place);
            if (on == Optic.None) return true;
            if (!_bag.StoreOptic(on)) { Say("Inventaire plein"); return false; }
            OpticRules.TakeOff(state, place);
            _loadout.Publish();
            Sfx.Play(SoundId.OpticDetach, _view.transform.position);
            return true;
        }

        /// <summary>Un viseur de l'inventaire va sur l'arme ; celui qui y était prend sa place.</summary>
        public void MountOptic(Optic optic)
        {
            var state = _loadout.Inventory.Get(_view.Item);
            if (!WeaponCatalog.IsCompatible(state.Model, optic) || !_bag.TakeOptic(optic)) return;
            if (!StowOptic(optic)) { _bag.StoreOptic(optic); return; }
            OpticRules.TryAttach(state, optic, WeaponCatalog.Get(state.Model).RailDefault);
            _loadout.Publish();
            Sfx.Play(SoundId.OpticAttach, _view.transform.position);
        }
    }
}
