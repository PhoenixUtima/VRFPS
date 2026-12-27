using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Affiche, panneau ou bombe sur une façade : son numéro (docs/preparation/textes/affiches.md), son milieu et son côté, dans le repère de la ville.</summary>
    public readonly struct Poster
    {
        public readonly byte Number;
        public readonly Vector3 At;
        /// <summary>Elle regarde par là ; penchée d'autant.</summary>
        public readonly float Yaw, Roll;
        /// <summary>Couche au-dessus du mur : 0 dessous, puis ce qui est collé dessus.</summary>
        public readonly byte Layer;
        /// <summary>Une petite lampe au-dessus d'elle.</summary>
        public readonly bool Lamp;
        public Poster(int number, Vector3 at, float yaw, float roll, int layer, bool lamp = false) { Lamp = lamp; Number = (byte)number; At = at; Yaw = yaw; Roll = roll; Layer = (byte)layer; }
        public Vector2 Size => CityPosters.SizeOf(Number);
    }

    /// <summary>
    /// Où vont les affiches : chacune près de ce dont elle parle (barrage, magasin, arrêt de bus, porte, ruine…), jamais deux fois la même dans un coin, les
    /// mêmes chez tous. Une bombe ne va que par-dessus l'affiche à laquelle elle répond. Tirage à part : rien d'autre ne change dans la ville.
    /// </summary>
    public sealed class CityPosters
    {
        public const int Count = 60;
        /// <summary>Taille de la grande image, en mètres : c'est elle qui donne celle de chaque affiche.</summary>
        const float Sheet = 5.9f;
        /// <summary>La même affiche n'est pas revue avant cette distance (m).</summary>
        public const float Apart = 45f;
        const float ByBarrier = 34f, ByStop = 16f, ByRuin = 28f, ByPower = 14f;

        /// <summary>Place de chaque affiche dans la grande image (0 à 1, depuis le bas).</summary>
        static readonly Rect[] Rects =
        {
            new Rect(0.00098f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.7666f, 0.44605f, 0.13135f, 0.09082f), new Rect(0.00098f, 0.29199f, 0.13135f, 0.09082f),
            new Rect(0.76318f, 0.13038f, 0.13135f, 0.06689f), new Rect(0.21973f, 0.21607f, 0.1792f, 0.07397f), new Rect(0.40088f, 0.21607f, 0.1792f, 0.07397f),
            new Rect(0.13428f, 0.29199f, 0.10742f, 0.09082f), new Rect(0.11035f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.24365f, 0.29199f, 0.10742f, 0.09082f),
            new Rect(0.21973f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.35303f, 0.29199f, 0.10742f, 0.09082f), new Rect(0.58203f, 0.21607f, 0.1792f, 0.07397f),
            new Rect(0.3291f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.43848f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.54785f, 0.84692f, 0.10742f, 0.1521f),
            new Rect(0.43848f, 0.40552f, 0.10742f, 0.13135f), new Rect(0.54785f, 0.40552f, 0.10742f, 0.13135f), new Rect(0.76318f, 0.21607f, 0.1792f, 0.07397f),
            new Rect(0.65723f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.4624f, 0.29199f, 0.13135f, 0.09082f), new Rect(0.5957f, 0.29199f, 0.10742f, 0.09082f),
            new Rect(0.7666f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.87598f, 0.84692f, 0.10742f, 0.1521f), new Rect(0.00098f, 0.69287f, 0.10742f, 0.1521f),
            new Rect(0.70508f, 0.29199f, 0.13135f, 0.09082f), new Rect(0.11035f, 0.69287f, 0.10742f, 0.1521f), new Rect(0.21973f, 0.69287f, 0.10742f, 0.1521f),
            new Rect(0.00098f, 0.1233f, 0.10742f, 0.07397f), new Rect(0.11035f, 0.1233f, 0.10742f, 0.07397f), new Rect(0.3291f, 0.69287f, 0.10742f, 0.1521f),
            new Rect(0.43848f, 0.69287f, 0.10742f, 0.1521f), new Rect(0.57007f, 0.07129f, 0.11938f, 0.05005f), new Rect(0.54785f, 0.69287f, 0.10742f, 0.1521f),
            new Rect(0.65723f, 0.69287f, 0.10742f, 0.1521f), new Rect(0.7666f, 0.69287f, 0.10742f, 0.1521f), new Rect(0.87598f, 0.69287f, 0.10742f, 0.1521f),
            new Rect(0.00098f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.21973f, 0.1233f, 0.1792f, 0.07397f), new Rect(0.26758f, 0.05933f, 0.15527f, 0.06201f),
            new Rect(0.11035f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.21973f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.3291f, 0.53882f, 0.10742f, 0.1521f),
            new Rect(0.00098f, 0.05445f, 0.13135f, 0.06689f), new Rect(0.83838f, 0.29199f, 0.10742f, 0.09082f), new Rect(0.00098f, 0.19922f, 0.10742f, 0.09082f),
            new Rect(0.43848f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.54785f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.65723f, 0.53882f, 0.10742f, 0.1521f),
            new Rect(0.7666f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.87598f, 0.53882f, 0.10742f, 0.1521f), new Rect(0.13428f, 0.05445f, 0.13135f, 0.06689f),
            new Rect(0.40088f, 0.1233f, 0.1792f, 0.07397f), new Rect(0.4248f, 0.05933f, 0.14331f, 0.06201f), new Rect(0.58203f, 0.1233f, 0.1792f, 0.07397f),
            new Rect(0.11035f, 0.19922f, 0.10742f, 0.09082f), new Rect(0.00098f, 0.38477f, 0.10742f, 0.1521f), new Rect(0.11035f, 0.38477f, 0.10742f, 0.1521f),
            new Rect(0.21973f, 0.38477f, 0.10742f, 0.1521f), new Rect(0.65723f, 0.40552f, 0.10742f, 0.13135f), new Rect(0.3291f, 0.38477f, 0.10742f, 0.1521f)
        };

        public static Rect RectOf(int number) => Rects[number - 1];
        public static Vector2 SizeOf(int number) => RectOf(number).size * Sheet;

        static readonly int[] Barrier = { 1, 2, 3, 4, 36, 49, 30, 31, 1 }, Shop = { 7, 8, 9, 10, 11, 40, 44, 55 }, Stop = { 19, 21, 37, 48 }, Entry = { 42, 14, 59, 51 },
            Ruin = { 45, 16 }, Power = { 25, 26 }, Works = { 27, 46, 47, 57, 35 }, Wall = { 13, 14, 15, 16, 17, 33, 41, 56, 13, 26, 60, 31, 27 }, Square = { 22, 23, 24, 34, 50, 57, 58 };

        /// <summary>Ce qu'on a bombé par-dessus celle-là ; 0 : rien.</summary>
        static int Answer(int number) => number switch { 1 => 5, 8 => 12, 13 => 18, 42 => 52, 36 => 6, 60 => 53, _ => 0 };

        readonly CityPlan _plan;
        readonly CityFurniture _rooms;
        readonly List<Poster> _out = new List<Poster>();
        CityRandom _rng;
        CityBuilding _b;
        readonly List<Rect>[] _busy = { new List<Rect>(), new List<Rect>(), new List<Rect>(), new List<Rect>() };

        CityPosters(CityPlan plan, CityFurniture rooms) { _plan = plan; _rooms = rooms; }

        public static List<Poster> Of(CityPlan plan, CityFurniture rooms)
        {
            var p = new CityPosters(plan, rooms);
            foreach (var b in plan.Buildings) p.Paste(b);
            return p._out;
        }

        void Paste(CityBuilding b)
        {
            _b = b;
            _rng = new CityRandom(CityDetail.SeedOf(b.Ground.Center) ^ 0x2b6d);
            Occupied();
            bool shop = CityFurniture.IsShop(b, _plan.Paved);
            for (int side = 0; side < 4; side++)
            {
                float half = Half(side);
                // Une petite rangée par pan de mur, plus fournie en ville ; une maison isolée n'en a presque pas.
                float chance = b.Kind == BuildingKind.House ? 0.22f : side == 0 ? 0.95f : 0.6f;
                int rows = b.Kind == BuildingKind.House || half < 5f ? 1 : 2;
                for (int r = 0; r < rows; r++)
                {
                    if (!_rng.Chance(chance)) continue;
                    int many = b.Kind == BuildingKind.House ? 1 : _rng.Int(1, 4);
                    for (int tries = 0; tries < 7; tries++)
                        if (Row(side, _rng.Range(-half + 0.6f, half - 0.6f), many, shop)) break;
                }
                foreach (var o in b.Openings)
                    if (o.Side == side && o.Storey == 0 && o.Kind == OpeningKind.Door && !o.Broken && _rng.Chance(0.45f))
                        Row(side, o.At + _rng.Pick(-1f, 1f) * (o.Width * 0.5f + 0.75f), 1, shop, true);
            }
        }

        float Half(int side) => side < 2 ? _b.Ground.Half.x : _b.Ground.Half.y;

        /// <summary>Ce qui est déjà accroché aux murs : on ne colle rien dessus.</summary>
        void Occupied()
        {
            foreach (var l in _busy) l.Clear();
            float hx = _b.Ground.Half.x, hz = _b.Ground.Half.y;
            foreach (var p in CityDetail.Of(_b))
            {
                if (p.Indoor || p.Shape == CityShape.Stain || p.Shape == CityShape.Drip || p.Center.y - p.Size.y * 0.5f > 2.8f || p.Center.y + p.Size.y * 0.5f < 0.7f) continue;
                bool turned = p.Shape == CityShape.Kit && Mathf.Abs(Mathf.Abs(Mathf.DeltaAngle(p.Euler.y, 0f)) - 90f) < 1f;
                float wx = turned ? p.Size.z : p.Size.x, wz = turned ? p.Size.x : p.Size.z;
                for (int side = 0; side < 4; side++)
                {
                    float face = side == 0 ? -hz : side == 1 ? hz : side == 2 ? -hx : hx, d = side < 2 ? p.Center.z : p.Center.x, deep = side < 2 ? wz : wx;
                    float outward = side == 0 || side == 2 ? face - (d - deep * 0.5f) : d + deep * 0.5f - face;
                    if (outward < 0.004f || outward > 2.5f) continue;
                    float s = side < 2 ? p.Center.x : p.Center.z, w = side < 2 ? wx : wz;
                    _busy[side].Add(Rect.MinMaxRect(s - w * 0.5f, p.Center.y - p.Size.y * 0.5f, s + w * 0.5f, p.Center.y + p.Size.y * 0.5f));
                }
            }
        }

        /// <summary>Un vrai mur derrière, aucune ouverture ni objet devant.</summary>
        bool Free(int side, Rect r)
        {
            bool wall = false;
            foreach (var w in _b.Walls) wall |= w.side == side && w.s0 <= r.xMin && w.s1 >= r.xMax && w.y0 <= r.yMin && w.y1 >= r.yMax;
            if (!wall) return false;
            foreach (var o in _b.Openings)
                if (o.Side == side && o.At - o.Width * 0.5f - 0.18f < r.xMax && o.At + o.Width * 0.5f + 0.18f > r.xMin && o.Bottom < r.yMax && o.Top + 0.2f > r.yMin) return false;
            foreach (var u in _busy[side]) if (u.Overlaps(r)) return false;
            return true;
        }

        Vector3 Place(int side, float s, float y)
        {
            float hx = _b.Ground.Half.x, hz = _b.Ground.Half.y;
            return _b.ToCity(side == 0 ? new Vector3(s, y, -hz) : side == 1 ? new Vector3(s, y, hz) : side == 2 ? new Vector3(-hx, y, s) : new Vector3(hx, y, s));
        }

        bool Row(int side, float s, int many, bool shop, bool door = false)
        {
            var foot = Place(side, s, 0f);
            var pool = Pool(foot, shop && side == 0, door);
            bool any = false;
            float way = _rng.Pick(-1f, 1f), eye = 1.62f + _rng.Range(-0.08f, 0.08f);
            for (int i = 0; i < many; i++)
            {
                int n = Pick(pool, foot);
                if (n == 0) break;
                var size = SizeOf(n);
                float y = eye + _rng.Range(-0.05f, 0.05f);
                if (i > 0) s += way * size.x * 0.5f;
                var r = new Rect(s - size.x * 0.5f - 0.02f, y - size.y * 0.5f - 0.02f, size.x + 0.04f, size.y + 0.04f);
                if (!Free(side, r)) break;
                bool plate = Plate(n);
                Add(n, side, s, y, plate ? _rng.Range(-0.6f, 0.6f) : _rng.Range(-2.6f, 2.6f), 0);
                any = true;
                int over = Answer(n) is int a && a > 0 && _rng.Chance(0.4f) ? a : !plate && _rng.Chance(0.07f) ? _rng.Pick(38, 39) : 0;
                if (over > 0 && Near(over, foot, Apart * 0.6f)) over = 0;
                if (over > 0)
                {
                    var big = SizeOf(over);
                    float up = y + _rng.Range(-0.12f, 0.1f);
                    if (Free(side, new Rect(s - big.x * 0.5f, up - big.y * 0.5f, big.x, big.y))) Add(over, side, s, up, _rng.Range(-5f, 5f), 2);
                }
                else if (!plate && _rng.Chance(0.13f) && Pick(pool, foot) is int m && m > 0 && !Plate(m) && m != n)
                {
                    // Une autre collée par-dessus, de travers.
                    float at = s + _rng.Range(-0.2f, 0.2f), up = y + _rng.Range(-0.22f, 0.05f);
                    var big = SizeOf(m);
                    if (Free(side, new Rect(at - big.x * 0.5f, up - big.y * 0.5f, big.x, big.y))) Add(m, side, at, up, _rng.Range(-6f, 6f), 1);
                }
                _busy[side].Add(r);
                s += way * (size.x * 0.5f + _rng.Range(0.05f, 0.22f));
            }
            return any;
        }

        /// <summary>Tôles, ardoises : vissées, droites, rien dessus.</summary>
        public static bool Plate(int n) => n == 2 || n == 3 || n == 4 || n == 7 || n == 20 || n == 25 || n == 32 || n == 43 || n == 44 || n == 51;

        /// <summary>Affiche officielle de l'Ordre, sur papier. La 8 reste dans le noir : sa lampe la montrerait à tous.</summary>
        public static bool Official(int n) => !Plate(n) && n switch
        {
            1 or 10 or 13 or 14 or 15 or 19 or 22 or 23 or 26 or 30 or 31 or 33 or 34 or 35 or 36 or 37 or 40 or 41 or 42 or 48 or 49 or 50 or 56 or 57 or 58 or 60 => true,
            _ => false,
        };

        /// <summary>Hauteur de mur qu'il faut au-dessus d'une affiche pour sa lampe (m) ; deux lampes ne se touchent pas.</summary>
        public const float LampRoom = 0.26f, LampsApart = 7f;

        void Add(int n, int side, float s, float y, float roll, int layer)
        {
            var at = Place(side, s, y);
            // Une sur deux, tirée de sa place : rien d'autre ne change dans la ville.
            var size = SizeOf(n);
            bool lamp = layer == 0 && !_b.Ruined && Official(n) && CityDetail.SeedOf(new Vector2(at.x, at.z)) % 2 == 0
                && Free(side, new Rect(s - 0.17f, y + size.y * 0.5f, 0.34f, LampRoom));
            if (lamp) foreach (var o in _out) if (o.Lamp && (o.At - at).sqrMagnitude < LampsApart * LampsApart) { lamp = false; break; }
            _out.Add(new Poster(n, at, _b.Ground.Yaw + (side == 0 ? 180f : side == 1 ? 0f : side == 2 ? 270f : 90f), roll, layer, lamp));
        }

        /// <summary>Ce qui a un rapport avec cet endroit, du plus parlant au plus commun.</summary>
        List<int[]> Pool(Vector3 at, bool shop, bool door)
        {
            var from = new Vector2(at.x, at.z);
            var all = new List<int[]>();
            if (door) all.Add(Entry);
            if (shop) all.Add(Shop);
            float edge = float.MaxValue;
            foreach (var p in _plan.Edge.Points) edge = Mathf.Min(edge, Vector2.Distance(p, from));
            if (edge < ByBarrier) all.Add(Barrier);
            foreach (var f in _rooms.Streets)
            {
                float far = Vector2.Distance(new Vector2(f.At.x, f.At.z), from);
                if (f.Kind == FurnitureKind.BusShelter && far < ByStop && !all.Contains(Stop)) all.Add(Stop);
                if (f.Kind == FurnitureKind.Cabinet && far < ByPower * 0.4f && !all.Contains(Power)) all.Add(Power);
            }
            if (_b.Ruined) all.Add(Ruin);
            else foreach (var b in _plan.Buildings) if (b.Ruined && Vector2.Distance(b.Ground.Center, from) < ByRuin) { all.Add(Ruin); break; }
            if (_b.Kind == BuildingKind.Hangar) all.Add(Works);
            if (Vector2.Distance(new Vector2(_plan.Middle.x, _plan.Middle.z), from) < 45f) all.Add(Square);
            if (all.Count == 0 || !door) all.Add(Wall);
            return all;
        }

        int Pick(List<int[]> pool, Vector3 at)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                // L'endroit parle deux fois sur trois ; sinon, une affiche de tous les murs.
                var from = pool[tries < 5 && _rng.Chance(0.66f) ? _rng.Int(0, pool.Count - 1) : pool.Count - 1];
                int n = from[_rng.Int(0, from.Length - 1)];
                if (!Near(n, at, Apart)) return n;
            }
            return 0;
        }

        bool Near(int n, Vector3 at, float within)
        {
            foreach (var p in _out) if (p.Number == n && (p.At - at).sqrMagnitude < within * within) return true;
            return false;
        }
    }
}
