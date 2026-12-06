using UnityEngine;

namespace VRFPS.Core
{
    public static class ScopeOptics
    {
        public static float Magnification(Optic optic) => optic switch
        {
            Optic.Scope4x => 4f,
            Optic.Scope8x => 8f,
            _ => 1f,
        };

        /// <summary>
        /// Champ vertical de la caméra de lunette : la lentille couvre un angle θ vu depuis l'œil,
        /// la caméra doit filmer θ / grossissement pour que tout paraisse « mag » fois plus gros.
        /// </summary>
        public static float CameraFovDeg(float lensRadius, float eyeToLens, float magnification) =>
            2f * Mathf.Atan(lensRadius / Mathf.Max(eyeToLens, 1e-3f) / magnification) * Mathf.Rad2Deg;
    }
}
