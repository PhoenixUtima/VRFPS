using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Barrages tout le long du contour : blocs de béton et barbelés, hauts murs, gabions, sacs de sable, grillage ; un vrai barrage routier en
    /// travers de chaque rue. Ils disent où la carte s'arrête ; un mur invisible, au même endroit, le fait respecter.
    /// </summary>
    public static class CityBarrier
    {
        public enum Kind : byte { Blocks, Walls, Gabions, Bags, Fence, Road }
        /// <summary>Morceaux de contour faits d'une seule sorte.</summary>
        const int ShortRun = 1, LongRun = 3;

        /// <summary>Sorte de barrage de chaque côté du contour.</summary>
        public static Kind[] Kinds(CityPlan plan)
        {
            var rng = new CityRandom(plan.Seed ^ 0x7a35);
            var kinds = new Kind[CityEdge.Count];
            var last = Kind.Road;
            for (int i = 0; i < kinds.Length;)
            {
                Kind k;
                do
                {
                    float r = rng.Range(0f, 1f);
                    k = r < 0.34f ? Kind.Blocks : r < 0.54f ? Kind.Walls : r < 0.72f ? Kind.Gabions : r < 0.82f ? Kind.Bags : Kind.Fence;
                } while (k == last);
                last = k;
                for (int n = rng.Int(ShortRun, LongRun); n > 0 && i < kinds.Length; n--) kinds[i++] = k;
            }
            for (int i = 0; i < kinds.Length; i++) if (Crossed(plan, i)) kinds[i] = Kind.Road;
            return kinds;
        }

        /// <summary>Une rue passe par ce côté du contour.</summary>
        static bool Crossed(CityPlan plan, int i)
        {
            Vector2 a = plan.Edge.At(i), b = plan.Edge.At(i + 1);
            if (plan.StreetEnds(a) || plan.StreetEnds(b)) return false;
            foreach (var s in plan.Streets)
            {
                float p = (s.AlongX ? a.y : a.x) - s.At, q = (s.AlongX ? b.y : b.x) - s.At, wide = CityStreet.HalfRoad;
                if (Mathf.Min(p, q) < wide && Mathf.Max(p, q) > -wide) return true;
            }
            return false;
        }

        /// <summary>Tous les barrages, dans le repère de la ville.</summary>
        public static List<CityPiece> Of(CityPlan plan)
        {
            var all = new List<CityPiece>();
            var rng = new CityRandom(plan.Seed ^ 0x22b9);
            var kinds = Kinds(plan);
            for (int i = 0; i < kinds.Length; i++)
            {
                Vector2 a = plan.Edge.At(i), b = plan.Edge.At(i + 1);
                float length = Vector2.Distance(a, b), step = kinds[i] == Kind.Gabions ? 1.15f : kinds[i] == Kind.Fence ? 2.6f : kinds[i] == Kind.Bags ? 2.4f : 2.1f;
                int n = Mathf.Max(1, Mathf.RoundToInt(length / step));
                float wide = length / n;
                for (int k = 0; k < n; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)n), q = Vector2.Lerp(a, b, (k + 1f) / n);
                    Put(all, kinds[i], k, wide, plan, p, q, rng);
                }
            }
            return all;
        }

        static void Put(List<CityPiece> all, Kind kind, int number, float wide, CityPlan plan, Vector2 a, Vector2 b, CityRandom rng)
        {
            float ya = plan.Terrain.Height(a), yb = plan.Terrain.Height(b), low = Mathf.Min(ya, yb), high = Mathf.Max(ya, yb);
            var m = (a + b) * 0.5f;
            // Repère du morceau : x le long du contour, z vers la ville ; à plat, enterré de ce que la pente demande.
            float yaw = Mathf.Atan2(-(b.y - a.y), b.x - a.x) * Mathf.Rad2Deg, sink = high - low + 0.25f;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            void Box(CityMat mat, float x, float y0, float z, float w, float h, float d, float tilt = 0f, float skew = 0f, float lean = 0f, bool solid = true, CityShape shape = CityShape.Box, bool fine = false)
            {
                float bury = y0 <= 0f ? sink : 0f;
                var at = new Vector3(m.x, high, m.y) + turn * new Vector3(x, y0 + (h - bury) * 0.5f, z);
                all.Add(new CityPiece(mat, at, new Vector3(w, h + bury, d), new Vector3(lean, yaw + skew, tilt), solid: solid, shape: shape, fine: fine));
            }
            void Wire(float y, float z)
            {
                // Rouleau de barbelés : des brins croisés d'un piquet à l'autre.
                for (int k = 0; k < 3; k++)
                {
                    Box(CityMat.Zinc, 0f, y + k * 0.16f, z, wide, 0.012f, 0.012f, solid: false, fine: true);
                    Box(CityMat.Zinc, 0f, y + 0.16f, z + (k - 1) * 0.1f, wide * 1.02f, 0.012f, 0.012f, tilt: (k - 1) * 9f, solid: false, fine: true);
                }
            }
            float jog = rng.Range(-0.05f, 0.05f), twist = rng.Range(-1.5f, 1.5f);
            switch (kind)
            {
                case Kind.Blocks:
                    Box(CityMat.Concrete, 0f, 0f, jog, wide - 0.06f, 0.32f, 0.72f, skew: twist);
                    Box(CityMat.Concrete, 0f, 0.3f, jog, wide - 0.08f, 0.8f, 0.56f, skew: twist, shape: CityShape.Foot);
                    Box(CityMat.Dark, -wide * 0.5f, 0.9f, jog, 0.05f, 0.95f, 0.05f, solid: false);
                    Wire(1.3f, jog);
                    break;
                case Kind.Walls:
                    Box(CityMat.Concrete, 0f, 0f, jog, wide - 0.04f, 0.35f, 1.15f, shape: CityShape.Bevel);
                    Box(CityMat.Concrete, 0f, 0.3f, jog, wide - 0.05f, 2.85f, 0.26f, skew: twist * 0.4f, shape: CityShape.Bevel);
                    if (number % 3 == 1) Box(rng.Pick(CityMat.PaintRed, CityMat.PaintWhite), 0f, 1.35f, jog + 0.135f, 0.9f, 0.3f, 0.01f, solid: false, fine: true);
                    break;
                case Kind.Gabions:
                    Box(CityMat.Sandbag, 0f, 0f, jog, wide - 0.05f, 1.35f, 1.1f, skew: twist, shape: CityShape.Bevel);
                    if (rng.Chance(0.55f)) Box(CityMat.Sandbag, 0f, 1.34f, jog, wide - 0.12f, 0.85f, 0.95f, skew: -twist, shape: CityShape.Bevel);
                    foreach (float y in new[] { 0.45f, 0.9f }) Box(CityMat.Zinc, 0f, y, jog, wide - 0.02f, 0.02f, 1.13f, skew: twist, solid: false, fine: true);
                    break;
                case Kind.Bags:
                    for (int k = 0; k < 5; k++)
                        Box(CityMat.Sandbag, k % 2 * 0.14f - 0.07f, k * 0.27f, jog, wide + 0.08f - k * 0.03f, 0.27f, 0.95f - k * 0.12f, shape: CityShape.Pillow);
                    Box(CityMat.Dark, -wide * 0.5f, 1.2f, 0f, 0.05f, 0.75f, 0.05f, solid: false);
                    Wire(1.5f, 0f);
                    break;
                case Kind.Fence:
                    Box(CityMat.Concrete, -wide * 0.5f, 0f, 0f, 0.4f, 0.25f, 0.4f);
                    Box(CityMat.Zinc, -wide * 0.5f, 0.2f, 0f, 0.07f, 2.3f, 0.07f);
                    foreach (float y in new[] { 0.3f, 1.35f, 2.4f }) Box(CityMat.Zinc, 0f, y, 0f, wide, 0.045f, 0.045f, solid: false);
                    for (int k = 1; k < 12; k++) Box(CityMat.Zinc, wide * (k / 12f - 0.5f), 0.3f, 0f, 0.014f, 2.1f, 0.014f, solid: false, fine: true);
                    for (int k = 1; k < 6; k++) Box(CityMat.Zinc, 0f, 0.3f + k * 0.35f, 0f, wide, 0.012f, 0.012f, solid: false, fine: true);
                    Box(CityMat.Concrete, 0f, 0f, -0.55f, wide * 0.8f, 0.75f, 0.5f, skew: twist, shape: CityShape.Foot);
                    break;
                default:
                    // Deux rangées de blocs en quinconce, barrière rouge et blanche, croix de fer devant.
                    Box(CityMat.Concrete, 0f, 0f, 0f, wide - 0.1f, 1.05f, 0.62f, skew: twist, shape: CityShape.Foot);
                    Box(CityMat.Concrete, wide * 0.3f, 0f, -1.1f, wide * 0.8f, 0.95f, 0.6f, skew: twist * 3f, shape: CityShape.Foot);
                    for (int k = 0; k < 4; k++) Box(k % 2 == 0 ? CityMat.PaintRed : CityMat.PaintWhite, wide * (k / 4f - 0.375f), 1.18f, 0.12f, wide * 0.25f, 0.16f, 0.05f, solid: false);
                    Box(CityMat.Dark, -wide * 0.5f, 0.9f, 0.12f, 0.06f, 0.5f, 0.06f, solid: false);
                    if (number % 2 == 0)
                    {
                        float x = rng.Range(-0.3f, 0.3f), z = 1.5f + rng.Range(0f, 0.4f), spin = rng.Range(0f, 90f);
                        foreach (var (tilt, lean) in new[] { (48f, 0f), (-48f, 0f), (0f, 48f) })
                            Box(CityMat.MetalRust, x, 0.05f, z, 0.13f, 1.35f, 0.13f, tilt: tilt, skew: spin, lean: lean);
                    }
                    break;
            }
        }
    }
}
