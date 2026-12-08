using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Modèle d'un chargeur. Origine : centre du haut du chargeur, posé sur l'ouverture de la poche ; <see cref="GripPoint"/> :
    /// là où la main le tient.
    /// </summary>
    public class MagazineView : MonoBehaviour
    {
        public AmmoType Type;
        public Transform GripPoint;
        /// <summary>Chargeur représenté (copies affichées).</summary>
        public ItemId Item;
    }
}
