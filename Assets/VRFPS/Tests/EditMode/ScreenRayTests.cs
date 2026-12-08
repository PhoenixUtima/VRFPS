using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Rayon du canon sur un écran plat (face avant côté −z de l'écran) : point visé et coordonnées sur l'écran.</summary>
    public class ScreenRayTests
    {
        static readonly Pose Screen = new Pose(new Vector3(0f, 1.4f, 2f), Quaternion.identity);
        static readonly Vector2 Size = new Vector2(0.7f, 0.35f);

        [Test]
        public void Front_Hit_GivesPointAndLocal()
        {
            Assert.IsTrue(ScreenRay.Hit(new Vector3(0.1f, 1.3f, 0f), Vector3.forward, Screen, Size, out var point, out var local));
            Assert.Less(Vector3.Distance(new Vector3(0.1f, 1.3f, 2f), point), 1e-4f);
            Assert.AreEqual(0.1f, local.x, 1e-4f);
            Assert.AreEqual(-0.1f, local.y, 1e-4f);
        }

        [Test]
        public void OutsideTheRect_Missed()
        {
            Assert.IsFalse(ScreenRay.Hit(new Vector3(0.4f, 1.4f, 0f), Vector3.forward, Screen, Size, out _, out _));
            Assert.IsFalse(ScreenRay.Hit(new Vector3(0f, 1.6f, 0f), Vector3.forward, Screen, Size, out _, out _));
        }

        [Test]
        public void FromBehind_OrPointingAway_Missed()
        {
            Assert.IsFalse(ScreenRay.Hit(new Vector3(0f, 1.4f, 3f), Vector3.back, Screen, Size, out _, out _), "dos de l'écran");
            Assert.IsFalse(ScreenRay.Hit(new Vector3(0f, 1.4f, 0f), Vector3.back, Screen, Size, out _, out _), "canon tourné de l'autre côté");
            Assert.IsFalse(ScreenRay.Hit(new Vector3(0f, 1.4f, 0f), Vector3.right, Screen, Size, out _, out _), "parallèle");
        }

        [Test]
        public void BeyondReach_Missed()
        {
            Assert.IsFalse(ScreenRay.Hit(new Vector3(0f, 1.4f, 2f - ScreenRay.MaxDistance - 0.5f), Vector3.forward, Screen, Size, out _, out _));
        }

        [Test]
        public void InRect_ButtonTest()
        {
            Assert.IsTrue(ScreenRay.InRect(new Vector2(0.26f, -0.12f), new Vector2(0.26f, -0.125f), new Vector2(0.13f, 0.06f)));
            Assert.IsFalse(ScreenRay.InRect(new Vector2(0.1f, -0.12f), new Vector2(0.26f, -0.125f), new Vector2(0.13f, 0.06f)));
        }
    }
}
