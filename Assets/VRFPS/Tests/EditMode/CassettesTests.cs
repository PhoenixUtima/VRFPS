using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CassettesTests
    {
        static List<Cassette> Real() => Cassettes.Read(Resources.Load<TextAsset>("VRFPS/Cassettes").text);

        [Test]
        public void TheListIsWhole()
        {
            var all = Real();
            Assert.AreEqual(32, all.Count);
            var seen = new HashSet<int>();
            foreach (var c in all)
            {
                Assert.IsTrue(seen.Add(c.Number));
                Assert.IsNotEmpty(c.Title);
                Assert.LessOrEqual((Cassettes.IdOf(c.Number) + "  " + c.Title).Length, 34, "tient sur sa ligne : " + c.Number);
                Assert.That(c.Size[0], Is.InRange(20_000, 1_000_000));
                Assert.Less(c.Size[1], c.Size[0], "réécoute : moins bonne");
                Assert.AreNotEqual(c.Print[0], c.Print[1]);
            }
            Assert.IsTrue(seen.Contains(Cassettes.Last));
        }

        [Test]
        public void EachIsFoundOnce_TheLastOnlyAtTheEnd()
        {
            var all = Real();
            var p = new Progress();
            var rng = new CityRandom(5);
            for (int i = 0; i < all.Count; i++)
            {
                int n = Cassettes.Next(all, p, new int[0], rng);
                if (n == Cassettes.Last) Assert.GreaterOrEqual(p.CassetteCount, Cassettes.LastAfter);
                Assert.IsTrue(p.Find(n), "jamais deux fois");
            }
            Assert.AreEqual(0, Cassettes.Next(all, p, new int[0], rng), "plus rien à trouver");
            p = new Progress();
            var here = new List<int>();
            for (int i = 0; i < 3; i++) { int n = Cassettes.Next(all, p, here, rng); Assert.IsFalse(here.Contains(n)); here.Add(n); }
        }

        [Test]
        public void Progress_KeepsFoundAndHeard()
        {
            var p = new Progress();
            Assert.IsFalse(p.Hear(4), "pas trouvée");
            Assert.IsTrue(p.Find(4)); Assert.IsTrue(p.Find(12)); Assert.IsFalse(p.Find(4));
            Assert.IsTrue(p.Hear(12)); Assert.IsFalse(p.Hear(12));
            var q = Progress.Read(p.Write());
            Assert.AreEqual(2, q.CassetteCount);
            Assert.IsTrue(q.Found(4) && !q.Heard(4) && q.Found(12) && q.Heard(12));
        }

        [Test]
        public void Television_AsksBeforeDownloading()
        {
            var m = new StartMenuModel();
            m.OpenTapes();
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.TapeShelf, 1));
            Assert.IsTrue(m.Shelf);
            Assert.IsFalse(Has(m, StartAction.Analyse), "aucune trouvée");
            var rows = new List<StartMenuModel.ReelRow>();
            for (int i = 1; i <= 7; i++) rows.Add(new StartMenuModel.ReelRow(i, "Titre " + i, i == 2, 200_000));
            m.SetReels(rows);
            foreach (var it in m.Items) Assert.IsFalse(it.Label.Contains("TITRE 1"), "titre caché avant l'écoute");
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.ReelPage, 1));
            Assert.AreEqual(5, m.ChosenReel);
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.Analyse, 0));
            Assert.AreEqual(StartMenuModel.ReelStep.Ask, m.Step);
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.Refuse, 0));
            Assert.AreEqual(StartMenuModel.ReelStep.List, m.Step);
            Press(m, StartAction.Analyse, 0);
            Assert.AreEqual(StartOrder.Analyse, Press(m, StartAction.Accept, 0));
            m.ReelStarts(20f);
            Assert.AreEqual(StartMenuModel.ReelStep.Listening, m.Step);
            Assert.IsTrue(m.Escape(out var order));
            Assert.AreEqual(StartOrder.StopReel, order);
            Assert.AreEqual(StartMenuModel.ReelStep.List, m.Step);
            Assert.AreEqual(6, m.Reel.Value.Number);
        }

        static bool Has(StartMenuModel m, StartAction a) { foreach (var i in m.Items) if (i.Action == a) return true; return false; }
        static StartOrder Press(StartMenuModel m, StartAction a, int index)
        {
            for (int i = 0; i < m.Items.Count; i++) if (m.Items[i].Action == a && m.Items[i].Index == index) return m.Press(i);
            Assert.Fail("pas de bouton " + a);
            return StartOrder.None;
        }
    }
}
