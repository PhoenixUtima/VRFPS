using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class ScopeScreenTests
    {
        static Color32[] Painted(int heading, int? meters)
        {
            var px = new Color32[ScopeScreen.Size * ScopeScreen.Size];
            ScopeScreen.Paint(px, heading, meters, 3f);
            return px;
        }

        [Test]
        public void Words()
        {
            Assert.AreEqual("N 000°", ScopeScreen.Heading(0));
            Assert.AreEqual("N 359°", ScopeScreen.Heading(359));
            Assert.AreEqual("NE 047°", ScopeScreen.Heading(47));
            Assert.AreEqual("O 270°", ScopeScreen.Heading(-90));
            Assert.AreEqual("142 m", ScopeScreen.Range(142));
            Assert.AreEqual("--- m", ScopeScreen.Range(null));
        }

        [Test]
        public void Meters_StopAtTheEndOfItsReach()
        {
            Assert.AreEqual(1, ScopeScreen.Meters(0.2f));
            Assert.AreEqual(25, ScopeScreen.Meters(25.4f));
            Assert.IsNull(ScopeScreen.Meters(ScopeScreen.FarthestRange + 1f));
            Assert.IsNull(ScopeScreen.Meters(null));
        }

        [Test]
        public void EverythingFits_InsideTheLens_AndLeavesTheMiddleFree()
        {
            const float half = ScopeScreen.Size * 0.5f;
            for (int h = 0; h < 360; h += 5)
            {
                var px = Painted(h, 800);
                for (int i = 0; i < px.Length; i++)
                {
                    if (px[i].a == 0) continue;
                    float r = new Vector2((i % ScopeScreen.Size + 0.5f - half) / half, (i / ScopeScreen.Size + 0.5f - half) / half).magnitude;
                    Assert.Less(r, 0.93f, "caché par la bague noire");
                    Assert.Greater(r, 0.55f, "sur la croix");
                }
            }
        }

        [Test]
        public void Paint_WipesWhatWasThere()
        {
            var px = new Color32[ScopeScreen.Size * ScopeScreen.Size];
            ScopeScreen.Paint(px, 315, 777, 3f);
            ScopeScreen.Paint(px, 0, null, 3f);
            CollectionAssert.AreEqual(Painted(0, null), px);
            CollectionAssert.AreNotEqual(Painted(0, 1), px);
        }
    }
}
