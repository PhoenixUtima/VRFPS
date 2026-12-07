using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>Points de repère d'un modèle d'arme (sur chaque prefab d'arme).</summary>
    public class WeaponView : MonoBehaviour
    {
        public WeaponId Id;
        /// <summary>Numéro de l'exemplaire affiché (posé à l'exécution par celui qui crée la copie).</summary>
        [System.NonSerialized] public ItemId Item;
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
        /// <summary>Face avant de la queue de détente, là où se pose la pulpe de l'index.</summary>
        public Transform TriggerPoint;
        /// <summary>Pose crosse calée sur cette poignée (générée avec le prefab).</summary>
        public CrosseFit HandFit;

        /// <summary>Distance paume → surface de la zone (0 si la paume est dedans).</summary>
        public static float SurfaceDistance(Collider zone, Vector3 palm) =>
            zone ? Vector3.Distance(zone.ClosestPoint(palm), palm) : float.PositiveInfinity;
    }
}
