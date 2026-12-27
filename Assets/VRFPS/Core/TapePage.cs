using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Écran de la télévision de l'accueil : places en pixels, depuis son coin en haut à gauche (docs/preparation/maquettes/television.html).</summary>
    public static class TapePage
    {
        public const float Pixel = 0.0016f, Wide = 1046f, High = 568f, Letters = 36f, Letter = Letters * 0.4f;
        public const float Left = 44f, RowTop = 108f, RowStep = 58f, RowWide = 548f, RowHigh = 52f;
        /// <summary>Image de la partie choisie.</summary>
        public static readonly Rect View = new Rect(620f, 112f, 388f, 218f);
        /// <summary>Entre le bord d'un bouton et son écriture : la place de son dessin.</summary>
        public const float Shift = 50f;

        public static Vector2 Point(float x, float y) => new Vector2((x - Wide * 0.5f) * Pixel, (High * 0.5f - y) * Pixel);

        public static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
        public static string Place(MatchMap map) => (map == MatchMap.Dense ? "Ville dense" : MatchRules.Name(map)).ToUpperInvariant();
        public static string Row(VideoTape t) => Place(t.Map).PadRight(13) + t.Played.ToString("dd-MM") + "  " + Clock(t.Seconds);
    }
}
