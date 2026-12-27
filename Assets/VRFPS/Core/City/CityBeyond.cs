using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum Crop : byte { Ploughed, Stubble, Green }

    /// <summary>Un champ : son emprise, les sillons le long de z, et des haies sur certains côtés (bits : -x, +x, -z, +z).</summary>
    public readonly struct CityParcel
    {
        public readonly Footprint Ground;
        public readonly Crop Crop;
        public readonly int Hedges;
        public CityParcel(Footprint ground, Crop crop, int hedges) { Ground = ground; Crop = crop; Hedges = hedges; }
    }

    /// <summary>
    /// Ce qu'on voit derrière les barrages, sans jamais y aller : le sol continue sans couture jusqu'aux montagnes, avec des maisons, des bois et
    /// des champs. Le sol est fait d'anneaux carrés posés les uns autour des autres, le premier exactement sur le bord du terrain.
    /// </summary>
    public sealed class CityBeyond
    {
        /// <summary>Anneaux : taille par rapport au terrain (150 m). Le dernier passe sous les montagnes.</summary>
        public static readonly float[] Rings = { 1f, 1.05f, 1.12f, 1.22f, 1.36f, 1.56f, 1.84f, 2.2f, 2.65f, 3.2f, 3.9f, 4.8f };
        public const int Around = CityTerrain.Cells * 4;

        readonly float[][] _h;
        readonly CityTerrain _terrain;
        readonly int _seed;

        public IReadOnlyList<CityBuilding> Buildings => _buildings;
        public IReadOnlyList<CityTree> Trees => _trees;
        readonly List<CityBuilding> _buildings = new List<CityBuilding>();
        readonly List<CityTree> _trees = new List<CityTree>();
        /// <summary>Champs, et chemins de terre qui relient chaque maison à sa rue.</summary>
        public IReadOnlyList<CityParcel> Parcels => _parcels;
        public IReadOnlyList<Footprint> Drives => _drives;
        readonly List<CityParcel> _parcels = new List<CityParcel>();
        readonly List<Footprint> _drives = new List<Footprint>(), _gardens = new List<Footprint>();
        /// <summary>Terrain clos de haies autour des maisons.</summary>
        public IReadOnlyList<Footprint> Gardens => _gardens;
        /// <summary>Une maison n'est jamais plus loin d'une rue, un immeuble encore moins (m).</summary>
        public const float HouseFromStreet = 60f, BlockFromStreet = 38f;

        /// <summary>Maisons à voir, à poser avant de donner sa forme au terrain ; elles tirent à part et ne changent pas la ville.</summary>
        public static List<CityBuilding> Houses(CityPlan plan)
        {
            var rng = new CityRandom(plan.Seed ^ 0x19f3);
            var list = new List<CityBuilding>();
            int count = plan.Style == CityStyle.Clearing ? 3 : plan.Style == CityStyle.Hamlet ? 9 : plan.Style == CityStyle.Town ? 18 : 24;
            float reach = plan.Style >= CityStyle.Town ? 75f : 130f;
            for (int tries = 0; list.Count < count && tries < 4000; tries++)
            {
                var at = new Vector2(rng.Range(-250f, 250f), rng.Range(-250f, 250f));
                float far = -plan.Edge.Depth(at);
                if (far < 16f || far > reach) continue;
                float roll = rng.Range(0f, 1f);
                bool city = plan.Style >= CityStyle.Town;
                var kind = !city ? (roll < 0.75f ? BuildingKind.House : BuildingKind.Hangar) : roll < 0.4f ? BuildingKind.House : roll < 0.78f ? BuildingKind.Block : BuildingKind.Tower;
                int w = kind == BuildingKind.House ? rng.Int(3, 4) : rng.Int(4, 6), d = kind == BuildingKind.House ? rng.Int(2, 3) : rng.Int(3, 4);
                int storeys = kind == BuildingKind.House ? rng.Int(1, 2) : kind == BuildingKind.Hangar ? 1 : kind == BuildingKind.Block ? rng.Int(2, 3) : rng.Int(4, plan.Style == CityStyle.Dense ? 7 : 5);
                var ground = new Footprint(at, CityBuilding.HalfSize(w, d), city ? rng.Int(0, 3) * 90f : rng.Int(0, 23) * 15f);
                float round = ground.Half.magnitude;
                if (far < round + 6f) continue;
                bool free = true;
                foreach (var b in list) free &= b.Ground.Gap(ground) > 7f;
                float street = float.PositiveInfinity;
                foreach (var s in plan.Streets) street = Mathf.Min(street, s.Distance(at));
                free &= street > round + CityStreet.HalfRoad + 2f;
                if (plan.Streets.Count > 0) free &= street < (kind == BuildingKind.House || kind == BuildingKind.Hangar ? HouseFromStreet : BlockFromStreet); // rien d'isolé au milieu des champs
                if (free) list.Add(new CityBuilding(kind, ground, storeys, false, rng));
            }
            return list;
        }

        public CityBeyond(CityPlan plan, List<CityBuilding> houses)
        {
            _terrain = plan.Terrain;
            _seed = plan.Seed & 0xffff;
            _h = new float[Rings.Length][];
            for (int k = 0; k < Rings.Length; k++)
            {
                _h[k] = new float[Around];
                for (int i = 0; i < Around; i++)
                {
                    var foot = Border(i);
                    float edge = _terrain.Height(foot), u = Mathf.Clamp01((Rings[k] - 1f) / 0.56f);
                    var at = foot * Rings[k];
                    float away = 2f + 9f * (CityTerrain.Noise(at.x, at.y, 170f, _seed) - 0.5f) * Mathf.Clamp01(Rings[k] - 0.6f);
                    _h[k][i] = Mathf.Lerp(edge, away, u * u * (3f - 2f * u));
                }
            }
            _buildings.AddRange(houses);
            foreach (var b in _buildings)
            {
                // Hors du terrain, rien n'est aplani : posé au plus haut de ses coins, le socle fait le reste.
                if (Mathf.Max(Mathf.Abs(b.Ground.Center.x), Mathf.Abs(b.Ground.Center.y)) + b.Ground.Half.magnitude < CityTerrain.HalfSize) continue;
                float top = Height(b.Ground.Center);
                for (int k = 0; k < 4; k++) top = Mathf.Max(top, Height(b.Ground.ToWorld(new Vector2((k & 1) == 0 ? -b.Ground.Half.x : b.Ground.Half.x, (k & 2) == 0 ? -b.Ground.Half.y : b.Ground.Half.y))));
                b.FloorY = top + CityBuilding.FloorLift;
            }
            Lay(plan);
            Plant(plan);
        }

        void Lay(CityPlan plan)
        {
            foreach (var b in _buildings)
            {
                CityStreet? best = null;
                foreach (var s in plan.Streets) if (best == null || s.Distance(b.Ground.Center) < best.Value.Distance(b.Ground.Center)) best = s;
                if (!(best is CityStreet street)) continue;
                var c = b.Ground.Center;
                float to = street.At - (street.AlongX ? c.y : c.x), side = Mathf.Sign(to), from = (street.AlongX ? b.Ground.Extent.y : b.Ground.Extent.x) * 0.8f, until = Mathf.Abs(to) - CityStreet.HalfRoad + 0.6f;
                if (until - from < 2f) continue;
                var way = street.AlongX ? new Vector2(0f, side) : new Vector2(side, 0f);
                var drive = new Footprint(c + way * ((from + until) * 0.5f), new Vector2(1.5f, (until - from) * 0.5f), street.AlongX ? 0f : 90f);
                bool free = !plan.StreetEnds(drive.Center) && plan.Edge.Depth(c + way * until) < -1f;
                foreach (var o in _buildings) if (o != b) free &= o.Ground.Gap(drive) > 0.5f;
                if (free) _drives.Add(drive);
            }
            foreach (var b in _buildings)
            {
                if (b.Kind != BuildingKind.House) continue;
                var g = new Footprint(b.Ground.Center, b.Ground.Half + new Vector2(5f, 6f), b.Ground.Yaw);
                bool free = plan.Edge.Depth(g.Center) < -(g.Half.magnitude + 2f) && !plan.StreetEnds(g.Center);
                foreach (var s in plan.Streets) free &= s.Distance(g.Center) > (s.AlongX ? g.Extent.y : g.Extent.x) + CityStreet.HalfRoad + 2.5f;
                foreach (var o in _buildings) free &= o == b || o.Ground.Gap(g) > 2.5f;
                foreach (var o in _gardens) free &= o.Gap(g) > 2.5f;
                if (free) _gardens.Add(g);
            }
            var rng = new CityRandom(plan.Seed ^ 0x6c1d);
            int count = plan.Style == CityStyle.Dense ? 20 : 24;
            for (int tries = 0; _parcels.Count < count && tries < 5000; tries++)
            {
                var f = new Footprint(new Vector2(rng.Range(-310f, 310f), rng.Range(-310f, 310f)), new Vector2(rng.Range(14f, 30f), rng.Range(18f, 38f)), rng.Int(0, 1) * 90f + rng.Range(-4f, 4f));
                var crop = (Crop)rng.Int(0, 2);
                int hedges = rng.Int(1, 15);
                bool free = true;
                for (int k = 0; k < 9 && free; k++)
                {
                    var p = f.ToWorld(new Vector2((k % 3 - 1) * f.Half.x, (k / 3 - 1) * f.Half.y));
                    free = plan.Edge.Depth(p) < -7f && !plan.StreetEnds(p);
                }
                if (!free) continue;
                foreach (var s in plan.Streets) free &= s.Distance(f.Center) > (s.AlongX ? f.Extent.y : f.Extent.x) + CityStreet.HalfRoad + 3f;
                foreach (var b in _buildings) free &= b.Ground.Gap(f) > 7f;
                foreach (var d in _drives) free &= d.Gap(f) > 1.5f;
                foreach (var g in _gardens) free &= g.Gap(f) > 3f;
                foreach (var o in _parcels) free &= o.Ground.Gap(f) > 4f;
                if (free) _parcels.Add(new CityParcel(f, crop, hedges));
            }
        }

        /// <summary>Point n° i du bord du terrain (un par maille), en tournant.</summary>
        public static Vector2 Border(int i)
        {
            const int n = CityTerrain.Cells;
            i = (i % Around + Around) % Around;
            int side = i / n;
            float t = CityTerrain.Coord(i % n);
            const float h = CityTerrain.HalfSize;
            return side == 0 ? new Vector2(t, -h) : side == 1 ? new Vector2(h, t) : side == 2 ? new Vector2(-t, h) : new Vector2(-h, -t);
        }

        public float RingHeight(int ring, int i) => _h[ring][(i % Around + Around) % Around];

        /// <summary>Hauteur du sol n'importe où, dans le terrain comme au-delà.</summary>
        public float Height(Vector2 p)
        {
            const float h = CityTerrain.HalfSize;
            float s = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) / h;
            if (s <= 1f) return _terrain.Height(p);
            var q = p / s; // sur le bord
            float along = q.y <= -h + 0.001f ? q.x + h : q.x >= h - 0.001f ? 2f * h + q.y + h : q.y >= h - 0.001f ? 4f * h + h - q.x : 6f * h + h - q.y;
            along /= CityTerrain.Step;
            int i = Mathf.FloorToInt(along), k = 0;
            float f = along - i;
            while (k < Rings.Length - 2 && Rings[k + 1] < s) k++;
            float t = Mathf.Clamp01((s - Rings[k]) / (Rings[k + 1] - Rings[k]));
            return Mathf.Lerp(Mathf.Lerp(RingHeight(k, i), RingHeight(k, i + 1), f), Mathf.Lerp(RingHeight(k + 1, i), RingHeight(k + 1, i + 1), f), t);
        }

        void Plant(CityPlan plan)
        {
            var rng = new CityRandom(plan.Seed ^ 0x5bd1);
            int count = plan.Style == CityStyle.Clearing ? 170 : plan.Style == CityStyle.Hamlet ? 140 : plan.Style == CityStyle.Town ? 110 : 80;
            bool pines = rng.Chance(0.5f);
            for (int tries = 0; _trees.Count < count && tries < count * 15; tries++)
            {
                var at = new Vector2(rng.Range(-340f, 340f), rng.Range(-340f, 340f));
                float far = -plan.Edge.Depth(at);
                if (far < 5f) continue;
                if (rng.Range(0f, 1f) > Mathf.Clamp01((CityTerrain.Noise(at.x, at.y, 60f, _seed + 3) - 0.35f) * 2.8f) + 0.05f) continue; // des bois et des clairières
                bool free = true;
                foreach (var b in _buildings) free &= b.Ground.Distance(at) > 3.5f;
                foreach (var s in plan.Streets) free &= s.Distance(at) > CityStreet.HalfRoad + 2f;
                foreach (var f in _parcels) free &= f.Ground.Distance(at) > 2.2f;
                foreach (var d in _drives) free &= d.Distance(at) > 1.5f;
                foreach (var t in _trees) free &= (new Vector2(t.Position.x, t.Position.z) - at).sqrMagnitude > 9f;
                if (!free) continue;
                float r = rng.Range(0f, 1f);
                var kind = r < 0.14f && far < 60f ? TreeKind.Bush : pines ? (r < 0.8f ? TreeKind.Pine : TreeKind.Birch) : (r < 0.5f ? TreeKind.Oak : r < 0.8f ? TreeKind.Poplar : TreeKind.Birch);
                _trees.Add(new CityTree(kind, rng.Int(0, CityPlan.TreeModels - 1), new Vector3(at.x, Height(at) - 0.1f, at.y), rng.Range(0f, 360f), rng.Range(0.9f, 1.5f)));
            }
        }
    }
}
