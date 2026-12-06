using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>Points de repère d'un modèle d'arme (sur chaque prefab d'arme).</summary>
    public class WeaponView : MonoBehaviour
    {
        public WeaponId Id;
        public Transform GripPoint;
        public Transform BarrelPoint;
        public Transform Muzzle;
        public Transform RailStart;
        public Transform RailEnd;
        public GameObject IronSights;
        /// <summary>Zones qui épousent la poignée et le garde-main : on n'attrape que si la paume les touche.</summary>
        public Collider GripZone;
        public Collider BarrelZone;
        public GameObject MuzzleFlash;

        /// <summary>Distance paume → surface de la zone (0 si la paume est dedans).</summary>
        public static float SurfaceDistance(Collider zone, Vector3 palm) =>
            zone ? Vector3.Distance(zone.ClosestPoint(palm), palm) : float.PositiveInfinity;
    }
}
