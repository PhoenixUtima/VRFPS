using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class BodyAnchorTests
    {
        [Test]
        public void HeadWithinLeanRadius_BodyStays()
        {
            var body = new Vector2(0.1f, 0.2f);
            Assert.AreEqual(body, BodyAnchor.Follow(body, body + new Vector2(0f, BodyAnchor.LeanRadius - 0.01f)));
        }

        [Test]
        public void HeadBeyondLeanRadius_BodyDraggedToTheEdge()
        {
            var b = BodyAnchor.Follow(Vector2.zero, new Vector2(0f, 0.6f));
            Assert.AreEqual(0.6f - BodyAnchor.LeanRadius, b.y, 1e-5f);
            Assert.AreEqual(0f, b.x, 1e-5f);
        }

        [Test]
        public void LeanRadius_LetsYouLeanOverATable()
        {
            Assert.GreaterOrEqual(BodyAnchor.LeanRadius, 0.3f);
            Assert.LessOrEqual(BodyAnchor.LeanRadius, 0.45f);
        }
    }
}
