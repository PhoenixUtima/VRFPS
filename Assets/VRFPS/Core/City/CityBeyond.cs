using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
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

        /// <summary>Maisons à voir, à poser avant de donner sa forme au terrain ; elles tirent à part et ne changent pas la ville.</summary>
        public static List<CityBuilding> Houses(CityPlan plan)
        {
            var rng = new CityRandom(plan.Seed ^ 0x19f3);
            var list = new List<CityBuilding>();
            int count = plan.Style == CityStyle.Clearing ? 3 : plan.Style == CityStyle.Hamlet ? 9 : plan.Style == CityStyle.Town ? 18 : 24;
            float reach = plan.Style >= CityStyle.Town ? 75f : 130f;
            for (int tries = 0; list.Count < count && tries < 1500; tries++)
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
                foreach (var s in plan.Streets) free &= s.Distance(at) > round + CityStreet.HalfRoad + 2f;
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
            Plant(plan);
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
                foreach (var t in _trees) free &= (new Vector2(t.Position.x, t.Position.z) - at).sqrMagnitude > 9f;
                if (!free) continue;
                float r = rng.Range(0f, 1f);
                var kind = r < 0.14f && far < 60f ? TreeKind.Bush : pines ? (r < 0.8f ? TreeKind.Pine : TreeKind.Birch) : (r < 0.5f ? TreeKind.Oak : r < 0.8f ? TreeKind.Poplar : TreeKind.Birch);
                _trees.Add(new CityTree(kind, rng.Int(0, CityPlan.TreeModels - 1), new Vector3(at.x, Height(at) - 0.1f, at.y), rng.Range(0f, 360f), rng.Range(0.9f, 1.5f)));
            }
        }

        /// <summary>Champ labouré ou fauché à cet endroit : par grandes parcelles.</summary>
        public bool Field(int ring, int i) => ring > 1 && ring < Rings.Length - 2 && CityTerrain.Noise(i / 34 * 7.3f, ring / 2 * 5.1f, 1f, _seed + 9) > 0.62f;
    }
}
