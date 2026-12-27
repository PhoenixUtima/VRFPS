using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Courant des rues : chaque armoire électrique en nourrit les alentours. Détruite, tout s'y éteint, puis revient.</summary>
    public static class PowerGrid
    {
        /// <summary>Lampadaires et fenêtres coupés à cette distance (m), pendant ce temps (s).</summary>
        public const float Reach = 45f, Out = 75f;
        /// <summary>Dégâts qu'une armoire supporte ; une explosion la détruit à cette distance (m).</summary>
        public const float Health = 110f, Blast = 4f;
        /// <summary>Fenêtres : un carré de ville par interrupteur.</summary>
        public const int Side = 8, Squares = Side * Side;

        /// <summary>Milieu de la façade de chaque armoire (repère de la ville).</summary>
        public static List<Vector3> Of(CityFurniture rooms)
        {
            var all = new List<Vector3>();
            foreach (var f in rooms.Streets)
                if (f.Kind == FurnitureKind.Cabinet) all.Add(f.At + Quaternion.Euler(0f, f.Yaw, 0f) * new Vector3(0f, 0.6f, Furniture.Size(f.Kind).z * 0.5f));
            return all;
        }

        public static bool Cuts(Vector3 cabinet, Vector3 at) { float x = cabinet.x - at.x, z = cabinet.z - at.z; return x * x + z * z < Reach * Reach; }

        public static int SquareOf(Vector3 at)
        {
            int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt((v / CityTerrain.HalfSize + 1f) * 0.5f * Side), 0, Side - 1);
            return Cell(at.x) + Side * Cell(at.z);
        }

        public static Vector3 Middle(int square)
        {
            float cell = CityTerrain.HalfSize * 2f / Side;
            return new Vector3((square % Side + 0.5f) * cell - CityTerrain.HalfSize, 0f, (square / Side + 0.5f) * cell - CityTerrain.HalfSize);
        }
    }
}
