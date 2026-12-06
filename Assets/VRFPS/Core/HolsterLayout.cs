using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Position des étuis autour du corps, déduite de la tête (pas de suivi du buste) : dos gauche et droit
    /// au-dessus des épaules, derrière la tête (on y tend la main par-dessus l'épaule), pistolet à la cuisse droite.
    /// Le corps suit le cap de la tête avec une zone morte, pour qu'un coup d'œil ne déplace pas les étuis.
    /// Repère du corps : x à droite, y en haut, z devant.
    /// </summary>
    public static class HolsterLayout
    {
        public const float YawDeadzone = 35f;
        public const float BackReach = 0.16f;
        public const float ThighReach = 0.14f;
        /// <summary>Hauteur de l'étui de cuisse, en fraction de la hauteur des yeux au-dessus du sol.</summary>
        public const float ThighHeight = 0.48f;

        static readonly Vector3 BackRightOffset = new Vector3(0.16f, -0.14f, -0.14f);
        static readonly Vector3 ThighSide = new Vector3(0.2f, 0f, 0.02f);

        /// <summary>Cap du corps : suit celui de la tête dès qu'il s'en écarte de plus de la zone morte.</summary>
        public static float FollowYaw(float bodyYaw, float headYaw, float deadzone = YawDeadzone)
        {
            float d = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(d) <= deadzone) return bodyYaw;
            return Mathf.Repeat(bodyYaw + d - Mathf.Sign(d) * deadzone, 360f);
        }

        /// <summary>Cap (degrés) d'une rotation de tête, même tête baissée.</summary>
        public static float HeadYaw(Quaternion head)
        {
            var f = Vector3.ProjectOnPlane(head * Vector3.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(head * Vector3.up, Vector3.up) * -1f;
            if (f.sqrMagnitude < 1e-6f) return 0f;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        public static float Reach(WeaponLocation holster) => holster == WeaponLocation.Thigh ? ThighReach : BackReach;

        /// <summary>Point où la main saisit l'arme rangée (et où elle doit la lâcher pour la ranger).</summary>
        public static Vector3 GrabPoint(WeaponLocation holster, Vector3 head, Quaternion bodyYaw, float floorY)
        {
            switch (holster)
            {
                case WeaponLocation.BackRight: return head + bodyYaw * BackRightOffset;
                case WeaponLocation.BackLeft: return head + bodyYaw * Vector3.Scale(BackRightOffset, new Vector3(-1f, 1f, 1f));
                case WeaponLocation.Thigh:
                    var p = head + bodyYaw * ThighSide;
                    p.y = floorY + (head.y - floorY) * ThighHeight;
                    return p;
                default: return head;
            }
        }

        /// <summary>Étui le plus proche de la paume, à portée, ou null.</summary>
        public static WeaponLocation? HolsterAt(Vector3 palm, Vector3 head, Quaternion bodyYaw, float floorY)
        {
            WeaponLocation? best = null;
            float bestD = float.MaxValue;
            foreach (var h in new[] { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh })
            {
                float d = Vector3.Distance(palm, GrabPoint(h, head, bodyYaw, floorY));
                if (d <= Reach(h) && d < bestD) { best = h; bestD = d; }
            }
            return best;
        }

        /// <summary>
        /// Pose de l'arme rangée : poignée sur le point de saisie, canon vers le bas.
        /// Dos : en travers vers la hanche opposée, dessus de l'arme vers l'arrière. Cuisse : dessus vers l'avant.
        /// </summary>
        public static Pose WeaponPose(WeaponLocation holster, Vector3 gripLocal, Vector3 head, Quaternion bodyYaw, float floorY)
        {
            Vector3 barrel, up;
            switch (holster)
            {
                case WeaponLocation.BackRight: barrel = new Vector3(-0.3f, -1f, 0f); up = Vector3.back; break;
                case WeaponLocation.BackLeft: barrel = new Vector3(0.3f, -1f, 0f); up = Vector3.back; break;
                default: barrel = new Vector3(0f, -1f, 0.05f); up = Vector3.forward; break;
            }
            var rot = bodyYaw * Quaternion.LookRotation(barrel.normalized, up);
            var pos = GrabPoint(holster, head, bodyYaw, floorY) - rot * gripLocal;
            return new Pose(pos, rot);
        }
    }
}
