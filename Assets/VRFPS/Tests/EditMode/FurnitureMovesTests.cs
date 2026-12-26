using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class FurnitureMovesTests
    {
        static IEnumerable<FurnitureKind> Movable => ((FurnitureKind[])Enum.GetValues(typeof(FurnitureKind))).Where(FurnitureMoves.Movable);

        [Test]
        public void Lying_RestsOnTheFloor_BesideWhereItStood()
        {
            foreach (var k in Movable.Where(FurnitureMoves.Tips))
            {
                var up = FurnitureMoves.Space(k, FurnitureTip.Up);
                foreach (FurnitureTip tip in Enum.GetValues(typeof(FurnitureTip)))
                {
                    var b = FurnitureMoves.Space(k, tip);
                    Assert.That(b.min.y, Is.InRange(-0.001f, 0.25f), $"{k} {tip}");
                    if (tip == FurnitureTip.Up) continue;
                    float across = tip == FurnitureTip.Front || tip == FurnitureTip.Back ? b.size.z : b.size.x;
                    Assert.AreEqual(up.size.y, across, 0.01f, $"{k} {tip} : sa hauteur est au sol");
                }
                Assert.Greater(FurnitureMoves.Space(k, FurnitureTip.Front).center.z, up.center.z);
                Assert.Less(FurnitureMoves.Space(k, FurnitureTip.Back).center.z, up.center.z);
                Assert.Greater(FurnitureMoves.Space(k, FurnitureTip.Right).center.x, 0f);
                Assert.Less(FurnitureMoves.Space(k, FurnitureTip.Left).center.x, 0f);
            }
        }

        /// <summary>Il pivote sans quitter le sol : son arête du bas ne bouge pas.</summary>
        [Test]
        public void Falling_TurnsOnItsEdge()
        {
            var s = Furniture.Size(FurnitureKind.Wardrobe);
            var edge = new Vector3(0f, 0f, s.z);
            for (float t = 0f; t <= 1f; t += 0.25f)
            {
                var at = FurnitureMoves.Lying(FurnitureKind.Wardrobe, FurnitureTip.Front, t);
                Assert.Less(Vector3.Distance(edge, at.position + at.rotation * edge), 0.001f);
            }
        }

        [Test]
        public void Falls_AwayFromWhoPushes_NeverTowardHim()
        {
            var sides = FurnitureMoves.Falls(FurnitureKind.DiningTable, new Vector3(0.3f, 0f, -1f)).ToArray();
            CollectionAssert.AreEqual(new[] { FurnitureTip.Back, FurnitureTip.Right, FurnitureTip.Left }, sides);
        }

        /// <summary>Rayon, étagère, armoire : jamais dressés sur leur petit côté.</summary>
        [Test]
        public void TallAndWide_FallsForwardOrBackward_Only()
        {
            foreach (var k in new[] { FurnitureKind.Rack, FurnitureKind.Bookcase, FurnitureKind.Wardrobe })
                for (int a = 0; a < 360; a += 15)
                {
                    var push = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    var sides = FurnitureMoves.Falls(k, push).ToArray();
                    Assert.IsNotEmpty(sides);
                    foreach (var s in sides) Assert.IsTrue(s == FurnitureTip.Front && push.z > -0.4f || s == FurnitureTip.Back && push.z < 0.4f, $"{k} {a}° {s}");
                }
            Assert.IsFalse(FurnitureMoves.Slim(FurnitureKind.Fridge), "carré au sol : il peut tomber de côté");
            Assert.IsFalse(FurnitureMoves.Leans(FurnitureKind.DiningTable));
        }

        [Test]
        public void Split_KeepsEveryPiece_AndTakesTheThingsOff()
        {
            foreach (var k in Movable)
                for (int look = 0; look < 3; look++)
                {
                    var things = new List<List<CityPiece>>();
                    var bare = FurnitureMoves.Split(k, look, things);
                    Assert.AreEqual(Furniture.Model(k, look).Count(), bare.Count + things.Sum(t => t.Count), k.ToString());
                    Assert.IsNotEmpty(bare, k.ToString());
                    foreach (var t in things) Assert.Less(FurnitureMoves.Around(t).size.magnitude, 1.4f, $"{k} : un objet, pas le meuble");
                }
            List<List<CityPiece>> Of(FurnitureKind k) { var l = new List<List<CityPiece>>(); FurnitureMoves.Split(k, 0, l); return l; }
            Assert.GreaterOrEqual(Of(FurnitureKind.DiningTable).Count, 5, "assiettes, verres, saladier, bouteille");
            Assert.GreaterOrEqual(Of(FurnitureKind.Desk).Count, 3);
            Assert.IsNotEmpty(Of(FurnitureKind.Nightstand));
            Assert.IsNotEmpty(Of(FurnitureKind.Television));
            Assert.Greater(Of(FurnitureKind.Bookcase).Count, 20, "les livres");
            Assert.Greater(Of(FurnitureKind.Rack).Count, 10, "les produits");
            Assert.IsEmpty(Of(FurnitureKind.Sofa));
        }

        [Test]
        public void Bullets_SoftWoodMetal()
        {
            Assert.AreEqual(0.6f, FurnitureMoves.Through(FurnitureKind.Sofa));
            Assert.AreEqual(0.35f, FurnitureMoves.Through(FurnitureKind.Wardrobe));
            Assert.AreEqual(0.1f, FurnitureMoves.Through(FurnitureKind.Fridge));
            Assert.IsTrue(FurnitureMoves.Steel(FurnitureKind.Fridge));
            Assert.AreEqual(0f, FurnitureMoves.Through(FurnitureKind.Bollard));
        }
    }
}
