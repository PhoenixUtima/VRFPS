using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Ce que la lunette thermique écrit sur son petit écran, point par point : cap en haut, distance en bas, grossissement à gauche, échelle de chaleur
    /// à droite. Rouge : clarté ; bleu : échelle (retournée avec la palette par le shader) ; alpha : couvert. Jamais de munitions ici.
    /// </summary>
    public static class ScopeScreen
    {
        /// <summary>Points de côté : l'écran couvre tout le disque de la lentille.</summary>
        public const int Size = 256;
        /// <summary>Au-delà, ou sans rien devant : pas de mesure (m).</summary>
        public const float FarthestRange = 800f;
        /// <summary>Lettres fines, hautes de neuf points, écartées de deux.</summary>
        const int High = 9, Wide = 5, Next = Wide + 2;
        /// <summary>Bas de la ligne du cap et de celle de la distance.</summary>
        const int Top = 218, Bottom = 29;

        static readonly string Known = "0123456789NESOmx-° ";
        // Cinq points par ligne, neuf lignes de haut en bas.
        static readonly string[] Shapes =
        {
            "01110 10001 10001 10001 10001 10001 10001 10001 01110", "00100 01100 00100 00100 00100 00100 00100 00100 01110",
            "01110 10001 00001 00001 00010 00100 01000 10000 11111", "01110 10001 00001 00001 00110 00001 00001 10001 01110",
            "00010 00110 00110 01010 01010 10010 11111 00010 00010", "11111 10000 10000 11110 00001 00001 00001 10001 01110",
            "00110 01000 10000 10000 11110 10001 10001 10001 01110", "11111 00001 00001 00010 00010 00100 00100 01000 01000",
            "01110 10001 10001 10001 01110 10001 10001 10001 01110", "01110 10001 10001 10001 01111 00001 00001 00010 01100",
            "10001 11001 11001 10101 10101 10101 10011 10011 10001", "11111 10000 10000 10000 11110 10000 10000 10000 11111",
            "01110 10001 10000 10000 01110 00001 00001 10001 01110", "01110 10001 10001 10001 10001 10001 10001 10001 01110",
            "00000 00000 00000 11010 10101 10101 10101 10101 10101", "00000 00000 00000 10001 01010 00100 00100 01010 10001",
            "00000 00000 00000 00000 01110 00000 00000 00000 00000", "01100 10010 10010 01100 00000 00000 00000 00000 00000",
            "00000 00000 00000 00000 00000 00000 00000 00000 00000",
        };

        public static string Heading(int degrees)
        {
            int d = (degrees % 360 + 360) % 360;
            return CompassRules.Text((int)Math.Round(d / 45.0) * 45) + " " + d.ToString("000") + "°";
        }

        public static string Range(int? meters) => (meters is int m ? m.ToString() : "---") + " m";

        /// <summary>Distance affichée : au mètre ; rien au-delà de la portée du télémètre.</summary>
        public static int? Meters(float? distance) => distance is float d && d <= FarthestRange ? Mathf.Max(1, Mathf.RoundToInt(d)) : (int?)null;

        /// <summary>Remplit l'écran (Size × Size, première ligne en bas).</summary>
        public static void Paint(Color32[] px, int heading, int? meters, float zoom)
        {
            Array.Clear(px, 0, px.Length);
            Write(px, Heading(heading), Size / 2, Top);
            Write(px, Range(meters), Size / 2, Bottom);
            Write(px, "x" + zoom.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), 36, Size / 2 - High / 2);
            // Échelle : froid en bas, chaud en haut.
            const int x0 = 220, y0 = 98, tall = 60;
            for (int y = -1; y <= tall; y++)
                for (int x = -1; x <= 3; x++)
                {
                    bool edge = y < 0 || y == tall || x < 0 || x == 3;
                    px[(y0 + y) * Size + x0 + x] = edge ? new Color32(0, 0, 0, 200) : new Color32((byte)(255 * y / (tall - 1)), 0, 255, 255);
                }
        }

        /// <summary>Écrit au milieu de x, à partir de la ligne du bas y ; un voile sombre autour pour se lire sur du clair.</summary>
        static void Write(Color32[] px, string text, int x, int y)
        {
            int from = x - (text.Length * Next - 2) / 2;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < text.Length; i++)
                {
                    int at = Known.IndexOf(text[i]);
                    if (at < 0) continue;
                    for (int k = 0; k < High; k++)
                        for (int j = 0; j < Wide; j++)
                        {
                            if (Shapes[at][k * (Wide + 1) + j] != '1') continue;
                            int cx = from + i * Next + j, cy = y + High - 1 - k;
                            if (pass == 1) px[cy * Size + cx] = new Color32(255, 0, 0, 255);
                            else for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) px[(cy + dy) * Size + cx + dx] = new Color32(0, 0, 0, 110);
                        }
                }
        }
    }
}
