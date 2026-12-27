using System;
using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class TelevisionTests
    {
        /// <summary>Cinq parties de deux passages : 4 s puis 6 s.</summary>
        public static VideoTape[] Shelf() => Enumerable.Range(0, VideoTape.MostTapes).Select(i =>
        {
            var t = new VideoTape { Map = i % 2 == 0 ? MatchMap.Dense : MatchMap.Town, Mode = MatchMode.FlagTeams, Played = new DateTime(2026, 12, 27 - i, 21, 14, 5) };
            foreach (int n in new[] { 8, 12 })
            {
                var s = new TapeShot { Camera = n, At = t.Played, Rate = 2f };
                for (int f = 0; f < n; f++) s.Frames.Add(new byte[] { 1 });
                t.Shots.Add(s);
            }
            return t;
        }).ToArray();

        static StartMenuModel Open(VideoTape[] tapes)
        {
            var m = new StartMenuModel();
            m.SetTapes(tapes);
            Assert.AreEqual(StartPage.Home, m.Page, "l'accueil reste l'accueil");
            m.OpenTapes();
            return m;
        }

        static void Press(StartMenuModel m, StartAction a, int index = 0) => m.Press(m.Items.ToList().FindIndex(i => i.Action == a && i.Index == index));

        [Test]
        public void Empty_SaysSo_AndGoesBack()
        {
            var m = Open(new VideoTape[0]);
            Assert.IsTrue(m.Items.Any(i => i.Label == "AUCUNE PARTIE JOUÉE"));
            Assert.AreEqual(1, m.Items.Count(i => i.Button), "seulement éteindre");
            Assert.IsFalse(m.TapeKey(0, 1, true));
            Assert.IsTrue(m.Escape());
            Assert.AreEqual(StartPage.Home, m.Page);
        }

        [Test]
        public void Choose_Play_EndsOnTheList()
        {
            var m = Open(Shelf());
            Assert.AreEqual(5, m.Items.Count(i => i.Action == StartAction.Tape));
            Assert.AreEqual("VILLE DENSE  27-12  00:10", m.Items.First(i => i.Action == StartAction.Tape).Label);
            Press(m, StartAction.Tape, 2);
            Assert.AreEqual(2, m.ChosenTape);
            Assert.IsFalse(m.Playing, "un premier appui choisit");
            Press(m, StartAction.Tape, 2);
            Assert.IsTrue(m.Playing, "un second la montre");
            m.Roll(3f);
            Press(m, StartAction.PauseTape);
            m.Roll(3f);
            Assert.AreEqual(3f, m.Clock, 1e-4f);
            Press(m, StartAction.PauseTape);
            m.Roll(7.5f);
            Assert.IsFalse(m.Playing);
            Assert.AreEqual(StartPage.Tapes, m.Page);
            Assert.AreEqual(2, m.ChosenTape);
        }

        [Test]
        public void Skip_GoesFromShotToShot()
        {
            var m = Open(Shelf());
            m.TapeKey(0, 0, true);
            m.TapeKey(1, 0, false);
            Assert.AreEqual(4f, m.Clock, 1e-4f);
            m.TapeKey(-1, 0, false);
            Assert.AreEqual(0f, m.Clock, 1e-4f, "tout juste commencé : le précédent");
            m.Roll(6f);
            m.TapeKey(-1, 0, false);
            Assert.AreEqual(4f, m.Clock, 1e-4f, "revient au début de celui-ci");
            m.TapeKey(1, 0, false);
            Assert.IsFalse(m.Playing, "après le dernier, la liste");
            m.TapeKey(0, 0, true);
            Assert.IsTrue(m.Escape(), "Échap arrête la lecture");
            Assert.IsFalse(m.Playing);
            Assert.AreEqual(StartPage.Tapes, m.Page);
        }
    }
}
