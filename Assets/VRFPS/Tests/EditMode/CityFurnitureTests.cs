using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CityFurnitureTests
    {
        static IEnumerable<FurnitureKind> Kinds => (FurnitureKind[])Enum.GetValues(typeof(FurnitureKind));

        /// <summary>Ce qui se voit et ce qui arrête : la même taille, le pied au sol, le dos au mur.</summary>
        [Test]
        public void Model_FillsItsSize([ValueSource(nameof(Kinds))] FurnitureKind kind)
        {
            var size = Furniture.Size(kind);
            for (int look = 0; look < Furniture.Looks; look++)
            {
                var all = Furniture.Model(kind, look);
                Assert.Greater(all.Count, 2);
                float x = 0f, lo = 9f, back = 9f, front = 0f, top = 0f;
                foreach (var p in all)
                {
                    Assert.IsTrue(p.Size.x > 0f && p.Size.y > 0f && p.Size.z > 0f, $"{kind} : pièce à l'envers {p.Center} {p.Size}");
                    var turn = Quaternion.Euler(p.Euler);
                    for (int c = 0; c < 8; c++)
                    {
                        var v = p.Center + turn * Vector3.Scale(p.Size * 0.5f, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                        x = Mathf.Max(x, Mathf.Abs(v.x)); lo = Mathf.Min(lo, v.y); back = Mathf.Min(back, v.z); front = Mathf.Max(front, v.z); top = Mathf.Max(top, v.y);
                    }
                }
                Assert.Less(x, size.x * 0.5f + 0.3f, "largeur");
                Assert.Greater(lo, -0.06f, "pied");
                Assert.Greater(back, -0.09f, "dos");
                Assert.Less(front, size.z + 0.16f, "devant");
                Assert.Greater(front, size.z * 0.6f, "profondeur");
                Assert.Greater(top, size.y * 0.8f, "hauteur");
            }
            foreach (var b in Furniture.Solids(kind))
            {
                Assert.LessOrEqual(b.max.x, size.x * 0.5f + 0.001f);
                Assert.LessOrEqual(b.max.z, size.z + 0.001f);
                Assert.LessOrEqual(b.max.y, size.y + 0.001f);
            }
        }

        [Test]
        public void SamePlan_SameFurniture()
        {
            string Print() => string.Join(";", CityFurniture.Of(new CityPlan(5, CityStyle.Town)).Indoors.SelectMany(l => l).Select(f => $"{f.Kind}{f.Look}{f.At}{f.Yaw}"));
            Assert.AreEqual(Print(), Print());
        }

        [TestCase(CityStyle.Hamlet, 11)]
        [TestCase(CityStyle.Town, 12)]
        [TestCase(CityStyle.Dense, 13)]
        public void Homes_AreFurnished_AndPassagesStayOpen(CityStyle style, int seed)
        {
            var plan = new CityPlan(seed, style);
            uint before = plan.Print();
            var all = CityFurniture.Of(plan);
            Assert.AreEqual(before, plan.Print(), "la ville n'a pas bougé");
            int storeys = 0, count = 0;
            var kinds = new HashSet<FurnitureKind>();
            for (int i = 0; i < plan.Buildings.Count; i++)
            {
                var b = plan.Buildings[i];
                storeys += b.Storeys - (b.Ruined ? 1 : 0);
                count += all.Indoors[i].Count;
                var placed = new List<(Rect r, Furnished f)>();
                foreach (var f in all.Indoors[i])
                {
                    kinds.Add(f.Kind);
                    var l = b.Ground.ToLocal(new Vector2(f.At.x, f.At.z));
                    var r = CityFurniture.Print(f.Kind, l, Mathf.RoundToInt((f.Yaw - b.Ground.Yaw) / 90f), f.Tip);
                    float y = f.At.y - b.FloorY;
                    int storey = Mathf.RoundToInt(y / b.StoreyHeight);
                    string who = $"{b.Kind} étage {storey} {f.Kind} {r}";
                    Assert.LessOrEqual(Mathf.Max(Mathf.Abs(r.xMin), Mathf.Abs(r.xMax)), b.Ground.Half.x - CityBuilding.Wall + 0.01f, who + " : dans un mur");
                    Assert.LessOrEqual(Mathf.Max(Mathf.Abs(r.yMin), Mathf.Abs(r.yMax)), b.Ground.Half.y - CityBuilding.Wall + 0.01f, who + " : dans un mur");
                    if (b.HasStairs) Assert.Less(r.yMax, b.StairEdge - 1f, who + " : dans le couloir");
                    foreach (var (o, g) in placed)
                        if (Mathf.Abs(g.At.y - f.At.y) < 0.5f)
                            Assert.IsFalse(o.xMin < r.xMax - 0.005f && r.xMin < o.xMax - 0.005f && o.yMin < r.yMax - 0.005f && r.yMin < o.yMax - 0.005f, who + " : dans " + g.Kind);
                    placed.Add((r, f));
                    foreach (var o in b.Openings)
                    {
                        if (o.Storey != storey || (o.Kind == OpeningKind.Window && storey > 0)) continue;
                        // Point où l'on arrive en passant par cette ouverture.
                        float inX = b.Ground.Half.x - 0.7f, inZ = b.Ground.Half.y - 0.7f;
                        var p = o.Side == 0 ? new Vector2(o.At, -inZ) : o.Side == 1 ? new Vector2(o.At, inZ) : o.Side == 2 ? new Vector2(-inX, o.At) : new Vector2(inX, o.At);
                        Assert.IsFalse(r.Contains(p), who + " : devant " + o.Kind);
                    }
                }
            }
            Console.WriteLine($"{style} : {count} meubles pour {storeys} étages, {all.Around.Sum(a => a.Count)} autour, {all.Streets.Count} dans les rues, {kinds.Count} sortes");
            Assert.Greater(count, storeys * 5, "assez de meubles");
            Assert.Greater(kinds.Count, 14);
            if (plan.Paved) Assert.Greater(all.Streets.Count, 40);
        }
    }
}
