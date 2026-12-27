using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRFPS.UI
{
    /// <summary>Traits dessinés à la main sur les papiers de la planque (carte, feuille des touches) : rubans qui se tracent peu à peu.</summary>
    public static class Ink
    {
        public sealed class Stroke
        {
            public Mesh Mesh;
            public MeshRenderer Look;
            public int Parts;
            public float Born = -9f;
        }

        /// <summary>Crayon gras : bords rongés, grain du papier. Se répète le long du trait.</summary>
        public static Texture2D Wax()
        {
            const int w = 256, h = 16;
            var dice = new System.Random(5);
            var grain = new float[w * h];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)dice.NextDouble();
            float At(int x, int y) => grain[Mathf.Clamp(y, 0, h - 1) * w + (x % w + w) % w];
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Crayon gras", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float soft = (At(x, y) + At(x - 1, y) + At(x + 1, y) + At(x, y - 1) + At(x, y + 1)) / 5f;
                    float edge = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float a = Mathf.Clamp01(edge * 3.0f - soft * 1.9f) * Mathf.Clamp01(1.75f - soft * 1.7f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(true, false);
            return t;
        }

        /// <summary>Matière d'un trait ou d'une image à plat ; à détruire par l'appelant.</summary>
        public static Material Paint(Material panel, Color color, Texture2D image)
        {
            var m = new Material(panel);
            m.SetTexture("_MainTex", image);
            m.SetColor(PanelKit.ColorId, color);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            return m;
        }

        public static Stroke New(string name, Transform on, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(on, false);
            var s = new Stroke { Mesh = new Mesh { name = name } };
            go.AddComponent<MeshFilter>().sharedMesh = s.Mesh;
            s.Look = go.AddComponent<MeshRenderer>();
            s.Look.sharedMaterial = look;
            s.Look.shadowCastingMode = ShadowCastingMode.Off;
            s.Look.receiveShadows = false;
            return s;
        }

        /// <summary>Ruban qui suit ces points ; un point « brisé » (NaN) lève le crayon.</summary>
        public static void Lay(Stroke s, List<Vector2> path, float width, float z)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float along = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (float.IsNaN(path[i].x)) continue;
                bool first = i == 0 || float.IsNaN(path[i - 1].x), last = i == path.Count - 1 || float.IsNaN(path[i + 1].x);
                var way = ((last ? path[i] : path[i + 1]) - (first ? path[i] : path[i - 1])).normalized;
                var side = new Vector2(-way.y, way.x) * width / 2f;
                if (!first)
                {
                    along += (path[i] - path[i - 1]).magnitude / (width * 14f);
                    int n = v.Count;
                    t.AddRange(new[] { n - 2, n - 1, n, n, n - 1, n + 1 });
                }
                v.Add(new Vector3(path[i].x + side.x, path[i].y + side.y, z));
                v.Add(new Vector3(path[i].x - side.x, path[i].y - side.y, z));
                uv.Add(new Vector2(along, 1f));
                uv.Add(new Vector2(along, 0f));
            }
            s.Mesh.Clear();
            s.Mesh.SetVertices(v);
            s.Mesh.SetUVs(0, uv);
            s.Mesh.SetTriangles(t, 0);
            s.Mesh.RecalculateBounds();
            s.Parts = t.Count;
        }

        /// <summary>Trace la première partie du trait seulement.</summary>
        public static void Reveal(Stroke s, float part)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(s.Parts / 6f * part), 0, s.Parts / 6) * 6;
            s.Mesh.SetSubMesh(0, new SubMeshDescriptor(0, n), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }
    }
}
