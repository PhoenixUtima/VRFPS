using UnityEngine;

namespace VRFPS.Core
{
    public static class ScopeOptics
    {
        public static float Magnification(Optic optic) => optic switch
        {
            Optic.Scope4x => 4f,
            Optic.Scope8x => 8f,
            Optic.NightVision => 4f,
            Optic.Thermal => 3f,
            _ => 1f,
        };

        /// <summary>Lunette (caméra de lunette, lentille oculaire) : tout ce qui grossit.</summary>
        public static bool IsScope(Optic optic) => Magnification(optic) > 1f;

        /// <summary>Vision nocturne : texture HDR (gain fort, sinon bandes).</summary>
        public static bool IsHdr(Optic optic) => optic == Optic.NightVision;

        /// <summary>Mode de la lentille (shader ScopeLens) : 0 lunette, 1 vision nocturne, 2 thermique.</summary>
        public static int LensMode(Optic optic) => optic switch
        {
            Optic.NightVision => 1,
            Optic.Thermal => 2,
            _ => 0,
        };

        /// <summary>
        /// Champ vertical de la caméra de lunette : la lentille couvre un angle θ vu depuis l'œil,
        /// la caméra doit filmer θ / grossissement pour que tout paraisse « mag » fois plus gros.
        /// </summary>
        public static float CameraFovDeg(float lensRadius, float eyeToLens, float magnification) =>
            2f * Mathf.Atan(lensRadius / Mathf.Max(eyeToLens, 1e-3f) / magnification) * Mathf.Rad2Deg;

        /// <summary>Dégagement oculaire de référence (m) : l'image de la lunette est calculée pour lui, quelle que soit la position réelle de l'œil.</summary>
        public const float NominalEyeRelief = 0.08f;

        /// <summary>Un millième (1 m à 1000 m) dans l'image, en rayons de lentille : les graduations du réticule sont justes.</summary>
        public static float MilInLens(float lensRadius, float magnification) => 0.001f * magnification * NominalEyeRelief / lensRadius;

        /// <summary>Champ fixe de la lunette (image stable, comme un écran filmé au bout du viseur).</summary>
        public static float FixedFovDeg(float lensRadius, float magnification) =>
            CameraFovDeg(lensRadius, NominalEyeRelief, magnification);
    }
}
