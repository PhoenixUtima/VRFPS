using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CityPassagesTests
    {
        [Test]
        public void SamePlan_SamePassages_OnePerOpening([Values(1, 4, 9)] int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Town);
            var a = CityPassages.Of(plan);
            var b = CityPassages.Of(new CityPlan(seed, CityStyle.Town));
            Assert.AreEqual(plan.Buildings.Sum(x => x.Openings.Count), a.Count);
            CollectionAssert.AreEqual(a.Select(p => (p.Kind, p.Foot, p.Start)).ToList(), b.Select(p => (p.Kind, p.Foot, p.Start)).ToList());
            Assert.Less(a.Count, ushort.MaxValue);
            foreach (var s in new[] { LeafState.Closed, LeafState.Open })
                Assert.IsTrue(a.Any(p => p.Kind == OpeningKind.Window && !p.Bare && p.Start == s && p.Lost == 0), "des fenêtres " + s);
            foreach (byte lost in new[] { CityPassages.LeftPane, CityPassages.RightPane, CityPassages.BothPanes })
                Assert.IsTrue(a.Any(p => p.Kind == OpeningKind.Window && p.Lost == lost && p.Start == LeafState.Closed), "vitres brisées, châssis entier : " + lost);
            Assert.IsFalse(a.Any(p => p.Kind != OpeningKind.Window && p.Lost != 0));
            CollectionAssert.AreEqual(a.Select(p => p.Lost).ToList(), b.Select(p => p.Lost).ToList());
        }

        /// <summary>Une seule poignée par fenêtre, sur un battant, côté pièce.</summary>
        [Test]
        public void Sash_OneHandle_Inside()
        {
            float[] Dark(CityPart part)
            {
                var e = VRFPS.Urban.CityKit.Find(part);
                Assert.IsNotNull(e, part.ToString());
                return e.Subs.Where(s => s.Slot == VRFPS.Urban.CityKit.Fixed + (int)CityMat.Dark).SelectMany(s => s.V).Where(v => v.x > 0.2f).Select(v => v.z).ToArray();
            }
            foreach (var part in new[] { CityPart.Sash, CityPart.SashBroken })
            {
                Assert.Greater(Dark(part).Length, 0, "une poignée");
                Assert.Less(Dark(part).Max(), 0f, "rien dehors");
            }
            foreach (var part in new[] { CityPart.SashBlind, CityPart.SashBlindBroken }) Assert.AreEqual(0, Dark(part).Length, "l'autre battant n'en a pas");
        }

        /// <summary>Le repère de chaque ouverture regarde dehors, son pied est dans le trou du mur.</summary>
        [Test]
        public void Passage_SitsInItsHole([Values(2, 7)] int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Dense);
            var all = CityPassages.Of(plan);
            int i = 0;
            foreach (var b in plan.Buildings)
                foreach (var o in b.Openings)
                {
                    var p = all[i++];
                    var center = b.ToCity(Vector3.zero);
                    var gap = p.Foot - center;
                    gap.y = 0f;
                    Assert.Greater(Vector3.Dot(gap, p.Out), 1f, "vers dehors");
                    Assert.AreEqual(o.Top - o.Bottom, p.Height, 1e-4f);
                    // Aucune pièce pleine du mur dans le trou.
                    var hole = p.At(0f, p.Height * 0.5f, -0.12f) - center;
                    var local = Quaternion.Inverse(Quaternion.Euler(0f, b.Ground.Yaw, 0f)) * hole;
                    foreach (var piece in b.Pieces)
                        if (piece.Solid && piece.Euler == Vector3.zero && piece.Shape == CityShape.Box)
                            Assert.IsFalse(new Bounds(piece.Center, piece.Size).Contains(local), $"{o.Kind} dans un mur");
                }
        }

        static CityPassage Window(LeafState s = LeafState.Open) => new CityPassage(OpeningKind.Window, new Vector3(0f, 1.05f, 0f), Quaternion.identity, 1.4f, 1.2f, 1f, s, CityMat.PaintWhite, false, 1f);

        [Test]
        public void Vault_FromBothSides_TowardTheWindowOnly()
        {
            var p = Window();
            Assert.IsTrue(VaultRules.Aims(p, new Vector3(0.2f, 0f, 0.4f), Vector3.back, out var inside));
            Assert.Less(inside.z, -0.6f, "de l'autre côté du mur");
            Assert.IsTrue(VaultRules.Aims(p, new Vector3(0f, 0.05f, -0.65f), Vector3.forward, out var outside));
            Assert.Greater(outside.z, 0.4f);
            Assert.IsFalse(VaultRules.Aims(p, new Vector3(0f, 0f, 0.4f), Vector3.forward, out _), "dos à la fenêtre");
            Assert.IsFalse(VaultRules.Aims(p, new Vector3(0f, 0f, 0.4f), Vector3.right, out _), "le long du mur");
            Assert.IsFalse(VaultRules.Aims(p, new Vector3(0f, 0f, 1.5f), Vector3.back, out _), "trop loin");
            Assert.IsFalse(VaultRules.Aims(p, new Vector3(1.2f, 0f, 0.4f), Vector3.back, out _), "devant le mur");
            Assert.IsFalse(VaultRules.Aims(p, new Vector3(0f, -3f, 0.4f), Vector3.back, out _), "fenêtre de l'étage");
        }

        [Test]
        public void Vault_HeadStaysUnderTheLintel()
        {
            var p = Window();
            foreach (float head in new[] { 1.1f, 1.5f, 1.72f, 1.95f })
            {
                float rise = VaultRules.Rise(p, 1.05f, head), top = 0f;
                for (float t = 0f; t <= 1f; t += 0.05f) top = Mathf.Max(top, VaultRules.Path(Vector3.forward, Vector3.back, rise, t).y + head);
                Assert.LessOrEqual(top, 1.05f + 1.2f, "tête à " + head);
                Assert.Greater(rise, 0.1f);
            }
            Assert.Less(VaultRules.Hold(1.1f), VaultRules.Hold(4f), "d'un étage, il faut insister");
        }
    }
}
