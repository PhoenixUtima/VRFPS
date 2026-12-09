using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Enveloppe d'une arme (E12) : quelques pavés qui épousent sa forme, au lieu d'un seul pavé englobant. L'arme est
    /// découpée en tranches le long de son axe (z) ; chaque tranche reçoit le pavé des points qu'elle contient ; les
    /// tranches voisines presque identiques sont fusionnées ; trop de pavés : tranches deux fois plus longues.
    /// </summary>
    public static class WeaponHull
    {
        /// <summary>Longueur d'une tranche (m).</summary>
        public const float SliceLength = 0.04f;
        /// <summary>Écart (m) en dessous duquel deux tranches voisines sont fusionnées.</summary>
        public const float MergeTolerance = 0.005f;
        /// <summary>Pas d'échantillonnage des arêtes (m) : un long cylindre n'a de sommets qu'à ses bouts.</summary>
        public const float EdgeStep = 0.01f;
        /// <summary>Au plus ce nombre de pavés par arme.</summary>
        public const int MaxParts = 16;

        /// <summary>Pavés (repère des points) couvrant tous les points ; vide sans point.</summary>
        public static List<Bounds> Fit(IReadOnlyList<Vector3> points, float slice = SliceLength, float merge = MergeTolerance)
        {
            var parts = new List<Bounds>();
            if (points == null || points.Count == 0) return parts;
            for (int attempt = 0; attempt < 10; attempt++, slice *= 2f)
            {
                FitOnce(points, slice, merge, parts);
                if (parts.Count <= MaxParts) break;
            }
            return parts;
        }

        static void FitOnce(IReadOnlyList<Vector3> points, float slice, float merge, List<Bounds> parts)
        {
            parts.Clear();
            float z0 = float.PositiveInfinity, z1 = float.NegativeInfinity;
            foreach (var p in points) { z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            int n = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / slice - 1e-4f));
            var mins = new Vector2[n];
            var maxs = new Vector2[n];
            var used = new bool[n];
            foreach (var p in points)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt((p.z - z0) / slice), 0, n - 1);
                var xy = new Vector2(p.x, p.y);
                if (!used[i]) { mins[i] = maxs[i] = xy; used[i] = true; }
                else { mins[i] = Vector2.Min(mins[i], xy); maxs[i] = Vector2.Max(maxs[i], xy); }
            }
            int start = -1;
            Vector2 lo = default, hi = default;
            for (int i = 0; i <= n; i++)
            {
                bool same = start >= 0 && i < n && used[i] && Close(lo, hi, mins[i], maxs[i], merge);
                if (same)
                {
                    lo = Vector2.Min(lo, mins[i]);
                    hi = Vector2.Max(hi, maxs[i]);
                    continue;
                }
                if (start >= 0)
                {
                    float za = z0 + start * slice, zb = Mathf.Min(z1, z0 + i * slice);
                    var b = new Bounds();
                    b.SetMinMax(new Vector3(lo.x, lo.y, za), new Vector3(hi.x, hi.y, zb));
                    parts.Add(b);
                    start = -1;
                }
                if (i < n && used[i])
                {
                    start = i;
                    lo = mins[i];
                    hi = maxs[i];
                }
            }
        }

        static bool Close(Vector2 lo, Vector2 hi, Vector2 lo2, Vector2 hi2, float tol) =>
            Mathf.Abs(lo.x - lo2.x) <= tol && Mathf.Abs(lo.y - lo2.y) <= tol &&
            Mathf.Abs(hi.x - hi2.x) <= tol && Mathf.Abs(hi.y - hi2.y) <= tol;

        /// <summary>Ajoute les sommets et des points le long des arêtes des triangles, passés en repère de l'arme.</summary>
        public static void SampleTriangles(Vector3[] vertices, int[] triangles, Matrix4x4 toRoot, List<Vector3> into, float step = EdgeStep)
        {
            foreach (var v in vertices) into.Add(toRoot.MultiplyPoint3x4(v));
            for (int t = 0; t + 2 < triangles.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    var a = toRoot.MultiplyPoint3x4(vertices[triangles[t + e]]);
                    var b = toRoot.MultiplyPoint3x4(vertices[triangles[t + (e + 1) % 3]]);
                    int k = Mathf.FloorToInt(Vector3.Distance(a, b) / step);
                    for (int s = 1; s < k; s++) into.Add(Vector3.Lerp(a, b, s / (float)k));
                }
        }
    }
}
