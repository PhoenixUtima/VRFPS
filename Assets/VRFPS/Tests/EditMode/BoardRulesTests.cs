using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class BoardRulesTests
    {
        static CityPassage Door(OpeningKind kind = OpeningKind.Door, float width = 1.4f) =>
            new CityPassage(kind, new Vector3(2f, 0f, 3f), Quaternion.identity, width, 2.1f, 0f, LeafState.Open, CityMat.PaintWhite, false, 1f);

        [Test]
        public void FourBlows_MakeAPlankWhole()
        {
            byte h = BoardRules.Fresh;
            Assert.AreEqual(4, BoardRules.BlowsLeft(h));
            for (int i = 0; i < 4; i++) h = BoardRules.Struck(h);
            Assert.AreEqual(BoardRules.Whole, h);
            Assert.AreEqual(BoardRules.Whole, BoardRules.Struck(h));
            Assert.AreEqual(0, BoardRules.Struck(0), "pas de planche, rien à clouer");
        }

        [Test]
        public void Kicks_BringItDown_AFreshOneAtOnce()
        {
            Assert.AreEqual(0, BoardRules.Hurt(BoardRules.Fresh, BoardRules.Kick));
            byte h = BoardRules.Whole;
            int n = 0;
            for (; h > 0; n++) h = BoardRules.Hurt(h, BoardRules.Kick);
            Assert.AreEqual(3, n);
        }

        [Test]
        public void ALongStep_IsStoppedJustInFront()
        {
            var p = Door();
            var set = new BoardSet { [0] = BoardRules.Whole };
            Vector3 At(float x, float z) => p.At(x, 0f, z);
            Assert.IsTrue(BoardRules.Crossed(p, set, At(0f, 1.2f), At(0f, -0.8f), out float stop));
            var there = Vector3.Lerp(At(0f, 1.2f), At(0f, -0.8f), stop);
            Assert.IsTrue(BoardRules.Stops(p, set, there, -p.Out), "assez près pour les casser");
            Assert.AreEqual(0.45f, p.Local(there).z, 0.01f, "du bon côté");
            Assert.IsFalse(BoardRules.Crossed(p, set, At(3f, 1.2f), At(3f, -0.8f), out _), "à côté");
            Assert.IsFalse(BoardRules.Crossed(p, new BoardSet(), At(0f, 1.2f), At(0f, -0.8f), out _), "rien de cloué");
        }

        [Test]
        public void Next_NailsFirst_ThenPlaces_ThenNothing()
        {
            var set = new BoardSet();
            Assert.AreEqual(-1, BoardRules.Next(set, 0, out _), "rien à poser");
            Assert.AreEqual(1, BoardRules.Next(set, 2, out bool place));
            Assert.IsTrue(place);
            set[1] = BoardRules.Fresh;
            Assert.AreEqual(1, BoardRules.Next(set, 2, out place));
            Assert.IsFalse(place, "la clouer avant d'en poser une autre");
            set[1] = BoardRules.Whole;
            Assert.AreEqual(0, BoardRules.Next(set, 1, out place));
            set[0] = set[2] = BoardRules.Whole;
            Assert.AreEqual(-1, BoardRules.Next(set, 5, out _));
        }

        [Test]
        public void Stops_WhoeverWalksIn_FromEitherSide_NotWhoLeaves()
        {
            var p = Door();
            var set = new BoardSet { Middle = 50 };
            var outside = p.At(0.2f, 0f, 0.5f);
            var inside = p.At(0f, 0f, -0.5f);
            Assert.IsTrue(BoardRules.Stops(p, set, outside, Vector3.back));
            Assert.IsFalse(BoardRules.Stops(p, set, outside, Vector3.forward), "il s'éloigne");
            Assert.IsTrue(BoardRules.Stops(p, set, inside, Vector3.forward));
            Assert.IsFalse(BoardRules.Stops(p, default, outside, Vector3.back), "plus de planche");
            Assert.IsFalse(BoardRules.Stops(p, set, p.At(0f, 0f, 2f), Vector3.back), "trop loin");
            Assert.IsFalse(BoardRules.Stops(p, set, p.At(0f, 3f, 0.5f), Vector3.back), "à l'étage");
        }

        [Test]
        public void Slots_AreApart_InsideTheOpening()
        {
            var p = Door();
            for (int s = 0; s < BoardRules.Slots; s++)
            {
                var at = p.Local(BoardRules.Slot(p, s, out var size).position);
                Assert.Less(at.y + size.y, p.Height);
                Assert.Greater(at.y - size.y, 0f);
                Assert.Less(size.x, p.Width);
                if (s > 0) Assert.Greater(at.y - p.Local(BoardRules.Slot(p, s - 1, out _).position).y, 0.4f, "on tire entre les planches");
            }
            Assert.IsFalse(BoardRules.Takes(Door(OpeningKind.Gate)));
            Assert.IsFalse(BoardRules.Takes(Door(OpeningKind.Window, 3f)));
        }

        [Test]
        public void Belt_HammerAndPlanks_AwayFromTheRest()
        {
            foreach (var at in new[] { BoardRules.HammerAt, BoardRules.PlanksAt })
                foreach (var other in new[] { CareRules.Carried(CareKind.Bandage, false), CareRules.Carried(CareKind.Plate, false), new Vector3(0.2f, -0.83f, -0.06f) })
                    Assert.Greater(Vector3.Distance(at, other), 0.18f);
        }

        // ---------- Bots ----------

        [Test]
        public void Waves_BringNewKinds_InOrder()
        {
            BotKind[] Kinds(int wave) => Enumerable.Range(0, MatchGame.WaveSize(wave)).Select(i => BotKinds.At(wave, i)).ToArray();
            Assert.IsTrue(Kinds(1).All(k => k == BotKind.Soldier));
            CollectionAssert.Contains(Kinds(2), BotKind.Runner);
            CollectionAssert.DoesNotContain(Kinds(2), BotKind.Marksman);
            CollectionAssert.Contains(Kinds(3), BotKind.Marksman);
            CollectionAssert.DoesNotContain(Kinds(3), BotKind.Heavy);
            CollectionAssert.Contains(Kinds(4), BotKind.Heavy);
            var last = Kinds(10);
            Assert.Greater(last.Count(k => k == BotKind.Soldier), last.Length / 4);
            Assert.LessOrEqual(last.Count(k => k == BotKind.Marksman), 4);
        }

        [Test]
        public void Marksman_LeavesTimeBetweenShots()
        {
            var s = BotKinds.Skill(BotKind.Marksman);
            Assert.AreEqual(1, s.BurstMax);
            Assert.Greater(s.PauseMin, 2f);
            Assert.Greater(s.Reaction, new BotSkill().Reaction);
        }

        [Test]
        public void Bot_HealsOnce_WhenLeftAlone()
        {
            Assert.IsTrue(BotNeeds.Heals(30f, false, 5f));
            Assert.IsFalse(BotNeeds.Heals(30f, true, 5f));
            Assert.IsFalse(BotNeeds.Heals(30f, false, 1f));
            Assert.IsFalse(BotNeeds.Heals(60f, false, 5f));
        }
    }
}
