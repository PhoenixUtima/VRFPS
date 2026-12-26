using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Pièces de ville modelées dans Blender.</summary>
    public class CityKitTests
    {
        static CityPart[] Parts => Enum.GetValues(typeof(CityPart)).Cast<CityPart>().Where(p => p != CityPart.None).ToArray();

        /// <summary>Une facette dont les trois sommets n'ont pas la même projection étire sa texture.</summary>
        [Test]
        public void Every_Facet_HasOneProjection()
        {
            var kit = UnityEngine.Resources.Load<CityKit>(CityKit.ResourcePath);
            foreach (var e in kit.All)
            {
                float bad = 0f, all = 0f;
                foreach (var sub in e.Subs)
                    for (int i = 0; i < sub.I.Length; i += 3)
                    {
                        int a = sub.I[i], b = sub.I[i + 1], c = sub.I[i + 2];
                        float area = Vector3.Cross(sub.V[b] - sub.V[a], sub.V[c] - sub.V[a]).magnitude;
                        all += area;
                        if (sub.Axis[a] != sub.Axis[b] || sub.Axis[a] != sub.Axis[c]) bad += area;
                    }
                Assert.Less(bad, all * 0.06f, e.Part.ToString());
            }
        }

        [Test]
        public void Every_Part_HasItsModel([ValueSource(nameof(Parts))] CityPart part)
        {
            var e = CityKit.Find(part);
            Assert.IsNotNull(e, part.ToString());
            Assert.Greater(e.Subs.Sum(s => s.I.Length), 0);
            foreach (var s in e.Subs)
            {
                Assert.Less(s.Slot - CityKit.Fixed, Enum.GetValues(typeof(CityMat)).Length);
                Assert.IsTrue(s.I.All(i => i >= 0 && i < s.V.Length));
                foreach (var v in s.V)
                    for (int k = 0; k < 3; k++) Assert.LessOrEqual(Mathf.Abs(v[k]), e.Size[k] * 0.5f + 0.13f, $"{part} dépasse de sa boîte {v}");
            }
        }

        /// <summary>Le trou de la fenêtre et de la porte reste libre : on tire et on passe au travers.</summary>
        [Test]
        public void Frames_LeaveTheHoleOpen()
        {
            foreach (var (part, half, y0, y1) in new[] { (CityPart.Window, 0.7f, -0.62f, 0.58f), (CityPart.Doorway, 0.7f, -1.18f, 1.02f) })
                foreach (var s in CityKit.Find(part).Subs)
                    for (int i = 0; i < s.I.Length; i += 3)
                    {
                        var c = (s.V[s.I[i]] + s.V[s.I[i + 1]] + s.V[s.I[i + 2]]) / 3f;
                        Assert.IsFalse(Mathf.Abs(c.x) < half - 0.09f && c.y > y0 + 0.09f && c.y < y1 - 0.09f, $"{part} : {c}");
                    }
        }

        [Test]
        public void Stretch_KeepsTheBorders_AndFillsTheSize()
        {
            Assert.AreEqual(1.5f, CityKit.Stretch(1f, 2f, 0.1f, 3f), 1e-5f);
            Assert.AreEqual(1.45f, CityKit.Stretch(0.95f, 2f, 0.1f, 3f), 1e-5f);
            Assert.AreEqual(-1.4f, CityKit.Stretch(-0.9f, 2f, 0.1f, 3f), 1e-5f);
            Assert.AreEqual(0.05f, CityKit.Stretch(1f, 2f, 0.1f, 0.1f), 1e-5f);
        }

        /// <summary>Retournée ou non, une pièce montre ses faces dehors.</summary>
        [Test]
        public void Mirrored_Part_FacesOutward([Values(false, true)] bool mirror)
        {
            var piece = new CityPiece(CityMat.PaintBlue, Vector3.zero, new Vector3(0.68f, 1.2f, 0.075f), shape: CityShape.Kit, part: CityPart.Shutter, mirror: mirror);
            var mesh = CityMesher.Bake("essai", new[] { piece }, new System.Collections.Generic.List<CityMat>());
            var v = mesh.vertices;
            var n = mesh.normals;
            var t = mesh.triangles;
            int good = 0;
            for (int i = 0; i < t.Length; i += 3)
                if (Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) > 0f) good++;
            Assert.Greater(good, t.Length / 3 * 0.97f);
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
