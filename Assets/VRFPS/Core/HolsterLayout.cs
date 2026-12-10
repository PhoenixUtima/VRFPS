using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Position des étuis autour du corps, déduite de la tête (pas de suivi du buste) : dos gauche et droit
    /// au-dessus des épaules, derrière la tête (on y tend la main par-dessus l'épaule), pistolet à la cuisse droite
    /// (gauche pour un gaucher ; hauteur, écart et sensibilité réglables : <see cref="BodyFit"/>, page Joueur du menu).
    /// Le corps suit le cap de la tête avec une zone morte, pour qu'un coup d'œil ne déplace pas les étuis.
    /// Tout est relatif au casque (jamais au sol) : les étuis suivent le joueur en haut d'une butte.
    /// Repère du corps : x à droite, y en haut, z devant.
    /// </summary>
    public static class HolsterLayout
    {
        public const float YawDeadzone = 35f;
        public const float BackReach = 0.16f;
        public const float ThighReach = 0.2f;
        /// <summary>Hauteur de l'étui de cuisse sous les yeux (m).</summary>
        public const float ThighDrop = 0.83f;
        /// <summary>Hauteur des yeux debout (m) : la chute de la cuisse est mise à l'échelle de la hauteur actuelle.</summary>
        public const float StandingEyeHeight = 1.65f;

        // Zone du dos (repère du corps, origine aux yeux) : main derrière le plan du visage, entre la taille et
        // au-dessus de la tête, pas trop loin. Le côté (gauche / droit) est donné par x.
        public const float BackMaxForward = 0.02f;
        /// <summary>Sous les épaules, la main doit être nettement derrière le buste (sinon c'est la poitrine).</summary>
        public const float BackShoulderY = -0.15f;
        public const float BackMaxForwardLow = -0.05f;
        public const float BackMinY = -0.45f;
        public const float BackMaxY = 0.3f;
        public const float BackMaxRadius = 0.5f;
        /// <summary>Entre les deux épaules, juste derrière la tête : on prend l'étui le plus proche.</summary>
        public const float BackCenterBand = 0.04f;

        static readonly Vector3 BackRightOffset = new Vector3(0.16f, -0.14f, -0.14f);
        static readonly Vector3 ThighSide = new Vector3(0.2f, 0f, 0.02f);

        /// <summary>Cap du corps : suit celui de la tête dès qu'il s'en écarte de plus de la zone morte.</summary>
        public static float FollowYaw(float bodyYaw, float headYaw, float deadzone = YawDeadzone)
        {
            float d = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(d) <= deadzone) return bodyYaw;
            return Mathf.Repeat(bodyYaw + d - Mathf.Sign(d) * deadzone, 360f);
        }

        /// <summary>
        /// Cap (degrés) d'une rotation de tête : ce qu'il en reste une fois la tête redressée par le plus court chemin.
        /// Juste même baissée de plus de 90° (l'avant du casque pointe alors derrière le joueur). Tête exactement à l'envers,
        /// il n'est plus défini : pour un cap suivi dans le temps, <see cref="HeadHeading"/>.
        /// </summary>
        public static float HeadYaw(Quaternion head)
        {
            if (head.y * head.y + head.w * head.w < 1e-10f) return 0f;
            return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(head.y, head.w) * Mathf.Rad2Deg);
        }

        public static float Reach(WeaponLocation holster) => holster == WeaponLocation.Thigh ? ThighReach : BackReach;

        /// <summary>Chute de la cuisse sous les yeux pour une hauteur d'yeux donnée (accroupi, assis), bornée.</summary>
        public static float ThighDropAt(float eyeHeight) => ThighDrop * Mathf.Clamp(eyeHeight / StandingEyeHeight, 0.45f, 1f);

        /// <summary>
        /// Point où la main saisit l'arme rangée (et où elle doit la lâcher pour la ranger).
        /// <paramref name="eyeHeight"/> : hauteur actuelle des yeux au-dessus du sol du joueur (debout par défaut).
        /// </summary>
        public static Vector3 GrabPoint(WeaponLocation holster, Vector3 head, Quaternion bodyYaw, float eyeHeight = StandingEyeHeight,
            BodyFit? fit = null)
        {
            switch (holster)
            {
                case WeaponLocation.BackRight: return head + bodyYaw * BackRightOffset;
                case WeaponLocation.BackLeft: return head + bodyYaw * Vector3.Scale(BackRightOffset, new Vector3(-1f, 1f, 1f));
                case WeaponLocation.Thigh:
                    var f = fit ?? BodyFit.Default;
                    var p = head + bodyYaw * new Vector3(f.LeftHanded ? -f.ThighSide : f.ThighSide, 0f, ThighSide.z);
                    p.y = head.y - ThighDropAt(eyeHeight) + f.ThighRaise;
                    return p;
                default: return head;
            }
        }

        /// <summary>
        /// Étui visé par la paume, ou null. Dos : toute la zone derrière la tête et au-dessus des épaules (côté selon
        /// x) ; cuisse : sphère autour de l'étui.
        /// </summary>
        public static WeaponLocation? HolsterAt(Vector3 palm, Vector3 head, Quaternion bodyYaw, float eyeHeight = StandingEyeHeight,
            BodyFit? fit = null)
        {
            var local = Quaternion.Inverse(bodyYaw) * (palm - head);
            float maxForward = local.y < BackShoulderY ? BackMaxForwardLow : BackMaxForward;
            if (local.z <= maxForward && local.y >= BackMinY && local.y <= BackMaxY && local.magnitude <= BackMaxRadius)
            {
                if (Mathf.Abs(local.x) > BackCenterBand) return local.x > 0f ? WeaponLocation.BackRight : WeaponLocation.BackLeft;
                float r = Vector3.Distance(palm, GrabPoint(WeaponLocation.BackRight, head, bodyYaw));
                float l = Vector3.Distance(palm, GrabPoint(WeaponLocation.BackLeft, head, bodyYaw));
                return r <= l ? WeaponLocation.BackRight : WeaponLocation.BackLeft;
            }
            if (Vector3.Distance(palm, GrabPoint(WeaponLocation.Thigh, head, bodyYaw, eyeHeight, fit)) <= (fit ?? BodyFit.Default).ThighReach)
                return WeaponLocation.Thigh;
            return null;
        }

        /// <summary>
        /// Pose de l'arme rangée : poignée sur le point de saisie, canon vers le bas.
        /// Dos : en travers vers la hanche opposée, dessus de l'arme vers l'arrière. Cuisse : dessus vers l'avant.
        /// </summary>
        public static Pose WeaponPose(WeaponLocation holster, Vector3 gripLocal, Vector3 head, Quaternion bodyYaw,
            float eyeHeight = StandingEyeHeight, BodyFit? fit = null)
        {
            Vector3 barrel, up;
            switch (holster)
            {
                case WeaponLocation.BackRight: barrel = new Vector3(-0.3f, -1f, 0f); up = Vector3.back; break;
                case WeaponLocation.BackLeft: barrel = new Vector3(0.3f, -1f, 0f); up = Vector3.back; break;
                default: barrel = new Vector3(0f, -1f, 0.05f); up = Vector3.forward; break;
            }
            var rot = bodyYaw * Quaternion.LookRotation(barrel.normalized, up);
            var pos = GrabPoint(holster, head, bodyYaw, eyeHeight, fit) - rot * gripLocal;
            return new Pose(pos, rot);
        }
    }
}
