using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class ChallengeRulesTests
    {
        const ulong Me = 4, Other = 7;
        const double T0 = 100, Go = T0 + ChallengeRules.ReadySeconds, End = Go + ChallengeRules.RunSeconds;

        static ChallengeLane Started(int points = 0, int hits = 0, int shots = 0, ChallengeLevel level = ChallengeLevel.Easy)
        {
            var c = new ChallengeLane();
            c.Step(points, hits, shots, Me, T0 - 1);
            c.Press(Me, level, T0);
            return c;
        }

        [Test]
        public void Phases_FollowTheClock()
        {
            Assert.AreEqual(ChallengePhase.Idle, ChallengeRules.Phase(0, 50));
            Assert.AreEqual(ChallengePhase.Ready, ChallengeRules.Phase(Go, T0));
            Assert.AreEqual(ChallengePhase.Run, ChallengeRules.Phase(Go, Go));
            Assert.AreEqual(ChallengePhase.Run, ChallengeRules.Phase(Go, End - 0.01));
            Assert.AreEqual(ChallengePhase.Done, ChallengeRules.Phase(Go, End));
            Assert.AreEqual(ChallengePhase.Idle, ChallengeRules.Phase(Go, End + ChallengeRules.DoneSeconds));
        }

        [Test]
        public void Left_Is3To1_Then60To1()
        {
            Assert.AreEqual(3, ChallengeRules.Left(Go, T0));
            Assert.AreEqual(3, ChallengeRules.Left(Go, T0 - 0.2), "horloge d'un invité un peu en retard : jamais 4");
            Assert.AreEqual(1, ChallengeRules.Left(Go, Go - 0.1));
            Assert.AreEqual(60, ChallengeRules.Left(Go, Go));
            Assert.AreEqual(1, ChallengeRules.Left(Go, End - 0.1));
            Assert.AreEqual(0, ChallengeRules.Left(Go, End));
        }

        [TestCase(30)] [TestCase(72)] [TestCase(144)]
        public void Cues_RingOnceEach_AtAnyFrameRate(int fps)
        {
            var n = new int[5];
            double before = T0 - 0.5;
            for (int i = 1; before < End + 5; i++)
            {
                double now = T0 - 0.5 + (double)i / fps;
                n[(int)ChallengeRules.Cue(Go, before, now)]++;
                before = now;
            }
            Assert.AreEqual(3, n[(int)ChallengeCue.Count]);
            Assert.AreEqual(1, n[(int)ChallengeCue.Go]);
            Assert.AreEqual(1, n[(int)ChallengeCue.Soon]);
            Assert.AreEqual(1, n[(int)ChallengeCue.End]);
        }

        [Test]
        public void Cues_StaySilent_WithoutChallenge_OrAfterAFreeze()
        {
            Assert.AreEqual(ChallengeCue.None, ChallengeRules.Cue(0, -1, 0.5));
            Assert.AreEqual(ChallengeCue.None, ChallengeRules.Cue(Go, T0, End + 1));
        }

        [Test]
        public void OnlyTheMinuteCounts()
        {
            var c = Started(20, 6, 10);
            c.Step(21, 7, 11, Me, Go - 0.5); // trop tôt
            Assert.AreEqual(0, c.Points);
            c.Step(26, 8, 12, Me, Go + 1);
            c.Step(26, 8, 13, Me, Go + 2); // raté
            Assert.AreEqual((5, 1, 2), (c.Points, c.Hits, c.Shots));
            c.Step(36, 9, 14, Me, End + 0.01); // trop tard
            Assert.AreEqual(5, c.Points);
            Assert.AreEqual(5, c.Best);
        }

        [Test]
        public void SomeoneElse_OrAGrenade_AddsNothing()
        {
            var c = Started();
            c.Step(10, 1, 1, Other, Go + 1);
            c.Step(15, 2, 1, Me, Go + 2); // touche sans tir
            c.Step(17, 3, 2, Me, Go + 3);
            Assert.AreEqual((2, 1, 1), (c.Points, c.Hits, c.Shots));
        }

        [Test]
        public void Press_StopsMine_NotSomeoneElses()
        {
            var c = Started();
            c.Press(Other, ChallengeLevel.Easy, T0 + 10);
            Assert.AreEqual(Me, c.Owner);
            Assert.AreEqual(Go, c.Start);
            c.Step(10, 1, 1, Me, Go + 1);
            c.Press(Me, ChallengeLevel.Easy, Go + 2);
            Assert.AreEqual(0, c.Start);
            Assert.AreEqual(0, c.Best, "arrêté en route : pas de record");
            c.Press(Other, ChallengeLevel.Easy, Go + 3);
            Assert.AreEqual(Other, c.Owner);
            Assert.AreEqual(0, c.Points);
        }

        [Test]
        public void ResettingTheLane_StopsIt()
        {
            var c = Started(8, 3, 5);
            c.Step(0, 0, 0, Me, Go + 5);
            Assert.AreEqual(0, c.Start);
        }

        [Test]
        public void Best_StaysAfterAWorseRun_AndNextMayStartOnTheResult()
        {
            var c = Started();
            c.Step(10, 1, 1, Me, Go + 1);
            c.Step(10, 1, 1, Me, End);
            c.Press(Other, ChallengeLevel.Easy, End + 1); // le résultat est encore affiché
            Assert.AreEqual(End + 1 + ChallengeRules.ReadySeconds, c.Start);
            c.Step(11, 2, 2, Other, c.Start + 1);
            c.Step(11, 2, 2, Other, c.Start + ChallengeRules.RunSeconds);
            Assert.AreEqual(1, c.Points);
            Assert.AreEqual(10, c.Best);
        }

        [Test]
        public void Medium_ForgetsTheNearestTarget_ButTakesNothingAway()
        {
            var c = Started(level: ChallengeLevel.Medium);
            c.Step(1, 1, 1, Me, Go + 1); // 10 m
            Assert.AreEqual((0, 0, 1), (c.Points, c.Hits, c.Shots));
            c.Step(3, 2, 2, Me, Go + 2); // 25 m
            c.Step(3, 2, 3, Me, Go + 3); // raté
            Assert.AreEqual((2, 1, 3), (c.Points, c.Hits, c.Shots));
        }

        [Test]
        public void Hard_CountsFrom50m_AndAMissCostsAPoint_NeverBelowZero()
        {
            var c = Started(level: ChallengeLevel.Hard);
            c.Step(0, 0, 1, Me, Go + 1); // raté, à zéro
            Assert.AreEqual(0, c.Points);
            c.Step(10, 1, 2, Me, Go + 2); // 200 m
            c.Step(12, 2, 3, Me, Go + 3); // 25 m : comme un raté
            Assert.AreEqual((9, 1), (c.Points, c.Hits));
            c.Step(15, 3, 4, Me, Go + 4); // 50 m
            Assert.AreEqual((12, 2, 4), (c.Points, c.Hits, c.Shots));
        }

        [Test]
        public void Best_IsKeptForEachLevel()
        {
            var c = Started();
            c.Step(10, 1, 1, Me, Go + 1);
            c.Step(10, 1, 1, Me, End);
            Assert.AreEqual(10, c.Best);
            c.Press(Me, ChallengeLevel.Hard, End + 1);
            Assert.AreEqual(0, c.Best);
        }

        [Test]
        public void Record_IsWritten_ReadBack_AndOnlyRises()
        {
            var p = new Progress();
            Assert.IsFalse(p.Beat(0));
            StringAssert.DoesNotContain("defi", p.Write());
            Assert.IsTrue(p.Beat(42));
            Assert.IsFalse(p.Beat(42));
            Assert.IsFalse(p.Beat(30));
            Assert.AreEqual(42, Progress.Read(p.Write()).Challenge);
        }

        [Test]
        public void Record_TakesOnlyMine_Hard_AndFinished()
        {
            Assert.IsTrue(ChallengeRules.Counts(Go, Me, Me, ChallengeLevel.Hard, End + 1));
            Assert.IsFalse(ChallengeRules.Counts(Go, Other, Me, ChallengeLevel.Hard, End + 1), "celui d'un autre");
            Assert.IsFalse(ChallengeRules.Counts(Go, Me, Me, ChallengeLevel.Medium, End + 1));
            Assert.IsFalse(ChallengeRules.Counts(Go, Me, Me, ChallengeLevel.Easy, End + 1));
            Assert.IsFalse(ChallengeRules.Counts(Go, Me, Me, ChallengeLevel.Hard, End - 1), "pas fini");
            Assert.IsFalse(ChallengeRules.Counts(0, Me, Me, ChallengeLevel.Hard, End + 1), "arrêté en route");
        }

        [Test]
        public void OldProgress_WithoutRecord_ReadsAsBefore()
        {
            // Fichier d'une version d'avant le défi, somme comprise.
            const string old = "VRFPS progression 1\npoints=120\ngagnes=500\nparties=7\npeinture=Rifle:3\npoignee=Rifle:0\nservice=Rifle:4\ncassette=2\nfin=3056775109\n";
            var p = Progress.Read(old);
            Assert.IsNotNull(p);
            Assert.AreEqual((120, 500, 7, 0), (p.Points, p.Earned, p.Matches, p.Challenge));
            Assert.AreEqual(4, p.Served("Rifle"));
            Assert.IsTrue(p.Found(2));
            Assert.AreEqual(old, p.Write(), "réécrit à l'identique tant qu'il n'y a pas de record");
            p.Beat(9);
            var after = Progress.Read(p.Write());
            Assert.AreEqual((120, 500, 7, 9), (after.Points, after.Earned, after.Matches, after.Challenge));
        }
    }
}
