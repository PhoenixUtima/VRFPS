using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Point du corps (au sol, repère du rig) : il ne suit la tête que quand elle s'en écarte de plus de
    /// <see cref="LeanRadius"/>. Se pencher (au-dessus d'une table) ne déplace donc pas la capsule du joueur :
    /// seule la vue bouge. Marcher dans la pièce, au-delà, entraîne le corps.
    /// </summary>
    public static class BodyAnchor
    {
        /// <summary>Écart tête-corps toléré avant d'entraîner le corps (m).</summary>
        public const float LeanRadius = 0.35f;

        public static Vector2 Follow(Vector2 body, Vector2 head, float radius = LeanRadius)
        {
            var d = head - body;
            float m = d.magnitude;
            return m <= radius ? body : head - d * (radius / m);
        }
    }
}
