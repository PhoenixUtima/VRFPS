using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Orientation de l'arme tenue à deux mains : de la poignée vers la main du canon.</summary>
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
    }
}
