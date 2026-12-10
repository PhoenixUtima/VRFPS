using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class MatchRulesTests
    {
        static MatchSetup Setup(Opposition o, int places) => new MatchSetup(o, places, MatchAccess.Lan);

        [Test]
        public void EmptyPlaces_AreBots_AndGiveWayToPlayers()
        {
            foreach (var o in new[] { Opposition.PlayersVsBots, Opposition.PlayersAndBots })
            {
                Assert.AreEqual(9, MatchRules.Bots(Setup(o, 10), 1));
                Assert.AreEqual(6, MatchRules.Bots(Setup(o, 10), 4));
                Assert.AreEqual(0, MatchRules.Bots(Setup(o, 10), 10));
                Assert.AreEqual(0, MatchRules.Bots(Setup(o, 2), 3));
            }
            Assert.AreEqual(0, MatchRules.Bots(Setup(Opposition.PlayersOnly, 10), 1));
            Assert.IsFalse(MatchRules.SetsBots(Opposition.Range), "au stand, le menu ≡ décide");
        }

        [Test]
        public void Places_StayBetweenTwoAndTen()
        {
            Assert.AreEqual(2, Setup(Opposition.PlayersOnly, 0).Places);
            Assert.AreEqual(10, Setup(Opposition.PlayersOnly, 99).Places);
        }

        [Test]
        public void PlayersVsBots_AreTwoSides()
        {
            const bool bot = true, player = false;
            Assert.IsFalse(MatchRules.CanHurt(Opposition.PlayersVsBots, player, player));
            Assert.IsFalse(MatchRules.CanHurt(Opposition.PlayersVsBots, bot, bot));
            Assert.IsTrue(MatchRules.CanHurt(Opposition.PlayersVsBots, bot, player));
            Assert.IsTrue(MatchRules.CanHurt(Opposition.PlayersAndBots, player, player));
            Assert.IsTrue(MatchRules.CanHurt(Opposition.Range, bot, bot));
        }

        [Test]
        public void Combat_NotAtTheRangeWithoutBots()
        {
            Assert.IsFalse(MatchRules.Combat(Opposition.Range, 0));
            Assert.IsTrue(MatchRules.Combat(Opposition.Range, 1));
            Assert.IsTrue(MatchRules.Combat(Opposition.PlayersOnly, 0));
        }

        [Test]
        public void Code_IsEasyToTypeAndReadable()
        {
            int n = 0;
            var code = JoinCode.Create(max => (n += 7) % max);
            Assert.IsTrue(JoinCode.IsComplete(code), code);
            Assert.AreEqual("ABC234", JoinCode.Clean(" abc-234xyz"));
            Assert.AreEqual("ABC 234", JoinCode.Pretty("ABC234"));
            Assert.AreEqual("", JoinCode.Clean("0O1IL"));
            Assert.IsFalse(JoinCode.IsComplete("ABC23"));
            Assert.IsFalse(JoinCode.IsComplete(null));
        }

        [Test]
        public void Ticket_RightCodeSameBuildAndRoom()
        {
            var t = JoinTicket.Write("ABC234", "b1");
            Assert.AreEqual(JoinAnswer.Welcome, JoinTicket.Check(t, "ABC234", "b1", 9, 10));
            Assert.AreEqual(JoinAnswer.Full, JoinTicket.Check(t, "ABC234", "b1", 10, 10));
            Assert.AreEqual(JoinAnswer.WrongCode, JoinTicket.Check(t, "ABC235", "b1", 1, 10));
            Assert.AreEqual(JoinAnswer.OtherBuild, JoinTicket.Check(t, "ABC234", "b2", 1, 10));
            Assert.AreEqual(JoinAnswer.Welcome, JoinTicket.Check(t, "ABC234", "", 1, 10), "éditeur : pas de construction");
            Assert.AreEqual(JoinAnswer.Welcome, JoinTicket.Check(null, "", "b1", 1, 10), "partie sans code");
            Assert.AreEqual(JoinAnswer.WrongCode, JoinTicket.Check(null, "ABC234", "b1", 1, 10));
            Assert.AreEqual(JoinAnswer.WrongCode, JoinTicket.Check(new byte[5000], "ABC234", "b1", 1, 10));
            foreach (var a in new[] { JoinAnswer.WrongCode, JoinAnswer.OtherBuild, JoinAnswer.Full }) Assert.IsNotEmpty(JoinTicket.Reason(a));
        }

        [Test]
        public void Lan_OnlyTheRightCodeIsAnswered()
        {
            var reply = LanCall.Reply(LanCall.Question("ABC234"), "ABC234", 7801);
            Assert.IsTrue(LanCall.TryReadReply(reply, "ABC234", out var port));
            Assert.AreEqual(7801, port);
            Assert.IsFalse(LanCall.TryReadReply(reply, "ABC235", out _));
            Assert.IsNull(LanCall.Reply(LanCall.Question("ABC235"), "ABC234", 7801));
            Assert.IsNull(LanCall.Reply(LanCall.Question(""), "", 7801), "partie sans code : on se tait");
            Assert.IsNull(LanCall.Reply(new byte[9000], "ABC234", 7801));
        }
    }
}
