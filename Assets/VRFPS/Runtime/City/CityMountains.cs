using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>
    /// Montagnes tout autour, bleuies par la brume : forêts et prés en bas, éboulis et roche, neige en haut. Dedans : des hameaux, une route en lacets,
    /// une ligne électrique dont un pylône est tombé, une forteresse en ruine. Tout est fondu en quelques objets, sans collision ni ombre.
    /// </summary>
    public sealed class CityMountains
    {
        const int Around = 300, Deep = 22;
        public const float Near = 430f, Reach = 1050f, SnowFrom = 150f;
        readonly float[] _h = new float[Around * (Deep + 1)];
        readonly CityPlan _plan;
        readonly int _seed;
        /// <summary>Place des hameaux, de la route en lacets et de la ligne électrique : la forêt les laisse voir.</summary>
        readonly Vector2[] _hamlets = new Vector2[4];
        readonly List<Vector2> _road = new List<Vector2>();
        readonly Vector2 _along, _off;
        readonly float _turn;

        CityMountains(CityPlan plan)
        {
            _plan = plan;
            _seed = (plan.Seed & 0xffff) + 31;
            for (int j = 0; j <= Deep; j++)
                for (int i = 0; i < Around; i++)
                {
                    float a = i * 2f * Mathf.PI / Around, t = j / (float)Deep, r = Mathf.Lerp(Near, Reach, t);
                    float ridge = 1f - Mathf.Abs(Noise(a, r, 210f, 0) * 2f - 1f), tall = 0.35f + 0.9f * Noise(a, 0f, 420f, 1);
                    float h = 265f * tall * Mathf.Pow(t, 1.2f) * (0.4f + 0.6f * ridge) + (Noise(a, r, 75f, 2) - 0.5f) * 46f * Mathf.Clamp01(t * 3f) + (Noise(a, r, 30f, 5) - 0.5f) * 20f * Mathf.Clamp01(t * 2f);
                    _h[j * Around + i] = h - 9f;
                }
            var rng = new CityRandom(plan.Seed ^ 0x53a7);
            _turn = rng.Range(0f, 6.28f);
            for (int k = 0; k < _hamlets.Length; k++)
                for (int tries = 0; tries < 60; tries++)
                {
                    var p = _hamlets[k] = Polar(_turn + k * 1.57f + rng.Range(-0.5f, 0.5f), rng.Range(385f, 480f));
                    bool free = true;
                    foreach (var s in plan.Streets) free &= s.Distance(p) > 48f;
                    foreach (var f in plan.Beyond.Parcels) free &= f.Ground.Distance(p) > 50f;
                    if (free) break;
                }
            for (int k = 0; k <= 150; k++)
            {
                float t = k / 150f, zig = Mathf.PingPong(t * 7f, 1f);
                _road.Add(Polar(_turn + 0.8f + (Mathf.SmoothStep(0f, 1f, zig) - 0.5f) * 0.3f, Mathf.Lerp(420f, 760f, t)));
            }
            _along = Polar(_turn + 2.2f, 1f);
            _off = new Vector2(-_along.y, _along.x) * 345f;
        }

        /// <summary>Sur un cercle : aucun raccord visible après un tour.</summary>
        float Noise(float a, float r, float size, int s) => CityTerrain.Noise(Mathf.Cos(a) * 640f + r * 0.35f, Mathf.Sin(a) * 640f + r * 0.2f, size, _seed + s);

        /// <summary>Hauteur du sol au loin : campagne, puis montagne.</summary>
        float Land(Vector2 p)
        {
            float r = p.magnitude, low = _plan.Beyond.Height(p);
            if (r <= Near) return low;
            float a = Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (2f * Mathf.PI), 1f) * Around, t = Mathf.Clamp((r - Near) / (Reach - Near), 0f, 0.9999f) * Deep;
            int i = (int)a % Around, k = (i + 1) % Around, j = (int)t;
            float h = Mathf.Lerp(Mathf.Lerp(_h[j * Around + i], _h[j * Around + k], a - (int)a), Mathf.Lerp(_h[(j + 1) * Around + i], _h[(j + 1) * Around + k], a - (int)a), t - j);
            return Mathf.Max(low, h);
        }

        Vector3 On(Vector2 p, float up = 0f) => new Vector3(p.x, Land(p) + up, p.y);
        static Vector2 Polar(float a, float r) => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;

        /// <summary>Deux feux lointains, d'où monte de la fumée (repère de la ville).</summary>
        public static Vector3[] Fires(CityPlan plan)
        {
            var land = new CityMountains(plan);
            var rng = new CityRandom(plan.Seed ^ 0x4f3b);
            float a = rng.Range(0f, 6.28f);
            return new[] { land.On(Polar(a, 430f)), land.On(Polar(a + rng.Range(2f, 4f), 480f)) };
        }

        public static IEnumerable<GameObject> Build(CityPlan plan, Transform parent, Material[] materials, List<Object> owned)
        {
            var land = new CityMountains(plan);
            yield return land.Slopes(parent, materials, owned);
            yield return land.Forest(parent, materials, owned);
            yield return land.Signs(parent, materials, owned);
        }

        GameObject Slopes(Transform parent, Material[] materials, List<Object> owned)
        {
            var v = new List<Vector3>(_h.Length);
            for (int j = 0; j <= Deep; j++)
                for (int i = 0; i < Around; i++)
                {
                    var p = Polar(i * 2f * Mathf.PI / Around, Mathf.Lerp(Near, Reach, j / (float)Deep));
                    v.Add(new Vector3(p.x, _h[j * Around + i], p.y));
                }
            var tris = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() }; // herbe, roche, éboulis, neige
            // Coupés le long de chaque limite : une matière par triangle ferait des dents de scie.
            float[] limits = { 64f, 88f, SnowFrom };
            int[] covers = { 0, 2, 1, 3 };
            var level = new List<float>(v.Count);
            foreach (var p in v) level.Add(p.y + (CityTerrain.Noise(p.x, p.z, 60f, _seed + 7) - 0.5f) * 56f);
            var cuts = new Dictionary<(int, int, int), int>();
            int Cut(int a, int b, int which)
            {
                if (a > b) (a, b) = (b, a);
                if (cuts.TryGetValue((a, b, which), out int k)) return k;
                float t = (limits[which] - level[a]) / (level[b] - level[a]);
                v.Add(Vector3.Lerp(v[a], v[b], t));
                level.Add(limits[which]);
                return cuts[(a, b, which)] = v.Count - 1;
            }
            void Slice(int a, int b, int c, int which)
            {
                if (which == limits.Length) { tris[covers[which]].AddRange(new[] { a, b, c }); return; }
                float at = limits[which];
                bool ia = level[a] < at, ib = level[b] < at, ic = level[c] < at;
                if (ia && ib && ic) { tris[covers[which]].AddRange(new[] { a, b, c }); return; }
                if (!ia && !ib && !ic) { Slice(a, b, c, which + 1); return; }
                if (ib != ia && ib != ic) (a, b, c, ia) = (b, c, a, ib);
                else if (ic != ia && ic != ib) (a, b, c, ia) = (c, a, b, ic);
                int ab = Cut(a, b, which), ac = Cut(a, c, which);
                void Side(bool under, int x, int y, int z) { if (under) tris[covers[which]].AddRange(new[] { x, y, z }); else Slice(x, y, z, which + 1); }
                Side(ia, a, ab, ac);
                Side(!ia, ab, b, c);
                Side(!ia, ab, c, ac);
            }
            for (int j = 0; j < Deep; j++)
                for (int i = 0; i < Around; i++)
                {
                    int k = (i + 1) % Around, a = j * Around + i, b = j * Around + k, c = a + Around, d = b + Around;
                    foreach (var tri in new[] { new[] { a, b, d }, new[] { a, d, c } })
                    {
                        if (Vector3.Cross(v[tri[1]] - v[tri[0]], v[tri[2]] - v[tri[0]]).y < 0f) (tri[1], tri[2]) = (tri[2], tri[1]);
                        Slice(tri[0], tri[1], tri[2], 0);
                    }
                }
            return CityGround.Far("Montagnes", parent, v, owned, new[]
            {
                materials[0], materials[4], CityGround.Tint(materials[3], "Éboulis", new Color(1.1f, 1.1f, 1.15f), owned), CityGround.Tint(materials[4], "Neige", new Color(2.6f, 2.75f, 3f), owned),
            }, tris);
        }

        /// <summary>Des milliers de sapins réduits à un cône : de si loin, on ne voit que leur masse.</summary>
        GameObject Forest(Transform parent, Material[] materials, List<Object> owned)
        {
            var rng = new CityRandom(_plan.Seed ^ 0x2e71);
            var v = new List<Vector3>();
            var tris = new[] { new List<int>(), new List<int>() };
            int most = Application.isMobilePlatform ? 2600 : 5200, count = 0;
            for (int tries = 0; count < most && tries < most * 8; tries++)
            {
                var p = Polar(rng.Range(0f, 2f * Mathf.PI), rng.Range(330f, 860f));
                float wood = CityTerrain.Noise(p.x, p.y, 95f, _seed + 11);
                if (wood < 0.52f || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > 700f && p.magnitude < Near) continue;
                bool free = true;
                foreach (var s in _plan.Streets) free &= s.Distance(p) > 9f || p.magnitude > 520f;
                foreach (var f in _plan.Beyond.Parcels) free &= f.Ground.Distance(p) > 5f;
                foreach (var b in _plan.Beyond.Buildings) free &= b.Ground.Distance(p) > 8f;
                foreach (var h in _hamlets) free &= (h - p).sqrMagnitude > 55f * 55f && !(Mathf.Abs(Vector2.Dot(p, new Vector2(-h.y, h.x).normalized)) < 40f && p.sqrMagnitude < h.sqrMagnitude); // rien devant
                free &= Mathf.Abs(Vector2.Dot(p - _off, _off.normalized)) > 11f;
                for (int k = 0; k < _road.Count && free; k += 2) free = (_road[k] - p).sqrMagnitude > 150f;
                if (!free) continue;
                var at = On(p, -1.2f);
                if (at.y > 100f + (wood - 0.5f) * 60f) continue;
                float tall = rng.Range(9f, 17f), wide = tall * rng.Range(0.2f, 0.28f), turn = rng.Range(0f, 6.28f);
                int first = v.Count;
                for (int k = 0; k < 5; k++) v.Add(at + new Vector3(Mathf.Cos(turn + k * 1.2566f) * wide, 0f, Mathf.Sin(turn + k * 1.2566f) * wide));
                v.Add(at + Vector3.up * tall);
                var into = tris[rng.Int(0, 1)];
                for (int k = 0; k < 5; k++) into.AddRange(new[] { first + k, first + 5, first + (k + 1) % 5 });
                count++;
            }
            return CityGround.Far("Forêts", parent, v, owned, new[]
            {
                CityGround.Tint(materials[0], "Sapins", new Color(0.3f, 0.42f, 0.3f), owned), CityGround.Tint(materials[0], "Sapins clairs", new Color(0.46f, 0.56f, 0.32f), owned),
            }, tris);
        }

        GameObject Signs(Transform parent, Material[] materials, List<Object> owned)
        {
            var rng = new CityRandom(_plan.Seed ^ 0x71c5);
            var v = new List<Vector3>();
            List<int> wall = new List<int>(), roof = new List<int>(), metal = new List<int>(), road = new List<int>(), ruin = new List<int>();
            void Quad(List<int> into, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int f = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                into.AddRange(new[] { f, f + 1, f + 2, f, f + 2, f + 3 });
            }
            void Box(List<int> into, Vector3 at, Vector3 half, Quaternion turn, List<int> top = null, float rise = 0f)
            {
                Vector3 P(float x, float y, float z) => at + turn * new Vector3(x * half.x, y, z * half.z);
                float h = half.y;
                Quad(into, P(-1, -4f, -1), P(-1, h, -1), P(1, h, -1), P(1, -4f, -1));
                Quad(into, P(1, -4f, 1), P(1, h, 1), P(-1, h, 1), P(-1, -4f, 1));
                Quad(into, P(-1, -4f, 1), P(-1, h, 1), P(-1, h, -1), P(-1, -4f, -1));
                Quad(into, P(1, -4f, -1), P(1, h, -1), P(1, h, 1), P(1, -4f, 1));
                if (top == null) { Quad(into, P(-1, h, -1), P(-1, h, 1), P(1, h, 1), P(1, h, -1)); return; }
                Quad(top, P(-1.08f, h - 0.3f, -1.15f), P(-1.08f, h + rise, 0f), P(1.08f, h + rise, 0f), P(1.08f, h - 0.3f, -1.15f));
                Quad(top, P(1.08f, h - 0.3f, 1.15f), P(1.08f, h + rise, 0f), P(-1.08f, h + rise, 0f), P(-1.08f, h - 0.3f, 1.15f));
                Quad(into, P(-1, h, 1), P(-1, h + rise, 0f), P(-1, h, -1), P(-1, h, 0f));
                Quad(into, P(1, h, -1), P(1, h + rise, 0f), P(1, h, 1), P(1, h, 0f));
            }
            void Beam(Vector3 a, Vector3 b, float wide)
            {
                var way = (b - a).normalized;
                var x = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized * wide;
                var y = Vector3.Cross(way, x);
                Vector3[] k = { x, -x * 0.5f + y * 0.87f, -x * 0.5f - y * 0.87f };
                for (int i = 0; i < 3; i++) { var p = k[i]; var q = k[(i + 1) % 3]; Quad(metal, a + p, b + p, b + q, a + q); Quad(metal, a + q, b + q, b + p, a + p); }
            }

            // Hameaux, un clocher dans le premier.
            float turnAll = _turn;
            for (int h = 0; h < _hamlets.Length; h++)
            {
                var center = _hamlets[h];
                float yaw = rng.Range(0f, 180f);
                for (int k = rng.Int(6, 9); k > 0; k--)
                {
                    var p = center + new Vector2(rng.Range(-42f, 42f), rng.Range(-42f, 42f));
                    Box(wall, On(p), new Vector3(rng.Range(4.5f, 7f), rng.Range(3f, 5.5f), rng.Range(3.2f, 4.2f)), Quaternion.Euler(0f, yaw + rng.Int(0, 1) * 90f + rng.Range(-8f, 8f), 0f), roof, rng.Range(2.4f, 3.4f));
                }
                if (h > 1) continue;
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Box(wall, On(center), new Vector3(8f, 7f, 4.5f), turn, roof, 4.5f);
                Box(wall, On(center) + turn * Vector3.right * 10f, new Vector3(2.4f, 17f, 2.4f), turn, roof, 8f);
            }

            // Route en lacets sur la pente.
            var line = _road;
            for (int k = 0; k + 1 < line.Count; k++)
            {
                Vector2 way = (line[k + 1] - line[k]).normalized, side = new Vector2(-way.y, way.x) * 3.6f;
                Vector2 way2 = k + 2 < line.Count ? (line[k + 2] - line[k + 1]).normalized : way, side2 = new Vector2(-way2.y, way2.x) * 3.6f;
                Vector3 a = On(line[k] - side, 1.1f), b = On(line[k] + side, 1.1f), c = On(line[k + 1] + side2, 1.1f), d = On(line[k + 1] - side2, 1.1f);
                if (Vector3.Cross(b - a, c - a).y > 0f) Quad(road, a, b, c, d); else Quad(road, d, c, b, a);
            }

            // Ligne électrique : tout droit, au pied des montagnes ; un pylône est tombé et ses fils avec.
            Vector2 along = _along, off = _off;
            const int towers = 13;
            int down = rng.Int(4, 8);
            var hooks = new Vector3[towers][];
            for (int k = 0; k < towers; k++)
            {
                var foot = On(off + along * ((k - towers / 2) * 85f));
                var turn = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
                if (k == down) turn = Quaternion.AngleAxis(74f, turn * Vector3.forward) * turn;
                Vector3 P(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
                for (int q = 0; q < 4; q++)
                {
                    float sx = q % 2 == 0 ? -1f : 1f, sz = q < 2 ? -1f : 1f;
                    Beam(P(sx * 3f, -1f, sz * 3f), P(sx * 0.6f, 20f, sz * 0.6f), 0.16f);
                    Beam(P(sx * 0.6f, 20f, sz * 0.6f), P(0f, 31f, 0f), 0.14f);
                }
                for (int q = 0; q < 3; q++)
                {
                    float y0 = 2f + q * 6f, y1 = y0 + 6f, w0 = 3f - y0 * 0.12f, w1 = 3f - y1 * 0.12f;
                    foreach (float z in new[] { -1f, 1f }) { Beam(P(-w0, y0, z * w0), P(w1, y1, z * w1), 0.09f); Beam(P(w0, y0, z * w0), P(-w1, y1, z * w1), 0.09f); }
                }
                foreach (var (y, w) in new[] { (20f, 7f), (25f, 5.2f) }) { Beam(P(-w, y, 0f), P(w, y, 0f), 0.16f); Beam(P(-w, y, 0f), P(0f, y + 2.4f, 0f), 0.1f); Beam(P(w, y, 0f), P(0f, y + 2.4f, 0f), 0.1f); }
                hooks[k] = new[] { P(-7f, 19f, 0f), P(7f, 19f, 0f), P(-5.2f, 24f, 0f), P(5.2f, 24f, 0f) };
            }
            for (int k = 0; k + 1 < towers; k++)
                if (k != down && k + 1 != down)
                    for (int w = 0; w < 4; w++)
                    {
                        var from = hooks[k][w];
                        for (int q = 1; q <= 6; q++)
                        {
                            float t = q / 6f;
                            var to = Vector3.Lerp(hooks[k][w], hooks[k + 1][w], t) + Vector3.down * (16f * t * (1f - t));
                            Beam(from, to, 0.05f);
                            from = to;
                        }
                    }

            // Forteresse en ruine sur une hauteur.
            Vector2 best = default;
            float top = float.NegativeInfinity;
            for (int k = 0; k < 60; k++)
            {
                var p = Polar(turnAll + 3.6f + k * 0.02f, 560f + k % 6 * 22f);
                if (Land(p) > top && Land(p) < 95f) (best, top) = (p, Land(p));
            }
            var keep = Quaternion.Euler(0f, turnAll * 57f, 0f);
            for (int k = 0; k < 4; k++)
            {
                var corner = keep * new Vector3(k % 2 == 0 ? -17f : 17f, 0f, k < 2 ? -13f : 13f);
                Box(ruin, On(best + new Vector2(corner.x, corner.z)), new Vector3(3.6f, rng.Range(8f, 19f), 3.6f), keep);
                var middle = keep * new Vector3(k == 0 ? -17f : k == 1 ? 17f : 0f, 0f, k == 2 ? -13f : k == 3 ? 13f : 0f);
                Box(ruin, On(best + new Vector2(middle.x, middle.z)), k < 2 ? new Vector3(1.4f, rng.Range(4f, 10f), 10f) : new Vector3(14f, rng.Range(4f, 10f), 1.4f), keep);
            }
            Box(ruin, On(best), new Vector3(6f, 24f, 6f), keep);

            return CityGround.Far("Signes au loin", parent, v, owned, new[]
            {
                CityGround.Tint(materials[2], "Murs lointains", new Color(1.5f, 1.4f, 1.2f), owned), CityGround.Tint(materials[2], "Toits lointains", new Color(1f, 0.42f, 0.3f), owned),
                CityGround.Tint(materials[2], "Pylônes", new Color(0.4f, 0.42f, 0.45f), owned), CityGround.Tint(materials[3], "Lacets", new Color(1.4f, 1.35f, 1.3f), owned), materials[4],
            }, wall, roof, metal, road, ruin);
        }
    }
}
