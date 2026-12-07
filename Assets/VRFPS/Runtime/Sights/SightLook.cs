using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Sights
{
    /// <summary>Applique les réglages d'un viseur à sa vitre, pour cet exemplaire seulement (bloc de propriétés).</summary>
    public static class SightLook
    {
        public static readonly int ReticleType = Shader.PropertyToID("_ReticleType");
        public static readonly int ReticleColorId = Shader.PropertyToID("_ReticleColor");
        public static readonly int RingRadius = Shader.PropertyToID("_RingRadiusDeg");

        public static readonly int PaletteId = Shader.PropertyToID("_Palette");

        static MaterialPropertyBlock _block;

        /// <summary>Palette d'une lentille de lunette numérique (shader ScopeLens).</summary>
        public static void ApplyPalette(Renderer lens, LensPalette p)
        {
            if (!lens) return;
            _block ??= new MaterialPropertyBlock();
            lens.GetPropertyBlock(_block);
            _block.SetFloat(PaletteId, (float)p);
            lens.SetPropertyBlock(_block);
        }

        public static void Apply(Renderer lens, SightSettings s)
        {
            if (!lens) return;
            _block ??= new MaterialPropertyBlock();
            lens.GetPropertyBlock(_block);
            _block.SetFloat(ReticleType, (int)s.Reticle);
            _block.SetColor(ReticleColorId, SightReticles.ToColor(s.Color));
            _block.SetFloat(RingRadius, SightReticles.RingRadiusDeg(s.Reticle));
            lens.SetPropertyBlock(_block);
        }
    }
}
