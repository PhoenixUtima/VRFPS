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

        /// <summary>Dégagement oculaire de référence (m) : l'image de la lunette est calculée pour lui, quelle que soit la position réelle de l'œil.</summary>
        public const float NominalEyeRelief = 0.08f;
        public const float MaxReversedFov = 150f;

        /// <summary>Champ fixe de la lunette (image stable, comme un écran filmé au bout du viseur).</summary>
        public static float FixedFovDeg(float lensRadius, float magnification) =>
            CameraFovDeg(lensRadius, NominalEyeRelief, magnification);

        /// <summary>Lunette regardée par l'objectif (arme à l'envers) : grossissement inversé, dézoom.</summary>
        public static float ReversedFovDeg(float lensRadius, float magnification) =>
            Mathf.Min(MaxReversedFov, CameraFovDeg(lensRadius, NominalEyeRelief, 1f / Mathf.Max(magnification, 1f)));
    }
}
