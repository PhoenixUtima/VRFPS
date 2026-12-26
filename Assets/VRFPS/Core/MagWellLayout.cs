using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Puits de chargeur : un chargeur tenu s'emboîte tout seul quand son haut arrive à moins de
    /// <see cref="InsertReach"/> de l'entrée du puits, axes à moins de <see cref="InsertAngleDeg"/> ; le puits s'allume
    /// à moins de <see cref="GlowReach"/>.
    /// </summary>
    public static class MagWellLayout
    {
        public const float InsertReach = 0.05f;
        public const float InsertAngleDeg = 35f;
        public const float GlowReach = 0.10f;

        public static bool CanSeat(Vector3 magTop, Vector3 magUp, Vector3 wellMouth, Vector3 wellUp) =>
            Vector3.Distance(magTop, wellMouth) <= InsertReach && Vector3.Angle(magUp, wellUp) <= InsertAngleDeg;

        /// <summary>Main serrée sur le chargeur, tirée d'un coup vers le bas : course (m) et vitesse (m/s) par rapport à l'arme.</summary>
        public static bool Tugged(float moved, float speed) => moved >= 0.03f && speed >= 0.6f;

        public static bool Glows(Vector3 magTop, Vector3 wellMouth) => Vector3.Distance(magTop, wellMouth) <= GlowReach;
    }
}
