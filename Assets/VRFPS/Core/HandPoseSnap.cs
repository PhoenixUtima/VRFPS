using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Main collée au garde-main. Repère de la main : origine = centre du poing fermé, +Y = axe du poing
    /// (côté pouce), +X = dos de la main droite (−X pour la gauche).
    /// </summary>
    public static class HandPoseSnap
    {
        public static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-12f) return a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
        }

        /// <summary>
        /// Pose collée : centre du poing sur le point de l'axe le plus proche de la main, axe du poing tourné
        /// vers la bouche (rotation minimale depuis la main réelle : on garde son roulis autour du canon),
        /// puis décalage <paramref name="radialOffset"/> vers le dos de la main (garde-main plus épais que le poing).
        /// </summary>
        /// <param name="backSign">+1 main droite, −1 main gauche (dos de la main = backSign · X).</param>
        public static Pose OnBarrel(Vector3 axisStart, Vector3 axisEnd, Vector3 handPos, Quaternion handRot,
            float radialOffset, float backSign)
        {
            var axis = axisEnd - axisStart;
            var dir = axis.sqrMagnitude > 1e-12f ? axis.normalized : handRot * Vector3.up;
            var up = handRot * Vector3.up;
            Quaternion rot;
            if (Vector3.Dot(up, dir) < -0.9999f)
                rot = Quaternion.AngleAxis(180f, handRot * Vector3.forward) * handRot; // à contresens : demi-tour sur l'avant
            else
                rot = Quaternion.FromToRotation(up, dir) * handRot;
            var pos = ClosestOnSegment(axisStart, axisEnd, handPos) + rot * Vector3.right * (backSign * radialOffset);
            return new Pose(pos, rot);
        }

        /// <summary>Axe d'une capsule (convention CapsuleCollider : direction 0 = X, 1 = Y, 2 = Z) entre les centres des calottes.</summary>
        public static void CapsuleAxis(Vector3 center, int direction, float height, float radius, out Vector3 a, out Vector3 b)
        {
            var d = direction == 0 ? Vector3.right : direction == 1 ? Vector3.up : Vector3.forward;
            float half = Mathf.Max(0f, height * 0.5f - radius);
            a = center - d * half;
            b = center + d * half;
        }
    }
}
