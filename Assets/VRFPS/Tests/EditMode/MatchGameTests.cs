using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class MatchGameTests
    {
        [Test]
        public void Zone_ClosesTheStartsNearIt()
        {
            var g = new MatchGame(MatchMode.Hold, Opposition.PlayersAndBots, 2) { Place = _ => new Vector3(100f, 4f, 0f) };
            for (ulong id = 1; id <= 4; id++) g.Join(id, id > 1);
            g.Start();
            var spots = new List<Vector3> { new Vector3(90f, 0f, 0f), new Vector3(60f, 0f, 20f), new Vector3(0f, 0f, 0f), new Vector3(-60f, 0f, 0f), new Vector3(100f, 0f, 90f) };
            var mates = g.Fighters.Where(f => f.Side == 0).ToList();
            var got = mates.Select(f => g.StartAwayFromZone(f, spots)).ToList();
            CollectionAssert.AreEqual(new[] { 2, 3 }, got, "les deux premiers assez loin, un chacun");
            g.Hurry(0f);
            g.Tick(0.1f);
            Assert.AreEqual(GamePhase.Play, g.Phase);
            foreach (var f in g.Fighters) f.At = f.Side == 0 ? spots[3] : spots[2] + Vector3.right * 5f;
            Assert.AreEqual(3, g.StartAwayFromZone(mates[0], spots), "un adversaire attend au départ 2");
            Assert.AreEqual(0, g.StartAwayFromZone(mates[0], new List<Vector3> { new Vector3(60f, 0f, 0f), new Vector3(90f, 0f, 0f) }), "tous trop près : le moins près");
        }

        static MatchGame Play(MatchMode mode, int players, int bots, Opposition who = Opposition.PlayersAndBots, int returns = 2)
        {
            var g = new MatchGame(mode, who, returns)
            {
                Base = f => f.Side < 2 ? new Vector3(f.Side == 0 ? -100f : 100f, 0f, 0f) : new Vector3(0f, 0f, 50f + 10f * f.Seat),
                Place = n => new Vector3(0f, 0f, n % 100 * 30f),
            };
            for (int i = 0; i < players; i++) g.Join((ulong)(1 + i), false);
            for (int i = 0; i < bots; i++) g.Join((ulong)(100 + i), true);
            g.Start();
            foreach (var f in g.Fighters) f.At = new Vector3(500f + 20f * f.Seat, 0f, 500f);
            if (mode == MatchMode.Survival)
            {
                Run(g, 25f);
                Assert.AreEqual(GamePhase.Prepare, g.Phase, "le temps de choisir ses armes");
                Assert.IsTrue(g.ArmsOut);
                Run(g, 5.2f);
            }
            else Run(g, g.Prepare + 0.2f);
            Assert.IsFalse(g.ArmsOut);
            Assert.AreEqual(GamePhase.Play, g.Phase);
            return g;
        }

        static void Run(MatchGame g, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.1f) g.Tick(0.1f);
        }

        // ---------- Camps ----------

        [Test]
        public void SidesComeFromTheMode_WhateverTheOppositionAsked()
        {
            foreach (var who in new[] { Opposition.PlayersVsBots, Opposition.PlayersAndBots })
                for (var m = MatchMode.LastStanding; m <= MatchMode.BattleRoyale; m++)
                {
                    var g = Play(m, 1, 7, who);
                    if (m == MatchMode.Survival) Assert.IsTrue(g.Fighters.All(f => f.Side == (f.Bot ? 1 : 0)), "survie : ensemble contre les bots");
                    else if (MatchModes.TwoTeams(m))
                    {
                        Assert.AreEqual(4, g.Fighters.Count(f => f.Side == 0), m + " : deux équipes égales");
                        Assert.AreEqual(4, g.Fighters.Count(f => f.Side == 1), m.ToString());
                    }
                    else Assert.AreEqual(8, g.Fighters.Select(f => f.Side).Distinct().Count(), m + " : tous contre tous, bots compris");
                }
        }

        [Test]
        public void ChosenTeam_IsKept_AndBotsEvenOut()
        {
            var g = new MatchGame(MatchMode.Teams, Opposition.PlayersAndBots, 0);
            for (ulong i = 1; i <= 3; i++) g.Join(i, false);
            for (ulong i = 100; i < 105; i++) g.Join(i, true);
            g.Start();
            var moved = new List<ulong>();
            g.SideChanged += f => moved.Add(f.Id);
            for (ulong i = 1; i <= 3; i++) Assert.IsTrue(g.ChooseSide(i, 1));
            Assert.IsTrue(g.Fighters.Where(f => !f.Bot).All(f => f.Side == 1), "tous les trois chez les rouges");
            Assert.AreEqual(4, g.Fighters.Count(f => f.Side == 0), "les bots rééquilibrent");
            Assert.IsNotEmpty(moved, "ceux qui changent sont replacés");
            Run(g, MatchGame.PrepareSeconds + 0.2f);
            Assert.IsTrue(g.ChooseSide(1, 0));
            Assert.AreEqual(1, g.Find(1).Side, "pas en pleine manche");
            foreach (var f in g.Fighters.Where(f => f.Side == 0).ToArray()) g.Down(f.Id, null);
            Run(g, MatchGame.OverSeconds + 0.4f);
            Assert.AreEqual(2, g.Round);
            Assert.AreEqual(0, g.Find(1).Side, "à la manche suivante");
            Assert.AreEqual(1, g.Find(2).Side, "choix gardé");
            Assert.AreEqual(4, g.Fighters.Count(f => f.Side == 0));
        }

        [Test]
        public void EveryoneReady_StartsSoon()
        {
            var g = new MatchGame(MatchMode.Teams, Opposition.PlayersAndBots, 0) { Prepare = 30f };
            g.Join(1, false);
            g.Join(100, true);
            g.Start();
            Run(g, 1f);
            Assert.AreEqual(GamePhase.Prepare, g.Phase);
            g.Hurry();
            Run(g, 3.2f);
            Assert.AreEqual(GamePhase.Play, g.Phase);
        }

        [Test]
        public void TwoTeams_AreEven_AndPlayersAreShared()
        {
            var g = Play(MatchMode.Teams, 4, 6);
            Assert.AreEqual(5, g.Fighters.Count(f => f.Side == 0));
            Assert.AreEqual(2, g.Fighters.Count(f => f.Side == 0 && !f.Bot));
        }

        [Test]
        public void Solo_EveryoneAlone()
        {
            var g = Play(MatchMode.LastStanding, 2, 8);
            Assert.AreEqual(10, g.Fighters.Select(f => f.Side).Distinct().Count());
        }

        [Test]
        public void Alone_WaitsForSomeone()
        {
            var g = new MatchGame(MatchMode.LastStanding, Opposition.PlayersOnly, 0);
            g.Join(1, false);
            g.Start();
            Run(g, 60f);
            Assert.AreEqual(GamePhase.Prepare, g.Phase);
            Assert.IsTrue(g.Lonely);
            g.Join(2, false);
            Run(g, 0.2f);
            Assert.AreEqual(GamePhase.Play, g.Phase);
        }

        [Test]
        public void LeavingPlayer_GivesTheSeat_ToTheBotThatComes()
        {
            var g = Play(MatchMode.LastStanding, 2, 1);
            g.Down(1, 2);
            var left = g.Find(1);
            g.Leave(1);
            Run(g, 0.5f);
            Assert.AreEqual(GamePhase.Play, g.Phase);
            var bot = g.Join(200, true);
            Assert.AreSame(left, bot);
            Assert.AreEqual(1, bot.Lives);
            Assert.IsTrue(bot.Bot);
        }

        [Test]
        public void LeavingPlayer_NotReplaced_LosesTheSeat()
        {
            var g = Play(MatchMode.BattleRoyale, 2, 0, Opposition.PlayersOnly);
            byte winner = g.Find(2).Side;
            g.Leave(1);
            Run(g, MatchGame.SeatSeconds + 0.3f);
            Assert.AreEqual(GamePhase.Over, g.Phase);
            Assert.AreEqual(winner, g.Winner);
        }

        // ---------- Éliminations ----------

        [Test]
        public void LastStanding_ReturnsAsOftenAsChosen_ThenOut()
        {
            var g = Play(MatchMode.LastStanding, 2, 0, returns: 1);
            var back = new List<ulong>();
            g.Returned += f => back.Add(f.Id);
            g.Down(1, 2);
            Run(g, 5.2f);
            CollectionAssert.AreEqual(new[] { 1ul }, back);
            g.Down(1, 2);
            Run(g, 0.2f);
            Assert.AreEqual(GamePhase.Over, g.Phase);
            Assert.AreEqual(g.Find(2).Side, g.Winner);
            Assert.AreEqual(2, g.Find(2).Kills);
            int round = g.Round;
            Run(g, MatchGame.OverSeconds + 0.2f);
            Assert.AreEqual(round + 1, g.Round);
            Assert.IsTrue(g.Find(1).Up);
            Assert.AreEqual(1, g.Find(1).Lives);
        }

        [Test]
        public void Teams_LongerEachDeath_FasterWithAllies_StoppedWithout()
        {
            var g = Play(MatchMode.Teams, 0, 6);
            var side = g.Fighters.Where(f => f.Side == 0).ToArray();
            g.Down(side[0].Id, null);
            Assert.AreEqual(10f, side[0].Wait, 1e-3f);
            Assert.AreEqual(1.25f, g.ReturnRate(side[0]), 1e-3f);
            g.Down(side[1].Id, null);
            Assert.AreEqual(1f, g.ReturnRate(side[0]), 1e-3f);
            Run(g, 10.2f);
            Assert.IsTrue(side[0].Up);
            g.Down(side[0].Id, null);
            Assert.AreEqual(15f, side[0].Wait, 1e-3f);
            Assert.AreEqual(GamePhase.Play, g.Phase);
        }

        [Test]
        public void Teams_WholeTeamDown_Loses()
        {
            var g = Play(MatchMode.Teams, 0, 4);
            foreach (var f in g.Fighters.Where(f => f.Side == 1).ToArray()) g.Down(f.Id, null);
            Run(g, 0.2f);
            Assert.AreEqual(GamePhase.Over, g.Phase);
            Assert.AreEqual(0, g.Winner);
        }

        [Test]
        public void BattleRoyale_NoReturn_LastOneWins()
        {
            var g = Play(MatchMode.BattleRoyale, 1, 3);
            for (ulong b = 100; b < 103; b++) g.Down(b, 1);
            Run(g, 0.2f);
            Assert.AreEqual(g.Find(1).Side, g.Winner);
        }

        [Test]
        public void AllDownTogether_NobodyWins()
        {
            var g = Play(MatchMode.BattleRoyale, 2, 0);
            g.Down(1, null);
            g.Down(2, null);
            Run(g, 0.2f);
            Assert.AreEqual(GamePhase.Over, g.Phase);
            Assert.AreEqual(MatchModes.Nobody, g.Winner);
        }

        [Test]
        public void TimeUp_LeaderWins_TieNobody()
        {
            var g = Play(MatchMode.LastStanding, 2, 0);
            Assert.AreEqual(MatchModes.Nobody, g.Leader());
            g.Down(1, 2);
            Run(g, MatchModes.TimeLimit(MatchMode.LastStanding));
            Assert.AreEqual(g.Find(2).Side, g.Winner);
        }

        // ---------- Drapeaux ----------

        [Test]
        public void FlagTeams_ThreeBroughtHome_Win()
        {
            var g = Play(MatchMode.FlagTeams, 2, 0);
            var f = g.Fighters.First(x => x.Side == 0);
            for (int i = 1; i <= 3; i++)
            {
                f.At = new Vector3(100f, 0f, 0f);
                Run(g, 0.2f);
                Assert.AreSame(f, g.Flags[1].Carrier);
                f.At = new Vector3(-100f, 0f, 0f);
                Run(g, 0.2f);
                Assert.AreEqual(i, (int)g.Points(0));
            }
            Assert.AreEqual(GamePhase.Over, g.Phase);
            Assert.AreEqual(0, g.Winner);
        }

        [Test]
        public void Flag_DropsWhereTheCarrierFalls_OwnTeamSendsItBack()
        {
            var g = Play(MatchMode.FlagTeams, 2, 0);
            var thief = g.Fighters.First(x => x.Side == 0);
            var owner = g.Fighters.First(x => x.Side == 1);
            thief.At = new Vector3(100f, 0f, 0f);
            Run(g, 0.2f);
            thief.At = new Vector3(20f, 0f, 0f);
            Run(g, 0.2f);
            g.Down(thief.Id, owner.Id);
            Run(g, 0.2f);
            Assert.AreEqual(20f, g.Flags[1].At.x, 0.01f);
            Assert.IsFalse(g.Flags[1].AtHome);
            owner.At = new Vector3(20f, 0f, 1f);
            Run(g, 0.2f);
            Assert.IsTrue(g.Flags[1].AtHome);
        }

        [Test]
        public void Flag_Forgotten_GoesBackAlone()
        {
            var g = Play(MatchMode.FlagSolo, 2, 0);
            var f = g.Find(1);
            f.At = g.Flags[0].At;
            Run(g, 0.2f);
            f.At = new Vector3(300f, 0f, 0f);
            Run(g, 0.2f);
            g.Down(1, null);
            Run(g, MatchGame.FlagSeconds + 0.3f);
            Assert.IsTrue(g.Flags[0].AtHome || g.Flags[0].Carrier != null);
        }

        [Test]
        public void FlagSolo_EachHisOwnBase()
        {
            var g = Play(MatchMode.FlagSolo, 3, 0);
            var f = g.Find(2);
            f.At = g.Flags[0].At;
            Run(g, 0.2f);
            f.At = g.Base(g.Find(1));
            Run(g, 0.2f);
            Assert.AreEqual(0f, g.Points(f.Side), "la base d'un autre ne compte pas");
            f.At = g.Base(f);
            Run(g, 0.2f);
            Assert.AreEqual(1f, g.Points(f.Side));
        }

        // ---------- Zone ----------

        [Test]
        public void Hold_OnlyOneSideInside_Scores()
        {
            var g = Play(MatchMode.Hold, 2, 0);
            var (a, b) = (g.Fighters.First(f => f.Side == 0), g.Fighters.First(f => f.Side == 1));
            a.At = g.Zone;
            Run(g, 10f);
            Assert.AreEqual(10f, g.Points(0), 0.3f);
            b.At = g.Zone + Vector3.right;
            Run(g, 10f);
            Assert.AreEqual(10f, g.Points(0), 0.3f, "disputée : personne ne marque");
            Assert.AreEqual(MatchModes.Nobody, g.ZoneSide);
        }

        [Test]
        public void Hold_ZoneMoves()
        {
            var g = Play(MatchMode.Hold, 2, 0);
            var first = g.Zone;
            Run(g, MatchGame.ZoneSeconds + 0.5f);
            Assert.AreNotEqual(first, g.Zone);
        }

        // ---------- Survie ----------

        [Test]
        public void Survival_BotsComeByWaves_TenWavesWin()
        {
            var g = Play(MatchMode.Survival, 2, 8);
            var up = new HashSet<ulong>();
            g.Returned += f => { if (f.Bot) up.Add(f.Id); };
            for (int wave = 1; wave <= 10; wave++)
            {
                Assert.AreEqual(wave, g.Wave);
                int killed = 0;
                for (int step = 0; step < 3000 && g.Break <= 0f && g.Phase == GamePhase.Play; step++)
                {
                    g.Tick(0.1f);
                    Assert.LessOrEqual(g.Fighters.Count(f => f.Bot && f.Up), 8);
                    if (step % 5 != 0) continue;
                    foreach (var b in g.Fighters.Where(f => f.Bot && f.Up).Take(1).ToArray()) { g.Down(b.Id, 1); killed++; }
                }
                Assert.AreEqual(MatchGame.WaveSize(wave), killed, "vague " + wave);
                g.Tick(0.1f);
                Assert.AreEqual(wave < 10, g.ArmsOut, "les armes reviennent entre deux vagues");
                Run(g, wave < 10 ? MatchGame.BreakSeconds + 0.2f : 0.1f);
            }
            Assert.AreEqual(GamePhase.Over, g.Phase);
            Assert.AreEqual(0, g.Winner);
            Assert.AreEqual(8, up.Count);
        }

        /// <summary>Dix secondes avant que les caisses du centre s'en aillent, on prévient : au début, puis à chaque pause, une seule fois.</summary>
        [Test]
        public void Survival_WarnsTenSecondsBeforeTheArmsLeave()
        {
            var g = new MatchGame(MatchMode.Survival, Opposition.PlayersVsBots, 0);
            var said = new List<string>();
            g.Said += said.Add;
            g.Join(1, false);
            g.Join(100, true);
            g.Start();
            int Warned() => said.Count(s => s.Contains("s'en vont"));
            Run(g, MatchGame.ArmingSeconds - MatchGame.ArmsWarning - 0.5f);
            Assert.AreEqual(0, Warned());
            Run(g, 1f);
            Assert.AreEqual(1, Warned());
            Assert.IsTrue(g.ArmsOut, "elles sont encore là");
            Run(g, 10f);
            Assert.IsFalse(g.ArmsOut);
            for (int step = 0; step < 3000 && g.Break <= 0f; step++)
            {
                g.Tick(0.1f);
                foreach (var b in g.Fighters.Where(f => f.Bot && f.Up).ToArray()) g.Down(b.Id, 1);
            }
            Run(g, MatchGame.BreakSeconds - MatchGame.ArmsWarning - 1f);
            Assert.AreEqual(1, Warned());
            Run(g, 1.5f);
            Assert.AreEqual(2, Warned());
            Assert.IsTrue(said.All(s => System.Text.Encoding.UTF8.GetByteCount(s) <= 61), "tient dans le message réseau");
        }

        [Test]
        public void Survival_FallenPlayer_IsBackAfterTheWave_AllDownLose()
        {
            var g = Play(MatchMode.Survival, 2, 8);
            Run(g, 10f);
            g.Down(1, 100);
            Run(g, 20f);
            Assert.IsFalse(g.Find(1).Up);
            for (int i = 0; i < 400 && g.Break <= 0f; i++)
            {
                g.Tick(0.1f);
                foreach (var b in g.Fighters.Where(f => f.Bot && f.Up).ToArray()) g.Down(b.Id, 2);
            }
            Assert.IsTrue(g.Find(1).Up);
            g.Down(1, 100);
            g.Down(2, 100);
            Run(g, 0.2f);
            Assert.AreEqual(1, g.Winner);
        }
    }
}
