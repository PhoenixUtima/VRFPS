using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Écritures de la feuille des touches : à gauche, au milieu, en rouge au milieu, signe dans la marge.</summary>
    public enum SheetText { Left, Center, Warn, Sign }

    /// <summary>Feuille des touches (page « Touches ») : places en pixels de la maquette validée (docs/preparation/maquettes/feuille-touches.html).</summary>
    public static class SheetPage
    {
        public const float Pixel = 0.001589f, MiddleX = 789.5f, MiddleY = 457f;
        public const float LineWide = 480f, LineHigh = 32f, BoxWide = 196f, BoxHigh = 30f, NameWide = 278f;

        public static Vector2 Point(float x, float y) => new Vector2((x - MiddleX) * Pixel, (MiddleY - y) * Pixel);
        public static float Font(float pixels) => pixels * Pixel * 10f;
        const int PerColumn = (KeyChoices.Count + 1) / 2;
        /// <summary>Bord gauche et milieu de la ligne d'une commande.</summary>
        public static Vector2 Line(int key) => new Vector2(key < PerColumn ? 276f : 802f, 216f + key % PerColumn * 32.6f);
        /// <summary>Milieu de la case où s'écrit sa touche.</summary>
        public static Vector2 Box(int key) { var l = Line(key); return Point(l.x + LineWide - BoxWide * 0.5f, l.y); }
        /// <summary>Carrés de la légende, jaune puis rouge.</summary>
        public static Vector2 Legend(int i) => new Vector2(296f, 757f + i * 23f);
    }
}
