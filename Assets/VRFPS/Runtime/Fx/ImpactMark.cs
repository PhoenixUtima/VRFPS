using System;
using UnityEngine;

namespace VRFPS.Fx
{
    /// <summary>
    /// Marque d'impact (quad sombre posé sur la surface, enfant de l'objet touché). L'objet s'appelle « Impact ».
    /// FxManager règle son opacité (FxRules.MarkAlpha) et la rend au pool quand elle a disparu.
    /// </summary>
    public class ImpactMark : MonoBehaviour
    {
        public const string ObjectName = "Impact";

        public MeshRenderer Renderer;

        [NonSerialized] public float Born;
        [NonSerialized] public float Life = 9f;
        [NonSerialized] public Color Tint = Color.white;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock s_Mpb;

        public float Alpha(float now) => FxRules.MarkAlpha(now - Born, Life);

        public void Apply(float alpha)
        {
            if (!Renderer) return;
            s_Mpb ??= new MaterialPropertyBlock();
            var c = Tint;
            c.a *= alpha;
            s_Mpb.SetColor(BaseColorId, c);
            Renderer.SetPropertyBlock(s_Mpb);
        }
    }
}
