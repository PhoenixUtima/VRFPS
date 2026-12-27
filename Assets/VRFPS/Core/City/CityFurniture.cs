using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Où vont les meubles et le mobilier de rue : même tirage sur toutes les machines, à part de celui de la ville, dont rien ne change.
    /// Une pièce meublée se traverse toujours : couloir, portes, fenêtres du rez-de-chaussée et marches restent libres.
    /// </summary>
    public sealed class CityFurniture
    {
        /// <summary>Par bâtiment, dans l'ordre du plan : intérieur, puis dehors contre ses murs et sur son toit.</summary>
        public readonly List<List<Furnished>> Indoors = new List<List<Furnished>>(), Around = new List<List<Furnished>>();
        /// <summary>Dans les rues.</summary>
        public readonly List<Furnished> Streets = new List<Furnished>();

        /// <summary>Passage gardé libre devant une porte ou une fenêtre qu'on enjambe, et largeur d'un corps (m).</summary>
        public const float Clear = 0.95f, Body = 0.6f;

        /// <summary>Un magasin au rez-de-chaussée (premier tirage de <see cref="Inside"/>).</summary>
        public static bool IsShop(CityBuilding b, bool town) => b.Kind == BuildingKind.Block && town && new CityRandom(CityDetail.SeedOf(b.Ground.Center) ^ 0x3f17).Chance(0.5f);

        public static CityFurniture Of(CityPlan plan)
        {
            var all = new CityFurniture();
            foreach (var b in plan.Buildings)
            {
                var rng = new CityRandom(CityDetail.SeedOf(b.Ground.Center) ^ 0x3f17);
                all.Indoors.Add(new Inside(b, rng, plan.Paved).Out);
            }
            new Outside(plan, all).Lay();
            return all;
        }

        /// <summary>Tout ce qui est dehors.</summary>
        public IEnumerable<Furnished> Outdoors()
        {
            foreach (var l in Around) foreach (var f in l) yield return f;
            foreach (var f in Streets) yield return f;
        }

        static Rect Box(float x0, float x1, float z0, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);

        /// <summary>Emprise d'un meuble (dos en <paramref name="at"/>) tourné par quarts de tour.</summary>
        public static Rect Print(FurnitureKind kind, Vector2 at, int quarter)
        {
            var s = Furniture.Size(kind);
            float h = s.x * 0.5f;
            switch (quarter & 3)
            {
                case 0: return Box(at.x - h, at.x + h, at.y, at.y + s.z);
                case 1: return Box(at.x, at.x + s.z, at.y - h, at.y + h);
                case 2: return Box(at.x - h, at.x + h, at.y - s.z, at.y);
                default: return Box(at.x - s.z, at.x, at.y - h, at.y + h);
            }
        }

        /// <summary>Emprise du même, peut-être renversé.</summary>
        public static Rect Print(FurnitureKind kind, Vector2 at, int quarter, FurnitureTip tip)
        {
            if (tip == FurnitureTip.Up) return Print(kind, at, quarter);
            var s = Furniture.Size(kind);
            var lying = FurnitureMoves.Lying(kind, tip);
            Vector3 a = lying.position + lying.rotation * new Vector3(-s.x * 0.5f, 0f, 0f), b = lying.position + lying.rotation * new Vector3(s.x * 0.5f, s.y, s.z);
            var turn = Quaternion.Euler(0f, quarter * 90f, 0f);
            a = turn * a;
            b = turn * b;
            return Box(at.x + Mathf.Min(a.x, b.x), at.x + Mathf.Max(a.x, b.x), at.y + Mathf.Min(a.z, b.z), at.y + Mathf.Max(a.z, b.z));
        }

        // ---------- Chez les gens ----------

        enum Use { Living, Kitchen, Bedroom, Bath, Office, Shop }

        sealed class Inside
        {
            public readonly List<Furnished> Out = new List<Furnished>();
            readonly CityBuilding _b;
            readonly CityRandom _rng;
            readonly float _hx, _hz;
            /// <summary>Un même goût par logement : bois et tissu.</summary>
            int _look;
            float _y;
            int _storey;
            /// <summary>Pièce en cours ; de vrais murs à gauche, à droite, au fond ?</summary>
            Rect _room;
            bool _left, _right, _back;
            readonly List<Rect> _taken = new List<Rect>(), _free = new List<Rect>();

            public Inside(CityBuilding b, CityRandom rng, bool town)
            {
                _b = b;
                _rng = rng;
                _hx = b.Ground.Half.x;
                _hz = b.Ground.Half.y;
                bool offices = b.Kind == BuildingKind.Tower && rng.Chance(0.45f), shop = b.Kind == BuildingKind.Block && town && rng.Chance(0.5f); // le même tirage que IsShop
                for (_storey = 0; _storey < b.Storeys; _storey++)
                {
                    if (b.Ruined && _storey == b.Storeys - 1) continue; // à ciel ouvert : tout a été emporté
                    _y = _storey * b.StoreyHeight;
                    _look = rng.Int(0, Furniture.Looks - 1);
                    if (b.Kind == BuildingKind.Hangar) Hangar();
                    else Storey(offices, shop && _storey == 0);
                }
            }

            void Reserve()
            {
                _taken.Clear();
                _free.Clear();
                foreach (var p in _b.Pieces)
                    if (p.Indoor && p.Solid && p.Mat == CityMat.Wood && Mathf.Abs(p.Center.y - p.Size.y * 0.5f - _y) < 0.1f)
                        _taken.Add(Box(p.Center.x - p.Size.x * 0.5f, p.Center.x + p.Size.x * 0.5f, p.Center.z - p.Size.z * 0.5f, p.Center.z + p.Size.z * 0.5f));
                foreach (var o in _b.Openings)
                {
                    if (o.Storey != _storey) continue;
                    bool way = o.Kind != OpeningKind.Window;
                    if (!way && _storey > 0) continue;
                    float half = o.Width * 0.5f + (way ? 0.1f : -0.1f), deep = way ? 1.3f : Clear;
                    // De la porte de devant et du portail, on va tout droit jusqu'au fond.
                    if (way && (o.Side == 0 || o.Kind == OpeningKind.Gate)) _free.Add(Box(o.At - half, o.At + half, -_hz, _hz));
                    else if (o.Side == 0) _free.Add(Box(o.At - half, o.At + half, -_hz, -_hz + CityBuilding.Wall + deep));
                    else if (o.Side == 1) _free.Add(Box(o.At - half, o.At + half, _hz - CityBuilding.Wall - deep, _hz));
                    else if (o.Side == 2) _free.Add(Box(-_hx, -_hx + CityBuilding.Wall + deep, o.At - half, o.At + half));
                    else _free.Add(Box(_hx - CityBuilding.Wall - deep, _hx, o.At - half, o.At + half));
                }
            }

            void Storey(bool offices, bool shop)
            {
                Reserve();
                float front = -_hz + CityBuilding.Wall, back = (_b.HasStairs ? _b.StairEdge : _hz - CityBuilding.Wall) - 1.5f;
                if (back - front < 1.6f) return;
                // Les cloisons de cet étage font les pièces ; une pièce trop longue sert à deux choses.
                var cuts = new List<(float x, bool wall)> { (-_hx + CityBuilding.Wall, true) };
                foreach (var p in _b.Pieces)
                    if (p.Indoor && p.Solid && p.Mat == CityMat.PlasterGrey && Mathf.Abs(p.Center.y - p.Size.y * 0.5f - _y) < 0.1f) cuts.Add((p.Center.x, true));
                cuts.Add((_hx - CityBuilding.Wall, true));
                cuts.Sort((a, c) => a.x.CompareTo(c.x));
                for (int i = 0; i + 1 < cuts.Count; i++)
                    if (cuts[i + 1].x - cuts[i].x > 6.6f) cuts.Insert(i + 1, (cuts[i].x + (cuts[i + 1].x - cuts[i].x > 9.5f ? 4.5f : (cuts[i + 1].x - cuts[i].x) * 0.5f), false));
                var last = Use.Shop;
                int rooms = cuts.Count - 1, turn = _rng.Int(0, 3);
                for (int i = 0; i < rooms; i++)
                {
                    bool inner(int k) => k > 0 && k < cuts.Count - 1 && cuts[k].wall;
                    _room = Box(cuts[i].x + (inner(i) ? 0.1f : 0f), cuts[i + 1].x - (inner(i + 1) ? 0.1f : 0f), front, back);
                    _left = cuts[i].wall;
                    _right = cuts[i + 1].wall;
                    _back = false;
                    Use use;
                    if (shop) use = Use.Shop;
                    else if (offices) use = Use.Office;
                    else if (_b.Kind == BuildingKind.House && _b.Storeys > 1) use = _storey == 0 ? (i % 2 == 0 ? Use.Living : Use.Kitchen) : i % 3 == 1 ? Use.Bath : Use.Bedroom;
                    else use = new[] { Use.Living, Use.Kitchen, Use.Bedroom, Use.Bath }[(i + turn) % 4];
                    // Une salle de bains ou une chambre a ses cloisons ; ce qui est d'un seul tenant fait salon et cuisine.
                    if (!(_left && _right) && !shop && !offices && (use != Use.Kitchen || last == Use.Kitchen)) use = last == Use.Living ? Use.Kitchen : Use.Living;
                    if (use == Use.Bath && _room.width > 4.7f) use = Use.Bedroom;
                    last = use;
                    Fill(use);
                    Left(use);
                }
            }

            void Fill(Use use)
            {
                switch (use)
                {
                    case Use.Living:
                        Lounge();
                        Wall(FurnitureKind.Bookcase, 0.7f);
                        Wall(FurnitureKind.Armchair, 0.6f);
                        Dining(0.5f);
                        Wall(FurnitureKind.Plant, 0.7f);
                        break;
                    case Use.Kitchen:
                        Run(FurnitureKind.Sink, FurnitureKind.Stove, FurnitureKind.Counter, FurnitureKind.Fridge, FurnitureKind.Counter);
                        Dining(1f);
                        Wall(FurnitureKind.Bookcase, 0.3f);
                        Wall(FurnitureKind.Plant, 0.4f);
                        break;
                    case Use.Bedroom:
                        Sleep();
                        Wall(FurnitureKind.Wardrobe, 0.95f);
                        Wall(FurnitureKind.Desk, 0.45f);
                        Wall(FurnitureKind.Bookcase, 0.3f);
                        Wall(FurnitureKind.Boxes, 0.2f);
                        break;
                    case Use.Bath:
                        Wall(FurnitureKind.Bath, 1f);
                        Wall(FurnitureKind.Basin, 1f);
                        Wall(FurnitureKind.Toilet, 1f);
                        Wall(FurnitureKind.Washer, 0.8f);
                        break;
                    case Use.Office:
                        for (int i = 0; i < 2; i++) Work();
                        Wall(FurnitureKind.FilingCabinet, 0.9f);
                        Wall(FurnitureKind.FilingCabinet, 0.5f);
                        Wall(FurnitureKind.Bookcase, 0.6f);
                        Wall(FurnitureKind.Plant, 0.6f);
                        break;
                    default:
                        Wall(FurnitureKind.Till, 0.8f);
                        for (int i = 0; i < 4; i++) Wall(FurnitureKind.Rack, 0.9f);
                        Middle(FurnitureKind.Rack, 0.8f);
                        Wall(FurnitureKind.Boxes, 0.6f);
                        break;
                }
            }

            /// <summary>Partis en vitesse (choix 13A du joueur) : cartons, sacs, une chaise par terre, des papiers partout.</summary>
            void Left(Use use)
            {
                if (use != Use.Bath)
                {
                    Wall(FurnitureKind.Boxes, 0.3f);
                    Wall(FurnitureKind.BinBags, 0.18f);
                    if (_rng.Chance(use == Use.Office ? 0.15f : 0.35f))
                        for (int tries = 0; tries < 8; tries++)
                            if (Place(FurnitureKind.Chair, Anywhere(), _rng.Int(0, 3), -1, _rng.Pick(FurnitureTip.Back, FurnitureTip.Left, FurnitureTip.Right, FurnitureTip.Front))) break;
                }
                // En dernier : rien ne se pose par-dessus.
                for (int i = 0, n = use == Use.Bath ? 1 : _rng.Int(1, 2); i < n; i++)
                    for (int tries = 0; tries < 10; tries++)
                    {
                        var at = Anywhere();
                        int q = _rng.Int(0, 3);
                        if (!Place(FurnitureKind.Litter, at, q, _rng.Int(0, 2))) continue;
                        _taken.Add(Print(FurnitureKind.Litter, at, q));
                        break;
                    }
            }

            Vector2 Anywhere() => new Vector2(_rng.Range(_room.xMin + 0.5f, _room.xMax - 0.5f), _rng.Range(_room.yMin + 0.5f, _room.yMax - 0.5f));

            void Hangar()
            {
                Reserve();
                _room = Box(-_hx + CityBuilding.Wall, _hx - CityBuilding.Wall, -_hz + CityBuilding.Wall, _hz - CityBuilding.Wall);
                _left = _right = _back = true;
                for (int i = 0; i < 2; i++) Wall(FurnitureKind.Workbench, 0.8f);
                for (int i = 0; i < 4; i++) Wall(FurnitureKind.Shelving, 0.75f);
                for (int i = 0; i < 4; i++) Wall(FurnitureKind.Drum, 0.7f);
                for (int i = 0; i < 2; i++) Wall(FurnitureKind.Boxes, 0.7f);
                for (int i = 0; i < 4; i++) Middle(FurnitureKind.Pallet, 0.7f);
            }

            // ---------- Poser ----------

            /// <summary>Place libre : dans la pièce, hors des passages, sans rien toucher ; et la pièce se parcourt encore.</summary>
            bool Fits(Rect r)
            {
                const float e = 0.002f;
                if (r.xMin < _room.xMin - e || r.xMax > _room.xMax + e || r.yMin < _room.yMin - e || r.yMax > _room.yMax + e) return false;
                foreach (var t in _taken) if (t.Overlaps(r)) return false;
                foreach (var f in _free) if (f.Overlaps(r)) return false;
                return true;
            }

            bool Place(FurnitureKind kind, Vector2 at, int quarter, int look = -1, FurnitureTip tip = FurnitureTip.Up)
            {
                var r = Print(kind, at, quarter, tip);
                if (!Fits(r) || Hides(kind, r)) return false;
                if (!Furniture.Soft(kind))
                {
                    _taken.Add(r);
                    if (!Walks()) { _taken.RemoveAt(_taken.Count - 1); return false; }
                }
                Out.Add(new Furnished(kind, look < 0 ? _look : look, _b.ToCity(new Vector3(at.x, _y + (kind == FurnitureKind.Litter ? 0.019f : 0.009f), at.y)), _b.Ground.Yaw + quarter * 90f, tip));
                return true;
            }

            /// <summary>Un meuble haut ne se met pas devant une fenêtre.</summary>
            bool Hides(FurnitureKind kind, Rect r)
            {
                if (!Furniture.Tall(kind)) return false;
                foreach (var o in _b.Openings)
                {
                    if (o.Storey != _storey || o.Kind != OpeningKind.Window) continue;
                    float a = o.At - o.Width * 0.5f - 0.05f, z = o.At + o.Width * 0.5f + 0.05f;
                    const float deep = CityBuilding.Wall + 0.7f;
                    var view = o.Side == 0 ? Box(a, z, -_hz, -_hz + deep) : o.Side == 1 ? Box(a, z, _hz - deep, _hz) : o.Side == 2 ? Box(-_hx, -_hx + deep, a, z) : Box(_hx - deep, _hx, a, z);
                    if (view.Overlaps(r)) return true;
                }
                return false;
            }

            const float Grid = 0.25f;

            /// <summary>De partout où un corps tient dans la pièce, il en sort.</summary>
            bool Walks()
            {
                int nx = Mathf.FloorToInt(_room.width / Grid), nz = Mathf.FloorToInt(_room.height / Grid);
                var open = new bool[nx, nz];
                const float m = Body * 0.5f;
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                    {
                        var p = new Vector2(_room.xMin + (i + 0.5f) * Grid, _room.yMin + (k + 0.5f) * Grid);
                        bool ok = (!_left || p.x > _room.xMin + m - 0.1f) && (!_right || p.x < _room.xMax - m + 0.1f) && p.y > _room.yMin + m - 0.1f;
                        for (int t = 0; ok && t < _taken.Count; t++) ok = !(p.x > _taken[t].xMin - m && p.x < _taken[t].xMax + m && p.y > _taken[t].yMin - m && p.y < _taken[t].yMax + m);
                        open[i, k] = ok;
                    }
                // Partir de la sortie : le bord côté couloir (au hangar, l'allée des portails).
                var todo = new Stack<(int, int)>();
                for (int i = 0; i < nx; i++)
                    if (!_back) Visit(i, nz - 1); else if (Mathf.Abs(_room.xMin + (i + 0.5f) * Grid - Gate()) < 0.4f) Visit(i, nz / 2);
                void Visit(int i, int k)
                {
                    if (i < 0 || k < 0 || i >= nx || k >= nz || !open[i, k]) return;
                    open[i, k] = false;
                    todo.Push((i, k));
                }
                while (todo.Count > 0)
                {
                    var (i, k) = todo.Pop();
                    Visit(i + 1, k); Visit(i - 1, k); Visit(i, k + 1); Visit(i, k - 1);
                }
                foreach (bool shut in open) if (shut) return false;
                return true;
            }

            float Gate()
            {
                foreach (var o in _b.Openings) if (o.Kind == OpeningKind.Gate) return o.At;
                return 0f;
            }

            /// <summary>Contre un mur : au hasard, plusieurs essais ; plus près des coins, c'est là qu'on range.</summary>
            bool Wall(FurnitureKind kind, float chance, int look = -1) => _rng.Chance(chance) && Against(kind, look, out _, out _);

            bool Against(FurnitureKind kind, int look, out Vector2 at, out int quarter)
            {
                float half = Furniture.Size(kind).x * 0.5f;
                for (int tries = 0; tries < 14; tries++)
                {
                    quarter = _rng.Int(0, 3);
                    bool corner = _rng.Chance(0.5f);
                    if ((quarter == 1 && !_left) || (quarter == 3 && !_right) || (quarter == 2 && !_back)) { at = default; continue; }
                    bool side = quarter % 2 == 1;
                    float lo = (side ? _room.yMin : _room.xMin) + half + 0.04f, hi = (side ? _room.yMax : _room.xMax) - half - 0.04f;
                    if (hi < lo) { at = default; continue; }
                    float s = corner ? (_rng.Chance(0.5f) ? lo : hi) : _rng.Range(lo, hi);
                    at = On(quarter, s);
                    if (Place(kind, at, quarter, look)) return true;
                }
                at = default;
                quarter = 0;
                return false;
            }

            /// <summary>Point au pied de ce mur ; un peu décollé là où il y a plinthes, radiateurs et rideaux.</summary>
            Vector2 On(int quarter, float s)
            {
                const float off = 0.035f;
                switch (quarter)
                {
                    case 0: return new Vector2(s, _room.yMin + (UnderWindow(0, s) ? 0.13f : off));
                    case 1: return new Vector2(_room.xMin + (_room.xMin < -_hx + 0.3f && UnderWindow(2, s) ? 0.13f : off), s);
                    case 2: return new Vector2(s, _room.yMax - off);
                    default: return new Vector2(_room.xMax - (_room.xMax > _hx - 0.3f && UnderWindow(3, s) ? 0.13f : off), s);
                }
            }

            bool UnderWindow(int side, float s)
            {
                foreach (var o in _b.Openings) if (o.Storey == _storey && o.Side == side && o.Kind == OpeningKind.Window && Mathf.Abs(o.At - s) < o.Width * 0.5f + 1.2f) return true;
                return false;
            }

            /// <summary>Au milieu de la pièce, dans un sens ou dans l'autre.</summary>
            void Middle(FurnitureKind kind, float chance)
            {
                if (!_rng.Chance(chance)) return;
                for (int tries = 0; tries < 10; tries++)
                {
                    int quarter = _rng.Int(0, 3);
                    var at = new Vector2(_rng.Range(_room.xMin + 0.6f, _room.xMax - 0.6f), _rng.Range(_room.yMin + 0.6f, _room.yMax - 0.6f));
                    if (Place(kind, at, quarter, _rng.Int(0, 2))) return;
                }
            }

            static Vector2 Way(int quarter) => quarter == 0 ? Vector2.up : quarter == 1 ? Vector2.right : quarter == 2 ? Vector2.down : Vector2.left;

            /// <summary>Canapé, table basse devant, télévision en face quand il y a un mur.</summary>
            void Lounge()
            {
                if (!Against(FurnitureKind.Sofa, -1, out var at, out int q)) { Wall(FurnitureKind.Television, 1f); return; }
                var way = Way(q);
                Place(FurnitureKind.CoffeeTable, at + way * 1.3f, q);
                bool side = q % 2 == 1;
                int facing = (q + 2) % 4;
                bool wall = facing == 1 ? _left : facing == 3 ? _right : facing == 0 || _back;
                if (!wall || !Place(FurnitureKind.Television, On(facing, side ? at.y : at.x), facing)) Wall(FurnitureKind.Television, 1f);
            }

            /// <summary>Un lit, ses tables de nuit de chaque côté.</summary>
            void Sleep()
            {
                var kind = _rng.Chance(0.65f) ? FurnitureKind.DoubleBed : FurnitureKind.Bed;
                if (!Against(kind, -1, out var at, out int q)) { kind = FurnitureKind.Bed; if (!Against(kind, -1, out at, out q)) return; }
                float off = Furniture.Size(kind).x * 0.5f + 0.28f;
                var across = new Vector2(Way(q).y, -Way(q).x);
                foreach (float k in new[] { -1f, 1f }) if (_rng.Chance(0.85f)) Place(FurnitureKind.Nightstand, at + across * k * off, q);
            }

            /// <summary>Éléments de cuisine côte à côte sur le même mur.</summary>
            void Run(params FurnitureKind[] row)
            {
                foreach (int q in _rng.Chance(0.5f) ? new[] { 1, 3, 0 } : new[] { 3, 1, 0 })
                {
                    if ((q == 1 && !_left) || (q == 3 && !_right)) continue;
                    float s = (q == 0 ? _room.xMin : _room.yMin) + 0.05f, end = q == 0 ? _room.xMax : _room.yMax;
                    int placed = 0;
                    var left = new List<FurnitureKind>(row);
                    while (left.Count > 0 && s < end - 0.5f)
                    {
                        bool put = false;
                        for (int i = 0; i < left.Count && !put; i++)
                        {
                            float w = Furniture.Size(left[i]).x;
                            if (!Place(left[i], On(q, s + w * 0.5f), q)) continue;
                            left.RemoveAt(i);
                            s += w + 0.004f;
                            put = true;
                        }
                        if (put) placed++; else s += 0.2f;
                    }
                    if (placed >= 2) return;
                }
            }

            /// <summary>Table et chaises : au milieu si la place y est, sinon contre un mur avec deux chaises.</summary>
            void Dining(float chance)
            {
                if (!_rng.Chance(chance)) return;
                for (int tries = 0; tries < 8; tries++)
                {
                    int q = _rng.Int(0, 1);
                    var c = new Vector2(_rng.Range(_room.xMin + 1f, _room.xMax - 1f), _rng.Range(_room.yMin + 1f, _room.yMax - 0.7f));
                    var way = Way(q);
                    if (!Place(FurnitureKind.DiningTable, c - way * 0.43f, q)) continue;
                    Seats(c, q, 0.43f, true);
                    return;
                }
                if (!Against(FurnitureKind.DiningTable, -1, out var at, out int wall)) return;
                Seats(at + Way(wall) * 0.43f, wall, 0.43f, false);
            }

            void Seats(Vector2 c, int q, float half, bool both)
            {
                Vector2 way = Way(q), across = new Vector2(way.y, -way.x);
                foreach (float k in new[] { -0.36f, 0.36f })
                {
                    if (_rng.Chance(0.85f)) Tuck(c + across * k + way * (half + 0.47f), (q + 2) % 4);
                    if (both && _rng.Chance(0.85f)) Tuck(c + across * k - way * (half + 0.47f), q);
                }
            }

            /// <summary>Chaise ou fauteuil devant sa table.</summary>
            void Tuck(Vector2 at, int q, FurnitureKind kind = FurnitureKind.Chair) => Place(kind, at, q);

            void Work()
            {
                if (!Against(FurnitureKind.Desk, -1, out var at, out int q)) return;
                Tuck(at + Way(q) * 1.28f, (q + 2) % 4, FurnitureKind.OfficeChair);
            }
        }

        // ---------- Dehors ----------

        sealed class Outside
        {
            readonly CityPlan _plan;
            readonly CityFurniture _all;
            readonly CityRandom _rng;
            readonly List<Footprint> _put = new List<Footprint>();
            readonly List<Vector2> _doors = new List<Vector2>(), _lamps = new List<Vector2>();
            readonly List<StreetCrossing> _crossings;

            public Outside(CityPlan plan, CityFurniture all)
            {
                _plan = plan;
                _all = all;
                _rng = new CityRandom(plan.Seed ^ 0x6e29);
                _crossings = StreetPlaces.Crossings(plan);
                foreach (var l in StreetLamps.Of(plan)) _lamps.Add(new Vector2(l.Foot.x, l.Foot.z));
                // Devant chaque ouverture du rez-de-chaussée : on y passe.
                foreach (var b in plan.Buildings)
                    foreach (var o in b.Openings)
                    {
                        if (o.Storey > 0) continue;
                        var h = b.Ground.Half;
                        var p = o.Side == 0 ? new Vector2(o.At, -h.y - 0.8f) : o.Side == 1 ? new Vector2(o.At, h.y + 0.8f) : o.Side == 2 ? new Vector2(-h.x - 0.8f, o.At) : new Vector2(h.x + 0.8f, o.At);
                        _doors.Add(b.Ground.ToWorld(p));
                    }
            }

            public void Lay()
            {
                foreach (var b in _plan.Buildings)
                {
                    var here = new List<Furnished>();
                    _all.Around.Add(here);
                    Walls(b, here);
                    if (b.FlatRoof) Roof(b, here);
                }
                if (!_plan.Paved) return;
                Signs(); // d'abord : ils ont leur place, le reste se met autour
                foreach (var s in _plan.Streets) Street(s);
            }

            /// <summary>Se pose ici : rien dessous, sol assez plat, aucun passage bouché.</summary>
            bool Try(FurnitureKind kind, Vector2 at, float yaw, List<Furnished> to, CityBuilding own = null, int look = -1)
            {
                var s = Furniture.Size(kind);
                bool soft = Furniture.Soft(kind);
                var turn = new Footprint(at, Vector2.zero, yaw);
                var f = new Footprint(turn.ToWorld(new Vector2(0f, s.z * 0.5f)), new Vector2(s.x, s.z) * 0.5f, yaw);
                if (!_plan.Edge.Contains(f) || _plan.StreetEnds(f.Center)) return false;
                foreach (var b in _plan.Buildings) if (b.Ground.Gap(f) < (b == own ? 0.02f : soft ? 0.1f : 0.3f)) return false;
                foreach (var o in _plan.Shelters) if (o.Gap(f) < 1.6f) return false;
                if (_plan.MiddleGround.Gap(f) < 0.5f) return false;
                foreach (var o in _plan.Props) if (o.Ground.Gap(f) < (soft ? 0.05f : 0.8f)) return false;
                foreach (var t in _plan.Trees) if (f.Distance(new Vector2(t.Position.x, t.Position.z)) < 0.6f) return false;
                foreach (var o in _put) if (o.Gap(f) < 0.12f) return false;
                foreach (var l in _lamps) if (f.Distance(l) < 0.25f) return false;
                foreach (var p in _plan.Parkings) if (p.Ground.Gap(f) < 0.05f) return false;
                if (!soft) foreach (var d in _doors) if (f.Distance(d) < 0.75f) return false;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (int x in new[] { -1, 0, 1 })
                    foreach (int z in new[] { -1, 0, 1 })
                    {
                        float y = _plan.Terrain.Height(f.ToWorld(new Vector2(x * f.Half.x, z * f.Half.y)));
                        lo = Mathf.Min(lo, y);
                        hi = Mathf.Max(hi, y);
                    }
                if (hi - lo > (s.y < 0.2f ? 0.02f : 0.1f)) return false;
                _put.Add(f);
                int drawn = _rng.Int(0, Furniture.Looks - 1);
                to.Add(new Furnished(kind, look < 0 ? drawn : look, new Vector3(at.x, s.y < 0.2f ? hi : lo, at.y), yaw));
                return true;
            }

            /// <summary>Contre les murs de côté et de derrière : ce qu'on laisse dehors.</summary>
            void Walls(CityBuilding b, List<Furnished> to)
            {
                int count = _rng.Int(1, 4);
                for (int i = 0; i < count; i++)
                {
                    var kind = b.Kind == BuildingKind.House
                        ? _rng.Pick(FurnitureKind.Woodpile, FurnitureKind.Bicycle, FurnitureKind.GasBottles, FurnitureKind.Planter, FurnitureKind.Bench, FurnitureKind.BinBags)
                        : b.Kind == BuildingKind.Hangar ? _rng.Pick(FurnitureKind.Pallet, FurnitureKind.Drum, FurnitureKind.Drum, FurnitureKind.Dumpster, FurnitureKind.GasBottles)
                        : _rng.Pick(FurnitureKind.Dumpster, FurnitureKind.BinBags, FurnitureKind.Bicycle, FurnitureKind.Cabinet, FurnitureKind.GasBottles, FurnitureKind.Boxes);
                    for (int tries = 0; tries < 6; tries++)
                    {
                        int side = _rng.Int(1, 3);
                        float half = (side == 1 ? b.Ground.Half.x : b.Ground.Half.y) - Furniture.Size(kind).x * 0.5f - 0.3f, s = _rng.Range(-half, half);
                        const float off = 0.09f;
                        var p = side == 1 ? new Vector2(s, b.Ground.Half.y + off) : side == 2 ? new Vector2(-b.Ground.Half.x - off, s) : new Vector2(b.Ground.Half.x + off, s);
                        if (Try(kind, b.Ground.ToWorld(p), b.Ground.Yaw + (side == 1 ? 0f : side == 2 ? 270f : 90f), to, b)) break;
                    }
                }
            }

            /// <summary>Toit plat : machines, citerne, linge. Loin de l'escalier et de l'antenne.</summary>
            void Roof(CityBuilding b, List<Furnished> to)
            {
                float hx = b.Ground.Half.x - 0.6f, z0 = -b.Ground.Half.y + 0.6f, z1 = b.HasStairs ? b.StairEdge - 1.6f : b.Ground.Half.y - 0.6f, y = b.Storeys * b.StoreyHeight;
                var used = new List<Rect> { Box(hx - 0.6f, hx + 0.6f, z0 - 0.6f, z0 + 0.6f) };
                int count = _rng.Int(2, 6);
                for (int i = 0; i < count; i++)
                {
                    var kind = _rng.Pick(FurnitureKind.RoofUnit, FurnitureKind.RoofUnit, FurnitureKind.WaterTank, FurnitureKind.Vent, FurnitureKind.Vent, FurnitureKind.SolarPanel, FurnitureKind.Clothesline);
                    for (int tries = 0; tries < 8; tries++)
                    {
                        int q = _rng.Int(0, 3);
                        var at = new Vector2(_rng.Range(-hx, hx), _rng.Range(z0, z1));
                        var r = Print(kind, at, q);
                        if (r.xMin < -hx || r.xMax > hx || r.yMin < z0 || r.yMax > z1) continue;
                        var wide = Box(r.xMin - 0.8f, r.xMax + 0.8f, r.yMin - 0.8f, r.yMax + 0.8f);
                        if (used.Exists(u => u.Overlaps(wide))) continue;
                        used.Add(r);
                        to.Add(new Furnished(kind, _rng.Int(0, 2), b.ToCity(new Vector3(at.x, y, at.y)), b.Ground.Yaw + q * 90f));
                        break;
                    }
                }
            }

            void Street(CityStreet s)
            {
                const float edge = CityStreet.HalfRoad + CityStreet.Sidewalk;
                bool Crossing(float along, float margin)
                {
                    foreach (var o in _plan.Streets) if (o.AlongX != s.AlongX && Mathf.Abs(o.At - along) < edge + margin) return true;
                    return false;
                }
                float Yaw(float side) => s.AlongX ? (side > 0f ? 180f : 0f) : side > 0f ? 270f : 90f; // le dos aux maisons, face à la chaussée
                bool shelter = false;
                // Les lampadaires sont tous les 24 m à partir de 9 : on reste entre eux.
                for (float t = -CityTerrain.HalfSize + 9f; t < CityTerrain.HalfSize; t += 24f)
                    foreach (float side in new[] { -1f, 1f })
                        for (float step = 3f; step < 22f; step += 3.2f)
                        {
                            float along = t + step + _rng.Range(-0.8f, 0.8f);
                            if (!_rng.Chance(0.62f) || Crossing(along, 1.5f)) continue;
                            if (!shelter && _rng.Chance(0.12f)) shelter = Try(FurnitureKind.BusShelter, s.Point(along, side * (edge - 0.02f)), Yaw(side), _all.Streets);
                            else
                            {
                                var kind = _rng.Pick(FurnitureKind.Bench, FurnitureKind.Bin, FurnitureKind.Bin, FurnitureKind.Planter, FurnitureKind.Cabinet, FurnitureKind.Mailbox, FurnitureKind.BinBags, FurnitureKind.BinBags,
                                    FurnitureKind.Bicycle, FurnitureKind.Hydrant, FurnitureKind.Litter, FurnitureKind.Litter, FurnitureKind.Dumpster, FurnitureKind.Chair, FurnitureKind.Boxes); // abandonnée : choix 12A du joueur
                                Try(kind, s.Point(along, side * (edge - 0.02f)), Yaw(side), _all.Streets);
                            }
                        }
                // Plaques d'égout, déchets, cônes sur la chaussée.
                for (float t = -CityTerrain.HalfSize + 6f; t < CityTerrain.HalfSize; t += 11f)
                {
                    if (Crossing(t, StreetCrossing.Half * 2f + 1f)) continue; // jamais sous un passage piéton
                    Try(FurnitureKind.Manhole, s.Point(t, _rng.Range(-1.5f, 1.5f)), s.AlongX ? 0f : 90f, _all.Streets);
                    if (_rng.Chance(0.6f)) Try(FurnitureKind.Litter, s.Point(t + 4f, _rng.Pick(-2.6f, 2.6f)), _rng.Range(0f, 360f), _all.Streets);
                    if (_rng.Chance(0.1f)) Try(FurnitureKind.Cone, s.Point(t + 6f, _rng.Range(-2.4f, 2.4f)), _rng.Range(0f, 360f), _all.Streets);
                }
            }

            /// <summary>Chaque panneau dit vrai : il lit la place des passages, des parkings et des barrages.</summary>
            void Signs()
            {
                const float post = CityStreet.HalfRoad + 0.4f;
                int bollard = new CityRandom(_plan.Seed ^ 0x19c3).Int(0, Furniture.Looks - 1); // les mêmes dans toute la ville
                void Post(FurnitureKind kind, int look, CityStreet s, float along, float before, float side) => Try(kind, s.Point(along, side * post), StreetPlaces.Facing(s, before), _all.Streets, look: look);
                foreach (var c in _crossings)
                {
                    var s = c.Street;
                    if (c.Marked)
                        foreach (float side in new[] { -1f, 1f })
                            for (int k = -1; k <= 1; k++) Try(FurnitureKind.Bollard, s.Point(c.Mid + k * 1.3f, side * (CityStreet.HalfRoad + 0.25f)), 0f, _all.Streets, look: bollard);
                    // À droite de qui arrive, tourné vers lui, à hauteur de la ligne.
                    float along = c.Line + c.Before * 0.35f;
                    if (!c.Yields) Post(FurnitureKind.StreetSign, 2, s, along, c.Before, c.Right); // route prioritaire
                    else if (c.Stop) Post(FurnitureKind.StopSign, 0, s, along, c.Before, c.Right);
                    else Post(FurnitureKind.RoadSign, 1, s, along, c.Before, c.Right);
                    // Passage annoncé un peu avant ; nom de la rue en face, pour qui y entre.
                    if (c.Marked && !c.Yields) Post(FurnitureKind.RoadSign, 0, s, along + c.Before * 1.6f, c.Before, c.Right);
                    int name = Name(s);
                    Post(name < Furniture.Looks ? FurnitureKind.NameSign : FurnitureKind.NameSign2, name % Furniture.Looks, s, along, -c.Before, -c.Right);
                }
                foreach (var p in _plan.Parkings)
                {
                    float before = p.Street.AlongX ? p.Side : -p.Side; // on y arrive par ce bout
                    Post(FurnitureKind.StreetSign, 1, p.Street, before > 0f ? p.From + CityParking.Length + 0.5f : p.From - 0.5f, before, p.Side);
                }
                // Au bout de chaque rue, le barrage : danger d'abord, puis route barrée et déviation.
                foreach (var s in _plan.Streets)
                    foreach (float way in new[] { -1f, 1f })
                    {
                        float end = 0f;
                        while (end < CityTerrain.HalfSize && _plan.Edge.Contains(s.Point(way * end, 0f)) && !_plan.StreetEnds(s.Point(way * end, 0f))) end += 0.5f;
                        if (end >= CityTerrain.HalfSize || _plan.StreetEnds(s.Point(way * end, 0f))) continue;
                        float right = StreetPlaces.Right(s, -way);
                        Post(FurnitureKind.RoadSign, 2, s, way * (end - 14f), -way, right);
                        Post(FurnitureKind.ClosedSign, 0, s, way * (end - 5f), -way, right);
                        Post(FurnitureKind.ClosedSign, 2, s, way * (end - 5f), -way, -right);
                    }
            }

            /// <summary>Un nom par rue, tant qu'il en reste.</summary>
            int Name(CityStreet s)
            {
                for (int i = 0; i < _plan.Streets.Count; i++) if (_plan.Streets[i].AlongX == s.AlongX && _plan.Streets[i].At == s.At) return i % (Furniture.Looks * 2);
                return 0;
            }
        }
    }
}
