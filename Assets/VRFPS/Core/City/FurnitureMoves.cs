using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>De quel côté un meuble est couché (repère du meuble : il regarde +z).</summary>
    public enum FurnitureTip : byte { Up, Front, Back, Right, Left }

    /// <summary>Meubles qu'on pousse et qu'on renverse : lesquels, à quelle allure, ce qui en tombe, ce qu'ils arrêtent d'une balle.</summary>
    public static class FurnitureMoves
    {
        /// <summary>Allure où un homme le pousse (m/s) ; 0 : il ne bouge pas (scellé, raccordé, trop lourd).</summary>
        public static float Pace(FurnitureKind k)
        {
            switch (k)
            {
                case FurnitureKind.Chair:
                case FurnitureKind.OfficeChair:
                case FurnitureKind.Plant:
                case FurnitureKind.Nightstand: return 1.9f;
                case FurnitureKind.CoffeeTable:
                case FurnitureKind.Armchair:
                case FurnitureKind.Drum: return 1.5f;
                case FurnitureKind.DiningTable:
                case FurnitureKind.Television:
                case FurnitureKind.Boxes: return 1.2f;
                case FurnitureKind.Sofa:
                case FurnitureKind.Desk:
                case FurnitureKind.FilingCabinet:
                case FurnitureKind.Rack:
                case FurnitureKind.Washer: return 0.9f;
                case FurnitureKind.Bed:
                case FurnitureKind.DoubleBed:
                case FurnitureKind.Wardrobe:
                case FurnitureKind.Bookcase:
                case FurnitureKind.Fridge:
                case FurnitureKind.Pallet: return 0.65f;
                default: return 0f;
            }
        }

        public static bool Movable(FurnitureKind k) => Pace(k) > 0f;
        /// <summary>Un lit ou une palette se pousse, mais ne se couche pas.</summary>
        public static bool Tips(FurnitureKind k) => Movable(k) && k != FurnitureKind.Bed && k != FurnitureKind.DoubleBed && k != FurnitureKind.Pallet;

        /// <summary>Haut et plus large que profond (étagère, armoire, rayon) : il ne tient pas dressé sur son petit côté, il tombe vers l'avant ou l'arrière.</summary>
        public static bool Slim(FurnitureKind k) { var s = Furniture.Size(k); return s.y > Tall && s.x > s.z * 1.3f; }
        /// <summary>Assez haut pour rester penché contre ce qui l'arrête.</summary>
        public static bool Leans(FurnitureKind k) => Furniture.Size(k).y > Tall;
        const float Tall = 1.2f;
        /// <summary>Penché : entre ces parts d'une chute complète ; plus droit que la première, il retombe sur ses pieds.</summary>
        public const float LeanFrom = 0.14f, LeanStep = 0.04f;

        /// <summary>Part des dégâts d'une balle qui traverse : mou, bois, métal ; 0 : béton ou fonte, elle s'arrête.</summary>
        public static float Through(FurnitureKind k)
        {
            switch (k)
            {
                case FurnitureKind.Bed:
                case FurnitureKind.DoubleBed:
                case FurnitureKind.Sofa:
                case FurnitureKind.Armchair:
                case FurnitureKind.OfficeChair:
                case FurnitureKind.Plant:
                case FurnitureKind.Boxes:
                case FurnitureKind.BinBags: return 0.6f;
                case FurnitureKind.Fridge:
                case FurnitureKind.Stove:
                case FurnitureKind.Washer:
                case FurnitureKind.FilingCabinet:
                case FurnitureKind.Drum:
                case FurnitureKind.Dumpster:
                case FurnitureKind.Bin:
                case FurnitureKind.Shelving:
                case FurnitureKind.Rack:
                case FurnitureKind.Bath: return 0.1f;
                case FurnitureKind.Wardrobe:
                case FurnitureKind.Nightstand:
                case FurnitureKind.CoffeeTable:
                case FurnitureKind.Television:
                case FurnitureKind.Bookcase:
                case FurnitureKind.DiningTable:
                case FurnitureKind.Chair:
                case FurnitureKind.Counter:
                case FurnitureKind.Sink:
                case FurnitureKind.Desk:
                case FurnitureKind.Till:
                case FurnitureKind.Workbench:
                case FurnitureKind.Pallet:
                case FurnitureKind.Bench: return 0.35f;
                default: return 0f;
            }
        }

        public static bool Steel(FurnitureKind k) => Through(k) == 0.1f;

        /// <summary>Où passe le modèle quand le meuble se couche : il pivote sur l'arête du bas. <paramref name="part"/> : 0 debout, 1 au sol.</summary>
        public static Pose Lying(FurnitureKind k, FurnitureTip tip, float part = 1f)
        {
            var s = Furniture.Size(k);
            Vector3 edge;
            Quaternion turn;
            switch (tip)
            {
                case FurnitureTip.Front: edge = new Vector3(0f, 0f, s.z); turn = Quaternion.Euler(90f * part, 0f, 0f); break;
                case FurnitureTip.Back: edge = Vector3.zero; turn = Quaternion.Euler(-90f * part, 0f, 0f); break;
                case FurnitureTip.Right: edge = new Vector3(s.x * 0.5f, 0f, 0f); turn = Quaternion.Euler(0f, 0f, -90f * part); break;
                case FurnitureTip.Left: edge = new Vector3(-s.x * 0.5f, 0f, 0f); turn = Quaternion.Euler(0f, 0f, 90f * part); break;
                default: return Pose.identity;
            }
            return new Pose(edge - turn * edge, turn);
        }

        /// <summary>Boîte qui contient tout ce qui est solide, une fois couché ainsi (repère du meuble debout).</summary>
        public static Bounds Space(FurnitureKind k, FurnitureTip tip, float part = 1f)
        {
            var at = Lying(k, tip, part);
            Bounds? all = null;
            foreach (var solid in Furniture.Solids(k))
                for (int i = 0; i < 8; i++)
                {
                    var p = at.position + at.rotation * (solid.center + Vector3.Scale(solid.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (!(all is Bounds b)) { all = new Bounds(p, Vector3.zero); continue; }
                    b.Encapsulate(p);
                    all = b;
                }
            return all ?? default;
        }

        /// <summary>Côtés où il peut tomber quand on le pousse dans ce sens (repère du meuble) : le plus proche d'abord, jamais vers celui qui pousse.</summary>
        public static IEnumerable<FurnitureTip> Falls(FurnitureKind k, Vector3 push)
        {
            bool slim = Slim(k);
            var sides = new List<(FurnitureTip tip, float along)>
            {
                (FurnitureTip.Front, push.z), (FurnitureTip.Back, -push.z), (FurnitureTip.Right, push.x), (FurnitureTip.Left, -push.x),
            };
            sides.Sort((a, b) => b.along.CompareTo(a.along));
            foreach (var (tip, along) in sides)
                if (!slim) { if (along > sides[3].along) yield return tip; }
                else if ((tip == FurnitureTip.Front || tip == FurnitureTip.Back) && along > -0.35f * push.magnitude) yield return tip;
        }

        // ---------- Ce qui est posé dessus ----------

        /// <summary>Hauteur du plateau ; au-dessus, tout est posé. 0 : rien ne traîne dessus.</summary>
        static float Table(FurnitureKind k)
        {
            switch (k)
            {
                case FurnitureKind.Nightstand:
                case FurnitureKind.CoffeeTable:
                case FurnitureKind.DiningTable:
                case FurnitureKind.Desk: return Furniture.Size(k).y;
                case FurnitureKind.Television: return 0.48f;
                default: return 0f;
            }
        }

        /// <summary>Livres d'une étagère, produits d'un rayon : ils ne tombent que s'il se renverse, ou soufflés.</summary>
        public static bool Shelved(FurnitureKind k) => k == FurnitureKind.Bookcase || k == FurnitureKind.Rack;
        /// <summary>Quelque chose peut en tomber.</summary>
        public static bool Laden(FurnitureKind k) => Shelved(k) || Table(k) > 0f;

        /// <summary>Sépare le meuble de ce qui est posé dessus : chaque objet est une liste de pièces qui se touchent vues de dessus.</summary>
        public static List<CityPiece> Split(FurnitureKind k, int look, List<List<CityPiece>> things)
        {
            var bare = new List<CityPiece>();
            float table = Table(k);
            var loose = new List<(CityPiece piece, Rect on)>();
            foreach (var p in Furniture.Model(k, look))
            {
                bool on = k == FurnitureKind.Rack ? p.Size.x < 0.25f && p.Size.y < 0.3f && p.Size.x > 0.035f : Shelved(k) ? p.Size.x < 0.08f && p.Size.y < 0.4f && p.Size.z < Furniture.Size(k).z - 0.02f : table > 0f && Low(p) > table - 0.012f;
                if (!on) { bare.Add(p); continue; }
                var half = Flat(p);
                loose.Add((p, Rect.MinMaxRect(p.Center.x - half.x, p.Center.z - half.y, p.Center.x + half.x, p.Center.z + half.y)));
            }
            while (loose.Count > 0)
            {
                var one = new List<CityPiece>();
                var ground = new List<Rect> { loose[0].on };
                one.Add(loose[0].piece);
                loose.RemoveAt(0);
                for (bool more = !Shelved(k); more;)
                {
                    more = false;
                    for (int i = loose.Count - 1; i >= 0; i--)
                    {
                        if (!ground.Exists(g => g.Overlaps(loose[i].on))) continue;
                        one.Add(loose[i].piece);
                        ground.Add(loose[i].on);
                        loose.RemoveAt(i);
                        more = true;
                    }
                }
                things.Add(one);
            }
            return bare;
        }

        /// <summary>Demi-encombrement d'une pièce tournée, dans les trois sens.</summary>
        static Vector3 Reach(in CityPiece p)
        {
            var q = Quaternion.Euler(p.Euler);
            var h = p.Size * 0.5f;
            Vector3 x = q * new Vector3(h.x, 0f, 0f), y = q * new Vector3(0f, h.y, 0f), z = q * new Vector3(0f, 0f, h.z);
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }

        static float Low(in CityPiece p) => p.Center.y - Reach(p).y;
        static Vector2 Flat(in CityPiece p) { var r = Reach(p); return new Vector2(r.x, r.z); }

        /// <summary>Boîte de quelques pièces.</summary>
        public static Bounds Around(List<CityPiece> pieces)
        {
            var b = new Bounds(pieces[0].Center, Reach(pieces[0]) * 2f);
            foreach (var p in pieces) b.Encapsulate(new Bounds(p.Center, Reach(p) * 2f));
            return b;
        }
    }
}
