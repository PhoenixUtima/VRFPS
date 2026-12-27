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
        /// <summary>Sac au dos : loin de la peau, il ne se réchauffe qu'un peu.</summary>
        public const float Pack = 0.45f;
        /// <summary>Silhouettes des cibles : tièdes, bien visibles sur le décor.</summary>
        public const float Target = 0.6f;
        /// <summary>Décor le plus chaud (sol en plein soleil).</summary>
        public const float AmbientMax = 0.35f;
        /// <summary>Rang des vitres dans la file de rendu, juste avant les autres transparents (3000).</summary>
        public const int GlassQueue = 2999;
        public const float PerShot = 0.08f;
        /// <summary>Constante de temps du refroidissement (s).</summary>
        public const float CoolTau = 8f;

        public static float AfterShot(float heat) => Mathf.Min(1f, heat + PerShot);

        public static float Cool(float heat, float dt) => heat * Mathf.Exp(-Mathf.Max(0f, dt) / CoolTau);
    }
}
