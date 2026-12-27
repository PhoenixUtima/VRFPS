using System.Collections.Generic;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class RoundTallyTests
    {
        [Test]
        public void KeepsTheBestRun_AndTheLongestShot()
        {
            var t = new RoundTally();
            t.Kill(10f, 12f); t.Kill(13f, 41f); // 2 en 3 s
            t.Kill(40f, 5f); t.Kill(45f, 5f); t.Kill(50f, 5f); // 3 en 10 s
            t.Kill(80f, 5f); t.Kill(81f, 5f);
            Assert.AreEqual(3, t.Chain);
            Assert.AreEqual(10f, t.ChainSeconds, 0.01f);
            Assert.AreEqual(41f, t.Longest);
            t.Shot(true); t.Shot(false); t.Shot(false);
            Assert.AreEqual("33 %", new TallyRow { Shots = t.Shots, Hits = t.Hits }.Accuracy);
            Assert.AreEqual("-", new TallyRow().Accuracy, "n'a pas tiré");
        }

        [Test]
        public void Best_PicksTheMostStriking_OrNothing()
        {
            TallyRow R(string n, int chain, int s, float far, int kills = 1, int deaths = 0) => new TallyRow { Name = n, Chain = chain, ChainSeconds = s, Longest = far, Kills = kills, Deaths = deaths };
            Assert.AreEqual("", RoundBoard.Best(new[] { R("Toi", 1, 0, 12f) }));
            Assert.AreEqual("Bot 2 : 3 abattus en 8 s", RoundBoard.Best(new[] { R("Toi", 2, 1, 60f), R("Bot 2", 3, 8, 9f) }));
            Assert.AreEqual("Toi : un abattu à 60 m", RoundBoard.Best(new[] { R("Toi", 1, 0, 60f), R("Bot 2", 2, 3, 9f) }));
            Assert.AreEqual("Bot 2 : 2 abattus en 3 s", RoundBoard.Best(new[] { R("Toi", 1, 0, 30f), R("Bot 2", 2, 3, 9f) }));
            var rows = new List<TallyRow> { R("a", 1, 0, 0f, 2, 3), R("b", 1, 0, 0f, 5), R("c", 1, 0, 0f, 2, 1) };
            RoundBoard.Sort(rows);
            Assert.AreEqual("bca", rows[0].Name + rows[1].Name + rows[2].Name);
        }
    }
}
