using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>R4, sac créatif : onglets en haut, tuiles 4 × 3, flèches en bas (repère du fond : x à droite, y vers le bas).</summary>
    public class CreativeBagLayoutTests
    {
        [Test]
        public void Hit_TabsTilesArrows()
        {
            var size = CreativeBagLayout.Size;
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Tab, 0), CreativeBagLayout.Hit(new Vector2(0.02f, 0.02f)));
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Tab, 2), CreativeBagLayout.Hit(new Vector2(size.x - 0.02f, 0.02f)));
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Tile, 0), CreativeBagLayout.Hit(CreativeBagLayout.Tile(0).center));
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Tile, 11), CreativeBagLayout.Hit(CreativeBagLayout.Tile(11).center));
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Tile, 5), CreativeBagLayout.Hit(CreativeBagLayout.Tile(5).center));
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Previous, 0), CreativeBagLayout.Hit(CreativeBagLayout.Previous.center));
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Next, 0), CreativeBagLayout.Hit(CreativeBagLayout.Next.center));
            Assert.AreEqual(CreativeHitKind.None, CreativeBagLayout.Hit(new Vector2(size.x * 0.5f, size.y - 0.01f)).Kind, "entre les flèches");
            Assert.AreEqual(CreativeHitKind.None, CreativeBagLayout.Hit(new Vector2(-0.01f, 0.1f)).Kind, "hors du fond");
        }

        [Test]
        public void Tiles_InsideBottom_NoOverlap()
        {
            var bounds = new Rect(Vector2.zero, CreativeBagLayout.Size);
            for (int i = 0; i < CreativeBagLayout.TilesPerPage; i++)
            {
                var t = CreativeBagLayout.Tile(i);
                Assert.IsTrue(bounds.Contains(t.min) && bounds.Contains(t.max - new Vector2(1e-5f, 1e-5f)), i.ToString());
                Assert.IsFalse(t.Overlaps(CreativeBagLayout.Tab(0)) || t.Overlaps(CreativeBagLayout.Previous), i.ToString());
                for (int j = 0; j < i; j++) Assert.IsFalse(t.Overlaps(CreativeBagLayout.Tile(j)), $"{i}/{j}");
            }
            Assert.AreEqual(12, CreativeBagLayout.TilesPerPage);
        }

        [Test]
        public void Weapons_TwoWideColumns_SixPerPage()
        {
            Assert.AreEqual(6, CreativeBagLayout.TilesPerPageOf(BagPage.Weapons));
            Assert.AreEqual(12, CreativeBagLayout.TilesPerPageOf(BagPage.Optics));
            var t = CreativeBagLayout.Tile(1, BagPage.Weapons);
            Assert.AreEqual(CreativeBagLayout.Size.x / 2f, t.width, 1e-5f, "deux fois plus larges : une arme est longue");
            Assert.AreEqual(new CreativeHit(CreativeHitKind.Tile, 5), CreativeBagLayout.Hit(CreativeBagLayout.Tile(5, BagPage.Weapons).center, BagPage.Weapons));
            Assert.AreEqual(2, CreativeBagLayout.PageCount(7, BagPage.Weapons));
            Assert.AreEqual(1, CreativeBagLayout.PageCount(7, BagPage.Magazines));
        }

        [Test]
        public void PageCount_AtLeastOne()
        {
            Assert.AreEqual(1, CreativeBagLayout.PageCount(0));
            Assert.AreEqual(1, CreativeBagLayout.PageCount(12));
            Assert.AreEqual(2, CreativeBagLayout.PageCount(13));
        }
    }
}
