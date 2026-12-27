using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    /// <summary>Monte la poignée choisie sur une arme affichée : le corps change de maillage, la main de pose. L'arme tire et se tient pareil.</summary>
    public sealed class GripKit : MonoBehaviour
    {
        public const string ForeModel = "PoigneeAvant";
        public GripShape Shape { get; private set; }
        public GameObject Fore { get; private set; }
        Mesh _own;
        CrosseFit _fit;

        /// <summary>Vrai : l'arme a changé de pièces, sa couche de peinture est à refaire.</summary>
        public static bool Set(WeaponView view, PaintJob job)
        {
            var shape = view.GripBody && view.GripForms.Length >= (int)job.Grip ? job.Grip : GripShape.Own;
            bool fore = job.Fore && view.ForeAt != Vector3.zero;
            if (!view.TryGetComponent(out GripKit kit))
            {
                if (shape == GripShape.Own && !fore) return false;
                kit = view.gameObject.AddComponent<GripKit>();
                kit._own = view.GripBody ? view.GripBody.sharedMesh : null;
                kit._fit = view.HandFit;
            }
            if (kit.Shape == shape && (bool)kit.Fore == fore) return false;
            if (kit.Shape != shape)
            {
                kit.Shape = shape;
                view.GripBody.sharedMesh = shape == GripShape.Own ? kit._own : view.GripForms[(int)shape - 1].Mesh;
                view.HandFit = shape == GripShape.Own ? kit._fit : view.GripForms[(int)shape - 1].Fit;
            }
            if (fore && !kit.Fore) kit.Mount(view);
            else if (!fore && kit.Fore) { kit.Fore.SetActive(false); Destroy(kit.Fore); kit.Fore.transform.SetParent(null, false); kit.Fore = null; }
            return true;
        }

        void Mount(WeaponView view)
        {
            if (!HeldModels.Find(ForeModel, out var mesh, out var look)) return;
            Fore = new GameObject("Poignée avant");
            Fore.layer = view.gameObject.layer;
            Fore.transform.SetParent(view.transform, false);
            Fore.transform.localPosition = view.ForeAt;
            Fore.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = Fore.AddComponent<MeshRenderer>();
            r.sharedMaterials = look;
            if (view.GripBody) r.forceRenderingOff = view.GripBody.GetComponent<Renderer>().forceRenderingOff;
        }
    }
}
