using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Où apparaît chaque joueur : l'hôte au poste équipé, les invités vers la gauche, puis un second rang.</summary>
    public static class SpawnSpots
    {
        public const int Lanes = 5;
        /// <summary>Écart entre deux postes de tir (m).</summary>
        public const float LaneWidth = 3f;

        /// <summary>Second rang : derrière le premier, entre deux postes (m).</summary>
        static readonly Vector3 SecondRow = new Vector3(-LaneWidth * 0.5f, 0f, -1.3f);
        public const int Count = Lanes * 2;

        /// <summary>Décalage par rapport à la place 0, celle de l'hôte.</summary>
        public static Vector3 Offset(int spot)
        {
            spot = (spot % Count + Count) % Count;
            var at = Vector3.left * (LaneWidth * (spot % Lanes));
            return spot < Lanes ? at : at + SecondRow;
        }

        /// <summary>Première place que personne n'occupe ; toutes prises : la dernière.</summary>
        public static int FirstFree(System.Func<int, bool> taken)
        {
            for (int i = 0; i < Count; i++) if (!taken(i)) return i;
            return Count - 1;
        }
    }
}
