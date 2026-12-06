using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class RadialSelectionTests
    {
        [Test]
        public void SlotAt_FourSlots_ClockwiseFromTop()
        {
            Assert.AreEqual(0, RadialSelection.SlotAt(new Vector2(0f, 1f), 4));
            Assert.AreEqual(1, RadialSelection.SlotAt(new Vector2(1f, 0f), 4));
            Assert.AreEqual(2, RadialSelection.SlotAt(new Vector2(0f, -1f), 4));
            Assert.AreEqual(3, RadialSelection.SlotAt(new Vector2(-1f, 0f), 4));
            Assert.AreEqual(0, RadialSelection.SlotAt(new Vector2(-0.3f, 0.9f), 4), "proche du haut");
        }

        [Test]
        public void SlotAt_InsideDeadzone_IsNone()
        {
            Assert.AreEqual(-1, RadialSelection.SlotAt(new Vector2(0.2f, 0.3f), 4));
        }

        [Test]
        public void SlotAt_FiveSlots()
        {
            Assert.AreEqual(0, RadialSelection.SlotAt(new Vector2(0f, 1f), 5));
            Assert.AreEqual(1, RadialSelection.SlotAt(Dir(72f), 5));
            Assert.AreEqual(4, RadialSelection.SlotAt(Dir(-72f), 5));
        }

        static Vector2 Dir(float clockwiseFromTop) =>
            new Vector2(Mathf.Sin(clockwiseFromTop * Mathf.Deg2Rad), Mathf.Cos(clockwiseFromTop * Mathf.Deg2Rad));

        [Test]
        public void PushThenRelease_Confirms()
        {
            var s = new RadialSelection(4);
            Assert.AreEqual(new RadialEvent(RadialEventKind.Hover, 1), s.Step(new Vector2(0.9f, 0f)));
            Assert.AreEqual(RadialEventKind.None, s.Step(new Vector2(0.95f, 0.05f)).Kind);
            Assert.AreEqual(new RadialEvent(RadialEventKind.Confirm, 1), s.Step(Vector2.zero));
            Assert.AreEqual(-1, s.Highlighted);
        }

        [Test]
        public void MovingAround_ChangesHover_WithoutConfirm()
        {
            var s = new RadialSelection(4);
            s.Step(new Vector2(0f, 1f));
            Assert.AreEqual(new RadialEvent(RadialEventKind.Hover, 1), s.Step(new Vector2(1f, 0f)));
            Assert.AreEqual(RadialEventKind.None, s.Step(new Vector2(0.4f, 0f)).Kind, "entre les deux seuils : rien");
            Assert.AreEqual(1, s.Highlighted);
        }

        [Test]
        public void DisabledSlot_IsDenied()
        {
            var s = new RadialSelection(4);
            s.SetEnabled(2, false);
            s.Step(new Vector2(0f, -1f));
            Assert.AreEqual(new RadialEvent(RadialEventKind.Denied, 2), s.Step(Vector2.zero));
        }

        [Test]
        public void SmallNoise_WithoutHighlight_DoesNothing()
        {
            var s = new RadialSelection(4);
            Assert.AreEqual(RadialEventKind.None, s.Step(new Vector2(0.3f, 0.2f)).Kind);
            Assert.AreEqual(RadialEventKind.None, s.Step(Vector2.zero).Kind);
        }
    }
}
