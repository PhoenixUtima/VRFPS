using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Sights
{
    /// <summary>Sur chaque prefab d'optique. Origine = point d'appui sur le rail, +Z = axe de visée.</summary>
    public class OpticView : MonoBehaviour
    {
        public Optic Type;
        /// <summary>Centre de la vitre (point rouge/holo) ou de la lentille oculaire (lunette) ; forward = axe.</summary>
        public Transform LensCenter;
        public float LensRadius = 0.015f;
        /// <summary>Vitre ou lentille portant le shader du viseur.</summary>
        public Renderer Lens;
        /// <summary>Longueur du tube devant la lentille : la caméra de lunette ne doit pas filmer l'intérieur.</summary>
        public float TubeLength;
        /// <summary>Lentille d'objectif (lunettes) : vue depuis l'avant, elle montre l'image dézoomée.</summary>
        public Transform FrontLensCenter;
        public Renderer FrontLens;

        public bool IsScope => Type == Optic.Scope4x || Type == Optic.Scope8x;
    }
}
