using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;

namespace VRFPS.Weapons
{
    /// <summary>Copies d'armes pour l'affichage (étuis, arme au sol) et volume solide d'une arme.</summary>
    public static class WeaponDisplay
    {
        public const float BodyPadding = 0.015f;

        /// <summary>
        /// Copie inerte d'une arme, avec son viseur monté. <paramref name="keepZones"/> : garde les zones de prise
        /// (arme au sol, à ramasser) ; sinon, aucun collider (arme dans un étui).
        /// </summary>
        public static WeaponView BuildCopy(WeaponView prefab, OpticView[] optics, WeaponSlotNet slot, Transform parent, bool keepZones)
        {
            var view = Object.Instantiate(prefab, parent, false);
            view.name = prefab.name;
            view.transform.localPosition = Vector3.zero;
            view.transform.localRotation = Quaternion.identity;
            if (view.MuzzleFlash) view.MuzzleFlash.SetActive(false);
            if (view.Selector) view.Selector.Set(slot.Mode, true);
            if (view.Cover) view.Cover.Show(ItemId.None, slot.PortOpen);
            if (!keepZones)
                foreach (var c in view.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);

            var opticPrefab = slot.Optic != Optic.None && optics != null && (int)slot.Optic < optics.Length ? optics[(int)slot.Optic] : null;
            if (opticPrefab)
            {
                var o = BuildOpticCopy(opticPrefab, view.transform);
                o.transform.localPosition = OpticMount.RailLocalPosition(view, slot.RailPos);
            }
            if (view.IronSights) view.IronSights.SetActive(!opticPrefab);
            if (slot.Suppressed && optics != null && (int)Optic.Suppressor < optics.Length && optics[(int)Optic.Suppressor])
                view.Screw(BuildOpticCopy(optics[(int)Optic.Suppressor], view.transform));
            if (slot.Side != Optic.None && optics != null && (int)slot.Side < optics.Length && optics[(int)slot.Side])
                view.Fix(BuildOpticCopy(optics[(int)slot.Side], view.transform));
            return view;
        }

        /// <summary>
        /// Enveloppe de l'arme (repère de l'arme) sur un enfant « Body » : un pavé par élément de
        /// <see cref="WeaponView.BodyParts"/> (E12) plus un pour le viseur monté, sinon un pavé englobant. Déclencheurs pour
        /// l'arme tenue (requêtes contre les murs), solides pour l'arme au sol. Rappelable : les pavés sont réutilisés.
        /// </summary>
        public static BoxCollider[] EnsureBody(WeaponView view, bool trigger)
        {
            var existing = view.transform.Find("Body");
            var go = existing ? existing.gameObject : null;
            if (!go)
            {
                go = new GameObject("Body");
                go.transform.SetParent(view.transform, false);
            }
            var parts = new List<Bounds>();
            if (view.BodyParts != null && view.BodyParts.Length > 0)
            {
                parts.AddRange(view.BodyParts);
                foreach (var o in view.GetComponentsInChildren<OpticView>(true))
                    if (MeshBounds(view.transform, o.transform, out var ob)) parts.Add(ob);
            }
            else parts.Add(LocalBounds(view));
            var boxes = new List<BoxCollider>();
            foreach (var c in go.GetComponents<BoxCollider>()) if (c.enabled) boxes.Add(c);
            while (boxes.Count < parts.Count) boxes.Add(go.AddComponent<BoxCollider>());
            for (int i = parts.Count; i < boxes.Count; i++)
            {
                boxes[i].enabled = false; // retiré en fin d'image : plus compté d'ici là
                Object.Destroy(boxes[i]);
            }
            if (boxes.Count > parts.Count) boxes.RemoveRange(parts.Count, boxes.Count - parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                boxes[i].center = parts[i].center;
                boxes[i].size = parts[i].size + Vector3.one * (BodyPadding * 2f);
                boxes[i].isTrigger = trigger;
            }
            return boxes.ToArray();
        }

        /// <summary>Distance de la paume à l'enveloppe (∞ sans pavé).</summary>
        public static float SurfaceDistance(BoxCollider[] parts, Vector3 palm)
        {
            float best = float.PositiveInfinity;
            if (parts == null) return best;
            foreach (var p in parts)
                if (p && p.enabled) best = Mathf.Min(best, WeaponView.SurfaceDistance(p, palm));
            return best;
        }

        /// <summary>Volume des maillages sous <paramref name="under"/>, en repère de <paramref name="root"/>.</summary>
        static bool MeshBounds(Transform root, Transform under, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (var mf in under.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any;
        }

        /// <summary>Volume des maillages visibles de l'arme (hors flash), à défaut ses points clés.</summary>
        /// <summary>Copie inerte d'un viseur (sans collider, scripts coupés : jamais reliée à la caméra de lunette).</summary>
        public static OpticView BuildOpticCopy(OpticView prefab, Transform parent)
        {
            var o = Object.Instantiate(prefab, parent, false);
            o.name = prefab.name;
            o.transform.localPosition = Vector3.zero;
            o.transform.localRotation = Quaternion.identity;
            foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var b in o.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
            return o;
        }

        /// <summary>Boîte des maillages sous <paramref name="content"/>, dans le repère de <paramref name="frame"/>.</summary>
        public static Bounds LocalBounds(Transform content, Transform frame)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in content.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = frame.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        public static Bounds LocalBounds(WeaponView view)
        {
            var root = view.transform;
            bool any = false;
            var b = new Bounds();
            void Add(Vector3 local)
            {
                if (!any) { b = new Bounds(local, Vector3.zero); any = true; }
                else b.Encapsulate(local);
            }
            foreach (var mf in view.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || (view.MuzzleFlash && mf.transform.IsChildOf(view.MuzzleFlash.transform))) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Add(root.InverseTransformPoint(mf.transform.TransformPoint(c)));
                }
            }
            if (!any)
            {
                foreach (var t in new[] { view.GripPoint, view.BarrelPoint, view.Muzzle, view.RailStart, view.RailEnd })
                    if (t) Add(root.InverseTransformPoint(t.position));
                b.Expand(0.04f);
            }
            return b;
        }
    }
}
