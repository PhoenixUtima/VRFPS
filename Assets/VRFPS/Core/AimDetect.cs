using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Mise en joue, au sens large (HUD de visée) : l'œil directeur est derrière le viseur (optique ou mire), près de sa
    /// ligne de visée, et l'arme pointe à peu près où l'on regarde. Pas d'alignement précis ni de distance d'œil exacte.
    /// </summary>
    public static class AimDetect
    {
        /// <summary>Écart maximal de l'œil à la ligne de visée (m).</summary>
        public const float AimRadius = 0.06f;
        /// <summary>Distance maximale de l'œil derrière le viseur (m) : au-delà, l'arme est tenue loin devant.</summary>
        public const float MaxBehind = 0.6f;
        /// <summary>Angle maximal entre le regard et l'axe de l'arme (°).</summary>
        public const float MaxAngle = 20f;

        public static bool Aiming(Vector3 eye, Vector3 eyeForward, Vector3 sightPoint, Vector3 sightForward)
        {
            var f = sightForward.normalized;
            var d = eye - sightPoint;
            float behind = -Vector3.Dot(d, f);
            if (behind <= 0f || behind > MaxBehind) return false;
            float lateral = (d + f * behind).magnitude;
            return lateral <= AimRadius && Vector3.Angle(eyeForward, f) <= MaxAngle;
        }
    }
}
