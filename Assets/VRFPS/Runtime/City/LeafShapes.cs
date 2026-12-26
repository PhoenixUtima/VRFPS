using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Battants des portes et fenêtres : le gond en x = 0, le battant vers +x, pied en y = 0, épaisseur autour de z = 0.</summary>
    static class LeafShapes
    {
        static CityPiece Box(CityMat m, float x0, float x1, float y0, float y1, float deep, float z = 0f, Vector3 euler = default) =>
            new CityPiece(m, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(x1 - x0, y1 - y0, deep), euler);

        static List<CityPiece> Kit(CityPart part, CityMat mat, float w, float h, float deep) => new List<CityPiece>
        { new CityPiece(mat, new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(w, h, deep), shape: CityShape.Kit, part: part, second: mat) };

        public static List<CityPiece> Window(float w, float h, CityMat frame, bool broken, bool handle)
        {
            var part = handle ? broken ? CityPart.SashBroken : CityPart.Sash : broken ? CityPart.SashBlindBroken : CityPart.SashBlind;
            if (CityKit.Find(part) != null) return Kit(part, frame, w, h, 0.13f);
            const float bar = 0.055f, deep = 0.04f, y0 = 0.045f;
            float y1 = h - 0.055f, x1 = w - 0.003f, mid = Mathf.Lerp(y0, y1, 0.62f);
            var all = new List<CityPiece>
            {
                Box(frame, 0f, bar, y0, y1, deep), Box(frame, x1 - bar, x1, y0, y1, deep), Box(frame, bar, x1 - bar, y0, y0 + bar, deep), Box(frame, bar, x1 - bar, y1 - bar, y1, deep),
            };
            if (handle) all.Add(Box(CityMat.Dark, x1 - 0.035f, x1 - 0.015f, y0 + 0.42f, y0 + 0.54f, 0.03f, -0.035f));
            if (broken) return all;
            all.Add(Box(frame, bar, x1 - bar, mid - 0.013f, mid + 0.013f, 0.028f));
            all.Add(Box(CityMat.Glass, bar, x1 - bar, y0 + bar, y1 - bar, 0.006f));
            return all;
        }

        /// <summary>Châssis arraché : il reste, le long du mur, le montant du gond en deux morceaux et des bouts de traverse.</summary>
        public static List<CityPiece> TornSash(float w, float h, CityMat frame)
        {
            const float bar = 0.055f, deep = 0.04f;
            return new List<CityPiece>
            {
                Box(frame, 0f, bar, 0.045f, h * 0.36f, deep, 0f, new Vector3(0f, 0f, -2f)), Box(CityMat.Wood, 0.008f, bar * 0.6f, h * 0.35f, h * 0.44f, deep * 0.5f, 0f, new Vector3(0f, 0f, -5f)),
                Box(frame, 0f, bar, h * 0.7f, h - 0.055f, deep, 0f, new Vector3(0f, 0f, 1.5f)), Box(CityMat.Wood, 0.02f, bar * 0.9f, h * 0.63f, h * 0.71f, deep * 0.5f, 0f, new Vector3(0f, 0f, 6f)),
                Box(frame, bar, w * 0.34f, 0.045f, 0.045f + bar, deep, 0f, new Vector3(0f, 7f, 0f)), Box(CityMat.Wood, w * 0.32f, w * 0.44f, 0.055f, 0.045f + bar * 0.6f, deep * 0.5f, -0.015f, new Vector3(0f, 9f, 4f)),
                Box(frame, bar, w * 0.2f, h - 0.055f - bar, h - 0.055f, deep, 0f, new Vector3(0f, -6f, 0f)),
            };
        }

        /// <summary>Morceaux du châssis tombés au pied du mur ; milieu de la fenêtre en x = 0, sol en y = 0.</summary>
        public static List<CityPiece> Splinters(float width, float h, CityMat frame)
        {
            var all = new List<CityPiece>();
            var rng = new CityRandom(31);
            for (int i = 0; i < 8; i++)
            {
                float length = i < 4 ? rng.Range(0.3f, h * 0.6f) : rng.Range(0.08f, 0.2f);
                all.Add(new CityPiece(i % 3 == 2 ? CityMat.Wood : frame, new Vector3(rng.Range(-0.5f, 0.5f) * width, 0.02f + (i % 2) * 0.012f, rng.Range(-0.35f, 0.35f)),
                    new Vector3(length, 0.035f, i < 4 ? 0.05f : 0.025f), new Vector3(0f, rng.Range(0f, 180f), rng.Range(-3f, 3f)), solid: false));
            }
            return all;
        }

        /// <summary>Le même battant vu de loin, et pour son ombre : le contour et la vitre.</summary>
        public static List<CityPiece> Plain(OpeningKind kind, float w, float h, CityMat paint, bool broken)
        {
            if (kind == OpeningKind.Door) return new List<CityPiece> { Box(paint, 0.003f, w - 0.003f, 0.012f, h - 0.01f, 0.036f), Box(CityMat.Zinc, w - 0.16f, w - 0.043f, 1.02f, 1.06f, 0.1f) };
            const float bar = 0.055f, deep = 0.04f, y0 = 0.045f;
            float y1 = h - 0.055f, x1 = w - 0.003f, mid = Mathf.Lerp(y0, y1, 0.62f);
            var all = new List<CityPiece> { Box(paint, 0f, bar, y0, y1, deep), Box(paint, x1 - bar, x1, y0, y1, deep), Box(paint, bar, x1 - bar, y0, y0 + bar, deep), Box(paint, bar, x1 - bar, y1 - bar, y1, deep) };
            if (broken) return all;
            all.Add(Box(paint, bar, x1 - bar, mid - 0.013f, mid + 0.013f, 0.028f));
            all.Add(Box(CityMat.Glass, bar, x1 - bar, y0 + bar, y1 - bar, 0.006f));
            return all;
        }

        public static List<CityPiece> Door(float w, float h, CityMat paint)
        {
            if (CityKit.Find(CityPart.Leaf) != null) return Kit(CityPart.Leaf, paint, w, h, 0.15f);
            float y1 = h - 0.01f, x1 = w - 0.003f;
            var all = new List<CityPiece> { Box(paint, 0.003f, x1, 0.012f, y1, 0.036f) };
            foreach (float z in new[] { -0.021f, 0.021f })
            {
                // Cadre en relief : deux montants, trois traverses ; un panneau bombé dans chaque creux.
                all.Add(Box(paint, 0.003f, 0.1f, 0.012f, y1, 0.012f, z));
                all.Add(Box(paint, x1 - 0.1f, x1, 0.012f, y1, 0.012f, z));
                foreach (var (a, b) in new[] { (0.012f, 0.2f), (0.94f, 1.08f), (y1 - 0.12f, y1) }) all.Add(Box(paint, 0.1f, x1 - 0.1f, a, b, 0.012f, z));
                foreach (var (a, b) in new[] { (0.24f, 0.9f), (1.12f, y1 - 0.16f) }) all.Add(Box(paint, 0.14f, x1 - 0.14f, a, b, 0.008f, z));
                float side = Mathf.Sign(z);
                all.Add(Box(CityMat.Zinc, x1 - 0.075f, x1 - 0.025f, 0.93f, 1.13f, 0.006f, side * 0.03f));
                all.Add(Box(CityMat.Zinc, x1 - 0.06f, x1 - 0.04f, 1.03f, 1.05f, 0.03f, side * 0.045f));
                all.Add(Box(CityMat.Zinc, x1 - 0.16f, x1 - 0.04f, 1.028f, 1.052f, 0.014f, side * 0.06f));
            }
            foreach (float y in new[] { 0.25f, h * 0.5f, h - 0.3f }) all.Add(Box(CityMat.Dark, -0.008f, 0.012f, y, y + 0.1f, 0.03f));
            return all;
        }

        /// <summary>Ce qui reste d'une porte : des planches déchirées près du gond, rien en travers du passage.</summary>
        public static List<CityPiece> BrokenDoor(float w, float h, CityMat paint)
        {
            var all = new List<CityPiece>();
            float[] low = { 0.62f, 0.4f, 0.17f }, high = { 0.45f, 0.2f, 0.08f };
            float board = 0.075f;
            for (int i = 0; i < low.Length; i++)
            {
                float x = 0.003f + i * board;
                all.Add(Box(i == 1 ? CityMat.Wood : paint, x, x + board - 0.004f, 0.012f, low[i], 0.036f, 0f, new Vector3(0f, 0f, -i * 1.5f)));
                all.Add(Box(i == 1 ? CityMat.Wood : paint, x, x + board - 0.004f, h - high[i], h - 0.01f, 0.036f));
            }
            foreach (float y in new[] { 0.25f, h - 0.3f }) all.Add(Box(CityMat.Dark, -0.008f, 0.012f, y, y + 0.1f, 0.03f));
            return all;
        }

        public static List<CityPiece> Gate(float w, float h, CityMat metal)
        {
            float half = w * 0.5f + 0.02f, top = h + 0.16f;
            var all = new List<CityPiece> { Box(metal, -half, half, 0.05f, top, 0.05f) };
            foreach (float y in new[] { 0.06f, h * 0.5f, top - 0.12f }) all.Add(Box(CityMat.Zinc, -half, half, y, y + 0.1f, 0.03f, 0.04f));
            for (float x = -half + 0.2f; x < half - 0.1f; x += 0.3f) all.Add(Box(metal, x - 0.03f, x + 0.03f, 0.05f, top, 0.02f, 0.03f));
            foreach (float z in new[] { -0.05f, 0.07f }) all.Add(Box(CityMat.Dark, half - 0.2f, half - 0.16f, 0.95f, 1.25f, 0.04f, z));
            return all;
        }

        /// <summary>Ajoute au maillage les dents de verre restées dans le cadre ; rend leur matière.</summary>
        public static CityMat Shards(Mesh mesh, float w, float h)
        {
            const float bar = 0.055f;
            float x0 = bar, x1 = w - bar, y0 = 0.045f + bar, y1 = h - 0.055f - bar;
            var rng = new CityRandom(77);
            var v = new List<Vector3>(mesh.vertices);
            var n = new List<Vector3>(mesh.normals);
            var t = new List<Vector4>(mesh.tangents);
            var uv = new List<Vector2>(mesh.uv);
            var tris = new List<int>();
            void Tooth(Vector2 a, Vector2 b, Vector2 tip)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    int first = v.Count;
                    foreach (var p in side < 0 ? new[] { a, tip, b } : new[] { a, b, tip })
                    {
                        v.Add(new Vector3(p.x, p.y, side * 0.002f));
                        n.Add(Vector3.forward * side);
                        t.Add(new Vector4(1f, 0f, 0f, 1f));
                        uv.Add(p);
                    }
                    var up = Vector3.Cross(v[first + 1] - v[first], v[first + 2] - v[first]);
                    bool keep = up.z * side > 0f;
                    tris.AddRange(new[] { first, first + (keep ? 1 : 2), first + (keep ? 2 : 1) });
                }
            }
            void Edge(Vector2 from, Vector2 to, Vector2 inward, float most)
            {
                float length = (to - from).magnitude;
                var way = (to - from) / length;
                for (float s = 0f; s < length - 0.02f;)
                {
                    float wide = Mathf.Min(length - s, rng.Range(0.07f, 0.17f));
                    if (rng.Chance(0.75f)) Tooth(from + way * s, from + way * (s + wide), from + way * (s + wide * rng.Range(0.2f, 0.8f)) + inward * rng.Range(0.04f, most));
                    s += wide;
                }
            }
            Edge(new Vector2(x0, y0), new Vector2(x1, y0), Vector2.up, 0.16f);
            Edge(new Vector2(x0, y1), new Vector2(x1, y1), Vector2.down, 0.2f);
            Edge(new Vector2(x0, y0), new Vector2(x0, y1), Vector2.right, 0.13f);
            Edge(new Vector2(x1, y0), new Vector2(x1, y1), Vector2.left, 0.13f);
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetTangents(t);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount++;
            mesh.SetTriangles(tris, mesh.subMeshCount - 1);
            return CityMat.Glass;
        }
    }
}
