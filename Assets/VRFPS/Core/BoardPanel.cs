using System.Collections.Generic;
using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une ligne du tableau des réglages.</summary>
    public enum BoardRow : byte { Volume, Mouse, Image, Screen, Steady, Film, Immersion, Play }

    /// <summary>
    /// Tableau électrique de la page « Réglages » : places en pixels de la maquette validée (docs/preparation/maquettes/reglages.html), les mêmes que tools/blender/tableau.py.
    /// Les lignes qui ne servent pas (au doigt, au casque) disparaissent, les autres se recentrent.
    /// </summary>
    public static class BoardPanel
    {
        /// <summary>Un pixel de la maquette, en unités de page ; milieu de la page dans la maquette.</summary>
        public const float Pixel = 0.001582f, MiddleX = 791.5f, MiddleY = 455.5f;
        /// <summary>Course des curseurs (pixels) ; colonne des voyants de gauche et de droite, des leviers et des afficheurs.</summary>
        public const float TrackLeft = 672f, TrackWide = 500f, LampLeft = 876f, LampRight = 1062f, Lever = 969f, Readout = 1262f;

        // Mots gravés, dans l'ordre de leur planche : tools/menu_reglages.py les lit ici. Les cinq derniers sont grands.
        public static readonly string[] Words =
        {
            "VOLUME", "VITESSE DE LA SOURIS", "IMAGE", "ÉCRAN", "VUE EN MARCHANT", "RENDU", "CAMÉRA", "ON JOUE", "LÉGÈRE", "ÉQUILIBRÉE", "BELLE", "PLEIN ÉCRAN", "FENÊTRE", "VIVANTE",
            "STABLE", "NET", "AU CASQUE", "AU CLAVIER", "LÉGER", "COMPLET", "RETOUR", "TOUCHES", "BOUTONS", "RÉGLAGES", "ICÔNE",
        };
        public const int Large = 20;

        static readonly BoardRow[] s_screen = { BoardRow.Volume, BoardRow.Mouse, BoardRow.Image, BoardRow.Screen, BoardRow.Steady, BoardRow.Film, BoardRow.Play };
        static readonly BoardRow[] s_headset = { BoardRow.Volume, BoardRow.Image, BoardRow.Screen, BoardRow.Steady, BoardRow.Immersion, BoardRow.Play };
        static readonly BoardRow[] s_touch = { BoardRow.Volume, BoardRow.Steady, BoardRow.Film };

        public static BoardRow[] Rows(bool headset, bool touch) => touch ? s_touch : headset ? s_headset : s_screen;

        /// <summary>Largeur d'un grand bouton ; à trois, ils sont plus étroits.</summary>
        public static float FootWide(int count) => count == 3 ? 290f : 382f;

        /// <summary>Grands boutons du bas, au milieu de la page. <paramref name="icon"/> : proposer l'icône du bureau.</summary>
        public static List<(StartAction action, string word, float x)> Feet(bool headset, bool touch, bool icon)
        {
            var all = new List<(StartAction, string, float)> { (StartAction.Back, "RETOUR", 0f) };
            if (!headset) all.Add((StartAction.OpenControls, touch ? "BOUTONS" : "TOUCHES", 0f));
            if (icon) all.Add((StartAction.MakeIcon, "ICÔNE", 0f));
            float step = all.Count == 3 ? 312f : 461f;
            for (int i = 0; i < all.Count; i++) all[i] = (all[i].Item1, all[i].Item2, MiddleX + 1f + (i - (all.Count - 1) * 0.5f) * step);
            return all;
        }

        /// <summary>Hauteur d'une ligne (pixels). Au doigt il y en a peu : plus espacées, donc plus faciles à toucher.</summary>
        public static float RowY(int row, int rows) => 440f + (row - (rows - 1) * 0.5f) * (rows < 5 ? 104f : 68f);

        public static Vector2 Point(float x, float y) => new Vector2((x - MiddleX) * Pixel, (MiddleY - y) * Pixel);

        public static string NameOf(BoardRow row) => row switch
        {
            BoardRow.Volume => "VOLUME", BoardRow.Mouse => "VITESSE DE LA SOURIS", BoardRow.Image => "IMAGE", BoardRow.Screen => "ÉCRAN", BoardRow.Steady => "VUE EN MARCHANT",
            BoardRow.Film => "RENDU", BoardRow.Immersion => "CAMÉRA", _ => "ON JOUE",
        };

        /// <summary>Choix d'une ligne, de gauche à droite : deux (un levier), trois, ou aucun (un curseur).</summary>
        public static string[] ChoicesOf(BoardRow row) => row switch
        {
            BoardRow.Image => MenuChoices.QualityNames, BoardRow.Immersion => SessionRules.ImmersionNames,
            BoardRow.Screen => new[] { "Plein écran", "Fenêtre" }, BoardRow.Steady => new[] { "Vivante", "Stable" },
            BoardRow.Film => new[] { "Caméra", "Net" }, BoardRow.Play => new[] { "Au casque", "Au clavier" },
            _ => Array.Empty<string>(),
        };

        public static bool IsSlider(BoardRow row) => row == BoardRow.Volume || row == BoardRow.Mouse;

        /// <summary>Milieu de la touche d'un choix (pixels).</summary>
        public static float ChoiceX(int choice, int choices) => choices == 3 ? 768f + choice * 218f : choice == 0 ? 747f : 1191f;
        public static float LampX(int choice, int choices) => choices == 3 ? 660f + choice * 218f : choice == 0 ? LampLeft : LampRight;

        /// <summary>Place d'un curseur, de 0 à 1.</summary>
        public static float SliderPart(BoardRow row, MenuChoices c) => row == BoardRow.Mouse ? c.Mouse / (float)MenuChoices.MaxMouse : c.Volume / (float)MenuChoices.MaxVolume;
    }
}
