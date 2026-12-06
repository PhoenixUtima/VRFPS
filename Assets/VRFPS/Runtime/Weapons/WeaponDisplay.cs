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
            if (!keepZones)
                foreach (var c in view.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);

            var opticPrefab = slot.Optic != Optic.None && optics != null && (int)slot.Optic < optics.Length ? optics[(int)slot.Optic] : null;
            if (opticPrefab)
            {
                var o = Object.Instantiate(opticPrefab, view.transform);
                o.name = opticPrefab.name;
                o.transform.localRotation = Quaternion.identity;
                o.transform.localPosition = OpticMount.RailLocalPosition(view, slot.RailPos);
                foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                foreach (var b in o.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
            }
            if (view.IronSights) view.IronSights.SetActive(!opticPrefab);
            return view;
        }

        /// <summary>
        /// Boîte englobant l'arme (repère de l'arme), sur un enfant « Body ». Déclencheur pour l'arme tenue
        /// (sert aux requêtes de collision contre les murs), solide pour l'arme au sol.
        /// </summary>
        public static BoxCollider EnsureBody(WeaponView view, bool trigger)
        {
            var existing = view.transform.Find("Body");
            var box = existing ? existing.GetComponent<BoxCollider>() : null;
            if (!box)
            {
                var go = new GameObject("Body");
                go.transform.SetParent(view.transform, false);
                box = go.AddComponent<BoxCollider>();
            }
            var b = LocalBounds(view);
            box.center = b.center;
            box.size = b.size + Vector3.one * (BodyPadding * 2f);
            box.isTrigger = trigger;
            return box;
        }

        /// <summary>Volume des maillages visibles de l'arme (hors flash), à défaut ses points clés.</summary>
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
