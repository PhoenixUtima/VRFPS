using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Sac d'inventaire (R4) : zone « main dans le dos » et pose du sac ouvert, d'après la tête et le cap du corps
    /// (repère du corps : x à droite, y en haut, z devant, origine aux yeux, comme <see cref="HolsterLayout"/>).
    /// </summary>
    public static class BagLayout
    {
        /// <summary>Zone derrière le bas du dos, sous les étuis du dos (qui se prennent par-dessus l'épaule).</summary>
        public const float ZoneTop = -0.5f, ZoneBottom = -0.95f, ZoneMaxForward = -0.1f, ZoneHalfWidth = 0.3f;

        /// <summary>Sac ouvert : devant et sous les yeux, fond incliné vers le joueur.</summary>
        public const float BagForward = 0.45f, BagDrop = 0.5f, BagTilt = 45f;

        /// <summary>Côté d'une place du quadrillage (m).</summary>
        public const float CellSize = 0.055f;

        public static Vector3 Local(Vector3 p, Vector3 head, Quaternion bodyYaw) => Quaternion.Inverse(bodyYaw) * (p - head);

        public static bool InZone(Vector3 palm, Vector3 head, Quaternion bodyYaw)
        {
            var l = Local(palm, head, bodyYaw);
            return l.y <= ZoneTop && l.y >= ZoneBottom && l.z <= ZoneMaxForward && Mathf.Abs(l.x) <= ZoneHalfWidth;
        }

        /// <summary>
        /// Pose du sac ouvert. Repère du sac : fond selon le plan xz (y = normale, vers le joueur), x à droite,
        /// +z vers le haut du fond (rangée 0 au bord du haut, loin du joueur).
        /// </summary>
        public static Pose BagPose(Vector3 head, Quaternion bodyYaw) =>
            new Pose(head + bodyYaw * new Vector3(0f, -BagDrop, BagForward), bodyYaw * Quaternion.Euler(-BagTilt, 0f, 0f));
    }

    /// <summary>
    /// Minuterie du geste : la main reste éligible (dans la zone, vide, gâchette latérale relâchée) pendant
    /// <see cref="HoldSeconds"/> → vrai une fois ; il faut sortir de la zone (un tick non éligible) pour recommencer.
    /// </summary>
    public sealed class BagGesture
    {
        public const float HoldSeconds = 3f;

        bool _armed = true;

        /// <summary>Remplissage de l'anneau, de 0 à 1.</summary>
        public float Progress { get; private set; }

        float _held;

        public bool Tick(bool eligible, float dt, float duration = HoldSeconds)
        {
            if (!eligible)
            {
                _armed = true;
                _held = 0f;
                Progress = 0f;
                return false;
            }
            if (!_armed) return false;
            _held += dt;
            if (_held >= duration - 1e-4f)
            {
                _armed = false;
                _held = 0f;
                Progress = 0f;
                return true;
            }
            Progress = Mathf.Clamp01(_held / duration);
            return false;
        }
    }
}
