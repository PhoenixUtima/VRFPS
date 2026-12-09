using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Enveloppe des armes (E12) : tranches le long du canon, fusionnées quand elles se ressemblent.</summary>
    public class WeaponHullTests
    {
        static bool Inside(List<Bounds> parts, Vector3 p, float tol = 0.0005f)
        {
            foreach (var b in parts)
            {
                var e = b; e.Expand(tol * 2f);
                if (e.Contains(p)) return true;
            }
            return false;
        }

        /// <summary>Barre horizontale (canon) de 40 cm et montant vertical (chargeur) au bout.</summary>
        static List<Vector3> LShape()
        {
            var pts = new List<Vector3>();
            for (float z = 0f; z <= 0.4001f; z += 0.01f)
                foreach (var y in new[] { 0f, 0.02f }) foreach (var x in new[] { -0.01f, 0.01f }) pts.Add(new Vector3(x, y, z));
            for (float y = -0.2f; y <= 0.0001f; y += 0.01f)
                foreach (var z in new[] { 0.37f, 0.4f }) foreach (var x in new[] { -0.01f, 0.01f }) pts.Add(new Vector3(x, y, z));
            return pts;
        }

        [Test]
        public void Fit_LShape_CoversPoints_LeavesCornerEmpty()
        {
            var pts = LShape();
            var parts = WeaponHull.Fit(pts);
            foreach (var p in pts) Assert.IsTrue(Inside(parts, p), $"point {p} couvert");
            Assert.IsFalse(Inside(parts, new Vector3(0f, -0.1f, 0.1f)), "coin vide sous le canon");
            Assert.LessOrEqual(parts.Count, 4, "tranches semblables fusionnées");
        }

        [Test]
        public void Fit_SlicesTouch_NoGapAlongTheBarrel()
        {
            var parts = WeaponHull.Fit(LShape());
            for (float z = 0f; z <= 0.4f; z += 0.005f)
                Assert.IsTrue(Inside(parts, new Vector3(0f, 0.01f, z)), $"canon couvert à z = {z}");
        }

        [Test]
        public void SampleTriangles_LongEdges_FillTheMiddle()
        {
            // Long cylindre réduit à deux triangles : sommets seulement aux deux bouts.
            var v = new[] { new Vector3(0f, 0f, 0f), new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.02f, 0.5f), new Vector3(0f, 0f, 0.5f) };
            var t = new[] { 0, 1, 2, 0, 2, 3 };
            var pts = new List<Vector3>();
            WeaponHull.SampleTriangles(v, t, Matrix4x4.identity, pts);
            var parts = WeaponHull.Fit(pts);
            Assert.IsTrue(Inside(parts, new Vector3(0f, 0.01f, 0.25f)), "milieu couvert");
        }

        [Test]
        public void Fit_ManyDifferentSlices_CoarsenedToMaxParts()
        {
            var pts = new List<Vector3>();
            for (float z = 0f; z <= 2f; z += 0.01f)
            {
                float h = Mathf.Repeat(z * 25f, 2f) < 1f ? 0.01f : 0.1f; // hauteur qui change toutes les 4 cm
                pts.Add(new Vector3(0f, 0f, z));
                pts.Add(new Vector3(0f, h, z));
            }
            var parts = WeaponHull.Fit(pts);
            Assert.LessOrEqual(parts.Count, WeaponHull.MaxParts);
            foreach (var p in pts) Assert.IsTrue(Inside(parts, p));
        }

        [Test]
        public void Fit_NoPoints_NoParts()
        {
            Assert.AreEqual(0, WeaponHull.Fit(new List<Vector3>()).Count);
        }
    }
}
