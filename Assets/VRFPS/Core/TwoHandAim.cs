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
            return Quaternion.LookRotation(dir.normalized, gripRot * Vector3.up);
        }
    }
}
