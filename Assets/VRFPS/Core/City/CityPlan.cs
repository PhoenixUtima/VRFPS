using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Genre de ville : de la maison perdue dans les arbres à la ville sans un arbre.</summary>
    public enum CityStyle : byte { Clearing, Hamlet, Town, Dense }

    public enum TreeKind : byte { Pine, Oak, Birch, Poplar, Dead, Bush }

    public readonly struct CityTree
    {
        public readonly TreeKind Kind;
        /// <summary>Modèle de cette espèce (<see cref="CityPlan.TreeModels"/>).</summary>
        public readonly int Model;
        public readonly Vector3 Position;
        public readonly float Yaw, Scale;
        public CityTree(TreeKind kind, int model, Vector3 position, float yaw, float scale) { Kind = kind; Model = model; Position = position; Yaw = yaw; Scale = scale; }

        /// <summary>Rayon du tronc à hauteur d'homme (m) ; 0 : on passe à travers.</summary>
        public float TrunkRadius => (Kind == TreeKind.Bush ? 0f : Kind == TreeKind.Oak ? 0.3f : Kind == TreeKind.Birch ? 0.14f : 0.22f) * Scale;
    }

    /// <summary>Rue droite, calée sur la grille du terrain.</summary>
    public readonly struct CityStreet
    {
        public const float HalfRoad = 3f, Sidewalk = 1.5f;
        /// <summary>Elle suit x (sinon z) ; <see cref="At"/> : sa place sur l'autre axe.</summary>
        public readonly bool AlongX;
        public readonly float At;
        public CityStreet(bool alongX, float at) { AlongX = alongX; At = at; }
        /// <summary>Distance à son axe.</summary>
        public float Distance(Vector2 p) => Mathf.Abs((AlongX ? p.y : p.x) - At);
        public Vector2 Point(float along, float aside) => AlongX ? new Vector2(along, At + aside) : new Vector2(At + aside, along);
    }

    public readonly struct CitySpawn
    {
        public readonly Vector3 Position;
        public readonly float Yaw;
        public CitySpawn(Vector3 position, float yaw) { Position = position; Yaw = yaw; }
    }

    /// <summary>
    /// Ville d'une partie, entièrement tirée d'une graine : l'hôte n'envoie qu'elle, chaque machine refait le même plan. Repère : centre de la
    /// ville en zéro. Rien ne se chevauche : tout passe par <see cref="Free"/>.
    /// </summary>
    public sealed class CityPlan
    {
        /// <summary>Plus de départs que de joueurs : ceux qui sont mal placés à un moment de la partie peuvent être écartés.</summary>
        public const int SpawnCount = 16;
        /// <summary>Les premiers départs, un par joueur au plus : tous à la même distance du milieu, où est le drapeau du chacun pour soi.</summary>
        public const int RingCount = MatchRules.MaxPlaces;
        /// <summary>Passage libre entre deux bâtiments, autour d'un bâtiment, et entre deux objets (m).</summary>
        public const float BuildingGap = 5.5f, WallGap = 1.6f, PropGap = 1.3f;
        /// <summary>Au-delà, un endroit découvert reçoit un abri (m).</summary>
        public const float CoverReach = 11f;
        /// <summary>Modèles différents par espèce.</summary>
        public const int TreeModels = 2;

        public int Seed { get; }
        public CityStyle Style { get; }
        public CityTerrain Terrain { get; }
        /// <summary>Contour de la carte, et le décor au-delà.</summary>
        public CityEdge Edge { get; }
        public CityBeyond Beyond { get; }
        public IReadOnlyList<CityStreet> Streets => _streets;
        /// <summary>Rues goudronnées avec trottoirs ; sinon chemins de terre.</summary>
        public bool Paved { get; }
        public IReadOnlyList<CityBuilding> Buildings => _buildings;
        public IReadOnlyList<CityProp> Props => _props;
        public IReadOnlyList<CityTree> Trees => _trees;
        public IReadOnlyList<CitySpawn> Spawns => _spawns;
        /// <summary>Base commune de chaque équipe : une grande plateforme, à la même distance du milieu que celle d'en face.</summary>
        public IReadOnlyList<CitySpawn> Bases => _bases;
        /// <summary>Le milieu du jeu : à plat, à ciel ouvert, et gardé libre.</summary>
        public Vector3 Middle { get; private set; }
        public Footprint MiddleGround { get; private set; }
        /// <summary>Emprises des bases, puis des départs.</summary>
        public IReadOnlyList<Footprint> Shelters => _shelters;
        public IReadOnlyList<CityParking> Parkings => _parkings;
        readonly List<CityParking> _parkings = new List<CityParking>();

        readonly List<CityStreet> _streets = new List<CityStreet>();
        readonly List<CityBuilding> _buildings = new List<CityBuilding>();
        readonly List<CityProp> _props = new List<CityProp>();
        readonly List<CityTree> _trees = new List<CityTree>();
        readonly List<CitySpawn> _spawns = new List<CitySpawn>(), _bases = new List<CitySpawn>();
        readonly List<Footprint> _shelters = new List<Footprint>();
        readonly CityRandom _rng;
        readonly float _ruins;
        readonly int _tallest;

        public CityPlan(int seed) : this(seed, null) { }

        static CityStyle Draw(CityRandom rng)
        {
            float roll = rng.Range(0f, 1f);
            return roll < 0.17f ? CityStyle.Clearing : roll < 0.42f ? CityStyle.Hamlet : roll < 0.72f ? CityStyle.Town : CityStyle.Dense;
        }

        /// <summary>Genre de la ville de cette graine, sans la dessiner.</summary>
        public static CityStyle StyleOf(int seed) => Draw(new CityRandom(seed));

        /// <summary>Première graine à partir de celle-ci qui donne ce genre de ville ; null : n'importe lequel.</summary>
        public static int SeedOf(int from, CityStyle? style)
        {
            int seed = from;
            while (style.HasValue && StyleOf(seed) != style.Value) seed = seed == int.MaxValue ? 1 : seed + 1;
            return seed;
        }

        /// <param name="style">Genre imposé (essais) ; null : tiré de la graine.</param>
        /// <param name="withMountain">Montagne imposée, ou interdite ; null : tirée de la graine.</param>
        public CityPlan(int seed, CityStyle? style, bool? withMountain = null)
        {
            Seed = seed;
            _rng = new CityRandom(seed);
            var drawn = Draw(_rng);
            Style = style ?? drawn;
            Paved = Style >= CityStyle.Town;
            _ruins = _rng.Chance(0.3f) ? _rng.Range(0.25f, 0.6f) : _rng.Range(0f, 0.15f); // parfois une ville en ruine
            int buildings, debris, trees;
            float relief;
            switch (Style)
            {
                case CityStyle.Clearing:
                    (buildings, debris, trees, _tallest) = (_rng.Int(1, 3), _rng.Int(50, 100), _rng.Int(160, 300), 2);
                    relief = _rng.Range(8f, 15f);
                    break;
                case CityStyle.Hamlet:
                    (buildings, debris, trees, _tallest) = (_rng.Int(6, 18), _rng.Int(45, 90), _rng.Int(80, 220), 3);
                    relief = _rng.Range(7f, 14f);
                    break;
                case CityStyle.Town:
                    (buildings, debris, trees, _tallest) = (_rng.Int(24, 50), _rng.Int(40, 100), _rng.Int(20, 110), _rng.Int(3, 5));
                    relief = _rng.Range(5f, 12f);
                    break;
                default:
                    (buildings, debris, trees, _tallest) = (_rng.Int(80, 170), _rng.Int(40, 110), _rng.Chance(0.35f) ? 0 : _rng.Int(10, 60), _rng.Int(4, 8));
                    relief = _rng.Range(4f, 10f);
                    break;
            }
            var ground = _rng.Int(1, 1 << 20);
            // Tirés à part : ils ne changent rien au reste du tirage.
            var high = new CityRandom(seed ^ 0x51a7);
            CityMountain mountain = null;
            var corner = new Vector2(high.Pick(-1f, 1f), high.Pick(-1f, 1f));
            bool wanted = high.Chance(Style == CityStyle.Dense ? 0.4f : Style == CityStyle.Town ? 0.5f : 0.65f);
            if (withMountain ?? wanted) mountain = new CityMountain(corner * (CityTerrain.Buildable - CityMountain.Radius), high.Int(1, 1 << 20), high.Pick(-1, 1));
            // Le quartier haut, dans le coin d'en face.
            var rise = !high.Chance(0.6f) ? default : new CityRise(new Vector2(-corner.x * high.Range(45f, 80f), -corner.y * high.Range(45f, 80f)), high.Range(7f, 11f));
            Terrain = new CityTerrain(ground, relief, mountain, rise);
            Edge = new CityEdge(seed, mountain);
            LayStreets();
            LayStarts();
            LayBuildings(buildings);
            LaySpawns();
            var houses = CityBeyond.Houses(this);
            ShapeGround(houses);
            Beyond = new CityBeyond(this, houses);
            LayParkings();
            LayProps(debris);
            LayTrees(trees);
            LayCover();
        }

        // ---------- Place libre ----------

        bool Inside(in Footprint f) => Edge.Contains(f);

        /// <summary>Les rues s'arrêtent au pied de la montagne.</summary>
        public bool StreetEnds(Vector2 p) => Terrain.Mountain != null && Terrain.Mountain.Contains(p, 1f);

        bool OnStreet(in Footprint f, float margin)
        {
            if (StreetEnds(f.Center)) return Terrain.Mountain.OnPath(f.Center, Mathf.Max(f.Extent.x, f.Extent.y) + 0.5f);
            foreach (var s in _streets)
                if (s.Distance(f.Center) < (s.AlongX ? f.Extent.y : f.Extent.x) + margin) return true;
            return false;
        }

        /// <summary>Emprise dans la carte, à ces distances au moins de ce qui est déjà posé.</summary>
        bool Free(in Footprint f, float fromBuildings, float fromProps)
        {
            if (!Inside(f)) return false;
            if (Terrain.Mountain != null && Terrain.Mountain.OnPath(f.Center, Mathf.Max(f.Extent.x, f.Extent.y) + 0.4f)) return false;
            foreach (var b in _buildings) if (b.Ground.Gap(f) < fromBuildings) return false;
            foreach (var s in _shelters) if (s.Gap(f) < fromBuildings) return false;
            if (MiddleGround.Half.x > 0f && MiddleGround.Gap(f) < fromBuildings) return false;
            foreach (var p in _props) if (p.Ground.Gap(f) < fromProps) return false;
            foreach (var t in _trees) if (f.Distance(new Vector2(t.Position.x, t.Position.z)) < 0.9f) return false;
            return true;
        }

        Vector2 Anywhere(float margin = 0f)
        {
            float r = CityTerrain.Buildable - margin;
            var p = Vector2.zero;
            for (int i = 0; i < 30; i++)
            {
                p = new Vector2(_rng.Range(-r, r), _rng.Range(-r, r));
                if (Edge.Contains(p, CityEdge.Margin + margin)) break;
            }
            return p;
        }

        // ---------- Rues et bâtiments ----------

        void LayStreets()
        {
            int along = Style == CityStyle.Clearing ? _rng.Int(0, 1) : Style == CityStyle.Hamlet ? 1 : Style == CityStyle.Town ? _rng.Int(1, 3) : _rng.Int(3, 5);
            int across = Style == CityStyle.Clearing ? 0 : Style == CityStyle.Hamlet ? _rng.Int(0, 1) : Style == CityStyle.Town ? _rng.Int(1, 3) : _rng.Int(3, 5);
            if (_rng.Chance(0.5f)) (along, across) = (across, along);
            Lay(true, along);
            Lay(false, across);

            void Lay(bool alongX, int count)
            {
                float space = 2f * CityTerrain.Buildable / Mathf.Max(1, count), shift = space * (count == 1 ? 0.3f : 0.14f);
                for (int i = 0; i < count; i++)
                {
                    float at = -CityTerrain.Buildable + space * (i + 0.5f) + _rng.Range(-shift, shift);
                    _streets.Add(new CityStreet(alongX, Mathf.Round(at / CityTerrain.Step) * CityTerrain.Step)); // bord net sur la grille
                }
            }
        }

        BuildingKind RandomKind()
        {
            float r = _rng.Range(0f, 1f);
            switch (Style)
            {
                case CityStyle.Clearing: return r < 0.8f ? BuildingKind.House : BuildingKind.Hangar;
                case CityStyle.Hamlet: return r < 0.7f ? BuildingKind.House : r < 0.85f ? BuildingKind.Block : BuildingKind.Hangar;
                case CityStyle.Town: return r < 0.5f ? BuildingKind.House : r < 0.85f ? BuildingKind.Block : r < 0.93f ? BuildingKind.Tower : BuildingKind.Hangar;
                default: return r < 0.3f ? BuildingKind.House : r < 0.72f ? BuildingKind.Block : r < 0.95f ? BuildingKind.Tower : BuildingKind.Hangar;
            }
        }

        (int w, int d, int storeys) RandomSize(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.House: return (_rng.Int(3, 4), _rng.Int(2, 3), _rng.Int(1, 2));
                case BuildingKind.Block: return (_rng.Int(4, 6), _rng.Int(3, 4), _rng.Int(2, Mathf.Max(2, Mathf.Min(4, _tallest))));
                case BuildingKind.Tower: return (_rng.Int(4, 5), _rng.Int(4, 5), _rng.Int(Mathf.Max(3, _tallest - 2), Mathf.Max(3, _tallest)));
                default: return (_rng.Int(5, 7), _rng.Int(4, 5), 1);
            }
        }

        bool NearMountain(in Footprint f) => Terrain.Mountain != null && Terrain.Mountain.Contains(f.Center, CityMountain.Apart + f.Half.magnitude);

        bool TryBuild(BuildingKind kind, (int w, int d, int storeys) size, Vector2 at, float yaw)
        {
            var ground = new Footprint(at, CityBuilding.HalfSize(size.w, size.d), yaw);
            if (NearMountain(ground) || !Free(ground, BuildingGap, 0f) || OnStreet(ground, CityStreet.HalfRoad + CityStreet.Sidewalk + 0.4f)) return false;
            _buildings.Add(new CityBuilding(kind, ground, size.storeys, _rng.Chance(_ruins), _rng));
            return true;
        }

        void LayBuildings(int count)
        {
            // Le long des rues d'abord, façade vers la chaussée.
            var lots = new List<(CityStreet street, float along, float side)>();
            foreach (var s in _streets)
                for (float t = -CityTerrain.Buildable + 6f; t < CityTerrain.Buildable - 6f; t += 4f)
                {
                    lots.Add((s, t, 1f));
                    lots.Add((s, t, -1f));
                }
            _rng.Shuffle(lots);
            int byStreet = _streets.Count == 0 ? 0 : Mathf.CeilToInt(count * 0.8f);
            foreach (var (street, along, side) in lots)
            {
                if (_buildings.Count >= byStreet) break;
                var kind = RandomKind();
                var size = RandomSize(kind);
                float back = kind == BuildingKind.House ? _rng.Range(0.5f, 4f) : 0.5f;
                float aside = CityStreet.HalfRoad + CityStreet.Sidewalk + back + size.d * CityBuilding.Cell * 0.5f;
                // Devant = −z local : regarder la rue depuis le côté où l'on est.
                float yaw = street.AlongX ? (side > 0f ? 0f : 180f) : (side > 0f ? 90f : 270f);
                TryBuild(kind, size, street.Point(along, side * aside), yaw);
            }
            bool straight = Style >= CityStyle.Town;
            for (int tries = 0; _buildings.Count < count && tries < 3000; tries++)
            {
                var kind = RandomKind();
                TryBuild(kind, RandomSize(kind), Anywhere(4f), straight ? _rng.Int(0, 3) * 90f : _rng.Int(0, 23) * 15f);
            }
        }

        // ---------- Départs ----------

        /// <summary>Ouvert vers le milieu, à un quart de tour près.</summary>
        static float Facing(Vector2 way) => Mathf.Abs(way.x) > Mathf.Abs(way.y) ? (way.x > 0f ? 270f : 90f) : (way.y > 0f ? 180f : 0f);

        bool CanStart(in Footprint f) => !NearMountain(f) && Free(f, BuildingGap, 0f) && !OnStreet(f, CityStreet.HalfRoad + CityStreet.Sidewalk + 1f);

        /// <summary>
        /// Le milieu, les deux bases et le cercle des départs, avant les bâtiments : ils ont la place qu'il faut, et des distances égales.
        /// </summary>
        void LayStarts()
        {
            const int turns = 120;
            var dirs = new Vector2[turns];
            for (int i = 0; i < turns; i++) // arrondi : pareil sur tous les processeurs
                dirs[i] = new Vector2((float)System.Math.Round(System.Math.Cos(i * 2.0 * System.Math.PI / turns), 5), (float)System.Math.Round(System.Math.Sin(i * 2.0 * System.Math.PI / turns), 5));
            int first = _rng.Int(0, turns - 1);
            List<int> ring = null;
            float ringFar = 0f;
            for (float off = 0f; off <= 60f && ring == null; off += 4f)
                for (int k = 0; k < (off == 0f ? 1 : 12) && ring == null; k++)
                {
                    var middle = dirs[(first + k * 10) % turns] * off;
                    var ground = new Footprint(middle, new Vector2(2.5f, 2.5f), 0f);
                    MiddleGround = default;
                    _shelters.Clear();
                    if (!CanStart(ground)) continue;
                    MiddleGround = ground;
                    if (!LayBases(middle)) continue;
                    ring = Ring(middle, out ringFar);
                }
            if (ring == null) throw new System.InvalidOperationException("ville sans place pour les départs : " + Seed);
            foreach (int i in ring) _shelters.Add(new Footprint(MiddleGround.Center + dirs[i] * ringFar, CityShelter.Half, Facing(dirs[i])));

            // Face à face autant que possible, et le plus loin possible.
            bool LayBases(Vector2 middle)
            {
                for (float far = 110f; far >= 60f; far -= 5f)
                    for (int aside = 0; aside <= 10; aside += 2)
                        for (int t = 0; t < turns; t++)
                        {
                            Vector2 a = dirs[(first + t) % turns], b = dirs[(first + t + turns / 2 + aside) % turns];
                            Footprint one = new Footprint(middle + a * far, CityShelter.BaseHalf, Facing(a)), two = new Footprint(middle + b * far, CityShelter.BaseHalf, Facing(b));
                            if (!CanStart(one) || !CanStart(two)) continue;
                            _shelters.Add(one);
                            _shelters.Add(two);
                            return true;
                        }
                return false;
            }

            // Tous à la même distance ; de toutes les distances possibles, celle où les voisins sont le plus loin les uns des autres.
            List<int> Ring(Vector2 middle, out float radius)
            {
                List<int> best = null;
                float widest = 26f;
                radius = 0f;
                for (float far = 100f; far >= 50f; far -= 2.5f)
                {
                    var can = new List<int>();
                    for (int i = 0; i < turns; i++) if (CanStart(new Footprint(middle + dirs[i] * far, CityShelter.Half, 0f))) can.Add(i);
                    if (can.Count < RingCount) continue;
                    var chosen = new List<int> { can[first % can.Count] };
                    float least = float.PositiveInfinity;
                    while (chosen.Count < RingCount)
                    {
                        int next = can[0];
                        float away = -1f;
                        foreach (int c in can)
                        {
                            float near = 1000f;
                            foreach (int o in chosen) near = Mathf.Min(near, Vector2.Distance(dirs[c], dirs[o]) * far);
                            if (near > away) (away, next) = (near, c);
                        }
                        least = Mathf.Min(least, away);
                        chosen.Add(next);
                    }
                    if (least > widest) (widest, best, radius) = (least, chosen, far);
                }
                return best;
            }
        }

        /// <summary>Les autres départs, chacun aussi loin que possible de tous.</summary>
        void LaySpawns()
        {
            var free = new List<Vector2>();
            for (int tries = 0; tries < 6000 && free.Count < 400; tries++)
            {
                var at = Anywhere(2f);
                if (CanStart(new Footprint(at, CityShelter.Half, 0f))) free.Add(at);
            }
            var chosen = new List<Vector2>();
            foreach (var s in _shelters) chosen.Add(s.Center);
            while (chosen.Count < 2 + SpawnCount)
            {
                var best = free[0];
                float far = -1f;
                foreach (var c in free)
                {
                    float near = 1000f;
                    foreach (var o in chosen) near = Mathf.Min(near, Vector2.Distance(c, o));
                    if (near > far) { far = near; best = c; }
                }
                chosen.Add(best);
                _shelters.Add(new Footprint(best, CityShelter.Half, Facing(best)));
            }
        }

        void ShapeGround(List<CityBuilding> houses)
        {
            var pads = new List<CityPad>();
            foreach (var b in _buildings) pads.Add(new CityPad { Ground = b.Ground, Height = Terrain.Natural(b.Ground.Center.x, b.Ground.Center.y) });
            foreach (var s in _shelters) pads.Add(new CityPad { Ground = s, Height = Terrain.Natural(s.Center.x, s.Center.y) });
            foreach (var b in houses) pads.Add(new CityPad { Ground = b.Ground, Height = Terrain.Natural(b.Ground.Center.x, b.Ground.Center.y) });
            pads.Add(new CityPad { Ground = MiddleGround, Height = Terrain.Natural(MiddleGround.Center.x, MiddleGround.Center.y) });
            CityTerrain.Relax(pads);
            Terrain.Shape(pads);
            for (int i = 0; i < _buildings.Count; i++) _buildings[i].FloorY = pads[i].Height + CityBuilding.FloorLift;
            for (int i = 0; i < houses.Count; i++) houses[i].FloorY = pads[_buildings.Count + _shelters.Count + i].Height + CityBuilding.FloorLift;
            for (int i = 0; i < _shelters.Count; i++)
            {
                var s = _shelters[i];
                (i < 2 ? _bases : _spawns).Add(new CitySpawn(new Vector3(s.Center.x, pads[_buildings.Count + i].Height + CityBuilding.FloorLift, s.Center.y), s.Yaw));
            }
            Middle = new Vector3(MiddleGround.Center.x, pads[pads.Count - 1].Height, MiddleGround.Center.y);
        }

        // ---------- Couverts et arbres ----------

        PropKind RandomProp(bool street)
        {
            if (street) return _rng.Pick(PropKind.Car, PropKind.Car, PropKind.Van, PropKind.Barrier, PropKind.Sandbags, PropKind.Rubble);
            return Paved
                ? _rng.Pick(PropKind.Barrier, PropKind.BrokenWall, PropKind.BrokenWall, PropKind.Sandbags, PropKind.Crates, PropKind.Crates, PropKind.Container, PropKind.Car, PropKind.Rubble, PropKind.Rubble)
                : _rng.Pick(PropKind.BrokenWall, PropKind.BrokenWall, PropKind.Hay, PropKind.Hay, PropKind.Log, PropKind.Log, PropKind.Crates, PropKind.Sandbags, PropKind.Car, PropKind.Rubble, PropKind.Container);
        }

        bool TryProp(PropKind kind, Vector2 at, float yaw)
        {
            // Sur la montagne : ce qu'on y trouverait. Une voiture n'y tiendrait pas.
            if (StreetEnds(at) && Terrain.Normal(at.x, at.y).y < 0.94f) kind = _rng.Pick(PropKind.Log, PropKind.Log, PropKind.BrokenWall);
            // Des gravats : seulement là où un immeuble s'est écroulé.
            if (kind == PropKind.Rubble && !NearRuin(at, 5f)) kind = Paved && OnStreet(new Footprint(at, Vector2.one, 0f), CityStreet.HalfRoad) ? PropKind.Barrier : PropKind.BrokenWall;
            var ground = new Footprint(at, CityProp.HalfSize(kind), yaw);
            if (!Free(ground, WallGap, PropGap)) return false;
            foreach (var p in _parkings) if (p.Ground.Gap(ground) < 0.6f) return false; // une place vide reste vide
            _props.Add(new CityProp(kind, at, yaw, _rng) { Y = Terrain.Height(at), Up = Terrain.Normal(at.x, at.y) });
            return true;
        }

        bool NearRuin(Vector2 at, float reach)
        {
            foreach (var b in _buildings) if (b.Ruined && b.Ground.Distance(at) < reach) return true;
            return false;
        }

        /// <summary>Petites zones de stationnement le long des rues goudronnées, loin des carrefours, avec des voitures bien garées. Tirées à part.</summary>
        void LayParkings()
        {
            if (!Paved) return;
            var rng = new CityRandom(Seed ^ 0x4b91);
            foreach (var s in _streets)
                for (int tries = 0; tries < 14 && _parkings.Count < 4; tries++)
                {
                    float half = CityParking.Length * 0.5f, mid = rng.Range(half - CityTerrain.Buildable, CityTerrain.Buildable - half);
                    var zone = new CityParking(s, mid - half, rng.Pick(-1f, 1f));
                    bool clear = true;
                    foreach (var o in _streets) if (o.AlongX != s.AlongX && Mathf.Abs(o.At - mid) < half + 9f) clear = false;
                    if (!clear || !Free(zone.Ground, WallGap, PropGap) || StreetEnds(zone.Ground.Center)) continue;
                    int empty = rng.Int(0, CityParking.Places * 2 - 1); // une fois sur deux, une place vide
                    int cars = 0;
                    for (int i = 0; i < CityParking.Places; i++)
                    {
                        if (i == empty) continue;
                        var at = zone.Place(i);
                        var car = new Footprint(at, CityProp.HalfSize(PropKind.Car), (s.AlongX ? 0f : 90f) + rng.Range(-1.5f, 1.5f) + (rng.Chance(0.2f) ? 180f : 0f));
                        if (!Free(car, WallGap, PropGap)) continue;
                        _props.Add(new CityProp(PropKind.Car, at, car.Yaw, rng) { Y = Terrain.Height(at), Up = Terrain.Normal(at.x, at.y) });
                        cars++;
                    }
                    if (cars > 0) _parkings.Add(zone);
                    break;
                }
        }

        void LayProps(int count)
        {
            int placed = 0;
            // D'abord un tas au pied de chaque ruine, s'il y a la place.
            foreach (var b in _buildings)
                for (int i = 0; b.Ruined && i < 3; i++)
                {
                    int side = _rng.Int(0, 3);
                    float out_ = WallGap + CityProp.HalfSize(PropKind.Rubble).y + 0.1f, s = _rng.Range(-0.7f, 0.7f);
                    var local = side < 2 ? new Vector3(s * b.Ground.Half.x, 0f, (side == 0 ? -1f : 1f) * (b.Ground.Half.y + out_)) : new Vector3((side == 2 ? -1f : 1f) * (b.Ground.Half.x + out_), 0f, s * b.Ground.Half.y);
                    var at = b.ToCity(local);
                    if (!TryProp(PropKind.Rubble, new Vector2(at.x, at.z), b.Ground.Yaw + (side < 2 ? 0f : 90f))) continue;
                    placed++;
                    break;
                }
            for (int tries = 0; placed < count && tries < count * 8; tries++)
            {
                bool street = Paved && _streets.Count > 0 && _rng.Chance(0.4f);
                var kind = RandomProp(street);
                if (street)
                {
                    var s = _streets[_rng.Int(0, _streets.Count - 1)];
                    float yaw = (s.AlongX ? 0f : 90f) + _rng.Range(-12f, 12f) + (_rng.Chance(0.15f) ? 60f : 0f); // parfois en travers
                    if (TryProp(kind, s.Point(_rng.Range(-CityTerrain.Buildable, CityTerrain.Buildable), _rng.Pick(-1.7f, 1.7f)), yaw)) placed++;
                }
                else if (TryProp(kind, Anywhere(), _rng.Range(0f, 360f))) placed++;
            }
        }

        bool TryTree(TreeKind kind, Vector2 at)
        {
            float room = kind == TreeKind.Bush ? 1.3f : kind == TreeKind.Oak ? 3.6f : 2.4f; // le feuillage n'entre pas chez les gens
            var trunk = new Footprint(at, new Vector2(0.3f, 0.3f), 0f);
            if (!Inside(trunk) || OnStreet(trunk, CityStreet.HalfRoad + (Paved ? 0.3f : 0.8f))) return false;
            if (Terrain.Mountain != null && Terrain.Mountain.OnPath(at, 0.6f)) return false;
            foreach (var b in _buildings) if (b.Ground.Distance(at) < room) return false;
            foreach (var s in _shelters) if (s.Distance(at) < room) return false;
            if (MiddleGround.Distance(at) < room) return false;
            foreach (var p in _props) if (p.Ground.Distance(at) < 1f) return false;
            foreach (var t in _trees) if ((new Vector2(t.Position.x, t.Position.z) - at).sqrMagnitude < 2.6f * 2.6f) return false;
            _trees.Add(new CityTree(kind, _rng.Int(0, TreeModels - 1), new Vector3(at.x, Terrain.Height(at) - 0.05f, at.y), _rng.Range(0f, 360f), _rng.Range(0.75f, 1.25f)));
            return true;
        }

        void LayTrees(int count)
        {
            int wood = _rng.Int(1, 1 << 20);
            bool conifers = _rng.Chance(0.5f); // forêt de pins ou de feuillus
            float dead = _rng.Chance(0.25f) ? 0.35f : 0.06f;
            for (int tries = 0; _trees.Count < count && tries < count * 12; tries++)
            {
                var at = Anywhere();
                float grove = CityTerrain.Noise(at.x, at.y, 34f, wood); // bosquets et trouées
                bool slope = StreetEnds(at);
                if (slope) grove += 0.15f;
                if (_rng.Range(0f, 1f) > Mathf.Clamp01((grove - 0.3f) * 2.6f) + 0.06f) continue;
                float r = _rng.Range(0f, 1f);
                var kind = r < 0.2f ? TreeKind.Bush : r < 0.2f + dead ? TreeKind.Dead : conifers
                    ? (r < 0.8f ? TreeKind.Pine : r < 0.92f ? TreeKind.Birch : TreeKind.Oak)
                    : (r < 0.55f ? TreeKind.Oak : r < 0.78f ? TreeKind.Birch : r < 0.92f ? TreeKind.Poplar : TreeKind.Pine);
                if (slope && kind != TreeKind.Bush && kind != TreeKind.Dead) kind = TreeKind.Pine;
                TryTree(kind, at);
            }
        }

        /// <summary>Distance à l'abri le plus proche : bâtiment, objet, abri de départ ou vrai tronc.</summary>
        public float CoverDistance(Vector2 at)
        {
            float best = 1000f;
            foreach (var b in _buildings) best = Mathf.Min(best, b.Ground.Distance(at));
            foreach (var s in _shelters) best = Mathf.Min(best, s.Distance(at));
            foreach (var p in _props) best = Mathf.Min(best, p.Ground.Distance(at));
            foreach (var t in _trees) if (t.TrunkRadius > 0.18f) best = Mathf.Min(best, Vector2.Distance(new Vector2(t.Position.x, t.Position.z), at));
            return best;
        }

        /// <summary>Tout endroit trop découvert reçoit un abri, au hasard dans les parages.</summary>
        void LayCover()
        {
            const float step = 6f;
            for (float x = -CityTerrain.Buildable + 2f; x <= CityTerrain.Buildable - 2f; x += step)
                for (float z = -CityTerrain.Buildable + 2f; z <= CityTerrain.Buildable - 2f; z += step)
                {
                    var at = new Vector2(x, z);
                    if (!Edge.Contains(at, CityEdge.Margin)) continue;
                    for (int tries = 0; tries < 8 && CoverDistance(at) > CoverReach; tries++)
                    {
                        var near = at + new Vector2(_rng.Range(-3f, 3f), _rng.Range(-3f, 3f));
                        var spot = new Footprint(near, Vector2.one, 0f);
                        TryProp(RandomProp(Paved && OnStreet(spot, CityStreet.HalfRoad)), near, _rng.Range(0f, 360f));
                    }
                }
        }

        /// <summary>Empreinte du plan : deux machines qui ne trouvent pas la même n'ont pas la même ville.</summary>
        public uint Print()
        {
            uint h = 2166136261;
            void Mix(float v) { unchecked { h = (h ^ (uint)Mathf.RoundToInt(v * 20f)) * 16777619u; } }
            foreach (var b in _buildings) { Mix(b.Ground.Center.x); Mix(b.Ground.Center.y); Mix(b.Storeys); Mix(b.Pieces.Count); }
            foreach (var p in _props) { Mix(p.Ground.Center.x); Mix(p.Ground.Center.y); Mix((int)p.Kind); }
            foreach (var t in _trees) { Mix(t.Position.x); Mix(t.Position.z); }
            foreach (var s in _spawns) { Mix(s.Position.x); Mix(s.Position.z); }
            foreach (var s in _bases) { Mix(s.Position.x); Mix(s.Position.z); }
            return h;
        }
    }
}
