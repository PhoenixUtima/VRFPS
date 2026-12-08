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
        /// Pose collée : centre du poing sur le point de l'axe le plus proche de la main, axe du poing aligné sur le
        /// canon dans le sens le plus proche de la main réelle (vers la bouche paume en haut, vers l'arrière paume en
        /// bas), par rotation minimale : on garde le roulis du poignet autour du canon,
        /// puis décalage <paramref name="radialOffset"/> vers le dos de la main (garde-main plus épais que le poing).
        /// </summary>
        /// <param name="backSign">+1 main droite, −1 main gauche (dos de la main = backSign · X).</param>
        public static Pose OnBarrel(Vector3 axisStart, Vector3 axisEnd, Vector3 handPos, Quaternion handRot,
            float radialOffset, float backSign)
        {
            bool reversed = Vector3.Dot(handRot * Vector3.up, axisEnd - axisStart) < 0f; // sans mémoire : côté réel
            return OnBarrel(axisStart, axisEnd, handPos, handRot, radialOffset, backSign, ref reversed);
        }

        /// <summary>Seuil d'hystérésis du retournement : poing presque perpendiculaire au canon → on garde le côté.</summary>
        public const float FlipHysteresis = 0.25f;

        /// <summary>
        /// Comme ci-dessus, avec hystérésis : <paramref name="reversed"/> (gardé par l'appelant d'une image à l'autre)
        /// ne change que quand le poing est franchement dans l'autre sens (|cos| ≥ <see cref="FlipHysteresis"/>), pour
        /// qu'un poing tenu à la verticale (garde-main pris comme une poignée) ne bascule pas d'une image à l'autre.
        /// </summary>
        public static Pose OnBarrel(Vector3 axisStart, Vector3 axisEnd, Vector3 handPos, Quaternion handRot,
            float radialOffset, float backSign, ref bool reversed)
        {
            var axis = axisEnd - axisStart;
            var dir = axis.sqrMagnitude > 1e-12f ? axis.normalized : handRot * Vector3.up;
            var up = handRot * Vector3.up;
            float cos = Vector3.Dot(up, dir);
            if (cos <= -FlipHysteresis) reversed = true;
            else if (cos >= FlipHysteresis) reversed = false;
            if (reversed) dir = -dir; // poignet retourné : le poing tient le canon à l'envers
            var rot = Quaternion.FromToRotation(up, dir) * handRot;
            var pos = ClosestOnSegment(axisStart, axisEnd, handPos) + rot * Vector3.right * (backSign * radialOffset);
            return new Pose(pos, rot);
        }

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
