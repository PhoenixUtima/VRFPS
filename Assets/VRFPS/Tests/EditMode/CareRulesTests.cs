using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CareRulesTests
    {
        [Test]
        public void Health_ComesBackOnlyPartWay_ABandageDoesTheRest()
        {
            var v = new Vitality();
            v.Hit(70f, 0f);
            for (int i = 0; i < 100; i++) v.Recover(10f + i, 0.1f);
            Assert.AreEqual(Vitality.RecoverTo, v.Health);
            Assert.IsTrue(CareRules.Useful(CareKind.Bandage, v.Health, 0f));
            Assert.IsTrue(v.Heal());
            Assert.AreEqual(Vitality.Max, v.Health);
            Assert.IsFalse(v.Heal());
            v.Hit(10f, 200f);
            v.Recover(300f, 1f);
            Assert.AreEqual(90f, v.Health, "au-dessus, elle ne bouge pas");
        }

        [Test]
        public void Plates_StopTheTorsoOnly_ThenBreak()
        {
            var v = new Vitality();
            Assert.IsTrue(v.AddPlate());
            Assert.IsTrue(v.AddPlate());
            Assert.IsFalse(v.AddPlate(), "deux au plus");
            v.Hit(30f, 0f, true);
            Assert.AreEqual((100f, 50f), (v.Health, v.Armor));
            v.Hit(20f, 0f);
            Assert.AreEqual((80f, 50f), (v.Health, v.Armor), "la tête et les jambes sont à nu");
            v.Hit(60f, 0f, true);
            Assert.AreEqual((70f, 0f), (v.Health, v.Armor));
            Assert.IsTrue(v.Hit(70f, 0f, true));
            Assert.IsFalse(v.AddPlate());
            Assert.IsFalse(v.Heal(), "à terre, un bandage ne suffit pas");
            v.Raise(RescueRules.Health);
            Assert.AreEqual(RescueRules.Health, v.Health);
        }

        [Test]
        public void CarePlaces_AreApart_AndMirrored()
        {
            var a = CareRules.Carried(CareKind.Bandage, false);
            var b = CareRules.Carried(CareKind.Plate, false);
            Assert.Greater(Vector3.Distance(a, b), CareRules.Reach * 1.5f);
            var belt = BandolierLayout.Pose(new Pose(Vector3.zero, Quaternion.identity), BodyFit.Default).position;
            foreach (var place in new[] { a, b }) Assert.Greater(Vector3.Distance(place, belt), CareRules.Reach * 1.5f, "à l'écart des cartouches");
            Assert.AreEqual(-a.x, CareRules.Carried(CareKind.Bandage, true).x);
        }

        // ---------- Relever ----------

        static MatchGame Teams(MatchMode mode, out List<Fighter> lost, out List<Fighter> raised)
        {
            var g = new MatchGame(mode, Opposition.PlayersOnly, 2) { Base = f => new Vector3(f.Side * 200f, 0f, 0f) };
            for (ulong i = 1; i <= 4; i++) { g.Join(i, false); g.ChooseSide(i, (byte)(i <= 2 ? 0 : 1)); }
            g.Start();
            foreach (var f in g.Fighters) f.At = new Vector3(100f * f.Side + f.Seat, 0f, 0f);
            for (int i = 0; i < 90; i++) g.Tick(0.1f);
            Assert.AreEqual(GamePhase.Play, g.Phase);
            Assert.AreEqual(0, g.Find(1).Side);
            Assert.AreEqual(0, g.Find(2).Side);
            var l = lost = new List<Fighter>();
            var r = raised = new List<Fighter>();
            g.Lost += l.Add;
            g.Raised += r.Add;
            return g;
        }

        [Test]
        public void Ally_RaisesHim_WhereHeFell()
        {
            var g = Teams(MatchMode.BattleRoyale, out var lost, out var raised);
            g.Down(1, 3);
            var f = g.Find(1);
            Assert.AreEqual(RescueRules.Window, f.Rescue);
            Assert.AreEqual(0, lost.Count, "ses affaires restent sur lui");
            for (int i = 0; i < 39; i++) { Assert.IsFalse(g.Help(2, 1, 0.1f)); g.Tick(0.1f); }
            Assert.AreEqual(RescueRules.Window, f.Rescue, "une main sur lui : le temps s'arrête");
            bool up = false;
            for (int i = 0; i < 3 && !up; i++) up = g.Help(2, 1, 0.1f);
            Assert.IsTrue(up);
            Assert.IsTrue(f.Up);
            Assert.AreEqual(0, f.Deaths);
            CollectionAssert.AreEqual(new[] { f }, raised);
            Assert.AreEqual(0, lost.Count);
        }

        [Test]
        public void LettingGo_StartsAgain_AndTimeRunsOut()
        {
            var g = Teams(MatchMode.BattleRoyale, out var lost, out _);
            g.Down(1, 3);
            var f = g.Find(1);
            for (int i = 0; i < 20; i++) { g.Help(2, 1, 0.1f); g.Tick(0.1f); }
            Assert.Greater(f.Help, 1.9f);
            for (int i = 0; i < 10; i++) g.Tick(0.1f);
            Assert.AreEqual(0f, f.Help);
            for (int i = 0; i < 310; i++) g.Tick(0.1f);
            CollectionAssert.AreEqual(new[] { f }, lost);
            Assert.IsFalse(g.Help(2, 1, 10f), "trop tard");
        }

        [Test]
        public void Hauled_FollowsAtARopesLength_NeverPushed()
        {
            var lies = Vector3.zero;
            Assert.AreEqual(lies, RescueRules.Hauled(lies, new Vector3(0.6f, 0f, 0f), 1f), "tout près : il ne bouge pas");
            for (int i = 0; i < 200; i++) lies = RescueRules.Hauled(lies, new Vector3(4f, 0.5f, 0f), 0.05f);
            Assert.AreEqual(4f - RescueRules.Rope, lies.x, 0.01f);
            Assert.AreEqual(0.5f, lies.y, 0.01f, "il monte avec lui");
            Assert.Less(RescueRules.Hauled(Vector3.zero, new Vector3(4f, 0f, 0f), 0.1f).x, 0.25f, "sans à-coup");
        }

        [Test]
        public void EnemiesFarOnesAndTheFallen_CannotHelp()
        {
            var g = Teams(MatchMode.BattleRoyale, out var lost, out _);
            g.Down(1, 3);
            Assert.IsFalse(g.Help(3, 1, 10f), "un adversaire");
            g.Find(2).At = g.Find(1).Fell + Vector3.right * 3.5f;
            Assert.IsFalse(g.Help(2, 1, 10f), "trop loin");
            g.Find(2).At = g.Find(1).Fell + Vector3.up * 3f;
            Assert.IsFalse(g.Help(2, 1, 10f), "à l'étage");
            g.Down(2, 3);
            Assert.AreEqual(0f, g.Find(2).Rescue, "plus personne debout");
            Assert.AreEqual(1, lost.Count);
        }

        [Test]
        public void ComingBackAlone_LosesHisThings_Before()
        {
            var g = Teams(MatchMode.Hold, out var lost, out _);
            int before = -1;
            g.Returned += _ => before = lost.Count;
            g.Down(1, 3);
            Assert.AreEqual(8f, g.Find(1).Rescue);
            for (int i = 0; i < 85; i++) g.Tick(0.1f);
            Assert.IsTrue(g.Find(1).Up);
            Assert.AreEqual(1, before);
            Assert.AreEqual(1, lost.Count);
        }

        [Test]
        public void EveryoneForHimself_FallsForGood()
        {
            var g = new MatchGame(MatchMode.LastStanding, Opposition.PlayersOnly, 2);
            g.Join(1, false); g.Join(2, false);
            g.Start();
            int lost = 0;
            g.Lost += _ => lost++;
            for (int i = 0; i < 90; i++) g.Tick(0.1f);
            g.Down(1, 2);
            Assert.AreEqual((1, 0f), (lost, g.Find(1).Rescue));
        }
    }
}
