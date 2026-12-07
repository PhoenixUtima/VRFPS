using TMPro;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Range
{
    /// <summary>
    /// Texte du stand (TextMeshPro, non éclairé) qui baisse avec l'obscurité publiée par <see cref="TimeOfDay"/>
    /// (variable globale _VRFPS_Darkness) : pleine couleur de jour, <see cref="NightScale"/> en nuit noire.
    /// L'alpha ne change pas. Ne recalcule que lorsque l'obscurité change.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class NightDimmer : MonoBehaviour
    {
        [Tooltip("Part de la couleur gardée en nuit noire (lisible, sans briller).")]
        [Range(0f, 1f)] public float NightScale = 0.4f;

        TMP_Text _text;
        Color _base;
        bool _hasBase;
        float _applied = -1f;

        void LateUpdate()
        {
            float d = Shader.GetGlobalFloat(TimeOfDay.DarknessId);
            if (d != _applied) Refresh(d);
        }

        /// <summary>Applique l'obscurité donnée (sert aussi hors jeu, pour les captures de l'éditeur).</summary>
        public void Refresh(float darkness)
        {
            if (!_hasBase)
            {
                _text = GetComponent<TMP_Text>();
                if (!_text) return;
                _base = _text.color;
                _hasBase = true;
            }
            float k = SunMath.NightTint(darkness, NightScale);
            _text.color = new Color(_base.r * k, _base.g * k, _base.b * k, _base.a);
            _applied = darkness;
        }
    }
}
