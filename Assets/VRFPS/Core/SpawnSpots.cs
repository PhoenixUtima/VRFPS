using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Où apparaît chaque joueur : l'hôte au poste équipé, les invités aux postes suivants vers la gauche.</summary>
    public static class SpawnSpots
    {
        public const int Lanes = 5;
        /// <summary>Écart entre deux postes de tir (m).</summary>
        public const float LaneWidth = 3f;

        /// <summary>Décalage par rapport au poste de l'hôte. Les numéros d'invités montent à chaque reconnexion : on boucle.</summary>
        public static Vector3 Offset(ulong clientId) =>
            clientId == 0 ? Vector3.zero : Vector3.left * (LaneWidth * (1 + (clientId - 1) % (Lanes - 1)));
    }
}
