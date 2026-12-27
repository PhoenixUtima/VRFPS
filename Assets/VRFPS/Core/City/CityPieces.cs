using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Matière d'une pièce ; un matériau par valeur, dans cet ordre (éditeur : CityAssets).</summary>
    public enum CityMat : byte { PlasterCream, PlasterOchre, PlasterGrey, Brick, Concrete, Roof, Wood, MetalGreen, MetalRust, MetalWhite, Rubble, Sandbag, Hay, Bark,
        Trim, PaintBlue, PaintGreen, PaintRed, PaintWhite, Zinc, Dark, Glass, CarGlass, Paper, PlasterRose, Planks, Tiling, Rug, Grime,
        // Meubles : ajouter à la fin.
        ClothBlue, Cloth, Cardboard, Ceramic, Leaf, PaintYellow, Enamel, Linen, LacquerRed, LacquerBlue, LacquerGreen, Peel }

    public enum CityShape : byte
    {
        Box,
        /// <summary>Toit à deux pentes : base en bas, faîte le long de x.</summary>
        Prism,
        /// <summary>Boîte resserrée vers le haut ; <see cref="Foot"/> : sur la largeur (z) seulement.</summary>
        Taper, Foot,
        /// <summary>Boîte au dessus biseauté ; <see cref="Pillow"/> : dessus et dessous, comme un sac plein.</summary>
        Bevel, Pillow,
        /// <summary>Disque épais, axe z.</summary>
        Wheel,
        /// <summary>Voile de crasse sur une façade, seulement sa face dehors : sale en bas ; <see cref="Drip"/> : sale en haut, il coule.</summary>
        Stain, Drip,
        /// <summary>Plaque d'enduit tombé, collée au mur : dehors, sa face dehors ; dedans, sa face vers la pièce. Morceau d'image : <see cref="CityPiece.Uv"/>.</summary>
        Peel,
        /// <summary>Pièce modelée (<see cref="CityPart"/>), étirée à la taille voulue. Dehors = −z.</summary>
        Kit
    }

    /// <summary>Pièces modelées dans Blender : tools/blender/facade.py, mêmes noms. Ajouter à la fin.</summary>
    public enum CityPart : byte
    {
        None, Window, Doorway, Shutter, Balcony, Awning, Porch, Canopy, Lantern, Conditioner, Dish, Planter, Course, Skirt, Quoin, Downspout, Gutter, Eave, Ridge, Chimney, Coping, Antenna, Meter, Vent, Cables,
        Radiator, Curtain, Rod, Ceiling, Picture, Skirting, Lamp, Kerb, Barrier, Container, Crate, Leaf, Sash, SashBroken,
        Stone, Stone2, Heap, Jagged, Bag, Gabion, Block, TWall, Fence, Razor, Beam, Step, Guard, Bale, Trunk, Board,
        Scree, Masonry, Masonry2, Slab, SashBlind, SashBlindBroken
    }

    /// <summary>Pièce d'un bâtiment ou d'un objet, dans son repère (m, degrés). L'étape des décors réalistes changera l'apparence, pas les places.</summary>
    public readonly struct CityPiece
    {
        public readonly CityShape Shape;
        public readonly CityMat Mat;
        public readonly Vector3 Center, Size, Euler;
        public readonly bool Visible, Solid;
        /// <summary>Aménagement intérieur : pas dessiné de loin (il revient en approchant ou à la lunette). Les collisions restent.</summary>
        public readonly bool Indoor;
        /// <summary>Petit détail : dessiné de près seulement.</summary>
        public readonly bool Fine;
        public readonly CityPart Part;
        /// <summary>Seconde matière d'une pièce modelée (la première est <see cref="Mat"/>).</summary>
        public readonly CityMat Second;
        /// <summary>Pièce modelée retournée, gauche pour droite.</summary>
        public readonly bool Mirror;
        /// <summary><see cref="CityShape.Peel"/> : coins de l'image (gauche, bas, droite, haut).</summary>
        public readonly Vector4 Uv;

        public CityPiece(CityMat mat, Vector3 center, Vector3 size, Vector3 euler = default, bool visible = true, bool solid = true, CityShape shape = CityShape.Box, bool indoor = false, bool fine = false,
            CityPart part = CityPart.None, CityMat second = default, bool mirror = false, Vector4 uv = default)
        {
            Uv = uv;
            Part = part;
            Second = second;
            Mirror = mirror;
            Mat = mat;
            Fine = fine;
            Center = center;
            Size = size;
            Euler = euler;
            Visible = visible;
            Solid = solid;
            Shape = shape;
            Indoor = indoor;
        }
    }

    public enum BuildingKind : byte { House, Block, Tower, Hangar }

    /// <summary>Bâtiment par modules : cases de 3 m, étages empilés. Devant = −z local, côté rue ; y = 0 au rez-de-chaussée.</summary>
    public sealed class CityBuilding
    {
        public const float Cell = 3f, Wall = 0.25f, Slab = 0.25f;
        /// <summary>Plancher au-dessus du terrain aplani (m), et profondeur du socle.</summary>
        public const float FloorLift = 0.05f, Plinth = 1.8f;
        const float OpeningTop = 2.2f, SillHeight = 1f, OpeningWidth = 1.4f, StairWidth = 1.5f, StairRun = 4.6f, Parapet = 1f;

        public BuildingKind Kind { get; }
        public Footprint Ground { get; }
        public int Storeys { get; }
        public float StoreyHeight { get; }
        /// <summary>Dernier étage à ciel ouvert, murs cassés.</summary>
        public bool Ruined { get; }
        public bool FlatRoof { get; }
        /// <summary>On peut monter sur le toit.</summary>
        public bool RoofAccess { get; }
        /// <summary>Hauteur du plancher du rez-de-chaussée (m, repère de la ville).</summary>
        public float FloorY { get; internal set; }
        public IReadOnlyList<CityPiece> Pieces => _pieces;
        /// <summary>Pour l'habillage (<see cref="CityDetail"/>) : ouvertures, pans de façade, matière des murs.</summary>
        public IReadOnlyList<CityOpening> Openings => _openings;
        public IReadOnlyList<(int side, float s0, float s1, float y0, float y1)> Walls => _walls;
        public CityMat WallMat => _wall;
        public bool HasStairs => Stairs;
        public float RoofRise => Kind == BuildingKind.Hangar ? D * 0.15f : D * 0.36f;

        readonly List<CityPiece> _pieces = new List<CityPiece>();
        readonly List<CityOpening> _openings = new List<CityOpening>();
        readonly List<(int, float, float, float, float)> _walls = new List<(int, float, float, float, float)>();
        readonly CityMat _wall;
        float L => Ground.Half.x * 2f;
        float D => Ground.Half.y * 2f;
        bool Stairs => Storeys > 1 || RoofAccess;
        /// <summary>Escalier : départ et arrivée le long du mur du fond, et son bord côté pièce.</summary>
        float StairFrom => -L * 0.5f + 1.6f;
        float StairTo => StairFrom + StairRun;
        public float StairEdge => D * 0.5f - Wall - StairWidth;

        /// <summary>Taille au sol d'un bâtiment de w × d cases.</summary>
        public static Vector2 HalfSize(int w, int d) => new Vector2(w, d) * (Cell * 0.5f);

        public CityBuilding(BuildingKind kind, Footprint ground, int storeys, bool ruined, CityRandom rng)
        {
            Kind = kind;
            Ground = ground;
            Storeys = kind == BuildingKind.Hangar ? 1 : storeys;
            StoreyHeight = kind == BuildingKind.Hangar ? 5f : 3f;
            Ruined = ruined;
            FlatRoof = !ruined && (kind == BuildingKind.Block || kind == BuildingKind.Tower);
            RoofAccess = FlatRoof && rng.Chance(0.6f);
            _wall = kind == BuildingKind.Hangar ? rng.Pick(CityMat.MetalGreen, CityMat.MetalRust, CityMat.Concrete)
                : kind == BuildingKind.Tower ? rng.Pick(CityMat.Concrete, CityMat.PlasterGrey, CityMat.Brick)
                : rng.Pick(CityMat.PlasterCream, CityMat.PlasterOchre, CityMat.PlasterGrey, CityMat.Brick);
            Build(rng);
        }

        /// <summary>Surfaces où l'on doit pouvoir aller à pied (repère local) : une par étage, toit accessible compris.</summary>
        public IEnumerable<Vector3> Rooms()
        {
            int top = RoofAccess ? Storeys : Storeys - 1;
            // Au bout de l'escalier, hors des cloisons et des meubles.
            for (int s = 0; s <= top; s++) yield return new Vector3(Stairs ? StairTo + 0.6f : 0f, s * StoreyHeight, Stairs ? StairEdge - 0.6f : D * 0.5f - Wall - 0.8f);
        }

        public Vector3 ToCity(Vector3 local)
        {
            var g = Ground.ToWorld(new Vector2(local.x, local.z));
            return new Vector3(g.x, FloorY + local.y, g.y);
        }

        void Add(CityMat mat, float x0, float x1, float y0, float y1, float z0, float z1, bool indoor = false)
        {
            if (x1 - x0 < 0.01f || y1 - y0 < 0.01f || z1 - z0 < 0.01f) return;
            _pieces.Add(new CityPiece(mat, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0), indoor: indoor));
        }

        void Build(CityRandom rng)
        {
            float hx = L * 0.5f, hz = D * 0.5f, h = StoreyHeight;
            Add(CityMat.Concrete, -hx, hx, -Plinth, 0f, -hz, hz);
            for (int s = 0; s < Storeys; s++)
            {
                bool open = Ruined && s == Storeys - 1; // à ciel ouvert
                float y = s * h;
                Side(rng, s, y, 0, open);
                Side(rng, s, y, 1, open);
                Side(rng, s, y, 2, open);
                Side(rng, s, y, 3, open);
                if (Kind != BuildingKind.Hangar && !open) Partitions(rng, y);
                Furnish(rng, y);
                bool climbs = s < Storeys - 1 || RoofAccess;
                if (climbs) Flight(y, y > 0f);
                if (!open) Ceiling(y + h, climbs);
                if (climbs && s == (RoofAccess ? Storeys - 1 : Storeys - 2)) Guard(y + h);
            }
            float top = Storeys * h;
            if (FlatRoof)
            {
                Add(_wall, -hx, hx, top, top + Parapet, -hz, -hz + Wall);
                Add(_wall, -hx, hx, top, top + Parapet, hz - Wall, hz);
                Add(_wall, -hx, -hx + Wall, top, top + Parapet, -hz + Wall, hz - Wall);
                Add(_wall, hx - Wall, hx, top, top + Parapet, -hz + Wall, hz - Wall);
            }
            else if (!Ruined)
            {
                float rise = RoofRise;
                _pieces.Add(new CityPiece(Kind == BuildingKind.Hangar ? CityMat.MetalRust : CityMat.Roof, new Vector3(0f, top + rise * 0.5f, 0f),
                    new Vector3(L + 0.8f, rise, D + 0.8f), shape: CityShape.Prism));
            }
        }

        /// <summary>Façade d'un étage. 0 : devant, 1 : fond, 2 : gauche, 3 : droite.</summary>
        void Side(CityRandom rng, int storey, float y, int side, bool broken)
        {
            bool lengthwise = side < 2;
            float half = lengthwise ? L * 0.5f : D * 0.5f - Wall; // les côtés tiennent entre les deux longs murs
            int cells = Mathf.RoundToInt((lengthwise ? L : D) / Cell);
            float at = (lengthwise ? D * 0.5f : L * 0.5f) * (side == 0 || side == 2 ? -1f : 1f);
            float a0 = Mathf.Min(at, at - Mathf.Sign(at) * Wall), a1 = Mathf.Max(at, at - Mathf.Sign(at) * Wall);

            void Panel(float s0, float s1, float y0, float y1)
            {
                _walls.Add((side, s0, s1, y0, y1));
                if (lengthwise) Add(_wall, s0, s1, y0, y1, a0, a1);
                else Add(_wall, a0, a1, y0, y1, s0, s1);
            }

            float h = StoreyHeight, from = -half;
            for (int c = 0; c < cells; c++)
            {
                float center = (c + 0.5f - cells * 0.5f) * Cell;
                bool stairs = side == 1 && Stairs && center > StairFrom - 1.6f && center < StairTo + 0.6f;
                bool hangar = Kind == BuildingKind.Hangar;
                bool gate = hangar && lengthwise && c == cells / 2;
                bool door = !hangar && storey == 0 && ((side == 0 && c == cells / 2) || (!stairs && side != 0 && c == cells / 2 && rng.Chance(0.4f)));
                bool window = !door && !gate && !stairs && rng.Chance(hangar ? 0.25f : 0.62f);
                if (!door && !window && !gate) continue;
                float w = gate ? 2.8f : OpeningWidth, bottom = window ? (hangar ? 1.2f : SillHeight) : 0f, top = gate ? 3.4f : OpeningTop;
                _openings.Add(new CityOpening(gate ? OpeningKind.Gate : door ? OpeningKind.Door : OpeningKind.Window, side, storey, center, w, y + bottom, y + top, broken));
                Pier(rng, Panel, from, center - w * 0.5f, y, h, broken);
                Panel(center - w * 0.5f, center + w * 0.5f, y, y + bottom);
                if (!broken) Panel(center - w * 0.5f, center + w * 0.5f, y + top, y + h);
                from = center + w * 0.5f;
            }
            Pier(rng, Panel, from, half, y, h, broken);
        }

        static void Pier(CityRandom rng, Action<float, float, float, float> panel, float from, float to, float y, float h, bool broken)
        {
            if (!broken) { panel(from, to, y, y + h); return; }
            for (float s = from; s < to - 0.01f;)
            {
                float next = to - s < 1.6f ? to : Mathf.Min(to, s + rng.Range(0.8f, 1.5f));
                panel(s, next, y, y + rng.Range(0.7f, h * 0.9f));
                s = next;
            }
        }

        /// <summary>Cloisons entre les pièces ; un couloir reste libre devant l'escalier (ou au fond).</summary>
        void Partitions(CityRandom rng, float y)
        {
            int cells = Mathf.RoundToInt(L / Cell), door = cells / 2;
            float front = -D * 0.5f + Wall, back = (Stairs ? StairEdge : D * 0.5f - Wall) - 1.6f;
            if (back - front < 1.5f) return;
            for (int c = 1; c < cells; c++)
            {
                if (!rng.Chance(c == door || c == door + 1 ? 0.45f : 0.25f)) continue;
                float x = (c - cells * 0.5f) * Cell;
                Add(CityMat.PlasterGrey, x - 0.08f, x + 0.08f, y, y + StoreyHeight - Slab, front, back, indoor: true);
            }
        }

        /// <summary>Un ou deux meubles bas contre les murs de côté : de quoi s'abriter.</summary>
        void Furnish(CityRandom rng, float y)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                if (!rng.Chance(Kind == BuildingKind.Hangar ? 0.9f : 0.45f)) continue;
                bool hangar = Kind == BuildingKind.Hangar;
                float w = hangar ? 1.2f : 0.7f, h = hangar ? rng.Pick(1.2f, 2.4f) : rng.Pick(0.75f, 0.95f, 1.9f), d = hangar ? 2.4f : 1.3f;
                float x = side * (L * 0.5f - Wall - w * 0.5f - 0.02f), z = -D * 0.5f + Wall + d * 0.5f + 0.05f;
                Add(CityMat.Wood, x - w * 0.5f, x + w * 0.5f, y, y + h, z - d * 0.5f, z + d * 0.5f, indoor: true);
            }
        }

        /// <summary>Volée droite : marches visibles, rampe lisse pour marcher.</summary>
        void Flight(float y, bool overHole)
        {
            const int steps = 15;
            float h = StoreyHeight, run = StairRun / steps, rise = h / steps, z0 = StairEdge, z1 = D * 0.5f - Wall;
            for (int i = 0; i < steps; i++)
            {
                float x = StairFrom + i * run, top = y + (i + 1) * rise;
                _pieces.Add(new CityPiece(CityMat.Concrete, new Vector3(x + run * 0.5f, top - 0.14f, (z0 + z1) * 0.5f), new Vector3(run, 0.28f, z1 - z0), solid: false, indoor: true));
            }
            float slope = Mathf.Atan2(h, StairRun), length = Mathf.Sqrt(h * h + StairRun * StairRun);
            const float thick = 0.2f;
            var normal = new Vector3(-Mathf.Sin(slope), Mathf.Cos(slope), 0f);
            _pieces.Add(new CityPiece(CityMat.Concrete, new Vector3((StairFrom + StairTo) * 0.5f, y + h * 0.5f, (z0 + z1) * 0.5f) - normal * (thick * 0.5f),
                new Vector3(length, thick, z1 - z0), new Vector3(0f, 0f, slope * Mathf.Rad2Deg), visible: false, indoor: true));
            // Rambarde de la volée, côté pièce, là où elle passe au-dessus du vide.
            if (overHole) Add(CityMat.MetalGreen, StairFrom + 1f, StairTo, y, y + 1f, z0 - 0.06f, z0, indoor: true);
        }

        /// <summary>Plancher haut d'un étage, percé au-dessus de l'escalier.</summary>
        void Ceiling(float top, bool hole)
        {
            float hx = L * 0.5f - Wall, hz = D * 0.5f - Wall, y0 = top - Slab;
            if (!hole) { Add(CityMat.Concrete, -hx, hx, y0, top, -hz, hz); return; }
            Add(CityMat.Concrete, -hx, hx, y0, top, -hz, StairEdge);
            Add(CityMat.Concrete, -hx, StairFrom + 1f, y0, top, StairEdge, hz);
            Add(CityMat.Concrete, StairTo, hx, y0, top, StairEdge, hz);
        }

        /// <summary>Dernier palier : rambardes autour du trou, sauf à l'arrivée des marches.</summary>
        void Guard(float y)
        {
            float x0 = StairFrom + 1f;
            Add(CityMat.MetalGreen, x0, StairTo, y, y + 1f, StairEdge - 0.06f, StairEdge);
            Add(CityMat.MetalGreen, x0 - 0.06f, x0, y, y + 1f, StairEdge - 0.06f, D * 0.5f - Wall);
        }
    }

    public enum PropKind : byte { Barrier, BrokenWall, Sandbags, Crates, Container, Car, Van, Rubble, Hay, Log }

    /// <summary>Débris ou objet qui sert de couvert, posé sur le terrain et incliné comme lui.</summary>
    public sealed class CityProp
    {
        public PropKind Kind { get; }
        public Footprint Ground { get; }
        public float Y { get; internal set; }
        public Vector3 Up { get; internal set; } = Vector3.up;
        public IReadOnlyList<CityPiece> Pieces => _pieces;
        readonly List<CityPiece> _pieces = new List<CityPiece>();

        public static Vector2 HalfSize(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Barrier: return new Vector2(1.1f, 0.35f);
                case PropKind.BrokenWall: return new Vector2(2.2f, 0.2f);
                case PropKind.Sandbags: return new Vector2(1.3f, 0.45f);
                case PropKind.Crates: return new Vector2(1.15f, 1.15f);
                case PropKind.Container: return new Vector2(3f, 1.25f);
                case PropKind.Car: return new Vector2(2.15f, 0.95f);
                case PropKind.Van: return new Vector2(3f, 1.1f);
                case PropKind.Rubble: return new Vector2(1.9f, 1.6f);
                case PropKind.Hay: return new Vector2(1.1f, 0.65f);
                default: return new Vector2(2.2f, 0.35f);
            }
        }

        public CityProp(PropKind kind, Vector2 at, float yaw, CityRandom rng)
        {
            Kind = kind;
            Ground = new Footprint(at, HalfSize(kind), yaw);
            Build(rng);
        }

        /// <summary>Boîte posée : pied en y0 (enterrée de 0,3 m quand y0 = 0, pour les pentes).</summary>
        void Add(CityMat mat, float x, float y0, float z, float w, float h, float d, Vector3 euler = default, bool solid = true)
        {
            float bury = y0 <= 0f ? 0.3f : 0f;
            _pieces.Add(new CityPiece(mat, new Vector3(x, y0 + (h - bury) * 0.5f, z), new Vector3(w, h + bury, d), euler, solid: solid));
        }

        void Build(CityRandom rng)
        {
            switch (Kind)
            {
                case PropKind.Barrier:
                    Add(CityMat.Concrete, 0f, 0f, 0f, 2.2f, 0.3f, 0.7f);
                    Add(CityMat.Concrete, 0f, 0.3f, 0f, 2.2f, 0.7f, 0.3f);
                    break;
                case PropKind.BrokenWall:
                    var wall = rng.Pick(CityMat.Brick, CityMat.PlasterCream, CityMat.Concrete);
                    for (int i = 0; i < 4; i++) Add(wall, -1.65f + i * 1.1f, 0f, 0f, 1.1f, rng.Range(0.8f, 2.1f), 0.3f);
                    break;
                case PropKind.Sandbags:
                    for (int i = 0; i < 4; i++)
                        Add(CityMat.Sandbag, i % 2 * 0.12f - 0.06f, i * 0.27f, 0f, 2.45f - i * 0.12f, 0.26f, 0.85f - i * 0.13f);
                    break;
                case PropKind.Crates:
                    Add(CityMat.Wood, -0.55f, 0f, -0.5f, 1f, 1f, 1f);
                    Add(CityMat.Wood, 0.55f, 0f, rng.Range(-0.5f, 0.5f), 1f, 1f, 1f);
                    if (rng.Chance(0.7f)) Add(CityMat.Wood, -0.45f, 1f, -0.5f, 0.9f, 0.9f, 0.9f);
                    if (rng.Chance(0.5f)) Add(CityMat.Wood, -0.6f, 0f, 0.62f, 0.9f, 0.6f, 0.9f);
                    break;
                case PropKind.Container:
                    var skin = rng.Pick(CityMat.MetalGreen, CityMat.MetalRust, CityMat.MetalWhite);
                    Add(skin, 0f, 0f, 0f, 6f, 0.15f, 2.5f);
                    Add(skin, 0f, 0.15f, -1.21f, 6f, 2.3f, 0.08f);
                    Add(skin, 0f, 0.15f, 1.21f, 6f, 2.3f, 0.08f);
                    Add(skin, -2.96f, 0.15f, 0f, 0.08f, 2.3f, 2.34f);
                    Add(skin, 0f, 2.45f, 0f, 6f, 0.08f, 2.5f);
                    if (rng.Chance(0.5f)) Add(CityMat.Wood, -2f, 0.15f, -0.6f, 0.9f, 0.9f, 0.9f);
                    break;
                case PropKind.Car:
                case PropKind.Van:
                    _pieces.AddRange(CarShape.Solids(this));
                    break;
                case PropKind.Rubble:
                    // Monticule modelé (sol à −0,20 dans le modèle) ; ce qui arrête : trois gradins sous sa peau, et les pans de mur tombés d'un bloc.
                    _pieces.Add(new CityPiece(CityMat.Rubble, new Vector3(0f, 0.2f, 0f), new Vector3(3.8f, 1f, 3.2f), solid: false, shape: CityShape.Kit, part: CityPart.Heap, mirror: rng.Chance(0.5f)));
                    foreach (var (w, top, d) in new[] { (2.5f, 0.18f, 2.1f), (1.8f, 0.36f, 1.5f), (1f, 0.5f, 0.85f) })
                        _pieces.Add(new CityPiece(CityMat.Rubble, new Vector3(0f, (top - 0.3f) * 0.5f, 0f), new Vector3(w, top + 0.3f, d), visible: false));
                    var coat = rng.Pick(CityMat.PlasterCream, CityMat.PlasterOchre, CityMat.PlasterGrey);
                    void Fallen(CityPart part, CityMat mat, float x, float y, float z, Vector3 size, Vector3 lean) =>
                        _pieces.Add(new CityPiece(mat, new Vector3(x, y, z), size, lean + new Vector3(rng.Range(-5f, 5f), rng.Range(-14f, 14f), rng.Range(-5f, 5f)), shape: CityShape.Kit, part: part, second: coat));
                    Fallen(CityPart.Masonry, CityMat.Brick, -0.4f, 0.68f, 0.2f, new Vector3(1.4f, 1.1f, 0.3f), new Vector3(-20f, 12f, 9f));
                    Fallen(CityPart.Masonry2, CityMat.Brick, 0.95f, 0.33f, -0.55f, new Vector3(0.9f, 0.63f, 0.3f), new Vector3(66f, -35f, 0f));
                    Fallen(CityPart.Slab, CityMat.Concrete, 0.75f, 0.52f, 0.5f, new Vector3(1.5f, 0.18f, 1f), new Vector3(8f, 25f, -24f));
                    break;
                case PropKind.Hay:
                    Add(CityMat.Hay, 0f, 0f, 0f, 2.1f, 1.15f, 1.2f);
                    break;
                default:
                    Add(CityMat.Bark, 0f, 0f, 0f, 4.3f, 0.5f, 0.55f);
                    Add(CityMat.Bark, 0.7f, 0.4f, 0f, 0.16f, 0.6f, 0.16f, new Vector3(25f, 0f, 20f));
                    break;
            }
        }

    }

    /// <summary>Abri où un joueur commence : trois murs, un toit, une table pour les munitions. Devant = +z, ouvert à droite.</summary>
    public static class CityShelter
    {
        public static readonly Vector2 Half = new Vector2(2.1f, 2.1f);
        /// <summary>Base d'une équipe : une plateforme pour tous, au large.</summary>
        public static readonly Vector2 BaseHalf = new Vector2(5f, 4f);
        public const int BasePlaces = 12;
        /// <summary>Drapeau de l'équipe, sur le devant de la plateforme.</summary>
        public static readonly Vector3 BaseFlag = new Vector3(0f, 0f, 2.9f);

        /// <summary>Place de chacun dans sa base : trois rangs de quatre, tournés vers la sortie.</summary>
        public static Vector3 BasePlace(int rank)
        {
            rank = (rank % BasePlaces + BasePlaces) % BasePlaces;
            return new Vector3((rank % 4 - 1.5f) * 2f, 0f, 0.9f - 1.7f * (rank / 4));
        }

        /// <summary>Murs derrière et sur les côtés, muret troué devant, auvent sur la moitié du fond.</summary>
        public static readonly CityPiece[] Base =
        {
            Box(CityMat.Concrete, -5f, 5f, -1.2f, 0f, -4f, 4f),
            Box(CityMat.Concrete, -5f, 5f, 0f, 2.6f, -4f, -3.8f),
            Box(CityMat.Concrete, -5f, -4.8f, 0f, 2.6f, -3.8f, 1.6f),
            Box(CityMat.Concrete, 4.8f, 5f, 0f, 2.6f, -3.8f, 1.6f),
            Box(CityMat.Concrete, -5f, -2.4f, 0f, 1.15f, 3.8f, 4f),
            Box(CityMat.Concrete, 2.4f, 5f, 0f, 1.15f, 3.8f, 4f),
            Box(CityMat.MetalGreen, -5.1f, 5.1f, 2.6f, 2.72f, -4.1f, 0f),
        };

        /// <summary>Dessus de la table, et place du bac, du râtelier, des deux casiers et des chargeurs par rapport au joueur (les mêmes au stand).</summary>
        public static readonly Vector3 Crate = new Vector3(-1.35f, 0.9f, 1.3f), Rack = new Vector3(0.9f, 0f, 0.02f), Locker = new Vector3(0.2f, 0f, -1.25f),
            Accessories = new Vector3(-0.66f, 0f, -1.19f), Magazines = new Vector3(-1.21f, 0f, -0.74f);

        /// <summary>Trois sortes de départ : l'abri, la maison écroulée, le bivouac entre un conteneur et des sacs de sable.</summary>
        public static CityPiece[] Of(int style) => style % 3 == 0 ? Shelter : style % 3 == 1 ? Ruin : Camp;

        static readonly CityPiece[] Shelter =
        {
            Box(CityMat.Concrete, -2.1f, 2.1f, -1.2f, 0f, -2.1f, 2.1f),
            Box(CityMat.Concrete, -2.1f, 2.1f, 0f, 2.4f, -2.1f, -1.9f),
            Box(CityMat.Concrete, -2.1f, -1.9f, 0f, 2.4f, -1.9f, 2.1f),
            Box(CityMat.Concrete, 1.9f, 2.1f, 0f, 2.4f, -1.9f, 0.9f),
            Box(CityMat.Concrete, -1.9f, -0.5f, 0f, 1.1f, 1.9f, 2.1f),
            Box(CityMat.MetalGreen, -2.2f, 2.2f, 2.4f, 2.52f, -2.2f, 2.2f),
            Box(CityMat.Wood, -1.88f, -0.8f, 0.82f, 0.9f, 1f, 1.6f),
            Box(CityMat.Wood, -1.86f, -1.78f, 0f, 0.82f, 1.02f, 1.58f),
            Box(CityMat.Wood, -0.9f, -0.82f, 0f, 0.82f, 1.02f, 1.58f),
        };

        static readonly CityPiece[] Table =
        {
            Box(CityMat.Wood, -1.88f, -0.8f, 0.82f, 0.9f, 1f, 1.6f),
            Box(CityMat.Wood, -1.86f, -1.78f, 0f, 0.82f, 1.02f, 1.58f),
            Box(CityMat.Wood, -0.9f, -0.82f, 0f, 0.82f, 1.02f, 1.58f),
        };

        static readonly CityPiece[] Ruin = With(
            Box(CityMat.Concrete, -2.1f, 2.1f, -1.2f, 0f, -2.1f, 2.1f),
            Box(CityMat.Brick, -2.1f, -0.7f, 0f, 2.3f, -2.1f, -1.85f),
            Box(CityMat.Brick, -0.7f, 0.5f, 0f, 1.5f, -2.1f, -1.85f),
            Box(CityMat.Brick, 0.5f, 2.1f, 0f, 0.8f, -2.1f, -1.85f),
            Box(CityMat.Brick, -2.1f, -1.88f, 0f, 1.9f, -1.85f, -0.4f),
            Box(CityMat.Brick, -2.1f, -1.88f, 0f, 1.1f, -0.4f, 0.8f),
            Box(CityMat.Brick, 1.88f, 2.1f, 0f, 1.2f, -1.85f, -0.6f),
            new CityPiece(CityMat.Wood, new Vector3(-0.9f, 1.55f, -1.2f), new Vector3(0.14f, 0.14f, 2f), new Vector3(38f, 14f, 0f), solid: false),
            new CityPiece(CityMat.Rubble, new Vector3(1.5f, 0.16f, -1.35f), new Vector3(0.9f, 0.34f, 0.8f), new Vector3(0f, 25f, 0f), shape: CityShape.Taper),
            new CityPiece(CityMat.Rubble, new Vector3(-0.2f, 0.12f, -1.65f), new Vector3(0.7f, 0.24f, 0.4f), new Vector3(0f, -12f, 0f), shape: CityShape.Taper));

        static readonly CityPiece[] Camp = With(
            Box(CityMat.Concrete, -2.1f, 2.1f, -1.2f, 0f, -2.1f, 2.1f),
            Box(CityMat.MetalRust, -2.1f, 2.1f, 0f, 2.3f, -2.1f, -1.75f),
            Bag(-1.95f, 0.13f, -1f, 0f), Bag(-1.95f, 0.13f, 0.1f, 0f), Bag(-1.95f, 0.38f, -0.45f, 0f), Bag(-1.95f, 0.38f, -1.3f, 0f), Bag(-1.95f, 0.63f, -0.9f, 0f),
            Bag(1.95f, 0.13f, -1.1f, 0f), Bag(1.95f, 0.13f, 0f, 0f), Bag(1.95f, 0.38f, -0.6f, 0f),
            Box(CityMat.Planks, 1.1f, 1.75f, 0f, 0.6f, 1.2f, 1.85f),
            new CityPiece(CityMat.Planks, new Vector3(1.4f, 0.8f, 1.5f), new Vector3(0.45f, 0.4f, 0.45f), new Vector3(0f, 20f, 0f)));

        static CityPiece Bag(float x, float y, float z, float yaw) =>
            new CityPiece(CityMat.Sandbag, new Vector3(x, y, z), new Vector3(0.36f, 0.26f, 1f), new Vector3(0f, yaw, 0f), shape: CityShape.Pillow);

        static CityPiece[] With(params CityPiece[] pieces)
        {
            var all = new CityPiece[pieces.Length + Table.Length];
            pieces.CopyTo(all, 0);
            Table.CopyTo(all, pieces.Length);
            return all;
        }

        static CityPiece Box(CityMat m, float x0, float x1, float y0, float y1, float z0, float z1) =>
            new CityPiece(m, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0));
    }
}
