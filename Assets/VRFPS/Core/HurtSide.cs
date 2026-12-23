using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>D'où vient un tir reçu, par rapport au regard.</summary>
    public static class HurtSide
    {
        /// <summary>Degrés dans le sens des aiguilles d'une montre : 0 devant, 90 à droite, 180 derrière, −90 à gauche. La hauteur ne compte pas.</summary>
        public static float Angle(Pose head, Vector3 from)
        {
            var to = Vector3.ProjectOnPlane(from - head.position, Vector3.up);
            var ahead = Flat(head.rotation);
            return to.sqrMagnitude < 1e-6f ? 0f : Vector3.SignedAngle(ahead, to, Vector3.up);
        }

        /// <summary>Cap de la tête ; tête baissée ou levée à la verticale : le haut du crâne donne l'avant.</summary>
        static Vector3 Flat(Quaternion head)
        {
            var f = Vector3.ProjectOnPlane(head * Vector3.forward, Vector3.up);
            if (f.sqrMagnitude > 0.05f) return f;
            var up = Vector3.ProjectOnPlane(head * Vector3.up, Vector3.up);
            return (head * Vector3.forward).y < 0f ? up : -up;
        }

        /// <summary>Place dans la vue (degrés à droite, degrés vers le haut) : devant = en haut, derrière = en bas.</summary>
        public static Vector2 Place(float angle, float wide, float high)
        {
            float a = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a) * wide, Mathf.Cos(a) * high);
        }
    }
}
