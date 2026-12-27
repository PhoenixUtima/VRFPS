using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Poste de liaison (page « Mise à jour ») et écriteau de la porte (« Quitter »), sur l'écran d'un PC ou d'un téléphone : places en pixels des maquettes
    /// validées (docs/preparation/maquettes/mise-a-jour.html, quitter.html).
    /// </summary>
    public static class TerminalPage
    {
        public const float Pixel = 0.0016f, MiddleX = 788f, MiddleY = 458.5f;
        public const float Left = 303f, Wide = 970f, Small = 38f, Step = 44f, Big = 62f, Key = 66f, KeyWide = 520f, KeyHigh = 78f;
        /// <summary>Barres de réception : huit blocs de quarante cases.</summary>
        public const int Blocks = 8, Cells = 40;
        public const float BarLeft = 425f, Cell = 14f;
        /// <summary>Lettres par ligne : toutes ont la même largeur (0,4 fois leur hauteur).</summary>
        public const int Columns = 63;

        public static Vector2 Point(float x, float y) => new Vector2((x - MiddleX) * Pixel, (MiddleY - y) * Pixel);
        public static float BarY(int block) => 332f + block * Step;
        /// <summary>Corps d'une écriture de cette hauteur (pixels), pour TextMeshPro.</summary>
        public static float Font(float pixels) => pixels * Pixel * 10f;

        /// <summary>Cases pleines d'un bloc quand cette part est reçue.</summary>
        public static int Filled(int block, float part) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(part) * Blocks * Cells + 1e-3f) - block * Cells, 0, Cells);

        /// <summary>Coupe un texte en lignes, entre deux mots.</summary>
        public static List<string> Wrap(string text, int columns = Columns)
        {
            var lines = new List<string>();
            foreach (var part in (text ?? "").Split('\n'))
            {
                string line = "";
                foreach (var word in part.Split(' '))
                {
                    if (line.Length > 0 && line.Length + 1 + word.Length > columns) { lines.Add(line); line = ""; }
                    line = line.Length > 0 ? line + " " + word : word;
                }
                lines.Add(line);
            }
            return lines;
        }
    }
}
