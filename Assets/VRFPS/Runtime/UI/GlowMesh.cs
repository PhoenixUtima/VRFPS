using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Lumière ajoutée à un objet de la planque (lampes, voyants, touches éclairées), dessinée par la matière des afficheurs à segments.</summary>
    public sealed class GlowMesh
    {
        readonly Mesh _mesh = new Mesh { name = "Lueurs", hideFlags = HideFlags.DontSave };
        readonly MeshRenderer _look;
        readonly List<Vector3> _at = new List<Vector3>();
        readonly List<Color> _color = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _tris = new List<int>();

        public GlowMesh(Transform on, Material light)
        {
            _mesh.MarkDynamic();
            var go = new GameObject("Lueurs");
            go.transform.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _look = go.AddComponent<MeshRenderer>();
            _look.sharedMaterial = light;
            _look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _look.receiveShadows = false;
        }

        public bool Seen => _look.isVisible;
        public void Destroy() => Object.Destroy(_mesh);
        public void Clear() { _at.Clear(); _color.Clear(); _uv.Clear(); _tris.Clear(); }

        public void Show(Bounds bounds)
        {
            _mesh.Clear();
            _mesh.SetVertices(_at);
            _mesh.SetColors(_color);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_tris, 0);
            _mesh.bounds = bounds; // toujours les mêmes : éteint, il reste « vu » et se rallume
        }

        int Dot(float x, float y, float z, Color c, Vector2 uv = default)
        {
            _at.Add(new Vector3(x, y, z));
            _color.Add(c);
            _uv.Add(uv);
            return _at.Count - 1;
        }

        void Quad(int a, int b, int c, int d) { _tris.Add(a); _tris.Add(b); _tris.Add(c); _tris.Add(a); _tris.Add(c); _tris.Add(d); }

        /// <summary>Lueur ovale, nulle au bord.</summary>
        public void Oval(float x, float y, float z, float halfWide, float halfHigh, Color c)
        {
            int a = Dot(x - halfWide, y - halfHigh, z, c, new Vector2(-1f, -1f));
            Dot(x - halfWide, y + halfHigh, z, c, new Vector2(-1f, 1f));
            Dot(x + halfWide, y + halfHigh, z, c, new Vector2(1f, 1f));
            Dot(x + halfWide, y - halfHigh, z, c, new Vector2(1f, -1f));
            Quad(a, a + 1, a + 2, a + 3);
        }

        /// <summary>Surface lumineuse dont la couleur suit une formule, de (−1, −1) à (1, 1).</summary>
        public void Sheet(float x, float y, float z, float halfWide, float halfHigh, int cols, int rows, System.Func<float, float, Color> shade)
        {
            int first = _at.Count;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++)
                {
                    float u = i * 2f / cols - 1f, v = j * 2f / rows - 1f;
                    Dot(x + u * halfWide, y + v * halfHigh, z, shade(u, v));
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++) { int a = first + j * (cols + 1) + i; Quad(a, a + cols + 1, a + cols + 2, a + 1); }
        }

        /// <summary>Disque plein.</summary>
        public void Disc(float x, float y, float z, float radius, Color middle, Color edge)
        {
            const int sides = 24;
            int first = Dot(x, y, z, middle);
            for (int i = 0; i < sides; i++) { float a = -i * Mathf.PI * 2f / sides; Dot(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius, z, edge); }
            for (int i = 0; i < sides; i++) { _tris.Add(first); _tris.Add(first + 1 + i); _tris.Add(first + 1 + (i + 1) % sides); }
        }
    }
}
