using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Dessin et couleur de chaque page du menu ≡. Dessins faits ici, à partir de rectangles arrondis.</summary>
    public static class MenuPictos
    {
        /// <summary>Rectangle arrondi (centre, demi-taille, rayon, angle en degrés), dans un carré de −1 à 1 ; Cut : creuse ce qui précède.</summary>
        readonly struct Shape
        {
            readonly Vector2 _at, _half;
            readonly float _round, _cos, _sin;
            public readonly bool Cut;

            public Shape(float x, float y, float w, float h, float round = 0f, float angle = 0f, bool cut = false)
            {
                _at = new Vector2(x, y);
                _half = new Vector2(w, h);
                _round = Mathf.Min(round, Mathf.Min(w, h));
                _cos = Mathf.Cos(angle * Mathf.Deg2Rad);
                _sin = Mathf.Sin(angle * Mathf.Deg2Rad);
                Cut = cut;
            }

            public float Distance(Vector2 p)
            {
                p -= _at;
                var q = new Vector2(Mathf.Abs(p.x * _cos + p.y * _sin), Mathf.Abs(p.y * _cos - p.x * _sin)) - _half + Vector2.one * _round;
                return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - _round;
            }
        }

        static readonly Shape[][] Drawings =
        {
            new[] // Partie : un drapeau
            {
                new Shape(-0.55f, 0f, 0.06f, 0.85f, 0.06f), new Shape(0.08f, 0.42f, 0.57f, 0.38f, 0.04f),
                new Shape(0.27f, 0.61f, 0.19f, 0.19f, cut: true), new Shape(-0.11f, 0.23f, 0.19f, 0.19f, cut: true),
            },
            new[] // Munitions : trois cartouches
            {
                new Shape(-0.52f, -0.22f, 0.17f, 0.46f, 0.03f), new Shape(-0.52f, 0.40f, 0.12f, 0.34f, 0.12f), new Shape(-0.52f, -0.77f, 0.20f, 0.06f, 0.02f),
                new Shape(0f, -0.22f, 0.17f, 0.46f, 0.03f), new Shape(0f, 0.40f, 0.12f, 0.34f, 0.12f), new Shape(0f, -0.77f, 0.20f, 0.06f, 0.02f),
                new Shape(0.52f, -0.22f, 0.17f, 0.46f, 0.03f), new Shape(0.52f, 0.40f, 0.12f, 0.34f, 0.12f), new Shape(0.52f, -0.77f, 0.20f, 0.06f, 0.02f),
            },
            new[] // Objets : une caisse
            {
                new Shape(0f, 0f, 0.78f, 0.62f, 0.05f), new Shape(0f, 0f, 0.64f, 0.48f, cut: true),
                new Shape(0f, 0f, 0.72f, 0.06f, 0f, 37f), new Shape(0f, 0f, 0.72f, 0.06f, 0f, -37f),
            },
            new[] // Joueur : une tête, des épaules
            {
                new Shape(0f, 0.42f, 0.32f, 0.36f, 0.32f), new Shape(0f, -0.52f, 0.68f, 0.42f, 0.34f), new Shape(0f, -0.86f, 0.80f, 0.16f, cut: true),
            },
            new[] // Équipement : un gilet et ses poches
            {
                new Shape(0f, -0.10f, 0.56f, 0.68f, 0.12f), new Shape(-0.36f, 0.62f, 0.13f, 0.24f, 0.05f), new Shape(0.36f, 0.62f, 0.13f, 0.24f, 0.05f),
                new Shape(-0.34f, -0.36f, 0.14f, 0.22f, 0.03f, cut: true), new Shape(0f, -0.36f, 0.14f, 0.22f, 0.03f, cut: true), new Shape(0.34f, -0.36f, 0.14f, 0.22f, 0.03f, cut: true),
                new Shape(0f, 0.16f, 0.42f, 0.04f, cut: true),
            },
            new[] // Armes : un fusil
            {
                new Shape(0.02f, 0.12f, 0.46f, 0.13f, 0.03f), new Shape(0.66f, 0.16f, 0.28f, 0.045f, 0.02f), new Shape(-0.68f, 0.03f, 0.24f, 0.16f, 0.04f, 8f),
                new Shape(0.12f, -0.24f, 0.10f, 0.28f, 0.03f, 12f), new Shape(-0.27f, -0.16f, 0.08f, 0.20f, 0.03f, -18f), new Shape(0.02f, 0.36f, 0.20f, 0.07f, 0.03f), new Shape(0.02f, 0.27f, 0.05f, 0.05f),
            },
        };

        static readonly Color[] Tints =
        {
            new Color(0.94f, 0.54f, 0.14f), new Color(0.88f, 0.74f, 0.28f), new Color(0.72f, 0.56f, 0.40f),
            new Color(0.45f, 0.68f, 0.82f), new Color(0.56f, 0.70f, 0.38f), new Color(0.84f, 0.38f, 0.28f),
        };

        static readonly Texture2D[] s_images = new Texture2D[Drawings.Length];

        public static Color Tint(MenuPage page) => Tints[(int)page];

        /// <summary>Dessin blanc sur fond transparent, partagé par tous les panneaux.</summary>
        public static Texture2D Image(MenuPage page)
        {
            int i = (int)page;
            if (s_images[i]) return s_images[i];
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Picto" + page, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    float d = 9f;
                    foreach (var s in Drawings[i]) d = s.Cut ? Mathf.Max(d, -s.Distance(p)) : Mathf.Min(d, s.Distance(p));
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(0.5f - d * n * 0.5f)));
                }
            t.SetPixels32(pixels);
            t.Apply();
            return s_images[i] = t;
        }
    }
}
