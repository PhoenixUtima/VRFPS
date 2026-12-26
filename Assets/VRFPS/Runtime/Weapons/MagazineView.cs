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
        /// <summary>Hauteur du chargeur (m).</summary>
        public float Height = 0.12f;
        /// <summary>Chargeur représenté (copies affichées).</summary>
        public ItemId Item;

        /// <summary>Haut du chargeur (E11) : une cartouche par rang (côté 0, côté 1).</summary>
        public GameObject[] TopRounds = new GameObject[2];
        /// <summary>Hauteur de la cartouche du dessus, puis de celle d'en dessous (repère du chargeur).</summary>
        public float RoundTopY, RoundSecondY;

        MagazineWindow _window;

        /// <summary>Balles affichées en dernier (−1 : jamais).</summary>
        public int ShownRounds { get; private set; } = -1;

        /// <summary>Montre le haut du chargeur pour ce nombre de balles : la plus haute change de côté à chaque balle, rien s'il est vide.</summary>
        public void ShowRounds(int rounds)
        {
            if (rounds == ShownRounds) return;
            ShownRounds = rounds;
            if (!_window) _window = GetComponentInChildren<MagazineWindow>(true);
            if (_window) _window.Show(rounds);
            var (top, second) = MagazineTop.Shown(rounds);
            int side = MagazineTop.TopSide(rounds);
            for (int i = 0; i < TopRounds.Length && i < 2; i++)
            {
                var r = TopRounds[i];
                if (!r) continue;
                bool isTop = i == side;
                bool on = isTop ? top : second;
                if (r.activeSelf != on) r.SetActive(on);
                var p = r.transform.localPosition;
                p.y = isTop ? RoundTopY : RoundSecondY;
                r.transform.localPosition = p;
            }
        }
    }
}
