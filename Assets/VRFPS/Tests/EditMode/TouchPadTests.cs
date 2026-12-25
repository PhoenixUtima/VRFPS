using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class TouchPadTests
    {
        TouchPad _pad;

        [SetUp]
        public void Phone()
        {
            _pad = new TouchPad();
            _pad.Layout(new Rect(80f, 0f, 2240f, 1080f));
        }

        Vector2 At(TouchButton b)
        {
            foreach (var s in _pad.Spots) if (s.Button == b) return s.Center;
            throw new System.Exception("absent : " + b);
        }

        [TestCase(80f, 2240f, 1080f)]
        [TestCase(0f, 1280f, 720f)]
        [TestCase(0f, 2048f, 1536f)]
        public void EveryButton_IsOnScreen_AndNoneOverlap(float x, float w, float h)
        {
            var safe = new Rect(x, 0f, w, h);
            _pad.Layout(safe);
            Assert.AreEqual(System.Enum.GetValues(typeof(TouchButton)).Length, _pad.Spots.Count);
            for (int i = 0; i < _pad.Spots.Count; i++)
            {
                var a = _pad.Spots[i];
                Assert.IsTrue(a.Center.x - a.Radius >= safe.xMin && a.Center.x + a.Radius <= safe.xMax && a.Center.y - a.Radius >= 0f && a.Center.y + a.Radius <= h, a.Button + " dépasse");
                for (int j = 0; j < i; j++)
                    Assert.Greater(Vector2.Distance(a.Center, _pad.Spots[j].Center), a.Radius + _pad.Spots[j].Radius, a.Button + " sur " + _pad.Spots[j].Button);
            }
        }

        [Test]
        public void LeftThumb_Moves_Runs_AndStops()
        {
            _pad.Down(1, new Vector2(400f, 300f));
            _pad.Drag(1, new Vector2(400f, 300f + TouchPad.StickReach * 1080f));
            Assert.AreEqual(1f, _pad.Move.y, 0.01f);
            Assert.IsFalse(_pad.Run);
            _pad.Drag(1, new Vector2(400f, 300f + TouchPad.StickReach * 1080f * 1.6f));
            Assert.IsTrue(_pad.Run);
            Assert.AreEqual(1f, _pad.Move.magnitude, 0.01f);
            _pad.Up(1);
            Assert.AreEqual(Vector2.zero, _pad.Move);
            Assert.IsFalse(_pad.Run);
        }

        /// <summary>Doigt que le téléphone n'a jamais dit levé : en reposer un à gauche rend le manche.</summary>
        [Test]
        public void NewLeftThumb_TakesTheStick_FromALostFinger()
        {
            _pad.Down(1, new Vector2(400f, 300f));
            _pad.Drag(1, new Vector2(600f, 300f));
            Assert.AreEqual(1f, _pad.Move.x, 0.01f);
            _pad.Down(2, new Vector2(300f, 400f));
            Assert.AreEqual(Vector2.zero, _pad.Move);
            _pad.Drag(2, new Vector2(300f, 600f));
            Assert.AreEqual(1f, _pad.Move.y, 0.01f);
            _pad.Up(1);
            Assert.AreEqual(1f, _pad.Move.y, 0.01f, "l'ancien doigt n'y touche plus");
            _pad.Up(2);
            Assert.AreEqual(Vector2.zero, _pad.Move);
        }

        [Test]
        public void MoveLookAndFire_TogetherWithThreeFingers()
        {
            _pad.Down(1, new Vector2(400f, 300f));
            _pad.Drag(1, new Vector2(500f, 300f));
            _pad.Down(2, new Vector2(1500f, 700f));
            _pad.Drag(2, new Vector2(1608f, 700f));
            Assert.AreEqual(TouchPad.DegreesPerHeight * 0.1f, _pad.TakeLook().x, 0.01f);
            Assert.AreEqual(Vector2.zero, _pad.TakeLook(), "lu une seule fois");
            _pad.Down(3, At(TouchButton.Fire));
            Assert.IsTrue(_pad.Fire);
            _pad.Drag(3, At(TouchButton.Fire) + new Vector2(0f, 108f));
            Assert.AreEqual(TouchPad.DegreesPerHeight * 0.1f, _pad.TakeLook().y, 0.01f, "le doigt qui tire vise aussi");
            Assert.IsTrue(_pad.Fire, "glisser hors du bouton ne lâche pas la gâchette");
            _pad.Up(2);
            Assert.IsTrue(_pad.Fire && _pad.Move.x > 0f);
            _pad.Up(3);
            Assert.IsFalse(_pad.Fire);
        }

        [Test]
        public void Buttons_PressOnce_AimToggles()
        {
            _pad.Down(1, At(TouchButton.Reload));
            _pad.Drag(1, At(TouchButton.Reload) + Vector2.one * 3f);
            CollectionAssert.AreEqual(new[] { TouchButton.Reload }, _pad.TakePressed());
            Assert.IsEmpty(_pad.TakePressed());
            Assert.AreEqual(Vector2.zero, _pad.TakeLook(), "un bouton ne tourne pas la vue");
            _pad.Down(2, At(TouchButton.Aim)); _pad.Up(2);
            Assert.IsTrue(_pad.Aim);
            _pad.Down(2, At(TouchButton.Aim)); _pad.Up(2);
            Assert.IsFalse(_pad.Aim);
        }

        [Test]
        public void TurningTheScreen_LetsGoOfEverything()
        {
            _pad.Down(1, new Vector2(400f, 300f));
            _pad.Drag(1, new Vector2(600f, 300f));
            _pad.Down(2, At(TouchButton.Fire));
            _pad.Layout(new Rect(0f, 0f, 2000f, 1000f));
            Assert.AreEqual(Vector2.zero, _pad.Move);
            Assert.IsFalse(_pad.Fire);
        }

        static readonly Rect Safe = new Rect(80f, 0f, 2240f, 1080f);

        [Test]
        public void Button_IsMoved_Resized_AndRemembered()
        {
            var mine = new TouchLayout();
            var to = new Vector2(1000f, 200f);
            Assert.IsTrue(TouchPad.TryMove(mine, Safe, TouchButton.Reload, to, 1.3f));
            float before = _pad.Find(TouchButton.Reload).Radius;
            var again = TouchLayout.Parse(mine.ToString());
            _pad.Layout(Safe, again);
            Assert.Less(Vector2.Distance(to, At(TouchButton.Reload)), 1f);
            Assert.AreEqual(before * 1.3f, _pad.Find(TouchButton.Reload).Radius, 0.1f);
            _pad.Down(4, to);
            CollectionAssert.AreEqual(new[] { TouchButton.Reload }, _pad.TakePressed());

            // Sur un autre écran, tout reste dedans.
            var small = new Rect(0f, 0f, 1280f, 720f);
            _pad.Layout(small, again);
            foreach (var s in _pad.Spots) Assert.IsTrue(small.Contains(s.Center), s.Button.ToString());
            mine.Clear();
            Assert.AreEqual("", mine.ToString());
        }

        [Test]
        public void Button_NeverLandsOnAnother_NorOutside()
        {
            var mine = new TouchLayout();
            Assert.IsFalse(TouchPad.TryMove(mine, Safe, TouchButton.Reload, At(TouchButton.Fire), 1f));
            Assert.IsFalse(mine.Changed);
            Assert.IsTrue(TouchPad.TryMove(mine, Safe, TouchButton.Reload, new Vector2(1100f, -500f), 9f));
            _pad.Layout(Safe, mine);
            var s = _pad.Find(TouchButton.Reload);
            Assert.GreaterOrEqual(s.Center.y - s.Radius, -0.5f);
            Assert.AreEqual(TouchLayout.MaxSize, mine[TouchButton.Reload].z, 1e-3f);
        }

        [TestCase(null)]
        [TestCase("n'importe quoi;1:2;999:0:0:1;3:NaN:0:1")]
        public void DamagedChoice_IsIgnored(string text) => Assert.IsFalse(TouchLayout.Parse(text).Changed);
    }
}
