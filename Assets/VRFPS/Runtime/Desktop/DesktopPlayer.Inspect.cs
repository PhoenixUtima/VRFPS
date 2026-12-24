using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Player;

namespace VRFPS.Desktop
{
    /// <summary>Arme regardée de près, souris libre : un clic sur son viseur le range, un clic sur un viseur de l'inventaire le monte.</summary>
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

        /// <summary>De profil devant les yeux, le dessus un peu tourné vers soi.</summary>
        Pose InspectPose()
        {
            var eye = Eye;
            var rot = eye.rotation * Quaternion.Euler(-24f, 0f, 0f) * Quaternion.LookRotation(Vector3.left, Vector3.up);
            var grip = _view.GripPoint.localPosition;
            var middle = Vector3.Lerp(grip, _view.transform.InverseTransformPoint(_view.Muzzle.position), 0.35f);
            float away = WeaponCatalog.Get(_view.Id).LongGun ? 0.52f : 0.4f;
            return new Pose(eye.position + eye.rotation * new Vector3(0f, -0.03f, away) - rot * middle, rot);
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
            var cam = _inputs.Head.GetComponent<Camera>();
            if (!optic || !cam) return null;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var r in optic.GetComponentsInChildren<MeshRenderer>())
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
            const float margin = 8f;
            return new Rect(min.x - margin, cam.pixelHeight - max.y - margin, max.x - min.x + 2f * margin, max.y - min.y + 2f * margin);
        }

        /// <summary>Clic (pixels, y vers le bas, comme les cases).</summary>
        public void ClickInspect(Vector2 at, float width, float height)
        {
            if (!Inspecting || !_view) return;
            var choices = InspectChoices();
            for (int i = 0; i < choices.Count; i++)
                if (ChoiceRect(i, choices.Count, width, height).Contains(at)) { MountOptic(choices[i].optic); return; }
            if (MountedRect() is Rect r && r.Contains(at)) StowOptic();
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
