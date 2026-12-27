using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace VRFPS.Shop
{
    /// <summary>
    /// Afficheurs à quatorze segments, tous dans un seul maillage : segments éteints à peine visibles, allumés en vert (comptoir), en ambre ou en rouge
    /// (établi), avec leur lueur. Cotes en millimètres du plateau, comptées du coin haut gauche (<see cref="CounterBoard"/>). Ni accent ni apostrophe sur ces segments.
    /// </summary>
    public sealed class SegmentPanel
    {
        // Contour de chaque segment, dans une lettre de 56 sur 96.
        static readonly Dictionary<char, float[]> Shapes = new Dictionary<char, float[]>
        {
            ['a'] = new float[] { 6, 0, 50, 0, 44, 8, 12, 8 }, ['d'] = new float[] { 6, 96, 50, 96, 44, 88, 12, 88 },
            ['f'] = new float[] { 0, 5, 8, 12, 8, 42, 4, 46, 0, 42 }, ['b'] = new float[] { 56, 5, 48, 12, 48, 42, 52, 46, 56, 42 },
            ['e'] = new float[] { 0, 91, 8, 84, 8, 54, 4, 50, 0, 54 }, ['c'] = new float[] { 56, 91, 48, 84, 48, 54, 52, 50, 56, 54 },
            ['g'] = new float[] { 8, 48, 12, 44, 23, 44, 26, 48, 23, 52, 12, 52 }, ['G'] = new float[] { 48, 48, 44, 44, 33, 44, 30, 48, 33, 52, 44, 52 },
            ['i'] = new float[] { 24, 11, 32, 11, 32, 41, 28, 45, 24, 41 }, ['l'] = new float[] { 24, 85, 32, 85, 32, 55, 28, 51, 24, 55 },
            ['h'] = new float[] { 11, 11, 21, 30, 21, 41, 11, 22 }, ['j'] = new float[] { 45, 11, 35, 30, 35, 41, 45, 22 },
            ['k'] = new float[] { 11, 85, 21, 66, 21, 55, 11, 74 }, ['m'] = new float[] { 45, 85, 35, 66, 35, 55, 45, 74 },
        };

        static readonly Dictionary<char, string> Letters = new Dictionary<char, string>
        {
            ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abgGed", ['3'] = "abGcd", ['4'] = "fgGbc", ['5'] = "afgGcd", ['6'] = "afgGecd", ['7'] = "abc", ['8'] = "abcdefgG",
            ['9'] = "abcdfgG", ['A'] = "abcefgG", ['B'] = "abcdilG", ['C'] = "afed", ['D'] = "abcdil", ['E'] = "afgGed", ['F'] = "afgGe", ['G'] = "afedcG", ['H'] = "fegGbc",
            ['I'] = "adil", ['J'] = "bcde", ['K'] = "fegjm", ['L'] = "fed", ['M'] = "fehjbc", ['N'] = "fehmbc", ['O'] = "abcdef", ['P'] = "abfegG", ['Q'] = "abcdefm",
            ['R'] = "abfegGm", ['S'] = "afgGcd", ['T'] = "ail", ['U'] = "fedcb", ['V'] = "fekj", ['W'] = "fekmcb", ['X'] = "hjkm", ['Y'] = "hjl", ['Z'] = "ajkd",
            ['-'] = "gG", ['%'] = "fjkc", [' '] = "",
        };

        /// <summary>Codes de partie : le 5 se distingue du S, le 7 et le 1 ont leur barre (maquette de la radio).</summary>
        public static readonly Dictionary<char, string> Codes = new Dictionary<char, string>(Letters) { ['0'] = "abcdefjk", ['1'] = "bcj", ['7'] = "ajk", ['S'] = "ahGcd" };

        /// <summary>Dessin des lettres qu'on écrit ensuite.</summary>
        public Dictionary<char, string> Face = Letters;

        /// <summary>Largeur d'une lettre et de son vide, en largeurs de lettre ; hauteur, de même.</summary>
        public const float Pitch = 1.36f, Tall = 1.75f;
        /// <summary>Couleur d'un afficheur : segment allumé, choisi, éteint, lueur, voyant.</summary>
        public sealed class Tint
        {
            public readonly Color Lit, Bright, Off, Halo, Lamp;
            public Tint(Color32 lit, Color32 bright, Color32 off, Color32 halo, Color32 lamp) => (Lit, Bright, Off, Halo, Lamp) = (lit, bright, off, halo, lamp);
        }

        static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        public static readonly Tint Green = new Tint(C(0x3F, 0xE8, 0x60), C(0xA4, 0xFF, 0xB0), C(0x35, 0xFF, 0x5A), C(0x12, 0xC0, 0x3A), C(0x7D, 0xFF, 0x8A)),
            Amber = new Tint(C(0xFF, 0xA0, 0x3A), C(0xFF, 0xC0, 0x70), C(0xFF, 0x8A, 0x1E), C(0xFF, 0x7A, 0x00), C(0xFF, 0xB6, 0x48)),
            Radio = new Tint(C(0xFF, 0xC4, 0x52), C(0xFF, 0xC4, 0x52), C(0xFF, 0x9A, 0x2E), C(0xFF, 0x90, 0x18), C(0xFF, 0xC4, 0x52)),
            Red = new Tint(C(0xE0, 0x24, 0x16), C(0xFF, 0x7A, 0x60), C(0xFF, 0x2A, 0x18), C(0xFF, 0x20, 0x10), C(0xFF, 0x53, 0x40));

        /// <summary>Couleur de ce qu'on écrit ensuite.</summary>
        public Tint Ink = Green;

        readonly Mesh _mesh = new Mesh { name = "Segments", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        readonly List<Vector3> _at = new List<Vector3>();
        readonly List<Color> _color = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _tris = new List<int>();
        readonly float _depth;

        public SegmentPanel(Transform on, Material material, float depth)
        {
            _depth = depth;
            var go = new GameObject("Segments");
            go.transform.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Destroy() => Object.Destroy(_mesh);

        public void Clear() { _at.Clear(); _color.Clear(); _uv.Clear(); _tris.Clear(); }

        public void Show()
        {
            _mesh.Clear();
            _mesh.SetVertices(_at);
            _mesh.SetColors(_color);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        static Color Light(Color c, float power) => c.linear * power;

        void Point(float x, float y, Color c, Vector2 uv, float lift = 0f)
        {
            _at.Add(new Vector3((x - CounterBoard.Across * 0.5f) * 0.001f, (CounterBoard.Down * 0.5f - y) * 0.001f, _depth - lift));
            _color.Add(c);
            _uv.Add(uv);
        }

        /// <summary>Majuscules sans accent, seules lettres que ces segments savent former.</summary>
        public static string Plain(string text)
        {
            var b = new StringBuilder();
            foreach (char c in text.Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(Letters.ContainsKey(char.ToUpperInvariant(c)) ? char.ToUpperInvariant(c) : ' ');
            return b.ToString();
        }

        /// <param name="cells">Nombre de lettres de l'afficheur, vides comprises.</param>
        /// <param name="wide">Largeur d'une lettre (mm).</param>
        public void Write(string text, float x, float y, int cells, float wide, bool bright = false)
        {
            text = Plain(text);
            float k = wide / 56f, slant = Mathf.Tan(5f * Mathf.Deg2Rad);
            Color on = Light(bright ? Ink.Bright : Ink.Lit, bright ? 1f : 0.8f), off = Light(Ink.Off, 0.011f), glow = Light(Ink.Halo, bright ? 0.30f : 0.10f);
            for (int i = 0; i < cells; i++)
            {
                float left = x + i * wide * Pitch + wide * 0.12f;
                var lit = i < text.Length ? Face[text[i]] : "";
                if (lit != "") Glow(left + 26f * k, y + 48f * k, wide * 1.15f, wide * 1.5f, glow);
                foreach (var pair in Shapes)
                {
                    bool shines = lit.IndexOf(pair.Key) >= 0;
                    var p = pair.Value;
                    int n = p.Length / 2, first = _at.Count;
                    float swell = "hjkm".IndexOf(pair.Key) >= 0 ? 3.2f : 1.5f; // les diagonales, plus fines, bavent plus
                    float cx = 0f, cy = 0f;
                    for (int j = 0; j < n; j++) { cx += p[j * 2] / n; cy += p[j * 2 + 1] / n; }
                    for (int j = 0; j < n; j++)
                    {
                        float u = p[j * 2], v = p[j * 2 + 1];
                        if (shines) { u += Mathf.Clamp(u - cx, -swell, swell); v += Mathf.Clamp(v - cy, -1.5f, 1.5f); } // un segment allumé bave un peu
                        Point(left + (u - v * slant) * k, y + v * k, shines ? on : off, Vector2.zero);
                    }
                    for (int j = 1; j < n - 1; j++) { _tris.Add(first); _tris.Add(first + j); _tris.Add(first + j + 1); }
                }
            }
        }

        /// <summary>Lueur ovale, qui s'efface vers son bord.</summary>
        public void Glow(float x, float y, float halfWide, float halfHigh, Color c, float lift = 0f)
        {
            int first = _at.Count;
            for (int j = 0; j < 4; j++) { float u = j == 1 || j == 2 ? 1f : -1f, v = j > 1 ? 1f : -1f; Point(x + u * halfWide, y + v * halfHigh, c, new Vector2(u, v), lift); }
            _tris.Add(first); _tris.Add(first + 1); _tris.Add(first + 2); _tris.Add(first); _tris.Add(first + 2); _tris.Add(first + 3);
        }

        /// <summary>Vitre éclairée de l'afficheur choisi.</summary>
        public void Backlight(float x, float y, float wide, float high)
        {
            int first = _at.Count;
            var c = Light(new Color32(0x1D, 0xFF, 0x4A, 255), 0.030f);
            for (int j = 0; j < 4; j++) Point(x + (j == 1 || j == 2 ? wide : 0f), y + (j > 1 ? high : 0f), c, Vector2.zero);
            _tris.Add(first); _tris.Add(first + 1); _tris.Add(first + 2); _tris.Add(first); _tris.Add(first + 2); _tris.Add(first + 3);
        }

        /// <summary>Voyant rond (<paramref name="hollow"/> &gt; 0 : anneau) ; lift : hauteur au-dessus des vitres (m).</summary>
        public void Lamp(float x, float y, float radius, float hollow = 0f, float lift = 0f)
        {
            const int sides = 32;
            int first = _at.Count;
            var c = Light(Ink.Lamp, 0.95f);
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides, u = Mathf.Cos(a), v = Mathf.Sin(a);
                Point(x + u * radius, y + v * radius, c, Vector2.zero, lift);
                Point(x + u * hollow, y + v * hollow, c, Vector2.zero, lift);
            }
            for (int j = 0; j < sides; j++)
            {
                int a = first + j * 2, b = first + (j + 1) % sides * 2;
                _tris.Add(a); _tris.Add(b); _tris.Add(a + 1); _tris.Add(b); _tris.Add(b + 1); _tris.Add(a + 1);
            }
            if (hollow <= 0f) Glow(x, y, radius * 3.2f, radius * 3.2f, Light(Ink.Halo, 0.6f), lift);
        }
    }
}
