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
        /// Prise du garde-main : la paume contre son flanc et un peu dessous (<see cref="ClampRoll"/>), la main presque dans le sens du
        /// canon (<see cref="ClampTilt"/>) : pouce allongé devant sur le côté, doigts passés dessous, poignet droit dans l'axe de
        /// l'avant-bras. Fixe par rapport à l'arme, à la hauteur du canon où est la main réelle.
        /// </summary>
        /// <param name="radialOffset">Décalage vers le dos de la main (garde-main plus épais que le poing).</param>
        /// <param name="backSign">+1 main droite, −1 main gauche (dos de la main = backSign · X).</param>
        public static Pose Clamp(Vector3 axisStart, Vector3 axisEnd, Vector3 handPos, Quaternion weaponRot, float radialOffset, float backSign)
        {
            float r = ClampRoll * Mathf.Deg2Rad, k = ClampTilt * Mathf.Deg2Rad;
            var palm = new Vector3(-backSign * Mathf.Cos(r), Mathf.Sin(r), 0f);
            var down = new Vector3(-backSign * Mathf.Sin(r), -Mathf.Cos(r), 0f); // doigts, main en travers du canon
            var fingers = down * Mathf.Cos(k) + Vector3.forward * Mathf.Sin(k);
            var thumb = Vector3.forward * Mathf.Cos(k) - down * Mathf.Sin(k);
            var rot = weaponRot * Quaternion.LookRotation(fingers, thumb);
            return new Pose(ClosestOnSegment(axisStart, axisEnd, handPos) - weaponRot * palm * radialOffset, rot);
        }

        /// <summary>Paume tournée vers le haut (0 : contre le flanc, 90 : dessous), et main couchée le long du canon (0 : en travers), en degrés.</summary>
        public static float ClampRoll = 42f, ClampTilt = 52f;

        /// <summary>
        /// Main de soutien sous la poignée d'un pistolet : axe du poing dans le sens du canon (vers la bouche), paume
        /// vers le haut, doigts qui remontent sur le flanc opposé. Fixe par rapport à l'arme (pas de roulis de la main réelle).
        /// </summary>
        /// <param name="backSign">+1 main droite, −1 main gauche (dos de la main = backSign · X).</param>
        public static Quaternion UnderGrip(Quaternion weaponRot, float backSign)
        {
            var up = weaponRot * Vector3.forward;
            var right = weaponRot * Vector3.up * -backSign; // dos de la main vers le bas
            return Quaternion.LookRotation(Vector3.Cross(right, up), up);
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
