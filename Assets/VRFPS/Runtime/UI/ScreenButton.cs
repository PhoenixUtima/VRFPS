using UnityEngine;

namespace VRFPS.UI
{
    public enum ScreenAction : byte { OpenMenu }

    /// <summary>Bouton d'un <see cref="PointerScreen"/> : rectangle centré sur l'objet, s'éclaire quand le laser est dessus.</summary>
    public class ScreenButton : MonoBehaviour
    {
        public Vector2 Size = new Vector2(0.13f, 0.06f);
        public ScreenAction Action;
        /// <summary>Face du bouton (shader VRFPS/Panel) ; son bord s'allume au survol.</summary>
        public Renderer Face;

        static readonly int GlowId = Shader.PropertyToID("_EdgeGlow");
        Material _material;
        public bool Hovered { get; private set; }
        /// <summary>Ce que fait ce bouton, à la place d'<see cref="Action"/>.</summary>
        public System.Action Pressed;

        public void SetHover(bool on)
        {
            if (Hovered == on) return;
            Hovered = on;
            if (!Face || !Application.isPlaying) return;
            if (!_material) _material = Face.material; // copie propre à ce bouton
            _material.SetFloat(GlowId, on ? 1f : 0.35f);
        }

        void OnDestroy()
        {
            if (_material) Destroy(_material);
        }
    }
}
