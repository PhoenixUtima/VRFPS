using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Cartouchière du fusil à pompe (E8) : bande de huit boucles sur la hanche côté main faible, attachée au bassin
    /// comme l'étui de cuisse (<see cref="BodyAnchors.Hips"/>). Écart, hauteur et sensibilité réglables (page Équipement).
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
        /// <summary>Place de la bande par rapport aux yeux (m, négatif = derrière) : sur le côté du bassin.</summary>
        public const float Forward = -0.06f;

        /// <summary>Centre de la bande, dans le repère du bassin <paramref name="hips"/>.</summary>
        public static Pose Pose(Pose hips, BodyFit fit) => new Pose(
            hips.position + hips.rotation * new Vector3(fit.LeftHanded ? fit.BeltSide : -fit.BeltSide, fit.BeltRaise - HipDrop, Forward),
            hips.rotation);

        /// <summary>La paume est assez près de la bande pour y prendre une cartouche, ou en remettre une.</summary>
        public static bool InReach(Vector3 palm, Pose belt, BodyFit fit) => Vector3.Distance(palm, belt.position) <= fit.BeltReach;

        /// <summary>Cartouches montrées sur la bande : toujours pleine en créatif, sinon ce qui reste (au plus 8).</summary>
        public static int Shown(int chestShells, GameMode mode) =>
            mode == GameMode.Creative ? Capacity : Mathf.Clamp(chestShells, 0, Capacity);
    }
}
