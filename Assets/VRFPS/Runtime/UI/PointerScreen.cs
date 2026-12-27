using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>
    /// Écran visé au canon (écran des scores) : rectangle centré sur l'objet, face avant côté −z. Ses boutons
    /// (<see cref="ScreenButton"/>, enfants) se cliquent en tirant dessus ; le tir ne part pas.
    /// </summary>
    public class PointerScreen : MonoBehaviour
    {
        public Vector2 Size = new Vector2(0.7f, 0.35f);
        /// <summary>Contenu masqué quand le menu s'affiche à la place (score, bouton « Menu »).</summary>
        public GameObject[] HideWhenMenu = new GameObject[0];

        /// <summary>Au clavier ou au doigt : ce que fait un clic dessus (ouvrir sa page à plat) ; null : le menu de la partie.</summary>
        public System.Action Flat;

        /// <summary>Tablette du menu affichée sur cet écran, ou null.</summary>
        public MenuTablet Menu { get; private set; }

        public void ShowMenu(MenuTablet tablet)
        {
            Menu = tablet;
            foreach (var g in HideWhenMenu) if (g) g.SetActive(!tablet);
        }

        static readonly List<PointerScreen> _all = new List<PointerScreen>();
        public static ReadList<PointerScreen> All => _all;

        void OnEnable() => _all.Add(this);
        void OnDisable() => _all.Remove(this);

        /// <summary>Agrandissement de l'écran dans le monde.</summary>
        public float Scale => Mathf.Max(1e-4f, transform.lossyScale.x);

        public Pose Pose => new Pose(transform.position, transform.rotation);

        /// <summary>Bouton sous ce point de l'écran, ou null.</summary>
        public ScreenButton ButtonAt(Vector2 local)
        {
            foreach (var b in GetComponentsInChildren<ScreenButton>())
            {
                var c = transform.InverseTransformPoint(b.transform.position);
                if (ScreenRay.InRect(local, new Vector2(c.x, c.y), b.Size)) return b;
            }
            return null;
        }
    }
}
