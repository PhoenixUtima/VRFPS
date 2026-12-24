using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum OpeningKind : byte { Window, Door, Gate }

    /// <summary>Ouverture d'une façade : côté (0 devant, 1 fond, 2 gauche, 3 droite), place le long du mur, bas et haut (m, repère du bâtiment).</summary>
    public readonly struct CityOpening
    {
        public readonly OpeningKind Kind;
        public readonly int Side, Storey;
        public readonly float At, Width, Bottom, Top;
        /// <summary>Étage en ruine : pas de linteau, rien à accrocher autour.</summary>
        public readonly bool Broken;
        public CityOpening(OpeningKind kind, int side, int storey, float at, float width, float bottom, float top, bool broken)
        { Kind = kind; Side = side; Storey = storey; At = at; Width = width; Bottom = bottom; Top = top; Broken = broken; }
    }

    /// <summary>
    /// Habillage de la ville : tout ce qui se voit sans rien changer au jeu. Aucune collision (sauf les lampadaires), aucun effet sur les places ni sur les tirages de la
    /// ville : chaque bâtiment tire le sien de sa propre position. Les petites pièces (<see cref="CityPiece.Fine"/>) ne se dessinent que de près.
    /// </summary>
    public sealed class CityDetail
    {
        readonly List<CityPiece> _out = new List<CityPiece>();
        CityBuilding _b;
        CityRandom _rng;
        float _hx, _hz;

        static int SeedOf(Vector2 p) => unchecked((int)(Mathf.RoundToInt(p.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.y * 10f) * 19349663));

        void Box(CityMat mat, float x0, float x1, float y0, float y1, float z0, float z1, bool fine = false, bool indoor = false, CityShape shape = CityShape.Box, Vector3 euler = default)
        {
            if (x1 - x0 < 0.002f || y1 - y0 < 0.002f || z1 - z0 < 0.002f) return;
            _out.Add(new CityPiece(mat, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0), euler, solid: false, shape: shape, indoor: indoor, fine: fine));
        }

        /// <summary>Boîte accrochée à une façade : s le long du mur, d vers l'extérieur depuis le nu du mur (négatif : dedans).</summary>
        void On(int side, CityMat mat, float s0, float s1, float y0, float y1, float d0, float d1, bool fine = false, bool indoor = false, float roll = 0f, CityShape shape = CityShape.Box)
        {
            float lo, hi;
            if (side == 0 || side == 2) { float face = side == 0 ? -_hz : -_hx; lo = face - d1; hi = face - d0; }
            else { float face = side == 1 ? _hz : _hx; lo = face + d0; hi = face + d1; }
            if (side < 2) Box(mat, s0, s1, y0, y1, lo, hi, fine, indoor, shape, euler: new Vector3(0f, 0f, roll));
            else Box(mat, lo, hi, y0, y1, s0, s1, fine, indoor, shape, euler: new Vector3(roll, 0f, 0f));
        }

        // ---------- Bâtiments ----------

        public static List<CityPiece> Of(CityBuilding b)
        {
            var d = new CityDetail { _b = b, _rng = new CityRandom(SeedOf(b.Ground.Center)), _hx = b.Ground.Half.x, _hz = b.Ground.Half.y };
            d.Facades();
            d.Tops();
            d.Rooms();
            return d._out;
        }

        void Facades()
        {
            bool house = _b.Kind == BuildingKind.House, hangar = _b.Kind == BuildingKind.Hangar, tower = _b.Kind == BuildingKind.Tower;
            var trim = _rng.Pick(CityMat.Trim, CityMat.Trim, CityMat.Concrete);
            var paint = _rng.Pick(CityMat.PaintBlue, CityMat.PaintGreen, CityMat.PaintRed, CityMat.PaintWhite, CityMat.Wood);
            bool shutters = house || (_b.Kind == BuildingKind.Block && _rng.Chance(0.45f));
            bool balconies = !house && !hangar && _rng.Chance(0.75f);
            float h = _b.StoreyHeight, top = _b.Storeys * h, full = _b.Ruined ? top - h : top;

            foreach (var o in _b.Openings)
            {
                if (o.Broken) continue;
                float a = o.At - o.Width * 0.5f, z = o.At + o.Width * 0.5f;
                if (hangar)
                {
                    const float f = 0.14f;
                    On(o.Side, CityMat.Zinc, a - f, a, o.Bottom, o.Top + f, 0f, 0.05f, o.Kind != OpeningKind.Gate);
                    On(o.Side, CityMat.Zinc, z, z + f, o.Bottom, o.Top + f, 0f, 0.05f, o.Kind != OpeningKind.Gate);
                    On(o.Side, CityMat.Zinc, a, z, o.Top, o.Top + f, 0f, 0.05f, o.Kind != OpeningKind.Gate);
                    if (o.Kind == OpeningKind.Gate) Sliding(o, z);
                    continue;
                }
                // Encadrement et appui.
                On(o.Side, trim, a - 0.13f, a, o.Bottom, o.Top + 0.16f, 0f, 0.035f, true);
                On(o.Side, trim, z, z + 0.13f, o.Bottom, o.Top + 0.16f, 0f, 0.035f, true);
                On(o.Side, trim, a, z, o.Top, o.Top + 0.16f, 0f, 0.035f, true);
                if (o.Kind == OpeningKind.Window) Window(o, a, z, trim, paint, shutters, balconies, tower);
                else Door(o, a, z, paint, house);
            }

            // Bandeaux entre les étages, soubassement.
            for (int side = 0; side < 4; side++)
            {
                float half = side < 2 ? _hx : _hz;
                Grime(side, half, full, hangar);
                if (hangar) { Ribs(side, half, top); continue; }
                Skirt(side, half);
                if (!tower) Quoins(side, half, full, trim);
                if (!house)
                    for (int s = 1; s <= _b.Storeys - (_b.Ruined ? 1 : 0); s++)
                        On(side, trim, -half - 0.05f, half + 0.05f, s * h - 0.22f, s * h - 0.04f, 0f, 0.05f);
                if (!tower) continue;
                int cells = Mathf.RoundToInt(half * 2f / CityBuilding.Cell);
                for (int c = 0; c <= cells; c++)
                {
                    float s = Mathf.Clamp((c - cells * 0.5f) * CityBuilding.Cell, -half + 0.15f, half - 0.15f);
                    On(side, CityMat.Concrete, s - 0.15f, s + 0.15f, 0f, full, 0f, 0.09f);
                }
            }
            // Descentes d'eau aux coins de derrière.
            if (_b.Ruined) return;
            foreach (float s in new[] { -_hx + 0.12f, _hx - 0.12f })
            {
                On(1, CityMat.Zinc, s - 0.045f, s + 0.045f, 0.1f, top, 0.04f, 0.13f);
                if (house || hangar) On(0, CityMat.Zinc, s - 0.045f, s + 0.045f, 0.1f, top, 0.04f, 0.13f);
            }
        }

        /// <summary>Boue rejaillie au pied des murs, et coulures sous le toit.</summary>
        void Grime(int side, float half, float full, bool hangar)
        {
            float from = -half;
            foreach (var o in Doors(side))
            {
                On(side, CityMat.Grime, from, o.At - o.Width * 0.5f - 0.13f, -0.05f, 0.95f, 0.036f, 0.04f, shape: CityShape.Stain);
                from = o.At + o.Width * 0.5f + 0.13f;
            }
            On(side, CityMat.Grime, from, half, -0.05f, 0.95f, 0.036f, 0.04f, shape: CityShape.Stain);
            if (!_b.Ruined) On(side, CityMat.Grime, -half, half, full - (hangar ? 1.4f : 0.8f), full - 0.04f, 0.001f, 0.004f, shape: CityShape.Drip);
        }

        /// <summary>Chaînes d'angle : pierres longues et courtes en alternance.</summary>
        void Quoins(int side, float half, float full, CityMat stone)
        {
            const float tall = 0.3f;
            for (int i = 0; 0.5f + (i + 1) * tall < full - 0.22f; i++)
            {
                float w = i % 2 == 0 == side < 2 ? 0.46f : 0.27f, y = 0.5f + i * tall;
                On(side, stone, -half - 0.03f, -half + w, y + 0.01f, y + tall - 0.01f, 0f, 0.03f, true);
                On(side, stone, half - w, half + 0.03f, y + 0.01f, y + tall - 0.01f, 0f, 0.03f, true);
            }
        }

        void Window(CityOpening o, float a, float z, CityMat trim, CityMat paint, bool shutters, bool balconies, bool tower)
        {
            On(o.Side, trim, a - 0.18f, z + 0.18f, o.Bottom - 0.09f, o.Bottom, -0.02f, 0.11f, true);
            if (_rng.Chance(0.75f)) On(o.Side, CityMat.Grime, a - 0.16f, z + 0.16f, o.Bottom - 0.09f - _rng.Range(0.45f, 0.85f), o.Bottom - 0.09f, 0.036f, 0.04f, shape: CityShape.Drip);
            // Dormant, et deux battants ouverts vers l'intérieur.
            var frame = tower ? CityMat.Zinc : CityMat.PaintWhite;
            On(o.Side, frame, a, a + 0.05f, o.Bottom, o.Top, -0.15f, -0.08f, true);
            On(o.Side, frame, z - 0.05f, z, o.Bottom, o.Top, -0.15f, -0.08f, true);
            On(o.Side, frame, a, z, o.Top - 0.05f, o.Top, -0.15f, -0.08f, true);
            On(o.Side, frame, a, z, o.Bottom, o.Bottom + 0.04f, -0.15f, -0.08f, true);
            if (_rng.Chance(0.7f))
                foreach (float s in new[] { a + 0.02f, z - 0.05f })
                {
                    float y0 = o.Bottom + 0.05f, y1 = o.Top - 0.06f, far = -0.16f - 0.62f;
                    On(o.Side, frame, s, s + 0.03f, y0, y0 + 0.07f, far, -0.16f, true, true);
                    On(o.Side, frame, s, s + 0.03f, y1 - 0.07f, y1, far, -0.16f, true, true);
                    On(o.Side, frame, s, s + 0.03f, y0, y1, far, far + 0.07f, true, true);
                    On(o.Side, CityMat.Glass, s + 0.01f, s + 0.02f, y0 + 0.07f, y1 - 0.07f, far + 0.07f, -0.16f, true, true);
                }
            bool balcony = balconies && o.Side < 2 && o.Storey > 0 && _rng.Chance(0.4f);
            if (balcony) Balcony(o, a, z);
            else if (o.Storey > 0 && !tower && _rng.Chance(0.1f)) Conditioner(o, z);
            if (!shutters) return;
            foreach (int k in new[] { -1, 1 })
            {
                if (_rng.Chance(0.07f)) continue; // arraché
                float w = o.Width * 0.5f - 0.02f, s0 = k < 0 ? a - 0.05f - w : z + 0.05f, roll = _rng.Chance(0.06f) ? k * 5f : 0f;
                On(o.Side, paint, s0, s0 + w, o.Bottom, o.Top, 0.04f, 0.075f, roll: roll);
                if (roll != 0f) continue;
                foreach (float y in new[] { o.Bottom + 0.14f, o.Top - 0.26f }) On(o.Side, paint, s0 + 0.03f, s0 + w - 0.03f, y, y + 0.1f, 0.075f, 0.1f, true);
                for (int i = 1; i < 5; i++) On(o.Side, CityMat.Dark, s0 + w * i / 5f - 0.004f, s0 + w * i / 5f + 0.004f, o.Bottom, o.Top, 0.075f, 0.077f, true);
            }
        }

        void Door(CityOpening o, float a, float z, CityMat paint, bool house)
        {
            On(o.Side, CityMat.Concrete, a - 0.15f, z + 0.15f, -0.02f, 0.03f, -0.25f, 0.3f, true);
            // Deux battants ouverts, plaqués dedans contre le mur : ils ne cachent personne et ne barrent rien.
            foreach (float s in new[] { a - 0.7f, z + 0.02f })
            {
                On(o.Side, paint, s, s + 0.68f, 0.03f, o.Top - 0.02f, -0.31f, -0.265f, false, true);
                On(o.Side, paint, s + 0.1f, s + 0.58f, 1.15f, o.Top - 0.15f, -0.32f, -0.31f, true, true);
                On(o.Side, paint, s + 0.1f, s + 0.58f, 0.15f, 0.95f, -0.32f, -0.31f, true, true);
                On(o.Side, CityMat.Zinc, s < o.At ? s + 0.04f : s + 0.56f, s < o.At ? s + 0.12f : s + 0.64f, 1.02f, 1.05f, -0.37f, -0.31f, true, true);
            }
            if (o.Side != 0) return;
            if (house)
            {
                // Petit auvent de tuiles sur deux consoles.
                On(0, CityMat.Roof, a - 0.35f, z + 0.35f, o.Top + 0.32f, o.Top + 0.42f, 0f, 0.8f);
                foreach (float c in new[] { a - 0.2f, z + 0.12f }) On(0, CityMat.Wood, c, c + 0.08f, o.Top + 0.02f, o.Top + 0.32f, 0f, 0.55f, true);
            }
            else On(0, CityMat.Concrete, a - 0.4f, z + 0.4f, o.Top + 0.25f, o.Top + 0.39f, 0f, 1f);
            // Lanterne et numéro.
            On(0, CityMat.Dark, z + 0.25f, z + 0.41f, 1.85f, 2.13f, 0f, 0.16f, true);
            On(0, CityMat.PaintBlue, a - 0.45f, a - 0.25f, 1.7f, 1.85f, 0f, 0.015f, true);
        }

        void Balcony(CityOpening o, float a, float z)
        {
            float y = o.Bottom - 0.1f, s0 = a - 0.25f, s1 = z + 0.25f, reach = 0.75f;
            On(o.Side, CityMat.Concrete, s0, s1, y - 0.14f, y, 0f, reach);
            On(o.Side, CityMat.Dark, s0, s1, y + 0.95f, y + 1f, reach - 0.05f, reach);
            On(o.Side, CityMat.Dark, s0, s1, y + 0.08f, y + 0.11f, reach - 0.04f, reach - 0.01f, true);
            foreach (float s in new[] { s0, s1 - 0.04f })
            {
                On(o.Side, CityMat.Dark, s, s + 0.04f, y + 0.95f, y + 1f, 0f, reach, true);
                On(o.Side, CityMat.Dark, s, s + 0.04f, y, y + 1f, reach - 0.045f, reach - 0.005f);
            }
            for (float s = s0 + 0.13f; s < s1 - 0.08f; s += 0.13f) On(o.Side, CityMat.Dark, s, s + 0.016f, y, y + 0.95f, reach - 0.033f, reach - 0.017f, true);
        }

        void Conditioner(CityOpening o, float z)
        {
            float y = o.Bottom - 0.75f, s = z - 0.75f;
            On(o.Side, CityMat.PaintWhite, s, s + 0.8f, y, y + 0.55f, 0.06f, 0.36f);
            On(o.Side, CityMat.Dark, s + 0.08f, s + 0.5f, y + 0.07f, y + 0.48f, 0.36f, 0.37f, true);
        }

        /// <summary>Porte coulissante du hangar, garée à côté de l'ouverture, sur son rail.</summary>
        void Sliding(CityOpening o, float z)
        {
            On(o.Side, CityMat.Zinc, o.At - 1.6f, z + 3f, o.Top + 0.16f, o.Top + 0.26f, 0.02f, 0.14f);
            float half = o.Side < 2 ? _hx : _hz;
            if (z + 2.95f > half) return;
            foreach (var w in _b.Openings) if (w.Side == o.Side && w.At + w.Width * 0.5f > z + 0.1f && w.At - w.Width * 0.5f < z + 3f) return; // jamais devant une fenêtre
            On(o.Side, CityMat.MetalGreen, z + 0.16f, z + 2.95f, 0.05f, o.Top + 0.16f, 0.06f, 0.12f);
            foreach (float y in new[] { 0.3f, 1.7f, 3.1f }) On(o.Side, CityMat.Zinc, z + 0.16f, z + 2.95f, y, y + 0.1f, 0.12f, 0.15f, true);
        }

        /// <summary>Nervures de la tôle.</summary>
        void Ribs(int side, float half, float top)
        {
            for (float s = -half + 0.25f; s < half - 0.1f; s += 0.5f)
            {
                bool free = true;
                foreach (var o in _b.Openings) free &= o.Side != side || Mathf.Abs(o.At - s) > o.Width * 0.5f + 0.2f;
                if (free) On(side, _b.WallMat, s - 0.05f, s + 0.05f, 0f, top, 0f, 0.035f, true);
            }
        }

        /// <summary>Soubassement, interrompu aux portes.</summary>
        void Skirt(int side, float half)
        {
            float from = -half - 0.03f;
            foreach (var o in Doors(side))
            {
                On(side, CityMat.Concrete, from, o.At - o.Width * 0.5f - 0.13f, -0.3f, 0.5f, 0f, 0.03f);
                from = o.At + o.Width * 0.5f + 0.13f;
            }
            On(side, CityMat.Concrete, from, half + 0.03f, -0.3f, 0.5f, 0f, 0.03f);
        }

        /// <summary>Portes et portails de ce côté, de gauche à droite.</summary>
        List<CityOpening> Doors(int side)
        {
            var doors = new List<CityOpening>();
            foreach (var o in _b.Openings) if (o.Side == side && o.Storey == 0 && o.Kind != OpeningKind.Window) doors.Add(o);
            doors.Sort((x, y) => x.At.CompareTo(y.At));
            return doors;
        }

        // ---------- Toits ----------

        void Tops()
        {
            float top = _b.Storeys * _b.StoreyHeight;
            if (_b.Ruined) return;
            if (!_b.FlatRoof)
            {
                float rise = _b.RoofRise;
                bool house = _b.Kind == BuildingKind.House;
                foreach (int k in new[] { -1, 1 })
                {
                    float z = k * (_hz + 0.44f);
                    Box(CityMat.Zinc, -_hx - 0.42f, _hx + 0.42f, top - 0.04f, top + 0.09f, z - 0.07f, z + 0.07f); // gouttière
                }
                if (!house) return;
                Box(CityMat.Roof, -_hx - 0.42f, _hx + 0.42f, top + rise - 0.06f, top + rise + 0.07f, -0.13f, 0.13f); // faîtage
                int stacks = _rng.Int(1, 2);
                for (int i = 0; i < stacks; i++)
                {
                    float x = (i == 0 ? 1f : -1f) * (_hx - _rng.Range(0.7f, 1.4f)), z = _rng.Range(-0.5f, 0.5f), y = top + rise + 0.75f;
                    Box(CityMat.Brick, x - 0.32f, x + 0.32f, top + rise * 0.55f, y, z - 0.26f, z + 0.26f);
                    Box(CityMat.Concrete, x - 0.39f, x + 0.39f, y, y + 0.09f, z - 0.33f, z + 0.33f);
                    foreach (float p in new[] { -0.15f, 0.15f }) Box(CityMat.Roof, x + p - 0.09f, x + p + 0.09f, y + 0.09f, y + 0.4f, z - 0.09f, z + 0.09f, true);
                }
                return;
            }
            // Couvertine de l'acrotère.
            float c = top + 1f;
            Box(CityMat.Zinc, -_hx - 0.05f, _hx + 0.05f, c, c + 0.05f, -_hz - 0.05f, -_hz + CityBuilding.Wall + 0.04f);
            Box(CityMat.Zinc, -_hx - 0.05f, _hx + 0.05f, c, c + 0.05f, _hz - CityBuilding.Wall - 0.04f, _hz + 0.05f);
            Box(CityMat.Zinc, -_hx - 0.05f, -_hx + CityBuilding.Wall + 0.04f, c, c + 0.05f, -_hz, _hz);
            Box(CityMat.Zinc, _hx - CityBuilding.Wall - 0.04f, _hx + 0.05f, c, c + 0.05f, -_hz, _hz);
            // Antenne dans un coin, loin de l'escalier.
            float ax = _hx - 0.5f, az = -_hz + 0.5f, tall = _rng.Range(2.5f, 4.5f);
            Box(CityMat.Zinc, ax - 0.025f, ax + 0.025f, top, top + tall, az - 0.025f, az + 0.025f);
            for (int i = 0; i < 5; i++)
                Box(CityMat.Zinc, ax - 0.5f + i * 0.05f, ax + 0.5f - i * 0.05f, top + tall - 0.1f - i * 0.16f, top + tall - 0.08f - i * 0.16f, az - 0.01f, az + 0.01f, true);
        }

        // ---------- Intérieurs ----------

        void Rooms()
        {
            if (_b.Kind == BuildingKind.Hangar) return;
            var lining = _rng.Pick(CityMat.Paper, CityMat.PlasterCream, CityMat.PlasterRose, CityMat.Paper);
            foreach (var w in _b.Walls) On(w.side, lining, w.s0, w.s1, w.y0, w.y1, -CityBuilding.Wall - 0.012f, -CityBuilding.Wall, false, true);
            var floor = _b.Kind == BuildingKind.House ? CityMat.Planks : _rng.Pick(CityMat.Planks, CityMat.Tiling, CityMat.Tiling);
            float x0 = -_hx + CityBuilding.Wall, z0 = -_hz + CityBuilding.Wall, h = _b.StoreyHeight;
            for (int s = 0; s < _b.Storeys; s++)
            {
                float y = s * h, back = s > 0 && _b.HasStairs ? _b.StairEdge : _hz - CityBuilding.Wall;
                Box(floor, x0, -x0, y, y + 0.008f, z0, back, false, true);
                bool open = _b.Ruined && s == _b.Storeys - 1;
                float lid = y + h - CityBuilding.Slab;
                if (!open) Box(CityMat.Trim, x0, -x0, lid - 0.01f, lid, z0, _b.HasStairs ? _b.StairEdge : -z0, false, true);
                if (_rng.Chance(0.6f) && !open)
                {
                    float w = _rng.Range(0.8f, 1.2f), rx = _rng.Range(-_hx + 2f, _hx - 2f), rz = (z0 + (_b.HasStairs ? _b.StairEdge : -z0)) * 0.5f;
                    Box(_rng.Pick(CityMat.PaintRed, CityMat.Rug, CityMat.Rug), rx - w, rx + w, y + 0.008f, y + 0.018f, rz - w * 0.65f, rz + w * 0.65f, true, true);
                }
                if (!open)
                {
                    // Plafonnier.
                    float lz = (z0 + (_b.HasStairs ? _b.StairEdge : -z0)) * 0.5f, ly = y + h - CityBuilding.Slab;
                    Box(CityMat.Dark, -0.01f, 0.01f, ly - 0.4f, ly, lz - 0.01f, lz + 0.01f, true, true);
                    Box(CityMat.PaintWhite, -0.17f, 0.17f, ly - 0.56f, ly - 0.38f, lz - 0.17f, lz + 0.17f, true, true, CityShape.Taper);
                }
            }
            // Plinthes, et ce qui s'accroche aux murs : cadres, rideaux et radiateurs près des fenêtres. Rien n'avance de plus de 12 cm.
            float inner = -CityBuilding.Wall;
            foreach (var w in _b.Walls)
            {
                int storey = Mathf.RoundToInt(w.y0 / h);
                if (Mathf.Abs(w.y0 - storey * h) > 0.01f) continue;
                On(w.side, CityMat.Trim, w.s0, w.s1, w.y0, w.y0 + 0.1f, inner - 0.03f, inner - 0.012f, true, true);
                bool steps = w.side == 1 || w.side == 2; // volée de l'escalier
                if (w.s1 - w.s0 < 1.5f || w.y1 - w.y0 < 2.5f || (steps && _b.HasStairs) || !_rng.Chance(0.6f)) continue;
                float at = _rng.Range(w.s0 + 0.6f, w.s1 - 0.6f), half = _rng.Range(0.18f, 0.34f), up = w.y0 + 1.6f, tall = _rng.Range(0.18f, 0.28f);
                On(w.side, CityMat.Wood, at - half, at + half, up - tall, up + tall, inner - 0.035f, inner - 0.012f, true, true);
                On(w.side, _rng.Pick(CityMat.Paper, CityMat.PaintBlue, CityMat.PlasterRose, CityMat.Hay), at - half + 0.04f, at + half - 0.04f, up - tall + 0.04f, up + tall - 0.04f, inner - 0.038f, inner - 0.035f, true, true);
            }
            var cloth = _rng.Pick(CityMat.Rug, CityMat.Hay, CityMat.Sandbag);
            bool curtains = _b.Kind != BuildingKind.Tower && _rng.Chance(0.7f);
            foreach (var o in _b.Openings)
            {
                if (o.Broken || o.Kind != OpeningKind.Window) continue;
                float a = o.At - o.Width * 0.5f, z = o.At + o.Width * 0.5f;
                if (curtains && _rng.Chance(0.75f))
                {
                    On(o.Side, CityMat.Dark, a - 0.4f, z + 0.4f, o.Top + 0.1f, o.Top + 0.125f, inner - 0.09f, inner - 0.065f, true, true);
                    foreach (float s in new[] { a - 0.36f, z + 0.02f })
                        for (int i = 0; i < 4; i++) On(o.Side, cloth, s + i * 0.085f, s + i * 0.085f + 0.08f, o.Bottom - 0.5f, o.Top + 0.1f, inner - (i % 2 == 0 ? 0.1f : 0.08f), inner - 0.04f, false, true);
                }
                if (!_rng.Chance(0.6f)) continue;
                float foot = o.Bottom - 0.88f;
                for (int i = 0; i < 9; i++) On(o.Side, CityMat.PaintWhite, o.At - 0.5f + i * 0.11f, o.At - 0.5f + i * 0.11f + 0.085f, foot, foot + 0.6f, inner - 0.12f, inner - 0.04f, true, true);
                On(o.Side, CityMat.PaintWhite, o.At - 0.5f, o.At + 0.465f, foot + 0.06f, foot + 0.1f, inner - 0.1f, inner - 0.05f, true, true);
            }
            foreach (var p in _b.Pieces)
                if (p.Indoor && p.Solid && p.Mat == CityMat.PlasterGrey)
                    Box(CityMat.Trim, p.Center.x - p.Size.x * 0.5f - 0.018f, p.Center.x + p.Size.x * 0.5f + 0.018f, p.Center.y - p.Size.y * 0.5f, p.Center.y - p.Size.y * 0.5f + 0.1f, p.Center.z - p.Size.z * 0.5f, p.Center.z + p.Size.z * 0.5f + 0.018f, true, true);
            foreach (var p in _b.Pieces)
                if (p.Mat == CityMat.Wood && p.Indoor && p.Solid) Front(p);
        }

        /// <summary>Devant d'un meuble : tiroirs, ou étagères garnies.</summary>
        void Front(in CityPiece p)
        {
            float into = p.Center.x > 0f ? -1f : 1f, face = p.Center.x + into * p.Size.x * 0.5f;
            float y0 = p.Center.y - p.Size.y * 0.5f, y1 = p.Center.y + p.Size.y * 0.5f, z0 = p.Center.z - p.Size.z * 0.5f, z1 = p.Center.z + p.Size.z * 0.5f;
            void Slab(CityMat m, float a, float b, float c, float d, float depth)
            {
                float q = face + into * depth;
                Box(m, Mathf.Min(face, q), Mathf.Max(face, q), a, b, c, d, true, true);
            }
            if (p.Size.y > 1.2f)
            {
                Slab(CityMat.Dark, y0 + 0.08f, y1 - 0.05f, z0 + 0.05f, z1 - 0.05f, 0.004f);
                int rows = 5;
                for (int r = 0; r < rows; r++)
                {
                    float y = y0 + 0.08f + r * (p.Size.y - 0.13f) / rows;
                    Slab(CityMat.Wood, y - 0.025f, y, z0 + 0.03f, z1 - 0.03f, 0.03f);
                    for (float z = z0 + 0.08f; z < z1 - 0.12f;)
                    {
                        float w = _rng.Range(0.03f, 0.08f);
                        if (_rng.Chance(0.8f)) Slab(_rng.Pick(CityMat.PaintRed, CityMat.PaintBlue, CityMat.PaintGreen, CityMat.Paper, CityMat.Rug), y, y + _rng.Range(0.18f, 0.28f), z, z + w - 0.005f, 0.02f);
                        z += w;
                    }
                }
                return;
            }
            Box(CityMat.Planks, p.Center.x - p.Size.x * 0.5f - 0.03f, p.Center.x + p.Size.x * 0.5f + 0.03f, y1, y1 + 0.03f, z0 - 0.03f, z1 + 0.03f, true, true);
            for (int r = 0; r < 3; r++)
                for (int k = 0; k < 2; k++)
                {
                    float dy = (p.Size.y - 0.1f) / 3f, dz = p.Size.z * 0.5f, y = y0 + 0.07f + r * dy, z = z0 + k * dz;
                    Slab(CityMat.Planks, y, y + dy - 0.03f, z + 0.03f, z + dz - 0.03f, 0.018f);
                    Slab(CityMat.Zinc, y + dy * 0.45f, y + dy * 0.45f + 0.02f, z + dz * 0.5f - 0.05f, z + dz * 0.5f + 0.05f, 0.035f);
                }
        }

        // ---------- Objets de rue ----------

        /// <summary>L'habillage remplace l'apparence d'origine (les collisions restent celles des pièces).</summary>
        public static bool Replaces(PropKind kind) => kind == PropKind.Car || kind == PropKind.Van || kind == PropKind.Barrier || kind == PropKind.Sandbags;

        public static List<CityPiece> Of(CityProp p)
        {
            var d = new CityDetail { _rng = new CityRandom(SeedOf(p.Ground.Center)) };
            switch (p.Kind)
            {
                case PropKind.Car: d.Car(); break;
                case PropKind.Van: d.Van(); break;
                case PropKind.Barrier:
                    d.Box(CityMat.Concrete, -1.1f, 1.1f, -0.3f, 0.12f, -0.35f, 0.35f);
                    d.Box(CityMat.Concrete, -1.1f, 1.1f, 0.12f, 0.38f, -0.35f, 0.35f, shape: CityShape.Foot);
                    d.Box(CityMat.Concrete, -1.1f, 1.1f, 0.36f, 1f, -0.15f, 0.15f);
                    foreach (float x in new[] { -0.7f, 0.7f }) d.Box(CityMat.PaintRed, x - 0.18f, x + 0.18f, 0.62f, 0.78f, -0.156f, 0.156f, true);
                    break;
                case PropKind.Sandbags:
                    for (int row = 0; row < 4; row++)
                    {
                        float w = 2.45f - row * 0.12f, deep = (0.85f - row * 0.13f) * 0.5f, off = row % 2 * 0.12f - 0.06f, bag = w / (5 - row % 2);
                        for (float x = off - w * 0.5f; x < off + w * 0.5f - 0.1f; x += bag)
                            d.Box(CityMat.Sandbag, x + 0.01f, x + bag - 0.01f, row * 0.27f - (row == 0 ? 0.25f : 0.02f), row * 0.27f + 0.28f, -deep + d._rng.Range(-0.03f, 0.03f), deep + d._rng.Range(-0.03f, 0.03f),
                                shape: CityShape.Pillow, euler: new Vector3(0f, d._rng.Range(-4f, 4f), d._rng.Range(-3f, 3f)));
                    }
                    break;
                case PropKind.Container:
                    var skin = p.Pieces[0].Mat;
                    for (float x = -2.8f; x < 2.9f; x += 0.28f)
                        foreach (int k in new[] { -1, 1 }) d.Box(skin, x - 0.07f, x + 0.07f, 0.2f, 2.4f, k > 0 ? 1.25f : -1.285f, k > 0 ? 1.285f : -1.25f, true);
                    foreach (float x in new[] { -3f, 2.9f })
                        foreach (float z in new[] { -1.29f, 1.19f }) d.Box(CityMat.Dark, x, x + 0.1f, 0f, 2.55f, z, z + 0.1f);
                    break;
                case PropKind.Crates:
                    foreach (var c in p.Pieces) d.Battens(c);
                    break;
            }
            return d._out;
        }

        void Battens(in CityPiece c)
        {
            Vector3 lo = c.Center - c.Size * 0.5f, hi = c.Center + c.Size * 0.5f;
            const float w = 0.09f, t = 0.022f;
            foreach (float z in new[] { lo.z - t, hi.z })
            {
                Box(CityMat.Planks, lo.x, hi.x, hi.y - w, hi.y, z, z + t, true);
                Box(CityMat.Planks, lo.x, hi.x, Mathf.Max(lo.y, 0.02f), Mathf.Max(lo.y, 0.02f) + w, z, z + t, true);
                Box(CityMat.Planks, lo.x, lo.x + w, lo.y, hi.y, z, z + t, true);
                Box(CityMat.Planks, hi.x - w, hi.x, lo.y, hi.y, z, z + t, true);
            }
            foreach (float x in new[] { lo.x - t, hi.x })
            {
                Box(CityMat.Planks, x, x + t, hi.y - w, hi.y, lo.z, hi.z, true);
                Box(CityMat.Planks, x, x + t, lo.y, hi.y, lo.z, lo.z + w, true);
                Box(CityMat.Planks, x, x + t, lo.y, hi.y, hi.z - w, hi.z, true);
            }
        }

        void Wheels(float x, float z, float r)
        {
            foreach (float sx in new[] { -x, x })
                foreach (float sz in new[] { -z, z })
                {
                    Box(CityMat.Dark, sx - r, sx + r, 0f, 2f * r, sz - 0.11f, sz + 0.11f, shape: CityShape.Wheel);
                    Box(CityMat.Zinc, sx - r * 0.55f, sx + r * 0.55f, r * 0.45f, r * 1.55f, sz - 0.12f, sz + 0.12f, true, shape: CityShape.Wheel);
                }
        }

        CityMat CarPaint() => _rng.Pick(CityMat.PaintBlue, CityMat.PaintRed, CityMat.PaintWhite, CityMat.PaintGreen, CityMat.Zinc, CityMat.MetalRust);

        void Car()
        {
            var paint = CarPaint();
            Wheels(1.32f, 0.8f, 0.32f);
            Box(CityMat.Dark, -2.05f, 2.05f, 0.2f, 0.36f, -0.82f, 0.82f);
            Box(paint, -2.12f, 2.12f, 0.34f, 0.68f, -0.9f, 0.9f);
            Box(paint, -2.1f, 2.08f, 0.66f, 0.9f, -0.89f, 0.89f, shape: CityShape.Bevel);
            Box(CityMat.CarGlass, -1.42f, 0.88f, 0.88f, 1.36f, -0.8f, 0.8f, shape: CityShape.Taper);
            Box(paint, -1.08f, 0.54f, 1.34f, 1.41f, -0.6f, 0.6f, shape: CityShape.Bevel);
            Box(paint, -0.32f, -0.24f, 0.88f, 1.36f, -0.74f, 0.74f, true); // montant
            foreach (float x in new[] { -2.2f, 2.05f }) Box(CityMat.Dark, x, x + 0.15f, 0.32f, 0.52f, -0.86f, 0.86f);
            foreach (float z in new[] { -0.8f, 0.52f })
            {
                Box(CityMat.PaintWhite, 2.09f, 2.13f, 0.58f, 0.74f, z, z + 0.28f, true);
                Box(CityMat.PaintRed, -2.14f, -2.1f, 0.58f, 0.74f, z, z + 0.28f, true);
            }
            foreach (float z in new[] { -0.905f, 0.9f })
                foreach (float x in new[] { -0.85f, 0.1f, 0.95f }) Box(CityMat.Dark, x, x + 0.012f, 0.36f, 0.86f, z, z + 0.005f, true); // portes
            foreach (float z in new[] { -1.02f, 0.88f }) Box(CityMat.Dark, 0.68f, 0.82f, 0.9f, 1.04f, z, z + 0.14f, true); // rétroviseurs
        }

        void Van()
        {
            var paint = CarPaint();
            Wheels(1.95f, 0.95f, 0.36f);
            Box(CityMat.Dark, -2.95f, 2.8f, 0.22f, 0.42f, -1f, 1f);
            Box(paint, -3f, 1.75f, 0.4f, 2.3f, -1.07f, 1.07f);
            Box(paint, -2.95f, 1.7f, 2.28f, 2.38f, -1.02f, 1.02f, shape: CityShape.Bevel);
            Box(paint, 1.7f, 2.9f, 0.4f, 1.2f, -1.03f, 1.03f, shape: CityShape.Bevel);
            Box(CityMat.CarGlass, 0.9f, 2.6f, 1.2f, 2.05f, -1f, 1f, shape: CityShape.Taper);
            Box(CityMat.CarGlass, 0.95f, 1.6f, 1.3f, 1.95f, -1.075f, 1.075f, true);
            foreach (float x in new[] { -3.08f, 2.84f }) Box(CityMat.Dark, x, x + 0.15f, 0.36f, 0.6f, -1.03f, 1.03f);
            foreach (float z in new[] { -0.95f, 0.65f })
            {
                Box(CityMat.PaintWhite, 2.88f, 2.92f, 0.75f, 0.95f, z, z + 0.3f, true);
                Box(CityMat.PaintRed, -3.02f, -2.98f, 0.8f, 1.15f, z, z + 0.16f, true);
            }
            foreach (float z in new[] { -1.076f, 1.07f }) foreach (float x in new[] { -1.4f, 0.8f, 1.72f }) Box(CityMat.Dark, x, x + 0.014f, 0.45f, 2.2f, z, z + 0.006f, true);
            Box(CityMat.Dark, -3.006f, -3f, 0.45f, 2.2f, -0.008f, 0.008f, true);
        }

        // ---------- Rues ----------

        /// <summary>Marques au sol et lampadaires des rues goudronnées (repère de la ville).</summary>
        public static List<CityPiece> Streets(CityPlan plan)
        {
            var d = new CityDetail { _rng = new CityRandom(plan.Seed ^ 0x2c1b) };
            if (!plan.Paved) return d._out;
            const float reach = CityTerrain.Buildable;
            foreach (var street in plan.Streets)
            {
                bool Crossing(float along, float margin)
                {
                    if (plan.StreetEnds(street.Point(along, 0f)) || plan.StreetEnds(street.Point(along - 3f, 0f)) || plan.StreetEnds(street.Point(along + 3f, 0f))) return true;
                    foreach (var o in plan.Streets) if (o.AlongX != street.AlongX && Mathf.Abs(o.At - along) < CityStreet.HalfRoad + margin) return true;
                    return false;
                }
                for (float s = -reach; s < reach - 3f; s += 6f)
                    if (!Crossing(s + 1.5f, 3f)) d.Paint(plan, street, s, s + 3f, 0f, 0.07f);
                // Bordures de trottoir.
                for (float s = -reach; s < reach - 2f; s += 2f)
                    if (!Crossing(s + 1f, 1f))
                        foreach (int k in new[] { -1, 1 }) d.Paint(plan, street, s + 0.01f, s + 1.99f, k * (CityStreet.HalfRoad + 0.04f), 0.08f, CityMat.Trim, 0.2f, -0.03f, false);
                int post = 0;
                for (float s = -reach + 9f; s < reach - 6f; s += 24f, post++)
                {
                    if (Crossing(s, 3f)) continue;
                    float aside = (post % 2 == 0 ? 1f : -1f) * (CityStreet.HalfRoad + 0.35f);
                    var at = street.Point(s, aside);
                    if (d.Near(plan, at)) continue;
                    d.Lamp(at, plan.Terrain.Height(at.x, at.y), street.AlongX, aside > 0f ? -1f : 1f);
                }
            }
            return d._out;
        }

        bool Near(CityPlan plan, Vector2 p)
        {
            foreach (var b in plan.Buildings) if (b.Ground.Distance(p) < 0.9f) return true;
            foreach (var o in plan.Props) if (o.Ground.Distance(p) < 0.5f) return true;
            foreach (var s in plan.Shelters) if (s.Distance(p) < 1f) return true;
            foreach (var t in plan.Trees) if ((new Vector2(t.Position.x, t.Position.z) - p).sqrMagnitude < 2f) return true;
            return false;
        }

        void Paint(CityPlan plan, CityStreet street, float from, float to, float aside, float half, CityMat mat = CityMat.PaintWhite, float thick = 0.02f, float lift = 0.006f, bool fine = true)
        {
            Vector2 a = street.Point(from, aside), b = street.Point(to, aside);
            float ya = plan.Terrain.Height(a.x, a.y), yb = plan.Terrain.Height(b.x, b.y), length = to - from;
            var m = (a + b) * 0.5f;
            // Le sol se courbe entre les deux bouts : posée au plus haut des trois points.
            float bump = Mathf.Max(0f, plan.Terrain.Height(m.x, m.y) - (ya + yb) * 0.5f), tilt = Mathf.Atan2(yb - ya, length) * Mathf.Rad2Deg;
            _out.Add(new CityPiece(mat, new Vector3(m.x, (ya + yb) * 0.5f + bump + lift, m.y),
                street.AlongX ? new Vector3(length, thick, half * 2f) : new Vector3(half * 2f, thick, length),
                street.AlongX ? new Vector3(0f, 0f, tilt) : new Vector3(-tilt, 0f, 0f), solid: false, fine: fine));
        }

        void Lamp(Vector2 p, float y, bool alongX, float toRoad)
        {
            const float tall = 5.2f, arm = 1.3f;
            Box(CityMat.Dark, p.x - 0.1f, p.x + 0.1f, y - 0.2f, y + 0.5f, p.y - 0.1f, p.y + 0.1f);
            // Le seul habillage qui arrête : on ne traverse pas un lampadaire.
            _out.Add(new CityPiece(CityMat.Dark, new Vector3(p.x, y + tall * 0.5f, p.y), new Vector3(0.1f, tall, 0.1f)));
            Vector2 way = alongX ? new Vector2(0f, toRoad) : new Vector2(toRoad, 0f), end = p + way * arm;
            Box(CityMat.Dark, Mathf.Min(p.x, end.x) - 0.03f, Mathf.Max(p.x, end.x) + 0.03f, y + tall - 0.06f, y + tall, Mathf.Min(p.y, end.y) - 0.03f, Mathf.Max(p.y, end.y) + 0.03f);
            Box(CityMat.Zinc, end.x - 0.17f, end.x + 0.17f, y + tall - 0.12f, y + tall + 0.02f, end.y - 0.17f, end.y + 0.17f);
        }
    }
}
