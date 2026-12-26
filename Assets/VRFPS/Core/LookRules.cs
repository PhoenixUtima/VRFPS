using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Hauteur du regard à l'écran et au doigt (degrés). Au casque, c'est la vraie tête : aucune limite.</summary>
    public static class LookRules
    {
        /// <summary>Vers le bas : on voit ses pieds. Vers le haut : ce qu'un cou permet, moins à plat ventre.</summary>
        public const float Down = 85f, UpStanding = 70f, UpProne = 45f;
        /// <summary>Le regard ralentit sur ces derniers degrés, au lieu de buter.</summary>
        const float Soft = 14f;

        public static float Up(bool prone) => prone ? UpProne : UpStanding;

        /// <param name="pitch">Regard d'avant, + vers le bas.</param>
        /// <param name="up">Mouvement demandé, + vers le haut.</param>
        public static float Pitch(float pitch, float up, bool prone)
        {
            float limit = Up(prone);
            if (up <= 0f) return Mathf.Min(pitch - up, Down);
            // Libre jusqu'à la zone molle, puis de moins en moins : même arrivée en un grand geste ou en dix petits.
            float free = Mathf.Max(0f, pitch + limit - Soft);
            if (up <= free) return pitch - up;
            float left = Mathf.Min(Soft, pitch + limit);
            return left <= 0f ? pitch : -limit + left * Mathf.Exp(-(up - free) / Soft);
        }
    }
}
