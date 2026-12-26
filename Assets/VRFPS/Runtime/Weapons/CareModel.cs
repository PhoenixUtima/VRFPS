using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;

namespace VRFPS.Weapons
{
    /// <summary>Bandage roulé dans sa sangle, et plaque de protection en céramique, modelés par code (origine au milieu, haut sur y).</summary>
    public static class CareModel
    {
        static readonly Mesh[] s_mesh = new Mesh[CareRules.Kinds];
        static Material[][] s_paint;

        public static Transform Build(CareKind kind, Transform parent)
        {
            if (!HeldModels.Find(kind == CareKind.Bandage ? "Bandage" : "Plaque", out var mesh, out var look))
            {
                if (s_paint == null || !s_paint[0][0]) Paint();
                if (!s_mesh[(int)kind]) s_mesh[(int)kind] = kind == CareKind.Bandage ? Roll() : Tile();
                (mesh, look) = (s_mesh[(int)kind], s_paint[(int)kind]);
            }
            var root = new GameObject(CareRules.Name(kind)).transform;
            root.SetParent(parent, false);
            var go = new GameObject("Corps");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = look;
            return root;
        }

        static void Paint()
        {
            var lib = FxLibrary.Load();
            Material Of(Color c, float smooth)
            {
                var m = new Material(lib.ShellPlastic);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            s_paint = new[]
            {
                new[] { Of(new Color(0.80f, 0.77f, 0.69f), 0.05f), Of(new Color(0.24f, 0.27f, 0.17f), 0.12f) },
                new[] { Of(new Color(0.17f, 0.18f, 0.16f), 0.22f), Of(new Color(0.55f, 0.52f, 0.42f), 0.1f) },
            };
        }

        static Vector2 V(float r, float y) => new Vector2(r, y) * 0.001f;

        /// <summary>Gaze roulée, ses tours visibles aux bouts, et une sangle au milieu.</summary>
        static Mesh Roll()
        {
            var b = new GrenadeModel.Maker(2);
            b.Turn(0, new[] { V(0f, -36f), V(8f, -36f), V(9f, -37.5f), V(15f, -37.5f), V(16f, -36f), V(22f, -36f), V(26f, -34f), V(27f, -30f), V(27.5f, 0f), V(27f, 30f), V(26f, 34f), V(22f, 36f), V(16f, 36f), V(15f, 37.5f), V(9f, 37.5f), V(8f, 36f), V(0f, 36f) });
            b.Turn(1, new[] { V(27.2f, -11f), V(28.8f, -10f), V(28.8f, 10f), V(27.2f, 11f) });
            b.Box(1, new Vector3(0f, 0f, 0.0295f), new Vector3(0.022f, 0.026f, 0.004f), Quaternion.identity);
            return b.Make("Bandage");
        }

        /// <summary>Plaque bombée, coins du haut coupés, étiquette au dos.</summary>
        static Mesh Tile()
        {
            var b = new GrenadeModel.Maker(2);
            const float half = 0.078f, up = 0.1f, thick = 0.009f, cut = 0.035f;
            const int nx = 8, ny = 8;
            // Largeur à cette hauteur ; creux vers le corps.
            float Wide(float y) => half - Mathf.Max(0f, y - (up - cut)) * 0.9f;
            float Bend(float x, float y) => -(x * x) * 2.2f - y * y * 0.35f;
            foreach (int face in new[] { 1, -1 })
            {
                var id = new int[nx + 1, ny + 1];
                for (int i = 0; i <= nx; i++)
                    for (int k = 0; k <= ny; k++)
                    {
                        float y = Mathf.Lerp(-up, up, k / (float)ny), x = Mathf.Lerp(-1f, 1f, i / (float)nx) * Wide(y);
                        id[i, k] = b.Point(new Vector3(x, y, Bend(x, y) + face * thick), new Vector3(face * 4.4f * x, face * 0.7f * y, face));
                    }
                for (int i = 0; i < nx; i++) for (int k = 0; k < ny; k++) b.Quad(0, id[i, k], id[i + 1, k], id[i + 1, k + 1], id[i, k + 1]);
            }
            void Edge(Vector2 p, Vector2 q)
            {
                var side = new Vector3(q.y - p.y, p.x - q.x, 0f);
                if (Vector2.Dot(side, p + q) < 0f) side = -side;
                Vector3 At(Vector2 v, float z) => new Vector3(v.x, v.y, Bend(v.x, v.y) + z);
                b.Quad(0, b.Point(At(p, -thick), side), b.Point(At(q, -thick), side), b.Point(At(q, thick), side), b.Point(At(p, thick), side));
            }
            for (int k = 0; k < ny; k++)
            {
                float y = Mathf.Lerp(-up, up, k / (float)ny), z = Mathf.Lerp(-up, up, (k + 1) / (float)ny);
                foreach (int s in new[] { -1, 1 }) Edge(new Vector2(s * Wide(y), y), new Vector2(s * Wide(z), z));
            }
            for (int i = 0; i < nx; i++)
                foreach (int s in new[] { -1, 1 })
                    Edge(new Vector2(Mathf.Lerp(-1f, 1f, i / (float)nx) * Wide(s * up), s * up), new Vector2(Mathf.Lerp(-1f, 1f, (i + 1) / (float)nx) * Wide(s * up), s * up));
            b.Box(1, new Vector3(0f, -0.01f, thick + 0.0002f), new Vector3(0.05f, 0.035f, 0.0016f), Quaternion.identity);
            return b.Make("Plaque");
        }
    }
}
