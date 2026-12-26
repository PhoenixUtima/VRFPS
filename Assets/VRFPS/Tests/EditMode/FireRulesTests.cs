using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class FireRulesTests
    {
        static System.Collections.Generic.List<Vector3> Pool(System.Func<Vector3, Vector3?> ground = null, System.Func<Vector3, Vector3, bool> clear = null) =>
            FireRules.Spread(Vector3.up, 2.5f, ground ?? (p => new Vector3(p.x, 0f, p.z)), clear ?? ((a, b) => true));

        [Test]
        public void Pool_FillsItsCircle_NotMore()
        {
            var cells = Pool();
            Assert.That(cells.Count, Is.InRange(40, 60));
            Assert.LessOrEqual(cells.Max(c => new Vector2(c.x, c.z).magnitude) + FireRules.Touch, 2.51f);
        }

        [Test]
        public void Pool_StopsAtWalls_AndEdges_ButFollowsSlopes()
        {
            Assert.IsTrue(Pool(clear: (a, b) => (a.x < 0.6f) == (b.x < 0.6f)).All(c => c.x < 0.6f), "mur");
            Assert.IsTrue(Pool(p => new Vector3(p.x, p.x > 0.6f ? -3f : 0f, p.z)).All(c => c.x < 0.6f), "bord d'un toit");
            Assert.AreEqual(Pool().Count, Pool(p => new Vector3(p.x, p.x * 0.4f, p.z)).Count, "pente");
            Assert.AreEqual(0, Pool(p => null).Count, "rien dessous");
        }

        [Test]
        public void Away_IsZeroInside_AndIgnoresOtherFloors()
        {
            var cells = Pool();
            Assert.AreEqual(0f, FireRules.Away(cells, Vector3.zero));
            Assert.AreEqual(1f, FireRules.Away(cells, new Vector3(3.45f, 0f, 0f)), 0.06f);
            Assert.IsTrue(float.IsPositiveInfinity(FireRules.Away(cells, new Vector3(0f, 3f, 0f))), "étage du dessus");
        }

        [Test]
        public void Burns_MoreAndMore_AndRainShortens()
        {
            Assert.Greater(FireRules.PerSecond(1f), FireRules.PerSecond(0f));
            Assert.AreEqual(FireRules.PerSecond(10f), FireRules.PerSecond(20f));
            Assert.Less(FireRules.Lasts(8f, 1f), FireRules.Lasts(8f, 0.6f));
            Assert.AreEqual(8f, FireRules.Lasts(8f, 0f));
        }
    }
}
