using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Chaleur vue par la lunette thermique, de 0 (froid) à 1 (corps humain). Canon : chauffe à chaque tir puis refroidit
    /// (exponentielle). Le décor sans source a une chaleur ambiante calculée par le shader de chaleur (au plus AmbientMax).
    /// </summary>
    public static class HeatModel
    {
        public const float Player = 1f;
        /// <summary>Silhouettes des cibles : tièdes, bien visibles sur le décor.</summary>
        public const float Target = 0.6f;
        /// <summary>Décor le plus chaud (sol en plein soleil).</summary>
        public const float AmbientMax = 0.35f;
        public const float PerShot = 0.08f;
        /// <summary>Constante de temps du refroidissement (s).</summary>
        public const float CoolTau = 8f;

        public static float AfterShot(float heat) => Mathf.Min(1f, heat + PerShot);

        public static float Cool(float heat, float dt) => heat * Mathf.Exp(-Mathf.Max(0f, dt) / CoolTau);
    }
}
