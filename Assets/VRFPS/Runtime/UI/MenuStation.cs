using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    public enum MenuSurface : byte { Air, Paper, Metal, Map, Radio, Board, Terminal, Door, Keys, Television }

    /// <summary>Endroit de la planque où se joue une page du menu : où elle est posée, sur quoi, et d'où on la regarde au clavier.</summary>
    [Serializable]
    public sealed class MenuStation
    {
        public StartPage[] Pages = new StartPage[0];
        public MenuSurface Surface;
        [Tooltip("Centre de la page, face avant vers -z ; son échelle est celle de la page.")]
        public Transform Page;
        [Tooltip("Caméra du joueur au clavier ou au doigt.")]
        public Transform View;

        [Tooltip("Dans le dos du joueur : au casque, ces pages restent là où l'on est.")]
        public bool ScreenOnly;

        [Tooltip("Dans la pièce du magasin : on y va à pied, par la porte.")]
        public bool Shop;

        public bool Has(StartPage page) => Array.IndexOf(Pages, page) >= 0;
    }
}
