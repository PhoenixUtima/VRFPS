using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Orientation de l'arme tenue à deux mains : de la poignée vers la main de soutien.</summary>
    public static class TwoHandAim
    {
        public const float MinHandSpacing = 0.05f;

        public static Quaternion Compute(Vector3 gripPos, Quaternion gripRot, Vector3 barrelHandPos)
        {
            var dir = barrelHandPos - gripPos;
            if (dir.magnitude < MinHandSpacing) return gripRot;
            var d = dir.normalized;
            // Haut de la main projeté perpendiculairement au canon, renforcé par l'arrière de la main :
            // quand le haut s'aligne sur le canon, l'arrière prend le relais (pas de rotation brutale).
            var up = Vector3.ProjectOnPlane(gripRot * Vector3.up, d) + Vector3.ProjectOnPlane(gripRot * Vector3.back, d);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.up, d);
            if (up.sqrMagnitude < 1e-6f) up = gripRot * Vector3.up;
            return Quaternion.LookRotation(d, up);
        }

        /// <summary>Le point d'appui (repère de l'arme) est assez loin de la poignée pour viser à deux mains.</summary>
        public static bool CanAim(Vector3 gripLocal, Vector3 supportLocal) =>
            (supportLocal - gripLocal).magnitude >= MinHandSpacing;

        /// <summary>
        /// Rotation de l'arme tenue par la poignée (repère <paramref name="gripRot"/> en <paramref name="gripPos"/>) dont le
        /// point <paramref name="supportLocal"/> (repère de l'arme : garde-main, ou point d'ancrage d'une prise libre) est
        /// tenu par la main de soutien en <paramref name="supportPos"/>. Mains trop proches : la rotation de la poignée.
        /// </summary>
        public static Quaternion WeaponRotation(Vector3 gripPos, Quaternion gripRot, Vector3 supportPos,
                                                Vector3 gripLocal, Vector3 supportLocal)
        {
            var local = supportLocal - gripLocal;
            if ((supportPos - gripPos).magnitude < MinHandSpacing || local.sqrMagnitude < 1e-8f) return gripRot;
            var n = local.normalized;
            var hint = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.999f ? Vector3.forward : Vector3.up;
            return Compute(gripPos, gripRot, supportPos) * Quaternion.Inverse(Quaternion.LookRotation(local, hint));
        }
    }
}
