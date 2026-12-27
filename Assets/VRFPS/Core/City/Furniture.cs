using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Meubles et mobilier : une ville ne garde que leur sorte et leur place. Ajouter à la fin.</summary>
    public enum FurnitureKind : byte
    {
        // chez les gens
        Bed, DoubleBed, Wardrobe, Nightstand, Sofa, Armchair, CoffeeTable, Television, Bookcase, DiningTable, Chair, Counter, Sink, Stove, Fridge, Bath, Basin, Toilet, Washer, Plant,
        // bureaux, boutiques, ateliers
        Desk, OfficeChair, FilingCabinet, Rack, Till, Workbench, Drum, Pallet, Boxes, Shelving,
        // rue
        Bench, Bin, Dumpster, Hydrant, StreetSign, StopSign, BusShelter, Bollard, Cabinet, Planter, BinBags, Mailbox, Cone, Bicycle, Woodpile, GasBottles, Litter, Manhole,
        // toits
        RoofUnit, WaterTank, Vent, SolarPanel, Clothesline,
        // panneaux : (passage piéton, cédez-le-passage, danger), (route barrée, sens interdit, déviation), noms de rues
        RoadSign, ClosedSign, NameSign, NameSign2,
    }

    /// <summary>Un meuble à sa place (repère de la ville). Son dos est au mur, il regarde +z.</summary>
    public readonly struct Furnished
    {
        public readonly FurnitureKind Kind;
        public readonly byte Look;
        public readonly Vector3 At;
        public readonly float Yaw;
        /// <summary>Renversé dès le départ : on est parti vite. Il se relève comme un autre.</summary>
        public readonly FurnitureTip Tip;
        public Furnished(FurnitureKind kind, int look, Vector3 at, float yaw, FurnitureTip tip = FurnitureTip.Up) { Kind = kind; Look = (byte)look; At = at; Yaw = yaw; Tip = tip; }
    }

    /// <summary>
    /// Modèles des meubles, dessinés avec les pièces de la ville. Repère : dos contre le mur en z = 0, devant vers +z, milieu en x = 0, pied en y = 0.
    /// Chaque modèle n'existe qu'une fois ; on le redessine à toutes ses places.
    /// </summary>
    public static class Furniture
    {
        /// <summary>Aspects de chaque sorte.</summary>
        public const int Looks = 3;

        /// <summary>Largeur, hauteur, profondeur (m).</summary>
        public static Vector3 Size(FurnitureKind k)
        {
            switch (k)
            {
                case FurnitureKind.Bed: return new Vector3(2.02f, 0.85f, 0.96f);
                case FurnitureKind.DoubleBed: return new Vector3(1.66f, 1.05f, 2.08f);
                case FurnitureKind.Wardrobe: return new Vector3(1.2f, 2f, 0.58f);
                case FurnitureKind.Nightstand: return new Vector3(0.45f, 0.5f, 0.4f);
                case FurnitureKind.Sofa: return new Vector3(1.95f, 0.82f, 0.88f);
                case FurnitureKind.Armchair: return new Vector3(0.88f, 0.82f, 0.86f);
                case FurnitureKind.CoffeeTable: return new Vector3(1.05f, 0.42f, 0.56f);
                case FurnitureKind.Television: return new Vector3(1.4f, 1.18f, 0.42f);
                case FurnitureKind.Bookcase: return new Vector3(0.92f, 1.95f, 0.32f);
                case FurnitureKind.DiningTable: return new Vector3(1.5f, 0.76f, 0.86f);
                case FurnitureKind.Chair: return new Vector3(0.44f, 0.9f, 0.46f);
                case FurnitureKind.Counter: return new Vector3(0.6f, 0.92f, 0.62f);
                case FurnitureKind.Sink: return new Vector3(0.9f, 0.92f, 0.62f);
                case FurnitureKind.Stove: return new Vector3(0.6f, 0.92f, 0.62f);
                case FurnitureKind.Fridge: return new Vector3(0.62f, 1.8f, 0.64f);
                case FurnitureKind.Bath: return new Vector3(1.6f, 0.58f, 0.72f);
                case FurnitureKind.Basin: return new Vector3(0.56f, 0.88f, 0.44f);
                case FurnitureKind.Toilet: return new Vector3(0.4f, 0.78f, 0.66f);
                case FurnitureKind.Washer: return new Vector3(0.6f, 0.86f, 0.58f);
                case FurnitureKind.Plant: return new Vector3(0.6f, 1.1f, 0.6f);
                case FurnitureKind.Desk: return new Vector3(1.4f, 0.75f, 0.7f);
                case FurnitureKind.OfficeChair: return new Vector3(0.56f, 0.98f, 0.56f);
                case FurnitureKind.FilingCabinet: return new Vector3(0.48f, 1.32f, 0.6f);
                case FurnitureKind.Rack: return new Vector3(1.3f, 1.55f, 0.5f);
                case FurnitureKind.Till: return new Vector3(1.6f, 0.98f, 0.6f);
                case FurnitureKind.Workbench: return new Vector3(2f, 0.92f, 0.72f);
                case FurnitureKind.Drum: return new Vector3(0.6f, 0.9f, 0.6f);
                case FurnitureKind.Pallet: return new Vector3(1.2f, 0.95f, 1f);
                case FurnitureKind.Boxes: return new Vector3(1f, 1.05f, 0.6f);
                case FurnitureKind.Shelving: return new Vector3(2.2f, 2.3f, 0.62f);
                case FurnitureKind.Bench: return new Vector3(1.7f, 0.82f, 0.58f);
                case FurnitureKind.Bin: return new Vector3(0.44f, 0.95f, 0.44f);
                case FurnitureKind.Dumpster: return new Vector3(1.35f, 1.3f, 0.85f);
                case FurnitureKind.Hydrant: return new Vector3(0.36f, 0.85f, 0.36f);
                case FurnitureKind.StreetSign: return new Vector3(0.6f, 2.7f, 0.12f);
                case FurnitureKind.RoadSign:
                case FurnitureKind.ClosedSign:
                case FurnitureKind.StopSign: return new Vector3(0.6f, 2.6f, 0.12f);
                case FurnitureKind.NameSign:
                case FurnitureKind.NameSign2: return new Vector3(0.9f, 2.7f, 0.12f);
                case FurnitureKind.BusShelter: return new Vector3(3f, 2.45f, 1.25f);
                case FurnitureKind.Bollard: return new Vector3(0.2f, 0.9f, 0.2f);
                case FurnitureKind.Cabinet: return new Vector3(0.95f, 1.2f, 0.4f);
                case FurnitureKind.Planter: return new Vector3(1.3f, 0.95f, 0.55f);
                case FurnitureKind.BinBags: return new Vector3(1.1f, 0.6f, 0.7f);
                case FurnitureKind.Mailbox: return new Vector3(0.45f, 1.2f, 0.4f);
                case FurnitureKind.Cone: return new Vector3(0.36f, 0.7f, 0.36f);
                case FurnitureKind.Bicycle: return new Vector3(1.7f, 1f, 0.4f);
                case FurnitureKind.Woodpile: return new Vector3(1.8f, 1f, 0.5f);
                case FurnitureKind.GasBottles: return new Vector3(0.75f, 1.25f, 0.4f);
                case FurnitureKind.Litter: return new Vector3(1.4f, 0.07f, 1f);
                case FurnitureKind.Manhole: return new Vector3(0.7f, 0.02f, 0.7f);
                case FurnitureKind.RoofUnit: return new Vector3(1.6f, 1.05f, 1f);
                case FurnitureKind.WaterTank: return new Vector3(1.5f, 1.95f, 1.5f);
                case FurnitureKind.Vent: return new Vector3(0.5f, 0.8f, 0.5f);
                case FurnitureKind.SolarPanel: return new Vector3(2.1f, 0.95f, 1.1f);
                default: return new Vector3(2.4f, 1.8f, 0.2f);
            }
        }

        /// <summary>Se traverse sans rien toucher : trop petit ou à plat.</summary>
        public static bool Soft(FurnitureKind k) => k == FurnitureKind.Litter || k == FurnitureKind.Manhole || k == FurnitureKind.Clothesline || k == FurnitureKind.Cone;

        /// <summary>Place libre sur ce meuble pour y laisser quelque chose (repère du meuble) ; null : rien ne s'y pose.</summary>
        public static Vector3? Top(FurnitureKind k)
        {
            switch (k)
            {
                case FurnitureKind.Bed: return new Vector3(0.35f, 0.555f, 0.5f);
                case FurnitureKind.DoubleBed: return new Vector3(0.25f, 0.572f, 1.45f);
                case FurnitureKind.Sofa: return new Vector3(0f, 0.475f, 0.68f);
                case FurnitureKind.CoffeeTable: return new Vector3(0.05f, 0.42f, 0.44f);
                case FurnitureKind.DiningTable: return new Vector3(0.38f, 0.76f, 0.62f);
                case FurnitureKind.Counter: return new Vector3(0f, 0.925f, 0.53f);
                case FurnitureKind.Desk: return new Vector3(-0.54f, 0.75f, 0.5f);
                case FurnitureKind.Workbench: return new Vector3(0.6f, 0.92f, 0.42f);
                case FurnitureKind.Till: return new Vector3(0f, 0.98f, 0.38f);
                case FurnitureKind.Washer: return new Vector3(0f, 0.86f, 0.32f);
                default: return null;
            }
        }

        /// <summary>Plus haut que l'appui d'une fenêtre : jamais devant.</summary>
        public static bool Tall(FurnitureKind k) => Size(k).y > 0.99f;

        /// <summary>Boîtes qui arrêtent corps et balles : là où il y a vraiment de la matière.</summary>
        public static IEnumerable<Bounds> Solids(FurnitureKind k)
        {
            if (Soft(k)) yield break;
            var s = Size(k);
            Bounds Part(float x0, float x1, float y0, float y1, float z0, float z1) => new Bounds(new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0));
            float hx = s.x * 0.5f;
            switch (k)
            {
                case FurnitureKind.Bed: yield return Part(-hx, hx, 0f, 0.52f, 0f, s.z); break;
                case FurnitureKind.DoubleBed: yield return Part(-hx, hx, 0f, 0.55f, 0f, s.z); yield return Part(-hx, hx, 0.55f, s.y, 0f, 0.08f); break;
                case FurnitureKind.Sofa:
                case FurnitureKind.Armchair: yield return Part(-hx, hx, 0f, 0.46f, 0f, s.z); yield return Part(-hx, hx, 0.46f, s.y, 0f, 0.28f); break;
                case FurnitureKind.Television: yield return Part(-hx, hx, 0f, 0.48f, 0f, s.z); break;
                case FurnitureKind.DiningTable: yield return Part(-hx, hx, 0.68f, s.y, 0f, s.z); yield return Part(-hx, hx, 0f, 0.68f, s.z * 0.5f - 0.1f, s.z * 0.5f + 0.1f); break;
                case FurnitureKind.Desk: yield return Part(-hx, hx, 0.68f, s.y, 0f, s.z); yield return Part(-hx, hx, 0f, 0.68f, 0f, 0.1f); yield return Part(hx - 0.42f, hx, 0f, 0.68f, 0f, s.z); break;
                case FurnitureKind.Chair: yield return Part(-hx, hx, 0f, 0.47f, 0f, s.z); break;
                case FurnitureKind.OfficeChair: yield return Part(-0.22f, 0.22f, 0f, 0.5f, 0.06f, 0.5f); break;
                case FurnitureKind.Plant: yield return Part(-0.14f, 0.14f, 0f, 0.34f, 0.16f, 0.44f); break;
                case FurnitureKind.Bench: yield return Part(-hx, hx, 0f, 0.47f, 0.08f, s.z); break;
                case FurnitureKind.BusShelter:
                    yield return Part(-hx, hx, 0f, 0.5f, 0f, 0.42f); yield return Part(-hx, hx, 2.33f, s.y, 0f, s.z);
                    foreach (float x in new[] { -hx, hx - 0.08f }) yield return Part(x, x + 0.08f, 0f, 2.33f, 0f, 0.08f);
                    break;
                case FurnitureKind.StreetSign:
                case FurnitureKind.RoadSign:
                case FurnitureKind.ClosedSign:
                case FurnitureKind.NameSign:
                case FurnitureKind.NameSign2:
                case FurnitureKind.StopSign: yield return Part(-0.05f, 0.05f, 0f, s.y, 0.01f, 0.11f); break;
                case FurnitureKind.Planter: yield return Part(-hx, hx, 0f, 0.5f, 0f, s.z); break;
                case FurnitureKind.Bicycle: yield return Part(-0.75f, 0.75f, 0f, 0.7f, 0.12f, 0.24f); break;
                case FurnitureKind.WaterTank: yield return Part(-0.7f, 0.7f, 0.5f, s.y, 0.05f, 1.45f); yield return Part(-0.6f, 0.6f, 0f, 0.5f, 0.15f, 1.35f); break;
                case FurnitureKind.SolarPanel: yield return Part(-hx, hx, 0f, 0.7f, 0.1f, 0.9f); break;
                default: yield return Part(-hx, hx, 0f, s.y, 0f, s.z); break;
            }
        }

        sealed class Kit
        {
            public readonly List<CityPiece> Out = new List<CityPiece>();
            public void Box(CityMat m, float x0, float x1, float y0, float y1, float z0, float z1, CityShape shape = CityShape.Box, float pitch = 0f, float yaw = 0f, float roll = 0f) =>
                Out.Add(new CityPiece(m, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0), new Vector3(pitch, yaw, roll), solid: false, shape: shape));
            /// <summary>Cylindre debout.</summary>
            public void Round(CityMat m, float x, float z, float r, float y0, float y1) =>
                Out.Add(new CityPiece(m, new Vector3(x, (y0 + y1) * 0.5f, z), new Vector3(r * 2f, r * 2f, y1 - y0), new Vector3(90f, 0f, 0f), solid: false, shape: CityShape.Wheel));
            /// <summary>Disque vu de face (axe z).</summary>
            public void Disc(CityMat m, float x, float y, float r, float z0, float z1) =>
                Out.Add(new CityPiece(m, new Vector3(x, y, (z0 + z1) * 0.5f), new Vector3(r * 2f, r * 2f, z1 - z0), solid: false, shape: CityShape.Wheel));
            public void Legs(CityMat m, float x0, float x1, float z0, float z1, float top, float w)
            {
                foreach (float x in new[] { x0, x1 - w }) foreach (float z in new[] { z0, z1 - w }) Box(m, x, x + w, 0f, top, z, z + w);
            }
            /// <summary>Porte ou tiroir et sa poignée.</summary>
            public void Panel(CityMat m, CityMat knob, float x0, float x1, float y0, float y1, float z, bool upright)
            {
                const float gap = 0.008f;
                Box(m, x0 + gap, x1 - gap, y0 + gap, y1 - gap, z, z + 0.018f);
                if (upright) Box(knob, x1 - 0.07f, x1 - 0.05f, (y0 + y1) * 0.5f - 0.07f, (y0 + y1) * 0.5f + 0.07f, z + 0.018f, z + 0.04f);
                else Box(knob, (x0 + x1) * 0.5f - 0.07f, (x0 + x1) * 0.5f + 0.07f, y1 - 0.075f, y1 - 0.055f, z + 0.018f, z + 0.04f);
            }
        }

        /// <summary>Le même modèle fondu dans la ville : ses petites pièces ne se dessinent que de près.</summary>
        public static List<CityPiece> Outdoors(FurnitureKind kind, int look)
        {
            var all = Model(kind, look);
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                var s = p.Size;
                float big = Mathf.Max(s.x, s.y, s.z), second = s.x + s.y + s.z - big - Mathf.Min(s.x, s.y, s.z);
                all[i] = new CityPiece(p.Mat, p.Center, s, p.Euler, solid: false, shape: p.Shape, fine: big < 1f || second < 0.35f);
            }
            return all;
        }

        /// <summary>Pièces du modèle.</summary>
        public static List<CityPiece> Model(FurnitureKind kind, int look)
        {
            var k = new Kit();
            var s = Size(kind);
            float hx = s.x * 0.5f;
            var rng = new CityRandom(((int)kind + 1) * 7919 + look);
            T Of<T>(params T[] all) => all[look % all.Length];
            var wood = Of(CityMat.Planks, CityMat.Wood, CityMat.Enamel);
            var cloth = Of(CityMat.ClothBlue, CityMat.Cloth, CityMat.Rug);
            switch (kind)
            {
                case FurnitureKind.Bed:
                    k.Box(wood, -hx, hx, 0.18f, 0.3f, 0.02f, s.z);
                    k.Legs(wood, -hx, hx, 0.02f, s.z, 0.2f, 0.07f);
                    k.Box(wood, -hx, -hx + 0.05f, 0.18f, s.y, 0.02f, s.z);
                    k.Box(wood, hx - 0.05f, hx, 0.18f, 0.55f, 0.02f, s.z);
                    k.Box(CityMat.Linen, -hx + 0.05f, hx - 0.05f, 0.28f, 0.48f, 0.05f, s.z - 0.03f, CityShape.Pillow);
                    k.Box(cloth, -hx + 0.62f, hx - 0.06f, 0.4f, 0.53f, 0.03f, s.z + 0.01f, CityShape.Pillow);
                    k.Box(cloth, -hx + 0.62f, -hx + 0.84f, 0.5f, 0.56f, 0.03f, s.z + 0.01f, CityShape.Pillow, yaw: look * 2f);
                    k.Box(CityMat.Linen, -hx + 0.1f, -hx + 0.48f, 0.46f, 0.58f, 0.2f, 0.78f, CityShape.Pillow, yaw: 6f - look * 5f);
                    break;
                case FurnitureKind.DoubleBed:
                    k.Box(wood, -hx, hx, 0.12f, 0.3f, 0.03f, s.z);
                    k.Legs(wood, -hx, hx, 0.03f, s.z, 0.14f, 0.08f);
                    k.Box(wood, -hx - 0.02f, hx + 0.02f, 0.1f, s.y, 0f, 0.06f, CityShape.Bevel);
                    k.Box(CityMat.Linen, -hx + 0.03f, hx - 0.03f, 0.28f, 0.52f, 0.06f, s.z - 0.02f, CityShape.Pillow);
                    k.Box(cloth, -hx - 0.01f, hx + 0.01f, 0.3f, 0.57f, 0.72f, s.z + 0.01f, CityShape.Pillow);
                    k.Box(CityMat.Linen, -hx, hx, 0.5f, 0.6f, 0.64f, 0.86f, CityShape.Pillow);
                    foreach (int e in new[] { -1, 1 }) k.Box(CityMat.Linen, e * 0.4f - 0.32f, e * 0.4f + 0.32f, 0.5f, 0.64f, 0.12f, 0.52f, CityShape.Pillow, yaw: e * (3f + look * 2f));
                    break;
                case FurnitureKind.Wardrobe:
                    k.Box(wood, -hx, hx, 0.06f, s.y - 0.04f, 0f, s.z - 0.03f);
                    k.Box(wood, -hx - 0.03f, hx + 0.03f, s.y - 0.05f, s.y, 0f, s.z + 0.01f);
                    k.Box(CityMat.Dark, -hx + 0.03f, hx - 0.03f, 0f, 0.06f, 0.03f, s.z - 0.07f);
                    k.Panel(wood, CityMat.Zinc, -hx, 0f, 0.45f, s.y - 0.06f, s.z - 0.03f, true);
                    k.Panel(wood, CityMat.Zinc, 0f, hx, 0.45f, s.y - 0.06f, s.z - 0.03f, true);
                    k.Panel(wood, CityMat.Zinc, -hx, hx, 0.08f, 0.44f, s.z - 0.03f, false);
                    if (look == 1) k.Box(CityMat.CarGlass, 0.12f, hx - 0.14f, 0.6f, s.y - 0.2f, s.z - 0.012f, s.z - 0.008f);
                    if (look != 2) k.Box(CityMat.Cardboard, -hx + 0.1f, -0.05f, s.y, s.y + 0.26f, 0.08f, 0.48f, yaw: 5f);
                    break;
                case FurnitureKind.Nightstand:
                    k.Box(wood, -hx, hx, 0.08f, s.y - 0.03f, 0f, s.z - 0.02f);
                    k.Box(wood, -hx - 0.015f, hx + 0.015f, s.y - 0.03f, s.y, 0f, s.z);
                    k.Panel(wood, CityMat.Zinc, -hx, hx, 0.26f, s.y - 0.03f, s.z - 0.02f, false);
                    k.Panel(wood, CityMat.Zinc, -hx, hx, 0.09f, 0.26f, s.z - 0.02f, false);
                    k.Round(CityMat.Zinc, -0.05f, 0.17f, 0.06f, s.y, s.y + 0.02f);
                    k.Round(CityMat.Zinc, -0.05f, 0.17f, 0.012f, s.y, s.y + 0.22f);
                    k.Box(CityMat.Trim, -0.17f, 0.07f, s.y + 0.18f, s.y + 0.36f, 0.05f, 0.29f, CityShape.Taper);
                    k.Box(Of(CityMat.LacquerRed, CityMat.LacquerBlue, CityMat.Paper), 0.06f, 0.18f, s.y, s.y + 0.03f, 0.16f, 0.34f, yaw: 12f);
                    break;
                case FurnitureKind.Sofa:
                case FurnitureKind.Armchair:
                    k.Box(cloth, -hx, hx, 0.09f, 0.3f, 0.02f, s.z - 0.02f, CityShape.Bevel);
                    k.Legs(CityMat.Dark, -hx + 0.05f, hx - 0.05f, 0.06f, s.z - 0.06f, 0.1f, 0.05f);
                    k.Box(cloth, -hx + 0.02f, hx - 0.02f, 0.28f, s.y - 0.04f, 0.02f, 0.24f, CityShape.Pillow);
                    foreach (int e in new[] { -1, 1 }) k.Box(cloth, e < 0 ? -hx : hx - 0.2f, e < 0 ? -hx + 0.2f : hx, 0.12f, 0.6f, 0.04f, s.z, CityShape.Pillow);
                    int seats = kind == FurnitureKind.Sofa ? 2 : 1;
                    float wide = (s.x - 0.4f) / seats;
                    for (int i = 0; i < seats; i++)
                    {
                        float x = -hx + 0.2f + i * wide;
                        k.Box(cloth, x + 0.005f, x + wide - 0.005f, 0.28f, 0.47f, 0.22f, s.z + 0.01f, CityShape.Pillow);
                        k.Box(cloth, x + 0.01f, x + wide - 0.01f, 0.45f, s.y, 0.17f, 0.36f, CityShape.Pillow, pitch: -9f);
                    }
                    if (seats == 2)
                    {
                        k.Box(Of(CityMat.Rug, CityMat.LacquerGreen, CityMat.Hay), -hx + 0.22f, -hx + 0.6f, 0.47f, 0.82f, 0.36f, 0.5f, CityShape.Pillow, pitch: -18f, yaw: 14f);
                        k.Box(Of(CityMat.Hay, CityMat.Rug, CityMat.ClothBlue), hx - 0.62f, hx - 0.24f, 0.46f, 0.8f, 0.38f, 0.5f, CityShape.Pillow, pitch: -20f, yaw: -10f);
                    }
                    break;
                case FurnitureKind.CoffeeTable:
                    k.Box(wood, -hx, hx, s.y - 0.04f, s.y, 0f, s.z);
                    k.Box(wood, -hx + 0.08f, hx - 0.08f, 0.12f, 0.14f, 0.06f, s.z - 0.06f);
                    k.Legs(wood, -hx + 0.03f, hx - 0.03f, 0.03f, s.z - 0.03f, s.y - 0.03f, 0.05f);
                    k.Box(CityMat.Paper, -0.3f, -0.08f, s.y, s.y + 0.012f, 0.14f, 0.42f, yaw: 16f);
                    k.Box(CityMat.LacquerBlue, -0.32f, -0.12f, s.y + 0.012f, s.y + 0.022f, 0.12f, 0.4f, yaw: -8f);
                    k.Round(CityMat.Ceramic, 0.18f, 0.2f, 0.04f, s.y, s.y + 0.09f);
                    k.Round(CityMat.Glass, 0.34f, 0.36f, 0.035f, s.y, s.y + 0.2f);
                    break;
                case FurnitureKind.Television:
                    k.Box(wood, -hx, hx, 0.06f, 0.46f, 0f, s.z - 0.02f);
                    k.Box(wood, -hx - 0.01f, hx + 0.01f, 0.45f, 0.48f, 0f, s.z);
                    k.Box(CityMat.Dark, -0.32f, 0.32f, 0.12f, 0.42f, s.z - 0.021f, s.z - 0.012f);
                    k.Panel(wood, CityMat.Zinc, -hx, -0.34f, 0.08f, 0.45f, s.z - 0.02f, true);
                    k.Panel(wood, CityMat.Zinc, 0.34f, hx, 0.08f, 0.45f, s.z - 0.02f, true);
                    k.Box(CityMat.Dark, -0.25f, 0.25f, 0.14f, 0.2f, s.z - 0.012f, s.z + 0.0f);
                    k.Box(CityMat.Dark, -0.16f, 0.16f, 0.48f, 0.5f, 0.1f, 0.3f);
                    k.Box(CityMat.Dark, -0.03f, 0.03f, 0.48f, 0.62f, 0.16f, 0.2f);
                    k.Box(CityMat.Dark, -0.54f, 0.54f, 0.56f, s.y, 0.17f, 0.22f);
                    k.Box(CityMat.CarGlass, -0.52f, 0.52f, 0.585f, s.y - 0.02f, 0.22f, 0.223f);
                    break;
                case FurnitureKind.Bookcase:
                    k.Box(wood, -hx, -hx + 0.03f, 0f, s.y, 0f, s.z);
                    k.Box(wood, hx - 0.03f, hx, 0f, s.y, 0f, s.z);
                    k.Box(wood, -hx, hx, 0f, s.y, 0f, 0.015f);
                    for (int i = 0; i < 6; i++)
                    {
                        float y = i == 5 ? s.y - 0.03f : 0.05f + i * 0.375f;
                        k.Box(wood, -hx, hx, y, y + 0.025f, 0f, s.z);
                        if (i == 5) break;
                        for (float x = -hx + 0.05f; x < hx - 0.12f;)
                        {
                            float w = rng.Range(0.03f, 0.075f);
                            if (rng.Chance(0.82f)) k.Box(rng.Pick(CityMat.LacquerRed, CityMat.LacquerBlue, CityMat.LacquerGreen, CityMat.Paper, CityMat.Rug, CityMat.Dark), x, x + w - 0.004f, y + 0.025f, y + 0.025f + rng.Range(0.18f, 0.3f), 0.05f, rng.Range(0.2f, 0.27f));
                            else x += 0.08f;
                            x += w;
                        }
                    }
                    break;
                case FurnitureKind.DiningTable:
                    k.Box(wood, -hx, hx, s.y - 0.04f, s.y, 0f, s.z);
                    k.Box(wood, -hx + 0.07f, hx - 0.07f, s.y - 0.13f, s.y - 0.04f, 0.07f, s.z - 0.07f);
                    k.Legs(wood, -hx + 0.05f, hx - 0.05f, 0.05f, s.z - 0.05f, s.y - 0.04f, 0.07f);
                    foreach (int e in new[] { -1, 1 })
                    {
                        k.Round(CityMat.Ceramic, e * 0.36f, 0.2f, 0.12f, s.y, s.y + 0.012f);
                        k.Round(CityMat.Glass, e * 0.36f + 0.18f, 0.27f, 0.033f, s.y, s.y + 0.11f);
                    }
                    k.Round(CityMat.Ceramic, 0f, 0.46f, 0.1f, s.y, s.y + 0.09f);
                    k.Round(CityMat.LacquerGreen, -0.45f, 0.62f, 0.036f, s.y, s.y + 0.22f);
                    k.Round(CityMat.LacquerGreen, -0.45f, 0.62f, 0.014f, s.y + 0.22f, s.y + 0.3f);
                    break;
                case FurnitureKind.Chair:
                    k.Legs(wood, -hx, hx, 0.02f, s.z, 0.45f, 0.035f);
                    k.Box(wood, -hx, hx, 0.44f, 0.47f, 0.01f, s.z);
                    foreach (float x in new[] { -hx, hx - 0.035f }) k.Box(wood, x, x + 0.035f, 0.45f, s.y, 0.015f, 0.045f, pitch: -5f);
                    foreach (float y in new[] { 0.6f, 0.74f, 0.86f }) k.Box(wood, -hx + 0.02f, hx - 0.02f, y - 0.03f, y + 0.03f, 0f, 0.022f);
                    if (look != 1) k.Box(cloth, -hx + 0.02f, hx - 0.02f, 0.465f, 0.5f, 0.05f, s.z - 0.02f, CityShape.Bevel);
                    break;
                case FurnitureKind.Counter:
                case FurnitureKind.Sink:
                    Base(k, s, Of(CityMat.Enamel, CityMat.Planks, CityMat.LacquerGreen), wood);
                    if (kind == FurnitureKind.Counter)
                    {
                        // Placard haut, et ce qui traîne sur le plan.
                        k.Box(Of(CityMat.Enamel, CityMat.Planks, CityMat.LacquerGreen), -hx, hx, 1.45f, 2.05f, 0f, 0.32f);
                        k.Panel(Of(CityMat.Enamel, CityMat.Planks, CityMat.LacquerGreen), CityMat.Zinc, -hx, hx, 1.45f, 2.05f, 0.32f, true);
                        if (look == 0) { k.Box(CityMat.Zinc, -0.17f, 0.13f, s.y, s.y + 0.2f, 0.16f, 0.36f, CityShape.Bevel); k.Box(CityMat.Dark, -0.12f, 0.08f, s.y + 0.19f, s.y + 0.202f, 0.2f, 0.32f); }
                        else if (look == 1) { k.Round(CityMat.Ceramic, -0.12f, 0.22f, 0.07f, s.y, s.y + 0.18f); k.Round(CityMat.LacquerRed, 0.1f, 0.26f, 0.05f, s.y, s.y + 0.14f); }
                        else { k.Box(CityMat.Planks, -0.2f, 0.16f, s.y, s.y + 0.02f, 0.2f, 0.44f, yaw: 8f); k.Box(CityMat.Hay, -0.1f, 0.1f, s.y + 0.02f, s.y + 0.12f, 0.26f, 0.38f, CityShape.Pillow, yaw: 20f); }
                    }
                    else
                    {
                        k.Box(CityMat.Zinc, -0.34f, 0.34f, s.y, s.y + 0.008f, 0.08f, 0.54f);
                        k.Box(CityMat.Dark, -0.28f, 0.1f, s.y + 0.008f, s.y + 0.011f, 0.14f, 0.48f);
                        k.Round(CityMat.Zinc, -0.09f, 0.1f, 0.014f, s.y, s.y + 0.26f);
                        k.Box(CityMat.Zinc, -0.102f, -0.078f, s.y + 0.24f, s.y + 0.264f, 0.1f, 0.3f);
                        for (int i = 0; i < 4; i++) k.Disc(CityMat.Ceramic, 0.25f, s.y + 0.12f, 0.11f, 0.18f + i * 0.045f, 0.19f + i * 0.045f);
                    }
                    break;
                case FurnitureKind.Stove:
                    k.Box(CityMat.MetalWhite, -hx, hx, 0.05f, s.y - 0.02f, 0f, s.z - 0.03f);
                    k.Box(CityMat.Dark, -hx, hx, s.y - 0.03f, s.y, 0f, s.z);
                    k.Box(CityMat.CarGlass, -hx + 0.07f, hx - 0.07f, 0.24f, 0.6f, s.z - 0.03f, s.z - 0.015f);
                    k.Box(CityMat.Zinc, -hx + 0.05f, hx - 0.05f, 0.66f, 0.685f, s.z - 0.01f, s.z + 0.015f);
                    for (int i = 0; i < 4; i++)
                    {
                        k.Round(CityMat.Zinc, (i % 2 - 0.5f) * 0.28f, 0.18f + i / 2 * 0.26f, i == 1 ? 0.1f : 0.08f, s.y, s.y + 0.012f);
                        k.Disc(CityMat.Zinc, -0.2f + i * 0.13f, 0.8f, 0.022f, s.z - 0.03f, s.z);
                    }
                    k.Round(Of(CityMat.LacquerRed, CityMat.Zinc, CityMat.LacquerBlue), -0.14f, 0.44f, 0.1f, s.y + 0.012f, s.y + 0.15f);
                    k.Box(CityMat.Zinc, -hx, hx, 1.5f, 1.62f, 0f, 0.45f, CityShape.Taper); // hotte
                    k.Box(CityMat.Zinc, -0.13f, 0.13f, 1.6f, 2.3f, 0f, 0.24f);
                    break;
                case FurnitureKind.Fridge:
                    var skin = Of(CityMat.Enamel, CityMat.MetalWhite, CityMat.LacquerGreen);
                    k.Box(skin, -hx, hx, 0.05f, s.y, 0f, s.z - 0.06f, CityShape.Bevel);
                    k.Box(CityMat.Dark, -hx + 0.02f, hx - 0.02f, 0f, 0.05f, 0.03f, s.z - 0.1f);
                    k.Box(skin, -hx, hx, 0.08f, 1.18f, s.z - 0.052f, s.z);
                    k.Box(skin, -hx, hx, 1.2f, s.y - 0.02f, s.z - 0.052f, s.z);
                    foreach (var (y0, y1) in new[] { (0.75f, 1.12f), (1.26f, 1.5f) }) k.Box(CityMat.Zinc, -hx + 0.05f, -hx + 0.075f, y0, y1, s.z, s.z + 0.04f);
                    k.Box(CityMat.Paper, 0.02f, 0.16f, 0.9f, 1.08f, s.z, s.z + 0.003f, roll: 4f);
                    k.Box(CityMat.PaintYellow, -0.06f, 0.02f, 1.52f, 1.6f, s.z, s.z + 0.003f, roll: -6f);
                    break;
                case FurnitureKind.Bath:
                    k.Box(CityMat.Ceramic, -hx, hx, 0f, 0.52f, 0f, s.z);
                    k.Box(CityMat.Ceramic, -hx - 0.01f, hx, s.y - 0.06f, s.y, 0f, 0.07f);
                    k.Box(CityMat.Ceramic, -hx - 0.01f, hx, s.y - 0.06f, s.y, s.z - 0.07f, s.z);
                    k.Box(CityMat.Ceramic, -hx - 0.01f, -hx + 0.08f, s.y - 0.06f, s.y, 0f, s.z);
                    k.Box(CityMat.Ceramic, hx - 0.08f, hx, s.y - 0.06f, s.y, 0f, s.z);
                    k.Box(CityMat.LacquerBlue, -hx + 0.08f, hx - 0.08f, 0.52f, 0.523f, 0.07f, s.z - 0.07f);
                    k.Round(CityMat.Zinc, -hx + 0.16f, 0.05f, 0.016f, s.y, s.y + 0.14f);
                    k.Box(CityMat.Zinc, -hx + 0.145f, -hx + 0.175f, s.y + 0.12f, s.y + 0.15f, 0.04f, 0.2f);
                    k.Box(CityMat.Dark, -hx + 0.3f, hx, 1.98f, 2f, s.z - 0.02f, s.z);
                    for (int i = 0; i < 7; i++) k.Box(cloth, -hx + 0.02f + i * 0.085f, -hx + 0.1f + i * 0.085f, 0.3f, 1.98f, s.z - (i % 2 == 0 ? 0.02f : 0f), s.z + (i % 2 == 0 ? 0f : 0.02f));
                    break;
                case FurnitureKind.Basin:
                    k.Box(CityMat.Ceramic, -0.1f, 0.1f, 0f, 0.7f, 0.05f, 0.24f, CityShape.Taper);
                    k.Box(CityMat.Ceramic, -hx, hx, 0.68f, 0.84f, 0f, s.z, CityShape.Bevel);
                    k.Box(CityMat.Dark, -0.16f, 0.16f, 0.84f, 0.843f, 0.13f, 0.34f);
                    k.Round(CityMat.Zinc, 0f, 0.07f, 0.015f, 0.84f, 0.97f);
                    k.Box(CityMat.Zinc, -0.012f, 0.012f, 0.95f, 0.975f, 0.07f, 0.2f);
                    k.Box(wood, -0.3f, 0.3f, 1.2f, 1.86f, 0f, 0.02f); // miroir
                    k.Box(CityMat.CarGlass, -0.27f, 0.27f, 1.23f, 1.83f, 0.02f, 0.023f);
                    k.Box(CityMat.Enamel, -0.2f, 0.2f, 1.92f, 1.99f, 0f, 0.09f);
                    k.Round(CityMat.LacquerBlue, 0.2f, 0.1f, 0.03f, 0.84f, 0.94f);
                    break;
                case FurnitureKind.Toilet:
                    k.Box(CityMat.Ceramic, -0.19f, 0.19f, 0.36f, s.y, 0f, 0.18f, CityShape.Bevel);
                    k.Box(CityMat.Ceramic, -0.11f, 0.11f, 0f, 0.32f, 0.1f, 0.5f);
                    k.Box(CityMat.Ceramic, -0.18f, 0.18f, 0.24f, 0.4f, 0.16f, s.z, CityShape.Pillow);
                    k.Box(Of(CityMat.Enamel, CityMat.Planks, CityMat.Dark), -0.185f, 0.185f, 0.4f, 0.43f, 0.18f, s.z);
                    k.Round(CityMat.Zinc, 0f, 0.09f, 0.025f, s.y, s.y + 0.012f);
                    k.Disc(CityMat.Paper, 0.32f, 0.7f, 0.055f, 0.02f, 0.13f);
                    break;
                case FurnitureKind.Washer:
                    k.Box(CityMat.Enamel, -hx, hx, 0.02f, s.y, 0f, s.z - 0.02f);
                    k.Disc(CityMat.Zinc, 0f, 0.42f, 0.2f, s.z - 0.02f, s.z + 0.01f);
                    k.Disc(CityMat.CarGlass, 0f, 0.42f, 0.155f, s.z + 0.01f, s.z + 0.025f);
                    k.Box(CityMat.Dark, 0.02f, hx - 0.05f, 0.72f, 0.81f, s.z - 0.02f, s.z - 0.012f);
                    k.Disc(CityMat.Zinc, -0.08f, 0.765f, 0.03f, s.z - 0.02f, s.z + 0.012f);
                    k.Box(cloth, -0.24f, 0.2f, s.y, s.y + 0.16f, 0.08f, 0.46f, CityShape.Pillow, yaw: 9f);
                    break;
                case FurnitureKind.Plant:
                    k.Box(Of(CityMat.Roof, CityMat.Ceramic, CityMat.LacquerBlue), -0.13f, 0.13f, 0f, 0.32f, 0.17f, 0.43f);
                    k.Box(CityMat.Dark, -0.11f, 0.11f, 0.32f, 0.325f, 0.19f, 0.41f);
                    for (int i = 0; i < 11; i++)
                    {
                        float a = i * 137.5f, lean = 14f + i * 4.5f, len = 0.72f - i * 0.03f;
                        var turn = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(lean, 0f, 0f);
                        var mid = new Vector3(0f, 0.32f, 0.3f) + turn * Vector3.up * len * 0.5f;
                        k.Out.Add(new CityPiece(look == 2 ? CityMat.Hay : CityMat.Leaf, mid, new Vector3(0.075f, len, 0.012f), turn.eulerAngles, solid: false));
                    }
                    break;
                case FurnitureKind.Desk:
                    k.Box(wood, -hx, hx, s.y - 0.035f, s.y, 0f, s.z);
                    k.Box(CityMat.Zinc, -hx + 0.02f, -hx + 0.06f, 0f, s.y - 0.03f, 0.04f, s.z - 0.04f);
                    k.Box(wood, hx - 0.42f, hx - 0.02f, 0.03f, s.y - 0.035f, 0.02f, s.z - 0.04f);
                    for (int i = 0; i < 3; i++) k.Panel(wood, CityMat.Zinc, hx - 0.42f, hx - 0.02f, 0.05f + i * 0.215f, 0.26f + i * 0.215f, s.z - 0.04f, false);
                    k.Box(CityMat.Dark, -0.36f, 0.2f, s.y + 0.1f, s.y + 0.44f, 0.16f, 0.19f);
                    k.Box(CityMat.CarGlass, -0.345f, 0.185f, s.y + 0.115f, s.y + 0.425f, 0.19f, 0.193f);
                    k.Box(CityMat.Dark, -0.11f, -0.05f, s.y, s.y + 0.14f, 0.13f, 0.17f);
                    k.Box(CityMat.Dark, -0.18f, 0.02f, s.y, s.y + 0.012f, 0.1f, 0.26f);
                    k.Box(CityMat.Dark, -0.3f, 0.12f, s.y, s.y + 0.018f, 0.4f, 0.54f, yaw: 2f);
                    k.Box(CityMat.Paper, 0.3f, 0.51f, s.y, s.y + 0.02f + look * 0.02f, 0.3f, 0.59f, yaw: -9f);
                    k.Round(Of(CityMat.LacquerRed, CityMat.Ceramic, CityMat.LacquerBlue), 0.56f, 0.18f, 0.04f, s.y, s.y + 0.1f);
                    break;
                case FurnitureKind.OfficeChair:
                    for (int i = 0; i < 5; i++) k.Box(CityMat.Dark, -0.02f, 0.02f, 0.05f, 0.08f, 0.28f - 0.25f, 0.28f + 0.03f, yaw: i * 72f);
                    k.Round(CityMat.Zinc, 0f, 0.28f, 0.025f, 0.06f, 0.44f);
                    k.Box(cloth, -0.24f, 0.24f, 0.42f, 0.52f, 0.06f, 0.52f, CityShape.Pillow);
                    k.Box(CityMat.Dark, -0.03f, 0.03f, 0.44f, 0.74f, 0.01f, 0.04f);
                    k.Box(cloth, -0.21f, 0.21f, 0.6f, s.y, 0.03f, 0.12f, CityShape.Pillow, pitch: -6f);
                    break;
                case FurnitureKind.FilingCabinet:
                    var tin = Of(CityMat.Zinc, CityMat.MetalGreen, CityMat.MetalWhite);
                    k.Box(tin, -hx, hx, 0.02f, s.y, 0f, s.z - 0.02f);
                    for (int i = 0; i < 4; i++) { k.Panel(tin, CityMat.Dark, -hx, hx, 0.05f + i * 0.315f, 0.355f + i * 0.315f, s.z - 0.02f, false); k.Box(CityMat.Paper, -0.06f, 0.06f, 0.16f + i * 0.315f, 0.2f + i * 0.315f, s.z - 0.002f, s.z + 0.001f); }
                    k.Box(CityMat.Cardboard, -0.2f, 0.16f, s.y, s.y + 0.24f, 0.08f, 0.44f, yaw: 7f);
                    break;
                case FurnitureKind.Rack:
                    k.Box(CityMat.Enamel, -hx, hx, 0f, 0.12f, 0f, s.z);
                    k.Box(CityMat.Enamel, -hx, hx, 0f, s.y, 0f, 0.03f);
                    foreach (float x in new[] { -hx, hx - 0.03f }) k.Box(CityMat.Zinc, x, x + 0.03f, 0f, s.y, 0f, 0.06f);
                    for (int r = 0; r < 4; r++)
                    {
                        float y = 0.12f + r * 0.36f, deep = r == 0 ? s.z : 0.4f;
                        k.Box(CityMat.Enamel, -hx, hx, y, y + 0.02f, 0f, deep);
                        k.Box(Of(CityMat.LacquerRed, CityMat.LacquerBlue, CityMat.LacquerGreen), -hx, hx, y - 0.015f, y + 0.03f, deep, deep + 0.01f);
                        for (float x = -hx + 0.06f; x < hx - 0.16f;)
                        {
                            float w = rng.Range(0.08f, 0.2f);
                            if (rng.Chance(0.6f))
                            {
                                float tall = rng.Range(0.12f, 0.27f), front = deep - rng.Range(0.03f, 0.14f);
                                var m = rng.Pick(CityMat.LacquerRed, CityMat.PaintYellow, CityMat.LacquerBlue, CityMat.Cardboard, CityMat.LacquerGreen, CityMat.Ceramic);
                                if (w < 0.12f) k.Round(m, x + w * 0.5f, front - 0.06f, w * 0.45f, y + 0.02f, y + 0.02f + tall);
                                else k.Box(m, x, x + w - 0.01f, y + 0.02f, y + 0.02f + tall, 0.06f, front);
                            }
                            x += w;
                        }
                    }
                    break;
                case FurnitureKind.Till:
                    k.Box(wood, -hx, hx, 0f, s.y - 0.04f, 0.04f, s.z - 0.04f);
                    k.Box(Of(CityMat.LacquerRed, CityMat.LacquerBlue, CityMat.LacquerGreen), -hx, hx, 0.5f, 0.62f, s.z - 0.04f, s.z - 0.03f);
                    k.Box(CityMat.Trim, -hx - 0.03f, hx + 0.03f, s.y - 0.04f, s.y, 0f, s.z);
                    k.Box(CityMat.Dark, 0.25f, 0.62f, s.y, s.y + 0.12f, 0.1f, 0.46f, CityShape.Bevel);
                    k.Box(CityMat.CarGlass, 0.3f, 0.57f, s.y + 0.14f, s.y + 0.34f, 0.34f, 0.37f, pitch: 12f);
                    k.Box(CityMat.PaintYellow, -0.5f, -0.2f, s.y, s.y + 0.16f, 0.2f, 0.42f);
                    break;
                case FurnitureKind.Workbench:
                    k.Box(CityMat.Wood, -hx, hx, s.y - 0.07f, s.y, 0f, s.z);
                    k.Legs(CityMat.Wood, -hx + 0.05f, hx - 0.05f, 0.04f, s.z - 0.04f, s.y - 0.06f, 0.1f);
                    k.Box(CityMat.Wood, -hx + 0.08f, hx - 0.08f, 0.2f, 0.24f, 0.06f, s.z - 0.06f);
                    k.Box(CityMat.MetalRust, 0.55f, 0.85f, 0.24f, 0.48f, 0.15f, 0.55f);
                    k.Box(CityMat.MetalGreen, -0.92f, -0.68f, s.y, s.y + 0.15f, 0.4f, 0.62f); // étau
                    k.Box(CityMat.Zinc, -0.95f, -0.65f, s.y + 0.1f, s.y + 0.2f, 0.6f, 0.66f);
                    k.Box(CityMat.LacquerRed, -0.2f, 0.28f, s.y, s.y + 0.22f, 0.18f, 0.42f, CityShape.Bevel); // caisse à outils
                    k.Box(CityMat.Planks, -hx + 0.1f, hx - 0.1f, 1.1f, 1.85f, 0f, 0.02f);
                    for (int i = 0; i < 9; i++) k.Box(i % 3 == 0 ? CityMat.LacquerRed : CityMat.Zinc, -0.8f + i * 0.19f, -0.77f + i * 0.19f, 1.25f + i % 2 * 0.06f, 1.62f, 0.02f, 0.04f, roll: i % 3 * 3f);
                    break;
                case FurnitureKind.Drum:
                    var drum = Of(CityMat.PaintBlue, CityMat.MetalRust, CityMat.PaintGreen);
                    k.Round(drum, 0f, 0.3f, 0.285f, 0f, s.y);
                    foreach (float y in new[] { 0.01f, 0.3f, 0.6f, s.y - 0.02f }) k.Round(drum, 0f, 0.3f, 0.3f, y, y + 0.025f);
                    k.Round(CityMat.Dark, 0.14f, 0.2f, 0.04f, s.y, s.y + 0.02f);
                    break;
                case FurnitureKind.Pallet:
                    for (int i = 0; i < 6; i++) k.Box(CityMat.Wood, -hx + i * 0.222f, -hx + i * 0.222f + 0.1f, 0.11f, 0.13f, 0f, s.z);
                    foreach (float z in new[] { 0.01f, 0.45f, 0.89f }) k.Box(CityMat.Wood, -hx, hx, 0f, 0.11f, z, z + 0.1f);
                    if (look == 0) for (int i = 0; i < 9; i++) k.Box(CityMat.Sandbag, -0.58f + i % 3 * 0.39f, -0.2f + i % 3 * 0.39f, 0.13f + i / 3 * 0.24f, 0.37f + i / 3 * 0.24f, 0.05f, 0.95f, CityShape.Pillow, yaw: i % 2 * 2f - 1f);
                    else for (int i = 0; i < 4; i++) k.Box(look == 1 ? CityMat.Cardboard : CityMat.Brick, -0.57f + i % 2 * 0.58f, i % 2 * 0.58f, 0.13f + i / 2 * 0.4f, 0.52f + i / 2 * 0.4f, 0.04f, 0.96f);
                    break;
                case FurnitureKind.Boxes:
                    k.Box(CityMat.Cardboard, -0.5f, 0.02f, 0f, 0.42f, 0.04f, 0.56f, yaw: 3f);
                    k.Box(CityMat.Cardboard, 0.06f, 0.5f, 0f, 0.36f, 0.06f, 0.5f, yaw: -5f);
                    k.Box(CityMat.Cardboard, -0.42f, 0.06f, 0.42f, 0.76f, 0.06f, 0.5f, yaw: -4f);
                    k.Box(CityMat.Cardboard, -0.3f, 0.04f, 0.76f, 1.02f, 0.1f, 0.44f, yaw: 11f);
                    foreach (var (x, y, z) in new[] { (-0.24f, 0.421f, 0.3f), (0.28f, 0.361f, 0.28f), (-0.13f, 1.021f, 0.27f) }) k.Box(CityMat.Planks, x - 0.03f, x + 0.03f, y, y + 0.003f, z - 0.17f, z + 0.17f);
                    break;
                case FurnitureKind.Shelving:
                    foreach (float x in new[] { -hx, -0.03f, hx - 0.05f }) foreach (float z in new[] { 0f, s.z - 0.05f }) k.Box(CityMat.PaintBlue, x, x + 0.05f, 0f, s.y, z, z + 0.05f);
                    for (int r = 0; r < 4; r++)
                    {
                        float y = 0.1f + r * 0.68f;
                        k.Box(CityMat.PaintRed, -hx, hx, y - 0.05f, y, 0f, 0.03f);
                        k.Box(CityMat.PaintRed, -hx, hx, y - 0.05f, y, s.z - 0.03f, s.z);
                        k.Box(CityMat.Planks, -hx, hx, y, y + 0.02f, 0f, s.z);
                        for (float x = -hx + 0.08f; x < hx - 0.4f;)
                        {
                            float w = rng.Range(0.25f, 0.5f);
                            if (rng.Chance(0.65f)) k.Box(rng.Pick(CityMat.Cardboard, CityMat.Cardboard, CityMat.MetalGreen, CityMat.PaintBlue), x, x + w - 0.04f, y + 0.02f, y + rng.Range(0.24f, 0.5f), 0.06f, s.z - 0.08f, yaw: rng.Range(-3f, 3f));
                            x += w;
                        }
                    }
                    break;
                case FurnitureKind.Bench:
                    foreach (float x in new[] { -hx + 0.15f, hx - 0.21f }) { k.Box(CityMat.Dark, x, x + 0.06f, 0f, 0.44f, 0.12f, s.z - 0.04f); k.Box(CityMat.Dark, x, x + 0.06f, 0.4f, s.y, 0.1f, 0.15f, pitch: -12f); }
                    for (int i = 0; i < 4; i++) k.Box(look == 2 ? CityMat.PaintGreen : CityMat.Wood, -hx, hx, 0.44f, 0.475f, 0.16f + i * 0.105f, 0.25f + i * 0.105f);
                    for (int i = 0; i < 3; i++) k.Box(look == 2 ? CityMat.PaintGreen : CityMat.Wood, -hx, hx, 0.54f + i * 0.1f, 0.62f + i * 0.1f, 0.11f - i * 0.02f, 0.145f - i * 0.02f, pitch: -12f);
                    break;
                case FurnitureKind.Bin:
                    k.Round(Of(CityMat.PaintGreen, CityMat.Zinc, CityMat.Dark), 0f, 0.22f, 0.2f, 0.06f, 0.82f);
                    k.Round(CityMat.Dark, 0f, 0.22f, 0.21f, 0.8f, 0.85f);
                    k.Round(CityMat.Dark, 0f, 0.22f, 0.06f, 0f, 0.07f);
                    k.Round(Of(CityMat.PaintGreen, CityMat.Zinc, CityMat.Dark), 0f, 0.22f, 0.14f, 0.85f, 0.9f);
                    k.Box(CityMat.Paper, 0.04f, 0.14f, 0.84f, 0.95f, 0.2f, 0.25f, roll: 24f);
                    break;
                case FurnitureKind.Dumpster:
                    var tub = Of(CityMat.PaintGreen, CityMat.PaintBlue, CityMat.MetalRust);
                    k.Box(tub, -hx, hx, 0.18f, 1.1f, 0.03f, s.z);
                    foreach (float x in new[] { -hx + 0.02f, 0f, hx - 0.06f }) k.Box(tub, x, x + 0.05f, 0.2f, 1.08f, s.z, s.z + 0.03f);
                    k.Box(CityMat.Dark, -hx - 0.02f, hx + 0.02f, 1.14f, 1.19f, 0f, s.z + 0.03f, pitch: 7f);
                    foreach (float x in new[] { -hx + 0.14f, hx - 0.14f }) foreach (float z in new[] { 0.14f, s.z - 0.1f }) k.Out.Add(new CityPiece(CityMat.Dark, new Vector3(x, 0.09f, z), new Vector3(0.18f, 0.18f, 0.06f), new Vector3(0f, 90f, 0f), solid: false, shape: CityShape.Wheel));
                    k.Box(CityMat.PaintYellow, -0.28f, 0.28f, 0.55f, 0.75f, s.z, s.z + 0.004f);
                    break;
                case FurnitureKind.Hydrant:
                    k.Round(CityMat.PaintRed, 0f, 0.18f, 0.15f, 0f, 0.05f);
                    k.Round(CityMat.PaintRed, 0f, 0.18f, 0.1f, 0.05f, 0.66f);
                    k.Round(CityMat.PaintRed, 0f, 0.18f, 0.125f, 0.62f, 0.67f);
                    k.Round(CityMat.PaintRed, 0f, 0.18f, 0.08f, 0.67f, 0.78f);
                    k.Round(CityMat.Zinc, 0f, 0.18f, 0.03f, 0.78f, 0.84f);
                    k.Disc(CityMat.Zinc, 0f, 0.46f, 0.07f, 0.26f, 0.36f);
                    k.Box(CityMat.Zinc, -0.17f, 0.17f, 0.44f, 0.52f, 0.14f, 0.22f);
                    break;
                case FurnitureKind.StreetSign:
                    k.Round(CityMat.Zinc, 0f, 0.06f, 0.03f, 0f, s.y);
                    if (look == 0) { k.Disc(CityMat.PaintRed, 0f, 2.35f, 0.3f, 0.09f, 0.105f); k.Disc(CityMat.Enamel, 0f, 2.35f, 0.225f, 0.105f, 0.109f); k.Box(CityMat.Dark, -0.1f, 0.1f, 2.31f, 2.39f, 0.109f, 0.112f); }
                    else if (look == 1) { k.Box(CityMat.PaintBlue, -0.28f, 0.28f, 2.07f, 2.63f, 0.09f, 0.105f); k.Box(CityMat.Enamel, -0.05f, 0.05f, 2.16f, 2.54f, 0.105f, 0.109f); k.Box(CityMat.Enamel, -0.17f, 0.17f, 2.4f, 2.48f, 0.105f, 0.109f); }
                    else { k.Box(CityMat.PaintYellow, -0.27f, 0.27f, 2.08f, 2.62f, 0.09f, 0.105f, roll: 45f); k.Box(CityMat.Dark, -0.03f, 0.03f, 2.24f, 2.5f, 0.105f, 0.109f); k.Box(CityMat.Dark, -0.03f, 0.03f, 2.15f, 2.2f, 0.105f, 0.109f); }
                    break;
                case FurnitureKind.RoadSign:
                case FurnitureKind.ClosedSign:
                    k.Round(CityMat.Zinc, 0f, 0.06f, 0.03f, 0f, s.y);
                    k.Box(CityMat.Enamel, -0.28f, 0.28f, 2.05f, 2.6f, 0.085f, 0.1f);
                    k.Box(look == 0 ? CityMat.PaintBlue : CityMat.PaintYellow, -0.25f, 0.25f, 2.08f, 2.57f, 0.1f, 0.105f);
                    break;
                case FurnitureKind.NameSign:
                case FurnitureKind.NameSign2:
                    k.Round(CityMat.Zinc, 0f, 0.06f, 0.03f, 0f, s.y);
                    k.Box(CityMat.Enamel, -0.45f, 0.45f, 2.38f, 2.66f, 0.085f, 0.1f);
                    k.Box(CityMat.PaintBlue, -0.43f, 0.43f, 2.4f, 2.64f, 0.1f, 0.105f);
                    break;
                case FurnitureKind.StopSign:
                    k.Round(CityMat.Zinc, 0f, 0.06f, 0.03f, 0f, s.y);
                    k.Disc(CityMat.Enamel, 0f, 2.3f, 0.32f, 0.09f, 0.1f);
                    k.Disc(CityMat.LacquerRed, 0f, 2.3f, 0.295f, 0.1f, 0.105f);
                    k.Box(CityMat.Enamel, -0.2f, 0.2f, 2.25f, 2.35f, 0.105f, 0.11f);
                    break;
                case FurnitureKind.BusShelter:
                    foreach (float x in new[] { -hx, hx - 0.08f }) { k.Box(CityMat.Dark, x, x + 0.08f, 0f, 2.35f, 0f, 0.08f); k.Box(CityMat.Dark, x, x + 0.06f, 0f, 2.35f, 0.9f, 0.96f); }
                    k.Box(CityMat.Dark, -hx - 0.05f, hx + 0.05f, 2.33f, s.y, -0.03f, s.z);
                    k.Box(CityMat.Glass, -hx + 0.08f, hx - 0.08f, 0.3f, 2.2f, 0.03f, 0.045f);
                    k.Box(CityMat.Dark, -hx + 0.08f, hx - 0.08f, 0.24f, 0.3f, 0.02f, 0.06f);
                    k.Box(CityMat.Glass, hx - 0.05f, hx - 0.035f, 0.3f, 2.2f, 0.08f, 0.9f);
                    k.Box(CityMat.Wood, -hx + 0.3f, hx - 0.8f, 0.45f, 0.49f, 0.1f, 0.42f);
                    foreach (float x in new[] { -hx + 0.5f, hx - 1.05f }) k.Box(CityMat.Dark, x, x + 0.05f, 0f, 0.45f, 0.2f, 0.32f);
                    k.Box(CityMat.PaintYellow, hx - 0.62f, hx - 0.2f, 1.15f, 1.75f, 0.046f, 0.06f); // horaires
                    k.Box(CityMat.Enamel, hx - 0.59f, hx - 0.23f, 1.18f, 1.6f, 0.06f, 0.063f);
                    k.Box(CityMat.PaintBlue, -hx, hx, 2.2f, 2.33f, s.z - 0.04f, s.z - 0.01f);
                    break;
                case FurnitureKind.Bollard:
                    k.Round(Of(CityMat.Dark, CityMat.Zinc, CityMat.Concrete), 0f, 0.1f, 0.06f, 0f, s.y - 0.03f);
                    k.Round(CityMat.Enamel, 0f, 0.1f, 0.063f, 0.7f, 0.78f);
                    k.Round(Of(CityMat.Dark, CityMat.Zinc, CityMat.Concrete), 0f, 0.1f, 0.075f, s.y - 0.05f, s.y);
                    break;
                case FurnitureKind.Cabinet:
                    var box = Of(CityMat.Zinc, CityMat.PaintGreen, CityMat.Trim);
                    k.Box(CityMat.Concrete, -hx - 0.03f, hx + 0.03f, 0f, 0.12f, 0f, s.z + 0.02f);
                    k.Box(box, -hx, hx, 0.12f, s.y - 0.05f, 0.02f, s.z - 0.02f);
                    k.Box(box, -hx - 0.03f, hx + 0.03f, s.y - 0.05f, s.y, 0f, s.z + 0.02f);
                    k.Panel(box, CityMat.Dark, -hx, 0f, 0.16f, s.y - 0.08f, s.z - 0.02f, true);
                    k.Panel(box, CityMat.Dark, 0f, hx, 0.16f, s.y - 0.08f, s.z - 0.02f, true);
                    k.Box(CityMat.PaintYellow, -0.32f, -0.16f, 0.8f, 0.94f, s.z - 0.002f, s.z + 0.002f);
                    break;
                case FurnitureKind.Planter:
                    k.Box(Of(CityMat.Concrete, CityMat.Wood, CityMat.Concrete), -hx, hx, 0f, 0.5f, 0f, s.z, CityShape.Bevel);
                    k.Box(CityMat.Dark, -hx + 0.08f, hx - 0.08f, 0.49f, 0.505f, 0.08f, s.z - 0.08f);
                    for (int i = 0; i < 16; i++)
                    {
                        float a = i * 137.5f, x = -hx + 0.16f + i * (s.x - 0.32f) / 15f, len = rng.Range(0.28f, 0.5f);
                        var turn = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(rng.Range(8f, 34f), 0f, 0f);
                        k.Out.Add(new CityPiece(CityMat.Leaf, new Vector3(x, 0.5f, s.z * 0.5f) + turn * Vector3.up * len * 0.5f, new Vector3(0.09f, len, 0.012f), turn.eulerAngles, solid: false));
                    }
                    for (int i = 0; i < 5; i++) k.Box(Of(CityMat.PaintRed, CityMat.PaintYellow, CityMat.Enamel), -0.46f + i * 0.23f, -0.39f + i * 0.23f, 0.76f + i % 2 * 0.08f, 0.82f + i % 2 * 0.08f, 0.2f + i % 3 * 0.06f, 0.27f + i % 3 * 0.06f, CityShape.Pillow);
                    break;
                case FurnitureKind.BinBags:
                    k.Box(CityMat.Dark, -0.52f, 0f, 0f, 0.48f, 0.08f, 0.6f, CityShape.Pillow, yaw: 14f);
                    k.Box(CityMat.Dark, 0.02f, 0.5f, 0f, 0.42f, 0.12f, 0.62f, CityShape.Pillow, yaw: -20f);
                    k.Box(CityMat.Dark, -0.24f, 0.22f, 0.26f, 0.6f, 0.02f, 0.44f, CityShape.Pillow, yaw: 30f, roll: 10f);
                    k.Box(CityMat.Cardboard, 0.3f, 0.55f, 0f, 0.3f, 0.02f, 0.3f, yaw: 8f);
                    break;
                case FurnitureKind.Mailbox:
                    k.Round(CityMat.Dark, 0f, 0.2f, 0.04f, 0f, 0.6f);
                    k.Box(CityMat.PaintYellow, -hx + 0.02f, hx - 0.02f, 0.55f, s.y, 0.05f, s.z - 0.03f, CityShape.Bevel);
                    k.Box(CityMat.Dark, -0.14f, 0.14f, 1f, 1.03f, s.z - 0.035f, s.z - 0.025f);
                    k.Box(CityMat.Enamel, -0.12f, 0.12f, 0.72f, 0.9f, s.z - 0.035f, s.z - 0.027f);
                    break;
                case FurnitureKind.Cone:
                    k.Box(CityMat.Dark, -0.18f, 0.18f, 0f, 0.035f, 0f, 0.36f);
                    k.Box(CityMat.PaintRed, -0.13f, 0.13f, 0.03f, 0.3f, 0.05f, 0.31f, CityShape.Taper);
                    k.Box(CityMat.Enamel, -0.092f, 0.092f, 0.3f, 0.48f, 0.088f, 0.272f, CityShape.Taper);
                    k.Box(CityMat.PaintRed, -0.065f, 0.065f, 0.48f, 0.7f, 0.115f, 0.245f, CityShape.Taper);
                    break;
                case FurnitureKind.Bicycle:
                    var frame = Of(CityMat.PaintRed, CityMat.PaintBlue, CityMat.PaintGreen);
                    foreach (float x in new[] { -0.52f, 0.52f })
                    {
                        for (int i = 0; i < 16; i++)
                        {
                            float a = i * Mathf.PI / 8f;
                            k.Out.Add(new CityPiece(CityMat.Dark, new Vector3(x + Mathf.Cos(a) * 0.32f, 0.34f + Mathf.Sin(a) * 0.32f, 0.18f), new Vector3(0.035f, 0.132f, 0.035f), new Vector3(0f, 0f, i * 22.5f), solid: false));
                        }
                        for (int i = 0; i < 4; i++) k.Box(CityMat.Zinc, x - 0.31f, x + 0.31f, 0.338f, 0.342f, 0.178f, 0.182f, roll: i * 45f);
                    }
                    void Tube(float xa, float ya, float xb, float yb, float r = 0.017f) => k.Out.Add(new CityPiece(frame, new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, 0.18f),
                        new Vector3(new Vector2(xb - xa, yb - ya).magnitude, r * 2f, r * 2f), new Vector3(0f, 0f, Mathf.Atan2(yb - ya, xb - xa) * Mathf.Rad2Deg), solid: false));
                    Tube(-0.52f, 0.34f, -0.06f, 0.3f); Tube(-0.52f, 0.34f, -0.2f, 0.76f); Tube(-0.06f, 0.3f, -0.22f, 0.86f); Tube(-0.06f, 0.3f, 0.36f, 0.72f); Tube(-0.2f, 0.76f, 0.34f, 0.8f); Tube(0.32f, 0.92f, 0.52f, 0.34f);
                    k.Box(CityMat.Dark, -0.34f, -0.1f, 0.86f, 0.91f, 0.12f, 0.24f, CityShape.Taper);
                    k.Box(CityMat.Zinc, 0.29f, 0.32f, 0.92f, 0.95f, -0.04f, 0.4f);
                    k.Disc(CityMat.Zinc, -0.06f, 0.3f, 0.08f, 0.2f, 0.21f);
                    break;
                case FurnitureKind.Woodpile:
                    for (int r = 0; r < 5; r++)
                        for (int i = 0; i < 9 - r % 2; i++)
                            k.Out.Add(new CityPiece(CityMat.Bark, new Vector3(-0.8f + r % 2 * 0.1f + i * 0.2f, 0.1f + r * 0.18f, 0.25f), new Vector3(rng.Range(0.17f, 0.2f), rng.Range(0.17f, 0.2f), rng.Range(0.42f, 0.5f)), default, solid: false, shape: CityShape.Wheel));
                    k.Box(CityMat.MetalRust, -hx, hx, s.y - 0.02f, s.y, -0.0f, s.z + 0.08f, pitch: 5f);
                    break;
                case FurnitureKind.GasBottles:
                    foreach (int e in new[] { -1, 1 })
                    {
                        k.Round(e < 0 ? CityMat.PaintBlue : CityMat.Zinc, e * 0.19f, 0.2f, 0.16f, 0f, 1f);
                        k.Round(CityMat.Zinc, e * 0.19f, 0.2f, 0.09f, 1f, 1.09f);
                        k.Round(CityMat.Dark, e * 0.19f, 0.2f, 0.035f, 1.09f, 1.18f);
                    }
                    k.Box(CityMat.Dark, -0.37f, 0.37f, 0.68f, 0.71f, 0.36f, 0.375f);
                    break;
                case FurnitureKind.Litter:
                    for (int i = 0; i < 9; i++)
                    {
                        float x = rng.Range(-0.6f, 0.6f), z = rng.Range(0.1f, 0.9f), yaw = rng.Range(0f, 180f);
                        var m = rng.Pick(CityMat.Paper, CityMat.Cardboard, CityMat.Enamel, CityMat.PaintRed, CityMat.Zinc);
                        if (i % 3 == 0) k.Out.Add(new CityPiece(m, new Vector3(x, 0.035f, z), new Vector3(0.065f, 0.065f, 0.12f), new Vector3(0f, yaw, 0f), solid: false, shape: CityShape.Wheel));
                        else k.Box(m, x - 0.09f, x + 0.09f, 0.004f, 0.012f, z - 0.12f, z + 0.12f, yaw: yaw, roll: rng.Range(-4f, 4f));
                    }
                    break;
                case FurnitureKind.Manhole:
                    k.Round(CityMat.Dark, 0f, 0.35f, 0.34f, -0.02f, 0.012f);
                    k.Round(CityMat.Zinc, 0f, 0.35f, 0.3f, 0.012f, 0.016f);
                    for (int i = 0; i < 5; i++) k.Box(CityMat.Dark, -0.22f, 0.22f, 0.016f, 0.02f, 0.19f + i * 0.07f, 0.22f + i * 0.07f);
                    break;
                case FurnitureKind.RoofUnit:
                    k.Box(CityMat.Concrete, -hx, hx, 0f, 0.1f, 0f, s.z);
                    k.Box(CityMat.Zinc, -hx + 0.05f, hx - 0.05f, 0.1f, s.y - 0.06f, 0.05f, s.z - 0.05f);
                    foreach (int e in new[] { -1, 1 }) { k.Round(CityMat.Dark, e * 0.38f, s.z * 0.5f, 0.3f, s.y - 0.06f, s.y); for (int i = 0; i < 3; i++) k.Box(CityMat.Zinc, e * 0.38f - 0.28f, e * 0.38f + 0.28f, s.y, s.y + 0.006f, s.z * 0.5f - 0.03f, s.z * 0.5f + 0.03f, yaw: i * 60f); }
                    for (int i = 0; i < 8; i++) k.Box(CityMat.Dark, -hx + 0.14f, -0.08f, 0.2f + i * 0.09f, 0.24f + i * 0.09f, s.z - 0.05f, s.z - 0.045f);
                    k.Box(CityMat.Zinc, hx - 0.05f, hx + 0.12f, 0.1f, 0.32f, 0.3f, 0.52f);
                    break;
                case FurnitureKind.WaterTank:
                    k.Legs(CityMat.Dark, -0.62f, 0.62f, 0.13f, 1.37f, 0.5f, 0.08f);
                    k.Box(CityMat.Dark, -0.68f, 0.68f, 0.46f, 0.52f, 0.07f, 1.43f);
                    k.Round(Of(CityMat.PaintBlue, CityMat.Zinc, CityMat.Dark), 0f, 0.75f, 0.66f, 0.52f, 1.8f);
                    foreach (float y in new[] { 0.6f, 1f, 1.4f }) k.Round(CityMat.Zinc, 0f, 0.75f, 0.675f, y, y + 0.03f);
                    k.Round(Of(CityMat.PaintBlue, CityMat.Zinc, CityMat.Dark), 0f, 0.75f, 0.45f, 1.8f, 1.9f);
                    k.Round(CityMat.Dark, 0f, 0.75f, 0.2f, 1.9f, s.y);
                    break;
                case FurnitureKind.Vent:
                    k.Box(CityMat.Brick, -0.22f, 0.22f, 0f, 0.5f, 0.03f, 0.47f);
                    k.Box(CityMat.Concrete, -0.25f, 0.25f, 0.5f, 0.56f, 0f, 0.5f);
                    k.Round(CityMat.Zinc, 0f, 0.25f, 0.1f, 0.56f, 0.72f);
                    k.Round(CityMat.Zinc, 0f, 0.25f, 0.16f, 0.74f, s.y);
                    break;
                case FurnitureKind.SolarPanel:
                    foreach (float x in new[] { -hx + 0.2f, hx - 0.25f }) { k.Box(CityMat.Zinc, x, x + 0.05f, 0f, 0.86f, 0.12f, 0.17f); k.Box(CityMat.Zinc, x, x + 0.05f, 0f, 0.22f, 0.95f, 1f); }
                    k.Box(CityMat.Zinc, -hx, hx, 0.5f, 0.54f, 0.02f, 1.12f, pitch: 36f);
                    k.Box(CityMat.CarGlass, -hx + 0.03f, hx - 0.03f, 0.541f, 0.546f, 0.05f, 1.09f, pitch: 36f);
                    break;
                default: // corde à linge
                    foreach (float x in new[] { -hx, hx - 0.05f }) k.Box(CityMat.Zinc, x, x + 0.05f, 0f, s.y, 0.08f, 0.13f);
                    k.Box(CityMat.Trim, -hx, hx, s.y - 0.06f, s.y - 0.05f, 0.1f, 0.11f);
                    float cursor = -hx + 0.2f;
                    while (cursor < hx - 0.6f)
                    {
                        float w = rng.Range(0.32f, 0.7f);
                        k.Box(rng.Pick(CityMat.Linen, CityMat.ClothBlue, CityMat.Rug, CityMat.Cloth), cursor, cursor + w - 0.08f, s.y - rng.Range(0.6f, 1.1f), s.y - 0.05f, 0.1f, 0.112f, pitch: rng.Range(-5f, 5f));
                        cursor += w;
                    }
                    break;
            }
            return k.Out;
        }

        /// <summary>Meuble bas de cuisine : plinthe, deux portes, plan de travail.</summary>
        static void Base(Kit k, Vector3 s, CityMat door, CityMat top)
        {
            float hx = s.x * 0.5f;
            k.Box(CityMat.Dark, -hx, hx, 0f, 0.1f, 0f, s.z - 0.08f);
            k.Box(door, -hx, hx, 0.1f, s.y - 0.04f, 0f, s.z - 0.03f);
            k.Panel(door, CityMat.Zinc, -hx, hx, s.y - 0.22f, s.y - 0.05f, s.z - 0.03f, false);
            k.Panel(door, CityMat.Zinc, -hx, s.x > 0.8f ? 0f : hx, 0.11f, s.y - 0.23f, s.z - 0.03f, true);
            if (s.x > 0.8f) k.Panel(door, CityMat.Zinc, 0f, hx, 0.11f, s.y - 0.23f, s.z - 0.03f, true);
            k.Box(top, -hx, hx, s.y - 0.04f, s.y, 0f, s.z);
        }
    }
}
