using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Cartouchière du fusil à pompe (E8) : bande de huit boucles sur la hanche côté main faible, déduite de la tête
    /// comme l'étui de cuisse (<see cref="HolsterLayout"/>). Écart, hauteur et sensibilité réglables (page Équipement).
    /// Repère du corps : x à droite, y en haut, z devant.
    /// </summary>
    public static class BandolierLayout
    {
        /// <summary>Boucles de la bande (cartouches visibles au plus).</summary>
        public const int Capacity = 8;
        /// <summary>Distance de la cartouche tenue à la fenêtre de chargement pour qu'elle entre dans le tube (m).</summary>
        public const float LoadReach = 0.04f;
        /// <summary>Hauteur de la hanche sous les yeux, debout (m).</summary>
        public const float HipDrop = 0.75f;
        /// <summary>Avance de la bande devant l'axe du corps (m).</summary>
        public const float Forward = 0.05f;

        /// <summary>Centre de la bande ; rotation : cap du corps.</summary>
        public static Pose Pose(Vector3 head, Quaternion bodyYaw, float eyeHeight, BodyFit fit)
        {
            var p = head + bodyYaw * new Vector3(fit.LeftHanded ? fit.BeltSide : -fit.BeltSide, 0f, Forward);
            p.y = head.y - HolsterLayout.ThighDropAt(eyeHeight) * (HipDrop / HolsterLayout.ThighDrop) + fit.BeltRaise;
            return new Pose(p, bodyYaw);
        }

        /// <summary>La paume est assez près de la bande pour y prendre une cartouche, ou en remettre une.</summary>
        public static bool InReach(Vector3 palm, Pose belt, BodyFit fit) => Vector3.Distance(palm, belt.position) <= fit.BeltReach;

        /// <summary>Cartouches montrées sur la bande : toujours pleine en créatif, sinon ce qui reste (au plus 8).</summary>
        public static int Shown(int chestShells, GameMode mode) =>
            mode == GameMode.Creative ? Capacity : Mathf.Clamp(chestShells, 0, Capacity);
    }
}
