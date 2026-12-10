using System;

namespace VRFPS.Core
{
    /// <summary>
    /// Canon basculant du pistolet (étape 2, 2026-12-10, système Browning) : il recule d'abord avec la glissière
    /// (<see cref="Unlock"/>), puis son arrière s'abaisse (la bouche se relève un peu) sur <see cref="TiltTravel"/>,
    /// et s'arrête là ; la glissière continue seule.
    /// </summary>
    public static class BarrelTilt
    {
        /// <summary>Recul commun du canon et de la glissière (m).</summary>
        public const float Unlock = 0.003f;
        /// <summary>Course de glissière pendant laquelle le canon bascule (m).</summary>
        public const float TiltTravel = 0.005f;
        /// <summary>Bascule finale (degrés ; arrière vers le bas).</summary>
        public const float MaxDeg = 1.1f;

        /// <summary>Recul (m) et bascule (degrés, arrière vers le bas) du canon pour cette course de glissière.</summary>
        public static (float back, float deg) Pose(float travel)
        {
            travel = Math.Max(0f, travel);
            float k = Math.Min(1f, Math.Max(0f, (travel - Unlock) / TiltTravel));
            return (Math.Min(travel, Unlock), MaxDeg * k);
        }
    }
}
