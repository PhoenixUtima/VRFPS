using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;

namespace VRFPS.Weapons
{
    /// <summary>Grenade et fumigène, modelés par code (origine au milieu du corps, haut sur y). Enfants « Goupille » et « Cuillère ».</summary>
    public static class GrenadeModel
    {
        public const string Pin = "Goupille", Spoon = "Cuillère", Flame = "Flamme";
        /// <summary>L'anneau, dans le repère de la grenade.</summary>
        public static readonly Vector3 Ring = new Vector3(-0.026f, 0.052f, 0f);

        /// <summary>Où l'autre main vient : l'anneau, ou le bout du chiffon.</summary>
        public static Vector3 RingOf(GrenadeKind kind) => kind == GrenadeKind.Molotov ? new Vector3(0f, 0.095f, 0f) : Ring;

        static readonly Mesh[] s_bodies = new Mesh[GrenadeRules.Kinds];
        static Mesh s_ring, s_spoon;
        static Material[][] s_paint;

        public static Transform Build(GrenadeKind kind, Transform parent)
        {
            if (kind == GrenadeKind.Molotov) return Bottle(parent);
            bool frag = kind == GrenadeKind.Frag || kind == GrenadeKind.Impact;
            string made = kind switch { GrenadeKind.Frag => "Grenade", GrenadeKind.Impact => "Impact", GrenadeKind.Flash => "Aveuglante", _ => "Fumigene" };
            if (HeldModels.Find(made, out var body, out var look))
            {
                var all = new GameObject(GrenadeRules.Name(kind)).transform;
                all.SetParent(parent, false);
                Part("Corps", body, look, all);
                if (HeldModels.Find(made + "_goupille", out var pin, out look)) Part(Pin, pin, look, all);
                if (HeldModels.Find(made + "_cuillere", out var spoon, out look)) Part(Spoon, spoon, look, all);
                return all;
            }
            if (s_paint == null || !s_paint[0][0]) Paint();
            if (!s_bodies[(int)kind]) s_bodies[(int)kind] = frag ? Body(FragShape, FragBand, 0.0285f) : Body(SmokeShape, SmokeBand, 0.0282f);
            if (!s_ring) { s_ring = Ringed(); s_spoon = Lever(); }
            var root = new GameObject(GrenadeRules.Name(kind)).transform;
            root.SetParent(parent, false);
            Part("Corps", s_bodies[(int)kind], s_paint[frag ? 0 : 1], root);
            Part(Pin, s_ring, new[] { s_paint[0][2] }, root);
            Part(Spoon, s_spoon, new[] { s_paint[0][2] }, root).localPosition = new Vector3(frag ? 0f : 0.004f, 0f, 0f);
            return root;
        }

        // ---------- Molotov ----------

        static Mesh s_bottle, s_flame, s_lighter;
        static Material[] s_glass, s_steel;
        static Material s_burning;

        // Bouteille de bière brune, étiquette, chiffon qui dépasse du goulot.
        static readonly Vector2[] BottleShape = { V(0f, -78f), V(27f, -78f), V(30f, -75f), V(30f, 4f), V(28.5f, 14f), V(24f, 24f), V(17f, 34f), V(12.5f, 43f), V(11.5f, 62f), V(13.2f, 63f), V(13.2f, 68f), V(11.5f, 69f), V(0f, 69f) };
        static readonly Vector2[] RagShape = { V(10f, 64f), V(12.5f, 70f), V(16f, 76f), V(13f, 83f), V(15f, 91f), V(9f, 98f), V(11f, 103f), V(0f, 106f) };

        static Transform Bottle(Transform parent)
        {
            if (!s_bottle || !s_glass[0])
            {
                var b = new Maker(3);
                b.Turn(0, BottleShape);
                b.Turn(1, new[] { V(30.2f, -52f), V(30.6f, -51.6f), V(30.6f, -12.4f), V(30.2f, -12f) });
                b.Turn(2, RagShape, 9);
                s_bottle = b.Make("Molotov");
                var lib = FxLibrary.Load();
                Material Of(Color c, float smooth) { var m = new Material(lib.ShellPlastic); m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); return m; }
                s_glass = new[] { Of(new Color(0.115f, 0.052f, 0.016f), 0.93f), Of(new Color(0.62f, 0.55f, 0.40f), 0.15f), Of(new Color(0.58f, 0.54f, 0.46f), 0.05f) };
            }
            var root = new GameObject(GrenadeRules.Name(GrenadeKind.Molotov)).transform;
            root.SetParent(parent, false);
            Part("Corps", s_bottle, s_glass, root);
            foreach (var none in new[] { Pin, Spoon }) new GameObject(none).transform.SetParent(root, false); // rien à ôter
            Fired(root, new Vector3(0f, 0.088f, 0f), 0.055f, 0.17f, true).gameObject.SetActive(false);
            return root;
        }

        /// <summary>Petite flamme, toujours debout, et sa lueur.</summary>
        static Transform Fired(Transform parent, Vector3 at, float wide, float high, bool glows)
        {
            if (!s_flame)
            {
                s_flame = new Mesh { name = "Flamme" };
                var v = new Vector3[8]; var uv = new Vector2[8]; var k = new Vector3[8]; var t = new int[12];
                for (int i = 0; i < 8; i++)
                {
                    uv[i] = new Vector2(i % 2 * 2 - 1, i % 4 / 2);
                    k[i] = new Vector3(i / 4 * 0.37f, 1f, i < 4 ? 1f : 0.7f);
                }
                for (int i = 0; i < 12; i++) t[i] = i / 6 * 4 + new[] { 0, 2, 1, 1, 2, 3 }[i % 6];
                s_flame.vertices = v; s_flame.uv = uv; s_flame.SetUVs(1, k); s_flame.triangles = t;
                s_flame.bounds = new Bounds(Vector3.zero, Vector3.one * 0.6f);
            }
            var flame = Part(Flame, s_flame, null, parent);
            flame.localPosition = at;
            var look = new Material(Resources.Load<Shader>("VRFPS/Flames"));
            look.SetVector("_Size", new Vector4(wide, high, 0f, 0f));
            var r = flame.GetComponent<MeshRenderer>();
            r.material = look;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (glows && !Application.isMobilePlatform)
            {
                var light = new GameObject("Lueur").AddComponent<Light>();
                light.transform.SetParent(flame, false);
                light.transform.localPosition = Vector3.up * 0.3f; // au-dessus : tout près, elle blanchirait la main
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.22f);
                light.range = 4.5f;
                light.intensity = 0.3f;
                light.shadows = LightShadows.None;
            }
            return flame;
        }

        /// <summary>Briquet allumé, tenu dans le poing.</summary>
        public static Transform Lighter(Transform parent)
        {
            if (!s_lighter || !s_steel[0])
            {
                var b = new Maker(1);
                b.Box(0, new Vector3(0f, 0.012f, 0.012f), new Vector3(0.026f, 0.05f, 0.012f), Quaternion.identity);
                b.Box(0, new Vector3(0f, 0.044f, 0.012f), new Vector3(0.012f, 0.014f, 0.008f), Quaternion.identity);
                s_lighter = b.Make("Briquet");
                var steel = new Material(FxLibrary.Load().Brass);
                steel.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.53f));
                s_steel = new[] { steel };
            }
            var root = new GameObject("Briquet").transform;
            root.SetParent(parent, false);
            Part("Corps", s_lighter, s_steel, root);
            Fired(root, new Vector3(0f, 0.05f, 0.012f), 0.016f, 0.05f, false);
            return root;
        }

        static Transform Part(string name, Mesh mesh, Material[] paint, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (paint != null) r.sharedMaterials = paint;
            return go.transform;
        }

        static void Paint()
        {
            var lib = FxLibrary.Load();
            Material Of(Material like, Color c, float metal, float smooth)
            {
                var m = new Material(like);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            var steel = Of(lib.Brass, new Color(0.42f, 0.42f, 0.40f), 0.9f, 0.5f);
            s_paint = new[]
            {
                new[] { Of(lib.ShellPlastic, new Color(0.155f, 0.18f, 0.105f), 0.1f, 0.32f), Of(lib.ShellPlastic, new Color(0.62f, 0.47f, 0.10f), 0f, 0.3f), steel },
                new[] { Of(lib.ShellPlastic, new Color(0.33f, 0.35f, 0.35f), 0.1f, 0.38f), Of(lib.ShellPlastic, new Color(0.70f, 0.71f, 0.68f), 0f, 0.3f), steel },
            };
        }

        // Profils (rayon, hauteur) de bas en haut ; corps, puis bouchon allumeur en métal.
        static readonly Vector2[] FragShape = { V(0f, -45f), V(14f, -44f), V(23f, -38f), V(29f, -25f), V(31f, -8f), V(30.5f, 8f), V(27f, 21f), V(20f, 30f), V(13f, 34f), V(0f, 34f) };
        static readonly Vector2 FragBand = new Vector2(-0.021f, -0.016f);
        static readonly Vector2[] SmokeShape = { V(0f, -62f), V(26f, -62f), V(28f, -60f), V(28f, -56f), V(27f, -55f), V(27f, 32f), V(28f, 33f), V(28f, 37f), V(26f, 39f), V(13f, 40f), V(0f, 40f) };
        static readonly Vector2 SmokeBand = new Vector2(0.006f, 0.019f);
        static readonly Vector2[] FuseShape = { V(11.5f, 32f), V(11.5f, 44f), V(9f, 46f), V(9f, 57f), V(7.5f, 59f), V(0f, 59f) };

        static Vector2 V(float r, float y) => new Vector2(r, y) * 0.001f;

        static Mesh Body(Vector2[] shape, Vector2 band, float wide)
        {
            var b = new Maker(3);
            b.Turn(0, shape);
            b.Turn(1, new[] { new Vector2(wide + 0.0005f, band.x), new Vector2(wide + 0.0022f, band.x + 0.0004f), new Vector2(wide + 0.0022f, band.y - 0.0004f), new Vector2(wide + 0.0005f, band.y) });
            b.Turn(2, FuseShape);
            return b.Make("Grenade");
        }

        /// <summary>Anneau de goupille, sur le côté du bouchon, et sa tige.</summary>
        static Mesh Ringed()
        {
            var b = new Maker(1);
            const int around = 20, tube = 6;
            for (int i = 0; i <= around; i++)
                for (int k = 0; k <= tube; k++)
                {
                    float a = i * 2f * Mathf.PI / around, c = k * 2f * Mathf.PI / tube;
                    var n = new Vector3(Mathf.Sin(c), Mathf.Cos(a) * Mathf.Cos(c), Mathf.Sin(a) * Mathf.Cos(c));
                    b.Point(Ring + new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * 0.0105f + n * 0.0011f, n);
                }
            for (int i = 0; i < around; i++)
                for (int k = 0; k < tube; k++)
                {
                    int p = i * (tube + 1) + k;
                    b.Quad(0, p, p + 1, p + tube + 2, p + tube + 1);
                }
            b.Box(0, new Vector3(-0.004f, 0.052f, 0f), new Vector3(0.044f, 0.0022f, 0.0022f), Quaternion.identity);
            return b.Make("Goupille");
        }

        /// <summary>Levier coudé, du dessus du bouchon jusqu'au bas du corps.</summary>
        static Mesh Lever()
        {
            var b = new Maker(1);
            b.Box(0, new Vector3(0.012f, 0.0605f, 0f), new Vector3(0.030f, 0.0022f, 0.012f), Quaternion.identity);
            b.Box(0, new Vector3(0.0305f, 0.046f, 0f), new Vector3(0.0022f, 0.034f, 0.012f), Quaternion.Euler(0f, 0f, 14f));
            b.Box(0, new Vector3(0.0355f, 0.004f, 0f), new Vector3(0.0022f, 0.056f, 0.012f), Quaternion.Euler(0f, 0f, 2f));
            return b.Make("Cuillère");
        }

        internal sealed class Maker
        {
            readonly List<Vector3> _at = new List<Vector3>(), _out = new List<Vector3>();
            readonly List<int>[] _faces;
            public Maker(int parts) { _faces = new List<int>[parts]; for (int i = 0; i < parts; i++) _faces[i] = new List<int>(); }

            public int Point(Vector3 p, Vector3 n) { _at.Add(p); _out.Add(n.normalized); return _at.Count - 1; }

            public void Quad(int part, int a, int b, int c, int d)
            {
                void Tri(int x, int y, int z)
                {
                    // Tourné vers dehors, quel que soit l'ordre donné.
                    var face = Vector3.Cross(_at[y] - _at[x], _at[z] - _at[x]);
                    if (Vector3.Dot(face, _out[x] + _out[y] + _out[z]) < 0f) (y, z) = (z, y);
                    _faces[part].Add(x); _faces[part].Add(y); _faces[part].Add(z);
                }
                Tri(a, b, c);
                Tri(a, c, d);
            }

            /// <summary>Profil tourné autour de y ; chaque tranche a ses normales, adoucies avec la suivante si l'angle est faible.</summary>
            public void Turn(int part, Vector2[] shape, int around = 22)
            {
                var side = new Vector2[shape.Length - 1];
                for (int i = 0; i < side.Length; i++) { var d = shape[i + 1] - shape[i]; side[i] = new Vector2(d.y, -d.x).normalized; }
                for (int i = 0; i < side.Length; i++)
                {
                    var low = i > 0 && Vector2.Dot(side[i], side[i - 1]) > 0.75f ? (side[i] + side[i - 1]).normalized : side[i];
                    var high = i + 1 < side.Length && Vector2.Dot(side[i], side[i + 1]) > 0.75f ? (side[i] + side[i + 1]).normalized : side[i];
                    int first = _at.Count;
                    for (int k = 0; k <= around; k++)
                    {
                        float a = k * 2f * Mathf.PI / around;
                        var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Point(way * shape[i].x + Vector3.up * shape[i].y, way * low.x + Vector3.up * low.y);
                        Point(way * shape[i + 1].x + Vector3.up * shape[i + 1].y, way * high.x + Vector3.up * high.y);
                    }
                    for (int k = 0; k < around; k++) Quad(part, first + k * 2, first + k * 2 + 1, first + k * 2 + 3, first + k * 2 + 2);
                }
            }

            public void Box(int part, Vector3 middle, Vector3 size, Quaternion turn)
            {
                foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    var u = new Vector3(n.y, n.z, n.x);
                    var v = Vector3.Cross(n, u);
                    int At(float a, float b) => Point(middle + turn * Vector3.Scale(n + u * a + v * b, size * 0.5f), turn * n);
                    Quad(part, At(-1f, -1f), At(1f, -1f), At(1f, 1f), At(-1f, 1f));
                }
            }

            public Mesh Make(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_at);
                m.SetNormals(_out);
                m.SetUVs(0, new Vector2[_at.Count]);
                m.subMeshCount = _faces.Length;
                for (int i = 0; i < _faces.Length; i++) m.SetTriangles(_faces[i], i);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }
    }
}
