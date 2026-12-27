using NUnit.Framework;
using UnityEngine;
using VRFPS.Desktop;

namespace VRFPS.Tests
{
    /// <summary>Menu courbé avec le jeu : on clique ce qu'on voit.</summary>
    public class MenuLensTests
    {
        [Test]
        public void Pointer_FollowsTheLens()
        {
            var middle = new Vector2(0.5f, 0.5f);
            Assert.AreEqual(middle, OverlayFilm.Behind(middle));
            // La même formule que celle qui place « Ennemi abattu ».
            Assert.AreEqual(OverlayFilm.Before(0.26f, 1f), OverlayFilm.Behind(new Vector2(0.5f, 0.26f)).y, 1e-5f);
            // Au milieu l'image est réduite, au bord agrandie ; jamais repliée.
            Assert.Greater(OverlayFilm.Behind(new Vector2(0.6f, 0.5f)).x, 0.6f);
            Assert.Less(OverlayFilm.Behind(Vector2.one).x, 1f);
            float last = 0.5f;
            for (float x = 0.51f; x <= 1f; x += 0.01f)
            {
                float now = OverlayFilm.Behind(new Vector2(x, 0.5f)).x;
                Assert.Greater(now, last);
                last = now;
            }
            // Les coins du menu (réduit à 0,89) restent dans l'image.
            var corner = OverlayFilm.Behind(Vector2.one) - middle;
            Assert.Greater(corner.y, 0.95f * 0.89f * 0.5f);
        }
    }
}
