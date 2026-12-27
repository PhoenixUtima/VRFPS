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

        public static int SeedOf(Vector2 p) => unchecked((int)(Mathf.RoundToInt(p.x * 10f) * 73856093 ^ Mathf.RoundToInt(p.y * 10f) * 19349663));

        void Box(CityMat mat, float x0, float x1, float y0, float y1, float z0, float z1, bool fine = false, bool indoor = false, CityShape shape = CityShape.Box, Vector3 euler = default, CityPart part = CityPart.None)
        {
            if (x1 - x0 < 0.002f || y1 - y0 < 0.002f || z1 - z0 < 0.002f) return;
            _out.Add(new CityPiece(mat, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0), euler, solid: false, shape: shape, indoor: indoor, fine: fine, part: part));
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

        /// <summary>Pièce modelée accrochée à une façade, mêmes cotes que <see cref="On"/>. <paramref name="mirror"/> : retournée le long du mur.</summary>
        void Kit(int side, CityPart part, CityMat mat, float s0, float s1, float y0, float y1, float d0, float d1, CityMat second = CityMat.PaintWhite, bool fine = true, bool indoor = false, bool mirror = false, float roll = 0f)
        {
            float s = (s0 + s1) * 0.5f, d = (d0 + d1) * 0.5f, y = (y0 + y1) * 0.5f;
            var at = side == 0 ? new Vector3(s, y, -_hz - d) : side == 1 ? new Vector3(s, y, _hz + d) : side == 2 ? new Vector3(-_hx - d, y, s) : new Vector3(_hx + d, y, s);
            // Fond et gauche : le sens du mur est retourné par le quart ou le demi-tour.
            bool back = side == 1 || side == 2;
            _out.Add(new CityPiece(mat, at, new Vector3(s1 - s0, y1 - y0, d1 - d0), new Vector3(0f, side == 0 ? 0f : side == 1 ? 180f : side == 2 ? 90f : 270f, back ? -roll : roll),
                solid: false, shape: CityShape.Kit, indoor: indoor, fine: fine, part: part, second: second, mirror: mirror != back));
        }

        /// <summary>Longue pièce modelée, en morceaux de la longueur du modèle à peu près.</summary>
        void Run(int side, CityPart part, CityMat mat, float s0, float s1, float each, float y0, float y1, float d0, float d1, bool fine = true, bool indoor = false)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / each));
            float w = (s1 - s0) / n;
            for (int i = 0; i < n; i++) Kit(side, part, mat, s0 + i * w, s0 + (i + 1) * w, y0, y1, d0, d1, fine: fine, indoor: indoor);
        }

        // ---------- Bâtiments ----------

        public static List<CityPiece> Of(CityBuilding b)
        {
            var d = new CityDetail { _b = b, _rng = new CityRandom(SeedOf(b.Ground.Center)), _hx = b.Ground.Half.x, _hz = b.Ground.Half.y };
            d.Facades();
            d.Tops();
            d.Rooms();
            d._rng = new CityRandom(SeedOf(b.Ground.Center) ^ 0x71c3); // à part : le reste garde son tirage
            d.Extras();
            d._rng = new CityRandom(SeedOf(b.Ground.Center) ^ 0x2e95);
            d.Peels();
            return d._out;
        }

        static (CityMat trim, CityMat paint) Palette(CityRandom rng) =>
            (rng.Pick(CityMat.Trim, CityMat.Trim, CityMat.Concrete), rng.Pick(CityMat.PaintBlue, CityMat.PaintGreen, CityMat.PaintRed, CityMat.PaintWhite, CityMat.Wood));

        /// <summary>Encadrements et peinture (volets, portes) de ce bâtiment : ses premiers tirages.</summary>
        public static (CityMat trim, CityMat paint) Palette(CityBuilding b) => Palette(new CityRandom(SeedOf(b.Ground.Center)));

        void Facades()
        {
            bool house = _b.Kind == BuildingKind.House, hangar = _b.Kind == BuildingKind.Hangar, tower = _b.Kind == BuildingKind.Tower;
            var (trim, paint) = Palette(_rng);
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
                        Kit(side, CityPart.Course, trim, -half - 0.045f, half + 0.045f, s * h - 0.23f, s * h - 0.03f, 0f, 0.09f, fine: false);
                if (!tower) continue;
                int cells = Mathf.RoundToInt(half * 2f / CityBuilding.Cell);
                for (int c = 0; c <= cells; c++)
                {
                    float s = Mathf.Clamp((c - cells * 0.5f) * CityBuilding.Cell, -half + 0.15f, half - 0.15f);
                    On(side, CityMat.Concrete, s - 0.15f, s + 0.15f, 0f, full, 0f, 0.09f);
                }
            }
            // Murs arrachés du dernier étage, là où le mur s'arrête à ciel ouvert.
            if (_b.Ruined)
                foreach (var w in _b.Walls)
                    if (w.y1 > full + 0.2f && w.s1 - w.s0 > 0.25f)
                        Run(w.side, CityPart.Jagged, _b.WallMat, w.s0, w.s1, 1.1f, w.y1 - 0.03f, w.y1 + 0.16f + 0.14f * Mathf.Abs(Mathf.Sin(w.s0 * 7f + w.side)), -CityBuilding.Wall, 0f);
            // Descentes d'eau aux coins de derrière.
            if (_b.Ruined) return;
            foreach (float s in new[] { -_hx + 0.12f, _hx - 0.12f })
            {
                Pipe(1, s, top);
                if (house || hangar) Pipe(0, s, top);
            }
        }

        /// <summary>Descente d'eau : de loin une simple boîte, de près le tuyau et ses colliers, étage par étage.</summary>
        void Pipe(int side, float s, float top)
        {
            On(side, CityMat.Zinc, s - 0.027f, s + 0.027f, 0.1f, top, 0.048f, 0.1f);
            int n = Mathf.Max(1, Mathf.RoundToInt((top - 0.1f) / 3f));
            float tall = (top - 0.1f) / n;
            for (int i = 0; i < n; i++) Kit(side, CityPart.Downspout, CityMat.Zinc, s - 0.07f, s + 0.07f, 0.1f + i * tall, 0.1f + (i + 1) * tall, 0f, 0.14f);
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

        // ---------- Enduit tombé ----------

        /// <summary>Côté d'une plaque (m) : la brique de l'image y est à sa vraie taille.</summary>
        const float PeelSide = 2.5f;

        /// <summary>Ville abandonnée (choix 12A et 13A du joueur) : l'enduit tombe par plaques, jusqu'à la brique, dehors et chez les gens. Chaque maison à son point.</summary>
        void Peels()
        {
            if (_b.Kind == BuildingKind.Hangar) return;
            bool coated = _b.WallMat == CityMat.PlasterCream || _b.WallMat == CityMat.PlasterOchre || _b.WallMat == CityMat.PlasterGrey, tower = _b.Kind == BuildingKind.Tower;
            float worn = _b.Ruined ? 1.6f : _rng.Range(0.35f, 1.35f), h = _b.StoreyHeight;
            for (int side = 0; side < 4; side++)
            {
                float half = side < 2 ? _hx : _hz;
                if (coated && !tower)
                {
                    int most = Mathf.RoundToInt(half * 2f * _b.Storeys * h / 13f * worn);
                    for (int i = 0; i < most; i++) Peel(side, _rng.Range(-half, half), _rng.Range(0f, _b.Storeys * h), 0f, _b.Storeys * h, false);
                }
                float inner = half - CityBuilding.Wall;
                for (int s = 0; s < _b.Storeys; s++)
                    for (int i = 0, n = Mathf.RoundToInt(inner * 2f / (tower ? 11f : 6f) * worn * _rng.Range(0.6f, 1.4f)); i < n; i++)
                        Peel(side, _rng.Range(-inner, inner), s * h + _rng.Range(0f, h), s * h, (s + 1) * h - CityBuilding.Slab, true);
            }
        }

        /// <summary>Une plaque, découpée par les ouvertures : un morceau par pan de mur touché.</summary>
        void Peel(int side, float at, float y, float low, float high, bool indoor)
        {
            float size = PeelSide * _rng.Range(0.88f, 1.12f), half = size * 0.5f;
            int look = _rng.Int(0, 3);
            bool flip = _rng.Chance(0.5f);
            if (look == 3) y = low + half; // celle du pied du mur
            foreach (var w in _b.Walls)
            {
                if (w.side != side) continue;
                float limit = (side < 2 ? _hx : _hz) - (indoor ? CityBuilding.Wall : 0f);
                float s0 = Mathf.Max(at - half, w.s0, -limit), s1 = Mathf.Min(at + half, w.s1, limit), y0 = Mathf.Max(y - half, w.y0, low), y1 = Mathf.Min(y + half, w.y1, high);
                if (s1 - s0 < 0.03f || y1 - y0 < 0.03f) continue;
                float U(float s) { float u = (s - at + half) / size; return (look % 2 + (flip ? 1f - u : u)) * 0.5f; }
                float V(float t) => (1 - look / 2 + (t - y + half) / size) * 0.5f; // l'image part d'en haut
                float d = indoor ? -CityBuilding.Wall - 0.0145f : 0.001f, face = side == 0 ? -_hz : side == 1 ? _hz : side == 2 ? -_hx : _hx, dir = side == 0 || side == 2 ? -1f : 1f;
                float c = face + dir * (d + 0.001f), sm = (s0 + s1) * 0.5f, ym = (y0 + y1) * 0.5f;
                _out.Add(new CityPiece(CityMat.Peel, side < 2 ? new Vector3(sm, ym, c) : new Vector3(c, ym, sm), side < 2 ? new Vector3(s1 - s0, y1 - y0, 0.002f) : new Vector3(0.002f, y1 - y0, s1 - s0),
                    solid: false, shape: CityShape.Peel, indoor: indoor, uv: new Vector4(U(s0), V(y0), U(s1), V(y1))));
            }
        }

        /// <summary>Chaînes d'angle : pierres longues et courtes en alternance.</summary>
        void Quoins(int side, float half, float full, CityMat stone)
        {
            const float tall = 0.3f;
            for (int i = 0; 0.5f + (i + 1) * tall < full - 0.22f; i++)
            {
                float w = i % 2 == 0 == side < 2 ? 0.46f : 0.27f, y = 0.5f + i * tall;
                Kit(side, CityPart.Quoin, stone, -half - 0.035f, -half + w, y + 0.005f, y + tall - 0.005f, 0f, 0.035f);
                Kit(side, CityPart.Quoin, stone, half - w, half + 0.035f, y + 0.005f, y + tall - 0.005f, 0f, 0.035f);
            }
        }

        void Window(CityOpening o, float a, float z, CityMat trim, CityMat paint, bool shutters, bool balconies, bool tower)
        {
            if (_rng.Chance(0.75f)) On(o.Side, CityMat.Grime, a - 0.16f, z + 0.16f, o.Bottom - 0.09f - _rng.Range(0.45f, 0.85f), o.Bottom - 0.09f, 0.036f, 0.04f, shape: CityShape.Drip);
            // Dormant ; les battants sont à part (CityPassages).
            var frame = tower ? CityMat.Zinc : CityMat.PaintWhite;
            Kit(o.Side, CityPart.Window, trim, a - 0.2f, z + 0.2f, o.Bottom - 0.14f, o.Top + 0.18f, -0.18f, 0.12f, frame);
            _rng.Chance(0.7f); // les battants bougent : CityPassages
            bool balcony = balconies && o.Side < 2 && o.Storey > 0 && _rng.Chance(0.4f);
            if (balcony) Balcony(o, a, z);
            else if (o.Storey > 0 && !tower && _rng.Chance(0.1f)) Conditioner(o, z);
            if (!shutters) return;
            foreach (int k in new[] { -1, 1 })
            {
                if (_rng.Chance(0.07f)) continue; // arraché
                float w = o.Width * 0.5f - 0.02f, s0 = k < 0 ? a - 0.05f - w : z + 0.05f, roll = _rng.Chance(0.06f) ? k * 5f : 0f;
                On(o.Side, paint, s0 + 0.02f, s0 + w - 0.02f, o.Bottom + 0.02f, o.Top - 0.02f, 0.03f, 0.052f, roll: roll); // de loin
                Kit(o.Side, CityPart.Shutter, paint, s0, s0 + w, o.Bottom, o.Top, 0.03f, 0.105f, mirror: k < 0, roll: roll);
            }
        }

        void Door(CityOpening o, float a, float z, CityMat paint, bool house)
        {
            Kit(o.Side, CityPart.Doorway, Palette(_b).trim, a - 0.16f, z + 0.16f, o.Bottom - 0.02f, o.Top + 0.18f, -0.25f, 0.31f);
            if (o.Side != 0) return;
            if (house)
            {
                // Petit auvent de tuiles sur deux consoles.
                Box(CityMat.Roof, a - 0.33f, z + 0.33f, o.Top + 0.52f, o.Top + 0.55f, -_hz - 0.84f, -_hz, euler: new Vector3(-22f, 0f, 0f)); // de loin
                Kit(0, CityPart.Porch, CityMat.Roof, a - 0.35f, z + 0.35f, o.Top + 0.2f, o.Top + 0.82f, 0f, 0.95f);
            }
            else Kit(0, CityPart.Canopy, CityMat.Concrete, a - 0.4f, z + 0.4f, o.Top + 0.23f, o.Top + 0.45f, 0f, 1.05f, fine: false);
            // Lanterne et numéro.
            Kit(0, CityPart.Lantern, CityMat.Dark, z + 0.25f, z + 0.43f, 1.83f, 2.17f, 0f, 0.22f);
            On(0, CityMat.PaintBlue, a - 0.45f, a - 0.25f, 1.7f, 1.85f, 0f, 0.015f, true);
        }

        void Balcony(CityOpening o, float a, float z)
        {
            float y = o.Bottom - 0.1f, s0 = a - 0.25f, s1 = z + 0.25f, reach = 0.75f;
            // De loin : la dalle et la main courante ; de près, tout le fer forgé.
            On(o.Side, CityMat.Concrete, s0 + 0.02f, s1 - 0.02f, y - 0.12f, y - 0.02f, 0f, reach - 0.04f);
            On(o.Side, CityMat.Dark, s0 + 0.03f, s1 - 0.03f, y + 0.986f, y + 0.998f, reach - 0.035f, reach - 0.015f);
            Kit(o.Side, CityPart.Balcony, CityMat.Concrete, s0, s1, y - 0.36f, y + 1f, 0f, 0.78f);
        }

        void Conditioner(CityOpening o, float z)
        {
            float y = o.Bottom - 0.75f, s = z - 0.75f;
            On(o.Side, CityMat.PaintWhite, s + 0.03f, s + 0.77f, y + 0.04f, y + 0.52f, 0.1f, 0.34f);
            Kit(o.Side, CityPart.Conditioner, CityMat.PaintWhite, s - 0.03f, s + 0.83f, y - 0.035f, y + 0.585f, 0f, 0.4f);
        }

        /// <summary>Aucune ouverture, ni ses volets, dans ce morceau de façade.</summary>
        bool Bare(int side, float s0, float s1, float y0, float y1, float room = 0.85f)
        {
            float half = side < 2 ? _hx : _hz;
            if (s0 < -half + 0.3f || s1 > half - 0.3f) return false;
            foreach (var o in _b.Openings)
                if (o.Side == side && o.At + o.Width * 0.5f + room > s0 && o.At - o.Width * 0.5f - room < s1 && o.Top + 0.35f > y0 && o.Bottom - 0.2f < y1) return false;
            return true;
        }

        /// <summary>Ce que les gens accrochent : paraboles, jardinières, linge, stores, compteurs, affiches, câbles.</summary>
        /// <summary>Éboulis au pied des murs d'une ruine, jamais devant une ouverture basse.</summary>
        void Debris()
        {
            foreach (var w in _b.Walls)
            {
                if (w.y0 > 0.05f) continue;
                float wide = _rng.Range(1.3f, 2.4f), room = w.s1 - w.s0 - wide, high = _rng.Range(0.45f, 0.8f), at = w.s0 + _rng.Range(0f, Mathf.Max(0f, room));
                if (!_rng.Chance(0.55f) || room < 0f || Doors(w.side).Exists(o => at < o.At + o.Width * 0.5f + 0.3f && at + wide > o.At - o.Width * 0.5f - 0.3f)) continue;
                Kit(w.side, CityPart.Scree, CityMat.Rubble, at, at + wide, -0.05f - high * 0.17f, -0.05f + high * 0.83f, 0f, 0.95f, fine: false, mirror: _rng.Chance(0.5f));
            }
        }

        void Extras()
        {
            if (_b.Ruined) Debris();
            if (_b.Kind == BuildingKind.Hangar || _b.Ruined) return;
            bool house = _b.Kind == BuildingKind.House, block = _b.Kind == BuildingKind.Block;
            float h = _b.StoreyHeight, top = _b.Storeys * h;
            var stripe = _rng.Pick(CityMat.PaintRed, CityMat.PaintBlue, CityMat.PaintGreen);
            bool awnings = block && _rng.Chance(0.5f);
            foreach (var o in _b.Openings)
            {
                if (o.Broken || o.Kind != OpeningKind.Window) continue;
                float a = o.At - o.Width * 0.5f, z = o.At + o.Width * 0.5f;
                if (awnings && o.Storey == 0 && o.Side == 0)
                {
                    // Store de toile, une bande sur deux.
                    Kit(0, CityPart.Awning, stripe, a - 0.22f, z + 0.22f, o.Top + 0.07f, o.Top + 0.53f, 0f, 1.06f, fine: false);
                    continue;
                }
                if (o.Storey == 0 ? house && _rng.Chance(0.4f) : _rng.Chance(0.16f))
                {
                    // Jardinière sous l'appui.
                    for (int i = 0; i < 8; i++) _rng.Range(0f, 0.06f); // le reste garde son tirage
                    Kit(o.Side, CityPart.Planter, stripe, a + 0.15f, z - 0.15f, o.Bottom - 0.395f, o.Bottom + 0.125f, 0f, 0.3f);
                }
                else if (!house && o.Storey > 0 && _rng.Chance(0.13f))
                {
                    // Linge à la fenêtre.
                    float y = o.Bottom - 0.16f;
                    foreach (float s in new[] { a, z - 0.02f }) On(o.Side, CityMat.Zinc, s, s + 0.02f, y, y + 0.02f, 0f, 0.42f, true);
                    foreach (float d in new[] { 0.22f, 0.4f })
                    {
                        On(o.Side, CityMat.Trim, a, z, y + 0.005f, y + 0.013f, d - 0.004f, d + 0.004f, true);
                        for (float s = a + 0.06f; s < z - 0.3f;)
                        {
                            float w = _rng.Range(0.2f, 0.42f);
                            if (_rng.Chance(0.75f)) On(o.Side, _rng.Pick(CityMat.PaintWhite, CityMat.ClothBlue, CityMat.Rug, CityMat.Cloth), s, Mathf.Min(z, s + w), y - _rng.Range(0.3f, 0.62f), y, d - 0.008f, d + 0.008f, true);
                            s += w + 0.05f;
                        }
                    }
                }
            }
            // Paraboles : devant et derrière, aux étages.
            for (int i = 0; i < (house ? 2 : 6); i++)
            {
                int side = _rng.Int(0, 1);
                float s = _rng.Range(-_hx + 0.8f, _hx - 0.8f), y = _rng.Int(house ? _b.Storeys - 1 : 1, _b.Storeys) * h - _rng.Range(0.9f, 1.4f);
                if (y < 1.8f || !_rng.Chance(0.6f) || !Bare(side, s - 0.4f, s + 0.4f, y - 0.4f, y + 0.4f)) continue;
                Kit(side, CityPart.Dish, CityMat.PaintWhite, s - 0.35f, s + 0.35f, y - 0.36f, y + 0.36f, 0f, 0.7f, fine: false);
            }
            for (int side = 0; side < 4; side++)
            {
                float half = side < 2 ? _hx : _hz, at = _rng.Range(-half + 0.6f, half - 0.6f);
                // Compteur et sa gaine.
                if (_rng.Chance(0.6f) && Bare(side, at - 0.25f, at + 0.25f, 0.6f, 1.6f))
                {
                    if (house || _rng.Chance(0.5f))
                    {
                        Kit(side, CityPart.Meter, CityMat.Zinc, at - 0.22f, at + 0.22f, 0f, 1.42f, 0f, 0.17f);
                    }
                    else for (int i = 0; i < 2; i++)
                    {
                        // Les affiches sont maintenant dans CityPosters ; le reste garde son tirage.
                        _rng.Pick(CityMat.Paper, CityMat.PaintYellow, CityMat.PaintWhite);
                        _rng.Range(-5f, 5f);
                        _rng.Pick(CityMat.PaintRed, CityMat.PaintBlue, CityMat.Dark);
                    }
                }
                // Câbles qui courent sous les bandeaux, et grilles d'aération.
                if (!house && _rng.Chance(0.6f))
                {
                    float y = _rng.Int(1, _b.Storeys) * h - 0.27f;
                    Run(side, CityPart.Cables, CityMat.Dark, -half + 0.2f, half - 0.2f, 2f, y - 0.04f, y + 0.02f, 0f, 0.05f);
                }
                for (int i = 0; i < 3; i++)
                {
                    float s = _rng.Range(-half + 0.5f, half - 0.5f), y = _rng.Int(0, _b.Storeys - 1) * h + 2.3f;
                    if (!Bare(side, s - 0.12f, s + 0.12f, y, y + 0.2f, 0.25f)) continue;
                    Kit(side, CityPart.Vent, CityMat.Zinc, s - 0.13f, s + 0.13f, y, y + 0.22f, 0f, 0.035f);
                }
            }
        }

        /// <summary>Rail du portail du hangar.</summary>
        void Sliding(CityOpening o, float z)
        {
            On(o.Side, CityMat.Zinc, o.At - 1.6f, z + 3f, o.Top + 0.16f, o.Top + 0.26f, 0.02f, 0.14f);
        }

        /// <summary>Le portail a la place de coulisser : ni bout de mur trop court, ni fenêtre qu'il cacherait.</summary>
        public static bool GateSlides(CityBuilding b, in CityOpening o)
        {
            float half = o.Side < 2 ? b.Ground.Half.x : b.Ground.Half.y, z = o.At + o.Width * 0.5f;
            if (z + 2.95f > half) return false;
            foreach (var w in b.Openings) if (w.Side == o.Side && w.At + w.Width * 0.5f > z + 0.1f && w.At - w.Width * 0.5f < z + 3f) return false;
            return true;
        }

        /// <summary>Nervures de la tôle.</summary>
        void Ribs(int side, float half, float top)
        {
            for (float s = -half + 0.25f; s < half - 0.1f; s += 0.5f)
            {
                bool free = true;
                foreach (var o in _b.Openings) free &= o.Side != side || Mathf.Abs(o.At - s) > o.Width * 0.5f + 0.2f;
                // Mur arraché : la nervure s'arrête avec lui.
                float up = _b.Ruined ? 0f : top;
                if (_b.Ruined)
                    foreach (var w in _b.Walls)
                        if (w.side == side && s >= w.s0 && s < w.s1) up = Mathf.Max(up, w.y1);
                if (free && up > 0f) On(side, _b.WallMat, s - 0.05f, s + 0.05f, 0f, up, 0f, 0.035f, true);
            }
        }

        /// <summary>Soubassement, interrompu aux portes.</summary>
        void Skirt(int side, float half)
        {
            float from = -half - 0.03f;
            foreach (var o in Doors(side))
            {
                Kit(side, CityPart.Skirt, CityMat.Concrete, from, o.At - o.Width * 0.5f - 0.148f, -0.3f, 0.5f, 0f, 0.037f, fine: false);
                from = o.At + o.Width * 0.5f + 0.148f;
            }
            Kit(side, CityPart.Skirt, CityMat.Concrete, from, half + 0.03f, -0.3f, 0.5f, 0f, 0.037f, fine: false);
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
                    Box(CityMat.Zinc, -_hx - 0.4f, _hx + 0.4f, top - 0.03f, top + 0.02f, z - 0.05f, z + 0.05f); // gouttière, de loin
                    Run(k < 0 ? 0 : 1, CityPart.Gutter, CityMat.Zinc, -_hx - 0.42f, _hx + 0.42f, 1f, top - 0.055f, top + 0.105f, 0.345f, 0.535f);
                    if (house) Eaves(k, top, rise);
                }
                if (!house) return;
                Box(CityMat.Roof, -_hx - 0.4f, _hx + 0.4f, top + rise - 0.06f, top + rise + 0.05f, -0.09f, 0.09f); // faîtage, de loin
                int tiles = Mathf.RoundToInt((_hx * 2f + 0.84f) / 0.4f);
                float long_ = (_hx * 2f + 0.84f) / tiles;
                for (int i = 0; i < tiles; i++)
                    _out.Add(new CityPiece(CityMat.Roof, new Vector3(-_hx - 0.42f + (i + 0.5f) * long_, top + rise + 0.015f, 0f), new Vector3(long_, 0.17f, 0.3f), solid: false, shape: CityShape.Kit, fine: true, part: CityPart.Ridge));
                int stacks = _rng.Int(1, 2);
                for (int i = 0; i < stacks; i++)
                {
                    float x = (i == 0 ? 1f : -1f) * (_hx - _rng.Range(0.7f, 1.4f)), z = _rng.Range(-0.5f, 0.5f), y = top + rise + 0.75f;
                    Box(CityMat.Brick, x - 0.4f, x + 0.4f, top + rise * 0.55f, y + 0.4f, z - 0.34f, z + 0.34f, shape: CityShape.Kit, part: CityPart.Chimney);
                }
                return;
            }
            // Couvertine de l'acrotère.
            float c = top + 1f, inside = CityBuilding.Wall + 0.04f;
            for (int side = 0; side < 4; side++)
            {
                float half = side < 2 ? _hx + 0.05f : _hz - inside;
                Run(side, CityPart.Coping, CityMat.Zinc, -half, half, 2f, c - 0.03f, c + 0.06f, -inside, 0.05f, fine: false);
            }
            // Antenne dans un coin, loin de l'escalier.
            float ax = _hx - 0.5f, az = -_hz + 0.5f, tall = _rng.Range(2.5f, 4.5f);
            Box(CityMat.Zinc, ax - 0.55f, ax + 0.55f, top, top + tall, az - 0.25f, az + 0.25f, shape: CityShape.Kit, part: CityPart.Antenna);
        }

        /// <summary>Tuiles du bas du toit, posées dans la pente (de près).</summary>
        void Eaves(int k, float top, float rise)
        {
            float edge = _hz + 0.4f, slope = Mathf.Atan2(rise, edge), sin = Mathf.Sin(slope), cos = Mathf.Cos(slope), length = _hx * 2f + 0.8f;
            int n = Mathf.RoundToInt(length);
            for (int i = 0; i < n; i++)
                _out.Add(new CityPiece(CityMat.Roof, new Vector3(-_hx - 0.4f + (i + 0.5f) * length / n, top + 0.16f * sin + 0.035f * cos, k * (edge - 0.16f * cos + 0.035f * sin)), new Vector3(length / n, 0.16f, 0.44f),
                    new Vector3(-slope * Mathf.Rad2Deg, k < 0 ? 0f : 180f, 0f), solid: false, shape: CityShape.Kit, fine: true, part: CityPart.Eave));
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
                    Box(CityMat.PaintWhite, -0.2f, 0.2f, ly - 0.58f, ly, lz - 0.2f, lz + 0.2f, true, true, CityShape.Kit, part: CityPart.Ceiling);
                }
            }
            // Plinthes, et ce qui s'accroche aux murs : cadres, rideaux et radiateurs près des fenêtres. Rien n'avance de plus de 12 cm.
            float inner = -CityBuilding.Wall;
            foreach (var w in _b.Walls)
            {
                int storey = Mathf.RoundToInt(w.y0 / h);
                if (Mathf.Abs(w.y0 - storey * h) > 0.01f) continue;
                Kit(w.side, CityPart.Skirting, CityMat.Trim, w.s0, w.s1, w.y0, w.y0 + 0.11f, inner - 0.034f, inner - 0.012f, indoor: true);
                bool steps = w.side == 1 || w.side == 2; // volée de l'escalier
                if (w.s1 - w.s0 < 1.5f || w.y1 - w.y0 < 2.5f || (steps && _b.HasStairs) || !_rng.Chance(0.6f)) continue;
                float at = _rng.Range(w.s0 + 0.6f, w.s1 - 0.6f), half = _rng.Range(0.18f, 0.34f), up = w.y0 + 1.6f, tall = _rng.Range(0.18f, 0.28f);
                Kit(w.side, CityPart.Picture, _rng.Pick(CityMat.Paper, CityMat.PaintBlue, CityMat.PlasterRose, CityMat.Hay), at - half, at + half, up - tall, up + tall, inner - 0.042f, inner - 0.012f, indoor: true);
            }
            var cloth = _rng.Pick(CityMat.Rug, CityMat.Hay, CityMat.Sandbag);
            bool curtains = _b.Kind != BuildingKind.Tower && _rng.Chance(0.7f);
            foreach (var o in _b.Openings)
            {
                if (o.Broken || o.Kind != OpeningKind.Window) continue;
                float a = o.At - o.Width * 0.5f, z = o.At + o.Width * 0.5f;
                if (curtains && _rng.Chance(0.75f))
                {
                    Kit(o.Side, CityPart.Rod, CityMat.Dark, a - 0.46f, z + 0.46f, o.Top + 0.09f, o.Top + 0.14f, inner - 0.122f, inner - 0.022f, indoor: true);
                    foreach (float s in new[] { a - 0.4f, z })
                    {
                        On(o.Side, cloth, s + 0.03f, s + 0.37f, o.Bottom - 0.5f, o.Top + 0.08f, inner - 0.086f, inner - 0.083f, false, true); // de loin
                        Kit(o.Side, CityPart.Curtain, cloth, s, s + 0.4f, o.Bottom - 0.52f, o.Top + 0.135f, inner - 0.127f, inner - 0.017f, indoor: true);
                    }
                }
                if (!_rng.Chance(0.6f)) continue;
                float foot = o.Bottom - 0.88f;
                Kit(o.Side, CityPart.Radiator, CityMat.PaintWhite, o.At - 0.5f, o.At + 0.5f, foot - 0.1f, foot + 0.56f, inner - 0.15f, inner - 0.01f, indoor: true);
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
        public static bool Replaces(PropKind kind) => kind == PropKind.Car || kind == PropKind.Van || kind == PropKind.Barrier || kind == PropKind.Sandbags || kind == PropKind.Container || kind == PropKind.Crates;

        public static List<CityPiece> Of(CityProp p)
        {
            var d = new CityDetail { _rng = new CityRandom(SeedOf(p.Ground.Center)) };
            switch (p.Kind)
            {
                case PropKind.Barrier:
                    d.Box(CityMat.Concrete, -1.1f, 1.1f, -0.33f, 1.03f, -0.37f, 0.37f, shape: CityShape.Kit, part: CityPart.Barrier);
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
                    d.Box(CityMat.Dark, -2.9f, 2.9f, -0.3f, 0.06f, -1.15f, 1.15f); // socle, sur les pentes
                    d.Box(skin, -3.01f, 3.01f, -0.02f, 2.55f, -1.27f, 1.27f, shape: CityShape.Kit, part: CityPart.Container);
                    for (int i = 5; i < p.Pieces.Count; i++) d.Crate(p.Pieces[i]);
                    break;
                case PropKind.BrokenWall:
                    foreach (var w in p.Pieces)
                    {
                        float up = w.Center.y + w.Size.y * 0.5f;
                        d.Box(w.Mat, w.Center.x - w.Size.x * 0.5f, w.Center.x + w.Size.x * 0.5f, up - 0.03f, up + d._rng.Range(0.16f, 0.32f), w.Center.z - w.Size.z * 0.5f, w.Center.z + w.Size.z * 0.5f, shape: CityShape.Kit, part: CityPart.Jagged);
                    }
                    // Ce qui est tombé du haut, des deux côtés.
                    for (int i = 0; i < 2; i++)
                    {
                        float x = d._rng.Range(-1f, 1f), wide = d._rng.Range(1.5f, 2.4f);
                        d._out.Add(new CityPiece(CityMat.Rubble, new Vector3(x, 0.17f, i == 0 ? -0.55f : 0.55f), new Vector3(wide, 0.55f, 0.85f), new Vector3(0f, i * 180f, 0f), solid: false, shape: CityShape.Kit, part: CityPart.Scree));
                    }
                    break;
                case PropKind.Crates:
                    foreach (var c in p.Pieces) d.Crate(c);
                    break;
            }
            return d._out;
        }

        /// <summary>Caisse à la place d'une boîte : au-dessus du sol si elle y est enfoncée.</summary>
        void Crate(in CityPiece c)
        {
            Vector3 lo = c.Center - c.Size * 0.5f, hi = c.Center + c.Size * 0.5f;
            const float over = 0.012f;
            Box(CityMat.Wood, lo.x + 0.03f, hi.x - 0.03f, lo.y, hi.y - 0.03f, lo.z + 0.03f, hi.z - 0.03f); // ce qu'on voit de loin, et le pied dans la pente
            Box(CityMat.Planks, lo.x - over, hi.x + over, Mathf.Max(lo.y, -0.03f), hi.y + over, lo.z - over, hi.z + over, true, shape: CityShape.Kit, part: CityPart.Crate);
        }

        /// <summary>Modèles de voiture et de camionnette, et peintures : dessinés par l'éditeur (CarMeshes).</summary>
        public const int CarModels = 3, VanModels = 2, CarPaints = 12;

        /// <summary>Stade de chaque peinture : 0 ternie, 1 des points de rouille, 2 rouillée, pneus à plat, 3 mangée, des vitres en moins.</summary>
        public static readonly byte[] CarStages = { 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3 };

        /// <summary>Aspect d'un véhicule, le même chez tous : modèle, peinture ; −1 : brûlé.</summary>
        public static (int model, int paint) CarLook(CityProp p)
        {
            var rng = new CityRandom(SeedOf(p.Ground.Center));
            return (rng.Int(0, (p.Kind == PropKind.Van ? VanModels : CarModels) - 1), rng.Chance(0.16f) ? -1 : rng.Int(0, CarPaints - 1));
        }

        // ---------- Rues ----------

        /// <summary>Un carrefour, ou le bout de la rue.</summary>
        internal static bool Crossing(CityPlan plan, CityStreet street, float along, float margin)
        {
            if (plan.StreetEnds(street.Point(along, 0f)) || plan.StreetEnds(street.Point(along - 3f, 0f)) || plan.StreetEnds(street.Point(along + 3f, 0f))) return true;
            foreach (var o in plan.Streets) if (o.AlongX != street.AlongX && Mathf.Abs(o.At - along) < CityStreet.HalfRoad + margin) return true;
            return false;
        }

        /// <summary>Marques au sol et lampadaires des rues goudronnées (repère de la ville).</summary>
        public static List<CityPiece> Streets(CityPlan plan)
        {
            var d = new CityDetail { _rng = new CityRandom(plan.Seed ^ 0x2c1b) };
            if (!plan.Paved) return d._out;
            var crossings = StreetPlaces.Crossings(plan);
            foreach (var p in plan.Parkings)
            {
                // Un trait entre les places, un autre le long de la chaussée.
                for (int i = 0; i <= CityParking.Places; i++) d.Paint(plan, p.Street, p.From + i * CityParking.Long - 0.06f, p.From + i * CityParking.Long + 0.06f, p.Aside, CityParking.Wide * 0.5f - 0.08f, thick: 0.01f);
                const float bit = CityParking.Long / 8f;
                for (int i = 0; i < CityParking.Places * 8; i++) d.Paint(plan, p.Street, p.From + i * bit, p.From + (i + 1) * bit + 0.01f, p.Side * (CityStreet.HalfRoad - CityParking.Wide), 0.05f, thick: 0.01f);
            }
            const float reach = CityTerrain.HalfSize; // elles passent sous les barrages et continuent
            foreach (var street in plan.Streets)
            {
                bool Crossing(float along, float margin) => CityDetail.Crossing(plan, street, along, margin);
                for (float s = -reach; s < reach - 3f; s += 6f)
                    if (!Crossing(s + 1.5f, 3f)) for (int k = 0; k < 4; k++) d.Paint(plan, street, s + k * 0.75f, s + k * 0.75f + 0.76f, 0f, 0.07f, thick: 0.01f); // par petits bouts : ils suivent la bosse
                // Bordures de trottoir.
                for (float s = -reach; s < reach - 1f; s += 1f)
                    if (!Crossing(s + 0.5f, 0.5f))
                    {
                        // Abaissée devant un passage piéton.
                        bool low = crossings.Exists(c => c.Marked && c.Street.AlongX == street.AlongX && c.Street.At == street.At && Mathf.Abs(c.Mid - s - 0.5f) < StreetCrossing.Half);
                        foreach (int k in new[] { -1, 1 }) d.Kerb(plan, street, s, k, low ? 0.055f : 0f);
                    }
                // Passages piétons aux carrefours, un peu effacés, et rustines de goudron.
                foreach (var c in crossings)
                {
                    if (c.Street.AlongX != street.AlongX || c.Street.At != street.At) continue;
                    float mid = c.Mid;
                    if (c.Yields)
                    {
                        // Sur la moitié de qui arrive : trait plein d'un stop, tirets d'un cédez-le-passage.
                        float from = c.Line - 0.2f;
                        if (c.Stop) d.Paint(plan, street, from, from + 0.4f, c.Right * 1.5f, 1.35f, thick: 0.01f);
                        else for (int i = 0; i < 4; i++) d.Paint(plan, street, from, from + 0.4f, c.Right * (0.42f + i * 0.72f), 0.22f, thick: 0.01f);
                    }
                    if (c.Marked)
                    {
                        for (float aside = -2.5f; aside < 2.6f; aside += 1f)
                            for (int i = 0; i < 3; i++)
                                if (!d._rng.Chance(0.07f)) d.Paint(plan, street, mid - 1.1f + i * 0.73f, mid - 1.1f + i * 0.73f + 0.735f, aside, 0.24f, thick: 0.01f);
                    }
                }
                for (float s = -reach + 5f; s < reach - 5f; s += 17f)
                    if (d._rng.Chance(0.6f) && !Crossing(s, 3f)) d.Paint(plan, street, s, s + d._rng.Range(0.6f, 1f), d._rng.Pick(-1.6f, 1.5f), d._rng.Range(0.3f, 0.6f), CityMat.Dark, 0.01f, 0.002f);
            }
            foreach (var l in StreetLamps.Of(plan)) d.Lamp(new Vector2(l.Foot.x, l.Foot.z), l.Foot.y, l.AlongX, l.ToRoad);
            return d._out;
        }

        internal static bool Near(CityPlan plan, Vector2 p)
        {
            foreach (var b in plan.Buildings) if (b.Ground.Distance(p) < 0.9f) return true;
            foreach (var o in plan.Props) if (o.Ground.Distance(p) < 0.5f) return true;
            foreach (var s in plan.Shelters) if (s.Distance(p) < 1f) return true;
            if (plan.MiddleGround.Distance(p) < 0.5f) return true;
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

        /// <summary>Un mètre de bordure, face côté chaussée, qui suit la pente.</summary>
        void Kerb(CityPlan plan, CityStreet street, float from, int k, float drop)
        {
            float aside = k * (CityStreet.HalfRoad + 0.04f);
            Vector2 a = street.Point(from, aside), b = street.Point(from + 1f, aside), m = (a + b) * 0.5f;
            float ya = plan.Terrain.Height(a.x, a.y), yb = plan.Terrain.Height(b.x, b.y), tilt = Mathf.Atan2(yb - ya, 1f) * Mathf.Rad2Deg;
            float bump = Mathf.Max(0f, plan.Terrain.Height(m.x, m.y) - (ya + yb) * 0.5f);
            bool along = street.AlongX == k > 0; // le long de la pièce va dans le sens de la rue
            _out.Add(new CityPiece(CityMat.Trim, new Vector3(m.x, (ya + yb) * 0.5f + bump - 0.05f - drop, m.y), new Vector3(1f, 0.24f, 0.18f),
                new Vector3(0f, street.AlongX ? (k > 0 ? 0f : 180f) : k > 0 ? 90f : 270f, along ? tilt : -tilt), solid: false, shape: CityShape.Kit, part: CityPart.Kerb));
        }

        void Lamp(Vector2 p, float y, bool alongX, float toRoad)
        {
            const float tall = 5.2f;
            // Le seul habillage qui arrête : on ne traverse pas un lampadaire.
            _out.Add(new CityPiece(CityMat.Dark, new Vector3(p.x, y + tall * 0.5f, p.y), new Vector3(0.1f, tall, 0.1f), visible: false));
            // Le bras va vers −z, le pied est à 66 cm du milieu de la pièce ; l'embase est au sol, le bas du fût dessous.
            Vector2 way = alongX ? new Vector2(0f, toRoad) : new Vector2(toRoad, 0f), mid = p + way * 0.66f;
            _out.Add(new CityPiece(CityMat.Dark, new Vector3(mid.x, y + 2.6f, mid.y), new Vector3(0.44f, 5.6f, 1.72f), new Vector3(0f, alongX ? (toRoad > 0f ? 180f : 0f) : toRoad > 0f ? 270f : 90f, 0f),
                solid: false, shape: CityShape.Kit, part: CityPart.Lamp));
        }
    }
}
