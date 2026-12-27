using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class StartMenuModelTests
    {
        static StartOrder Press(StartMenuModel m, StartAction a, int index = 0)
        {
            int i = m.Items.ToList().FindIndex(x => x.Action == a && x.Index == index);
            Assert.GreaterOrEqual(i, 0, a + " absent de la page " + m.Page);
            Assert.AreEqual(i, m.IndexAt(m.Items[i].Center), a + " recouvert");
            return m.Press(i);
        }

        [Test]
        public void EveryPage_FitsThePanel_WithoutOverlap()
        {
            var m = new StartMenuModel();
            var pages = new Action[]
            {
                () => { }, () => Press(m, StartAction.OpenCreate), () => { Press(m, StartAction.Back); Press(m, StartAction.OpenJoin); },
                () => m.ShowBusy("…"), () => m.ShowMessage("…"), () => m.OpenTapes(), () => m.SetTapes(TelevisionTests.Shelf()), () => Press(m, StartAction.PlayTape),
                () => { m.ShowHome(); Press(m, StartAction.OpenSettings); }, () => Press(m, StartAction.OpenControls), () => Press(m, StartAction.Bind, 3), () => Press(m, StartAction.Back), () => { m.ShowHome(); Press(m, StartAction.OpenUpdate); }, () => { m.ShowHome(); m.OfferUpdate("9.9.9"); Press(m, StartAction.OpenUpdate); }, () => { m.ShowHome(); Press(m, StartAction.OpenQuit); }, () => { m.ShowHome(); Press(m, StartAction.OpenSettings); }, () => m.InHeadset = true, () => m.Remember(MenuChoices.Default), () => m.Touch = true,
                () => m.Remember(MenuChoices.Default), () => m.AskHow(), () => { m.Headset = "Meta Quest Link"; m.AskHow(5); },
            };
            foreach (var go in pages)
            {
                go();
                var items = m.Items.Where(i => i.Button).ToArray();
                for (int i = 0; i < items.Length; i++)
                {
                    var a = items[i];
                    Assert.LessOrEqual(Mathf.Abs(a.Center.x) + a.Size.x / 2f, StartMenuModel.PanelSize.x / 2f, m.Page + " " + a.Label);
                    Assert.LessOrEqual(Mathf.Abs(a.Center.y) + a.Size.y / 2f, StartMenuModel.PanelSize.y / 2f, m.Page + " " + a.Label);
                    for (int j = 0; j < i; j++)
                    {
                        var b = items[j];
                        bool over = Mathf.Abs(a.Center.x - b.Center.x) < (a.Size.x + b.Size.x) / 2f - 1e-4f
                            && Mathf.Abs(a.Center.y - b.Center.y) < (a.Size.y + b.Size.y) / 2f - 1e-4f;
                        Assert.IsFalse(over, m.Page + " : " + a.Label + " sur " + b.Label);
                    }
                }
            }
        }

        /// <summary>Échap revient d'une page à la fois, comme le bouton « Retour » ; à l'accueil, il ne fait rien.</summary>
        [Test]
        public void Escape_GoesBackOnePage()
        {
            var m = new StartMenuModel();
            Assert.IsFalse(m.Escape());
            Press(m, StartAction.OpenCreate);
            Assert.IsTrue(m.Escape());
            Assert.AreEqual(StartPage.Home, m.Page);
            Press(m, StartAction.OpenSettings);
            Press(m, StartAction.OpenControls);
            Assert.IsTrue(m.Escape());
            Assert.AreEqual(StartPage.Settings, m.Page);
            Assert.IsTrue(m.Escape());
            Assert.AreEqual(StartPage.Home, m.Page);
        }

        [Test]
        public void Gate_HeadsetOnlyWhenThereIsOne()
        {
            var m = new StartMenuModel();
            m.AskHow();
            Assert.AreEqual(StartPage.Gate, m.Page);
            Assert.IsFalse(m.Items.First(i => i.Action == StartAction.Headset).Enabled, "aucun logiciel de casque");
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.Headset));
            Assert.AreEqual(StartOrder.Keyboard, Press(m, StartAction.Keyboard));
            m.Headset = "SteamVR";
            m.AskHow();
            Assert.AreEqual(StartOrder.Headset, Press(m, StartAction.Headset));
        }

        [Test]
        public void Gate_EnterFollowsTheCountdown()
        {
            var m = new StartMenuModel { Headset = "SteamVR" };
            m.AskHow();
            Assert.AreEqual(StartOrder.Keyboard, m.Enter());
            m.AskHow(5);
            m.Count(3);
            StringAssert.Contains("3", string.Join(" ", m.Items.Select(i => i.Label)));
            Assert.AreEqual(StartOrder.Headset, m.Enter());
        }

        [Test]
        public void Shop_IsAPlaceOfTheMenu_AndTheOutfitTurnsRound()
        {
            var m = new StartMenuModel();
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.Shop, 2), "aucune partie à lancer");
            Assert.AreEqual(StartPage.Counter, m.Page);
            Press(m, StartAction.Shop, 0);
            Assert.AreEqual(StartPage.Mirror, m.Page, "de l'un à l'autre");
            m.Wear(0, 0);
            Assert.AreEqual(StartOrder.Settings, Press(m, StartAction.Dress, 1), "gardé");
            Assert.AreEqual((0, 1, 0), (Wardrobe.Shade(m.Outfit, Camps.Garde, OutfitPiece.Helmet), Wardrobe.Shade(m.Outfit, Camps.Garde, OutfitPiece.Top), Wardrobe.Shade(m.Outfit, Camps.Garde, OutfitPiece.Legs)), "la veste seule");
            Press(m, StartAction.Dress, 1);
            Assert.AreEqual(0, m.Outfit);
            Press(m, StartAction.Dress, StartMenuModel.DressCamp);
            Assert.AreEqual(Camps.Veilleurs, m.Camp);
            Press(m, StartAction.Dress, StartMenuModel.DressFigure);
            Assert.AreEqual(1, m.Figure);
            Assert.IsTrue(m.Escape());
            Assert.AreEqual(StartPage.Home, m.Page);
        }

        [Test]
        public void Busy_StaysInTheMiddleOfAPlate_AndLeftAtHome()
        {
            var m = new StartMenuModel();
            m.ShowBusy("…");
            Assert.Less(m.Items[0].Center.x, 0f);
            m.ShowHome();
            Press(m, StartAction.OpenCreate);
            m.ShowBusy("…");
            Assert.IsTrue(m.Items.All(i => i.Center.x == 0f));
            m.ShowHome();
            Press(m, StartAction.OpenSettings);
            m.ShowBusy("…");
            Assert.Less(m.Items[0].Center.x, 0f, "le tableau n'a pas de place pour écrire : à l'accueil");
        }

        /// <summary>Poste de liaison : cherche, annonce, reçoit par blocs ; annuler et échouer laissent au poste, le casque garde sa page.</summary>
        [Test]
        public void Terminal_TellsEachStep_AndStaysThere()
        {
            var m = new StartMenuModel { Installed = "0.7.0" };
            bool Says(string s) => m.Items.Any(i => i.Label.Contains(s));
            Press(m, StartAction.OpenUpdate);
            m.ShowProgress("Téléchargement", "Réception de la 0.7.1", 0.57f, 40L << 20);
            Assert.IsTrue(Says("RÉCEPTION DE LA 0.7.1   57 %"));
            Assert.AreEqual(4, m.Items.Count(i => i.Label == "reçu"));
            Assert.IsTrue(Says("22,8 Mo"));
            int version = m.Version;
            m.ShowProgress("Téléchargement", "Réception de la 0.7.1", 0.575f, 40L << 20);
            Assert.AreEqual(version, m.Version, "même pourcentage : rien à refaire");
            Assert.AreEqual(0.575f, m.Part);
            Assert.IsTrue(m.Escape(out var order));
            Assert.AreEqual(StartOrder.Cancel, order);
            Assert.AreEqual(StartPage.Update, m.Page);
            m.ShowMessage(string.Join(" ", Enumerable.Repeat("connexion", 34)), "Pas de liaison");
            Assert.IsTrue(m.Items.Where(i => !i.Button).All(i => i.Label.Length <= TerminalPage.Columns));
            Assert.Greater(m.Items.Last(i => !i.Button).Center.y - 0.03f, m.Items.First(i => i.Button).Center.y + m.Items.First(i => i.Button).Size.y / 2f, "le texte finit au-dessus des choix");
            foreach (var b in m.Items.Where(i => i.Button)) Assert.LessOrEqual(Mathf.Abs(b.Center.y) + b.Size.y / 2f, StartMenuModel.PanelSize.y / 2f);
            Assert.AreEqual(StartOrder.Update, Press(m, StartAction.Update), "réessayer");
            m.ShowMessage("Rien de plus récent.", "Tout est à jour", false);
            Assert.IsFalse(m.Items.Any(i => i.Action == StartAction.Update));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Home, m.Page);
            m.InHeadset = true;
            Press(m, StartAction.OpenUpdate);
            Assert.IsFalse(Says("POSTE"));
            Assert.AreEqual(0, TerminalPage.Filled(0, 0f));
            Assert.AreEqual(TerminalPage.Cells, TerminalPage.Filled(TerminalPage.Blocks - 1, 1f));
        }

        [Test]
        public void Update_AndQuit_HaveTheirOwnPage()
        {
            var m = new StartMenuModel { Installed = "1.2.3" };
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.OpenUpdate), "ne cherche rien tout seul");
            Assert.AreEqual(StartPage.Update, m.Page);
            Assert.IsTrue(m.Items.Any(i => i.Label.Contains("1.2.3")));
            Assert.AreEqual(StartOrder.Update, Press(m, StartAction.Update));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.OpenQuit), "demande d'abord");
            Assert.AreEqual(StartPage.Quit, m.Page);
            Assert.AreEqual(StartOrder.Quit, Press(m, StartAction.Quit));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Home, m.Page);
        }

        [Test]
        public void Headset_OffersTheCameraLook_OffUntilAsked()
        {
            var m = new StartMenuModel { InHeadset = true };
            Press(m, StartAction.OpenSettings);
            Assert.AreEqual(0, m.Immersion);
            Assert.IsFalse(m.Items.Any(i => i.Action == StartAction.Film), "celui de l'écran");
            Assert.AreEqual(StartOrder.Settings, Press(m, StartAction.Immersion, 2));
            Assert.AreEqual(2, m.Immersion);
            Assert.IsTrue(m.Items.First(i => i.Action == StartAction.Immersion && i.Index == 2).Selected);
        }

        [Test]
        public void Settings_ChangeOneAtATime_WithinLimits()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenSettings);
            Assert.AreEqual(StartOrder.None, m.Nudge(StartAction.Volume, 1), "déjà au maximum");
            Assert.AreEqual(StartOrder.Settings, m.Nudge(StartAction.Volume, -1));
            m.Nudge(StartAction.Mouse, 1);
            Press(m, StartAction.Quality, 2);
            Assert.AreEqual(new MenuChoices(9, 9, 2), m.Choices);
            Press(m, StartAction.Screen, 1);
            Assert.IsTrue(m.Choices.Window);
            m.Nudge(StartAction.Volume, -1);
            Assert.AreEqual(new MenuChoices(8, 9, 2, true), m.Choices, "la fenêtre est gardée");
            Press(m, StartAction.Steady, 1);
            Assert.AreEqual(new MenuChoices(8, 9, 2, true, true), m.Choices);
            Press(m, StartAction.Film, 0);
            Assert.AreEqual(new MenuChoices(8, 9, 2, true, true, false), m.Choices, "image nette");
            m.Nudge(StartAction.Volume, 1);
            Assert.IsFalse(m.Choices.Film, "gardée");
            m.Nudge(StartAction.Volume, -1);
            Assert.AreEqual(new MenuChoices(0, MenuChoices.MinMouse, 0), new MenuChoices(-4, -4, -4));
            Assert.AreEqual(new MenuChoices(MenuChoices.MaxVolume, MenuChoices.MaxMouse, 2), new MenuChoices(99, 99, 99));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Home, m.Page);
        }

        /// <summary>Un curseur suit le doigt, s'arrête à ses bouts et ne redit pas ce qui n'a pas changé ; un levier bascule de l'autre côté.</summary>
        [Test]
        public void Board_SlidersFollowTheFinger_LeversSwing()
        {
            var m = new StartMenuModel();
            Assert.AreEqual(StartOrder.None, m.Slide(StartAction.Volume, 0f), "pas sur une autre page");
            Press(m, StartAction.OpenSettings);
            float X(float part) => BoardPanel.Point(BoardPanel.TrackLeft + BoardPanel.TrackWide * part, 0f).x;
            Assert.AreEqual(StartOrder.Settings, m.Slide(StartAction.Volume, X(0.7f)));
            Assert.AreEqual(7, m.Choices.Volume);
            Assert.AreEqual(StartOrder.None, m.Slide(StartAction.Volume, X(0.72f)), "même cran");
            m.Slide(StartAction.Volume, X(-3f));
            Assert.AreEqual(0, m.Choices.Volume);
            m.Slide(StartAction.Mouse, X(0f));
            Assert.AreEqual(MenuChoices.MinMouse, m.Choices.Mouse);
            m.Slide(StartAction.Mouse, X(9f));
            Assert.AreEqual(MenuChoices.MaxMouse, m.Choices.Mouse);
            foreach (bool window in new[] { true, false })
            {
                m.Press(m.Items.ToList().FindIndex(i => i.Action == StartAction.Screen && i.Label == ""));
                Assert.AreEqual(window, m.Choices.Window);
                Assert.AreEqual(window ? 1 : 0, m.Chosen(BoardRow.Screen));
            }
        }

        /// <summary>Chaque mot gravé a sa place sur la planche.</summary>
        [Test]
        public void Board_HasEveryWord()
        {
            foreach (var (headset, touch) in new[] { (false, false), (true, false), (false, true) })
                foreach (var row in BoardPanel.Rows(headset, touch))
                    foreach (var word in BoardPanel.ChoicesOf(row).Select(w => w.ToUpperInvariant()).Append(BoardPanel.NameOf(row)))
                        CollectionAssert.Contains(BoardPanel.Words, word);
            foreach (var (headset, touch, icon) in new[] { (false, false, true), (true, false, true), (false, true, false) })
                foreach (var foot in BoardPanel.Feet(headset, touch, icon)) CollectionAssert.Contains(BoardPanel.Words, foot.word);
        }

        /// <summary>L'icône du bureau : une question à deux réponses, et un bouton dans les réglages tant qu'elle n'existe pas.</summary>
        [Test]
        public void Icon_IsAsked_AndStaysInTheSettings([Values] bool headset)
        {
            var m = new StartMenuModel { InHeadset = headset, CanMakeIcon = true };
            m.ShowHome();
            m.AskIcon();
            Assert.AreEqual(2, m.Items.Count(i => i.Button));
            Assert.AreEqual(StartOrder.None, m.Press(m.Items.ToList().FindIndex(i => i.Label == "Non")));
            Assert.AreEqual(StartPage.Home, m.Page);
            m.AskIcon();
            Assert.IsTrue(m.Escape(), "Échap : non");
            Press(m, StartAction.OpenSettings);
            Assert.AreEqual(StartOrder.MakeIcon, m.Press(m.Items.ToList().FindIndex(i => i.Action == StartAction.MakeIcon)));
            m.CanMakeIcon = false;
            m.ShowHome();
            Press(m, StartAction.OpenSettings);
            Assert.IsFalse(m.Items.Any(i => i.Action == StartAction.MakeIcon));
        }

        /// <summary>Deux commandes sur la même touche : signe, raison en bas ; on est prévenu une fois en partant, jamais bloqué.</summary>
        [Test]
        public void Controls_WarnAboutClashes_WithoutBlocking()
        {
            var keys = Enumerable.Range(1, KeyChoices.Count).ToArray();
            var m = new StartMenuModel { KeyCode = i => keys[i], PushToTalk = true };
            void Open() { m.ShowHome(); Press(m, StartAction.OpenSettings); Press(m, StartAction.OpenControls); }
            int Count(string s) => m.Items.Count(i => !i.Button && i.Label == s);
            Open();
            Assert.AreEqual((1, 1), (Count("!"), Count("=")), "la légende seulement");
            keys[(int)GameKey.Plate] = keys[(int)GameKey.Bandage];
            Open();
            Assert.AreEqual((1, 3), (Count("!"), Count("=")));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Settings, m.Page, "sans gêne : rien à dire");
            keys[(int)GameKey.Right] = keys[(int)GameKey.Left];
            Open();
            Assert.AreEqual(3, Count("!"));
            Assert.IsTrue(m.Items.Any(i => i.Label.StartsWith("Aller à gauche + aller à droite : ")));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Controls, m.Page);
            Assert.IsTrue(m.Items.Any(i => i.Label.Contains("se gênent encore")));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Settings, m.Page);
        }

        [Test]
        public void Controls_WaitForAKey_ThenShowIt()
        {
            var m = new StartMenuModel { KeyName = i => "T" + i };
            Press(m, StartAction.OpenSettings);
            Press(m, StartAction.OpenControls);
            Assert.AreEqual(KeyChoices.Count, m.Items.Count(i => i.Action == StartAction.Bind));
            Press(m, StartAction.Bind, (int)GameKey.Reload);
            Assert.AreEqual((int)GameKey.Reload, m.Listening);
            m.KeyName = i => "N" + i;
            m.StopListening();
            Assert.AreEqual("N8", m.Items.First(i => i.Action == StartAction.Bind && i.Index == (int)GameKey.Reload).Label);
            Assert.AreEqual(StartOrder.ResetKeys, Press(m, StartAction.ResetKeys));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Settings, m.Page);
            m.Touch = true;
            m.Remember(MenuChoices.Default);
            Assert.AreEqual(StartOrder.TouchKeys, Press(m, StartAction.OpenControls), "au doigt : on déplace les boutons");
            Assert.AreEqual(StartPage.Settings, m.Page);
        }

        [Test]
        public void Range_StartsAtOnce()
        {
            var m = new StartMenuModel();
            Assert.AreEqual(StartOrder.Host, Press(m, StartAction.Range));
            Assert.AreEqual(MatchSetup.Range, m.Setup);
        }

        [Test]
        public void Create_BotLevel_IsChosen_AndHidesWithoutBots()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenCreate);
            Assert.AreEqual(BotLevel.Normal, m.Setup.Level);
            Press(m, StartAction.BotLevel, (int)BotLevel.Hard);
            Assert.AreEqual(BotLevel.Hard, m.Setup.Level);
            Press(m, StartAction.Mode, (int)MatchMode.LastStanding);
            Assert.AreEqual(BotLevel.Hard, m.Setup.Level, "gardé en changeant de mode");
            Press(m, StartAction.BotLevel, (int)BotLevel.Easy);
            Assert.AreEqual(BotLevel.Easy, m.Setup.Level);
            Press(m, StartAction.Opposition, (int)Opposition.PlayersOnly);
            Assert.IsFalse(m.Items.Any(i => i.Action == StartAction.BotLevel));
        }

        [Test]
        public void Create_WordsStayOnTheMap_AndApart()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenCreate);
            foreach (MatchMode mode in System.Enum.GetValues(typeof(MatchMode)))
            {
                Press(m, StartAction.Mode, (int)mode);
                var b = m.Items.Where(i => i.Button).ToList();
                foreach (var i in b) Assert.Less(Mathf.Abs(i.Center.x) + i.Size.x / 2f, 0.911f, mode + " : " + i.Label);
                for (int i = 0; i < b.Count; i++)
                    for (int j = i + 1; j < b.Count; j++)
                        Assert.IsFalse(Mathf.Abs(b[i].Center.x - b[j].Center.x) < (b[i].Size.x + b[j].Size.x) / 2f - 0.012f
                            && Mathf.Abs(b[i].Center.y - b[j].Center.y) < (b[i].Size.y + b[j].Size.y) / 2f - 0.004f, $"{mode} : {b[i].Label} sur {b[j].Label}");
            }
        }

        [Test]
        public void Home_Camp_Switches_AndIsKept()
        {
            var m = new StartMenuModel { Camp = 0 };
            m.ShowHome();
            Assert.AreEqual(StartOrder.Settings, Press(m, StartAction.Camp));
            Assert.AreEqual(1, m.Camp);
            Assert.IsTrue(m.Items.Any(i => i.Label == "Camp : Veilleurs"));
            Press(m, StartAction.Camp);
            Assert.AreEqual(0, m.Camp);
        }

        [Test]
        public void Create_KeepsWhatIsChosen()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenCreate);
            Assert.AreEqual(MatchMap.AnyCity, m.Setup.Map, "une ville, sauf choix contraire");
            Press(m, StartAction.Map, (int)MatchMap.Hamlet);
            Press(m, StartAction.Opposition, (int)Opposition.PlayersVsBots);
            Press(m, StartAction.Places, -1);
            Press(m, StartAction.Access, (int)MatchAccess.Internet);
            Assert.AreEqual(StartOrder.Host, Press(m, StartAction.Launch));
            Assert.AreEqual(new MatchSetup(Opposition.PlayersVsBots, 9, MatchAccess.Internet, MatchMap.Hamlet), m.Setup);
        }

        [Test]
        public void Mode_NeedsACityAndEnemies()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenCreate);
            Press(m, StartAction.Map, (int)MatchMap.Range);
            Press(m, StartAction.Opposition, (int)Opposition.Range);
            Press(m, StartAction.Mode, (int)MatchMode.Teams);
            Assert.AreEqual(MatchMap.AnyCity, m.Setup.Map);
            Assert.AreEqual(Opposition.PlayersAndBots, m.Setup.Opposition);
            Press(m, StartAction.Mode, (int)MatchMode.Survival);
            Assert.AreEqual(Opposition.PlayersVsBots, m.Setup.Opposition);
            Assert.IsFalse(m.Items.Any(i => i.Action == StartAction.Opposition), "la survie sans bots n'existe pas");
            Press(m, StartAction.Mode, (int)MatchMode.LastStanding);
            Assert.AreEqual(Opposition.PlayersAndBots, m.Setup.Opposition, "en mêlée, chacun pour soi");
            Press(m, StartAction.Opposition, (int)Opposition.PlayersOnly);
            Assert.AreEqual(MatchMode.LastStanding, m.Setup.Mode);
            Press(m, StartAction.Mode, (int)MatchMode.Hold);
            Assert.AreEqual(Opposition.PlayersOnly, m.Setup.Opposition, "sans bots, gardé");
            Press(m, StartAction.Map, (int)MatchMap.Range);
            Assert.AreEqual(MatchMode.Free, m.Setup.Mode, "au stand, pas de manche");
        }

        [Test]
        public void Returns_OnlyForLastStanding()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenCreate);
            Assert.IsFalse(m.Items.Any(i => i.Action == StartAction.Returns));
            Press(m, StartAction.Mode, (int)MatchMode.LastStanding);
            Press(m, StartAction.Returns, 1);
            Assert.AreEqual(3, m.Setup.Returns);
        }

        [Test]
        public void Join_NeedsTheWholeCode()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenJoin);
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.Join));
            Press(m, StartAction.Key, RadioKeys.Of('2'));
            Assert.AreEqual("2", m.Code);
            m.Type("a");
            m.Erase();
            Assert.AreEqual("2", m.Code);
            m.Type("ABC 234");
            Assert.AreEqual("ABC234", m.Code, "un code collé remplace ce qui est tapé");
            Assert.AreEqual(StartOrder.Join, Press(m, StartAction.Join));
            Assert.AreEqual(StartOrder.Join, m.Enter());
            m.Type("5");
            Assert.AreEqual("ABC234", m.Code);
        }

        /// <summary>Clavier complet pour faire vrai ; cinq touches n'écrivent rien, et tout signe d'un code a la sienne.</summary>
        [Test]
        public void Radio_HasEveryKey_FiveStayMute()
        {
            var m = new StartMenuModel();
            Press(m, StartAction.OpenJoin);
            Assert.AreEqual(RadioKeys.Count, m.Items.Count(i => i.Button));
            foreach (char c in "01ILO") Press(m, StartAction.Key, RadioKeys.Of(c));
            Assert.AreEqual("", m.Code);
            Assert.AreEqual(RadioState.Waiting, m.Radio);
            foreach (char c in JoinCode.Alphabet) Assert.GreaterOrEqual(RadioKeys.Of(c), 0, c.ToString());
            Assert.AreEqual(5, RadioKeys.Signs.Count(c => JoinCode.Alphabet.IndexOf(c) < 0));
        }

        [Test]
        public void Radio_Calls_CanBeStopped_AndSaysWhyItFailed()
        {
            var m = new StartMenuModel();
            m.Call("abc234"); // « -menu -code » : depuis n'importe quelle page
            Assert.AreEqual(StartPage.Join, m.Page);
            Assert.AreEqual(RadioState.Calling, m.Radio);
            m.Type("K7M4XR");
            m.Erase();
            Assert.AreEqual("ABC234", m.Code, "pendant l'appel, le code ne bouge plus");
            Assert.AreEqual(StartOrder.None, m.Enter());
            Assert.AreEqual(StartOrder.None, Press(m, StartAction.Join));
            Assert.IsTrue(m.Escape(out var order));
            Assert.AreEqual(StartOrder.Cancel, order);
            Assert.AreEqual(StartPage.Join, m.Page, "l'appel s'arrête, on garde son code");
            Assert.AreEqual(StartOrder.Join, m.Enter());
            m.Call(m.Code);
            m.NoAnswer("Aucune partie à ce code");
            Assert.IsTrue(m.Items.Any(i => i.Label == "AUCUNE PARTIE À CE CODE"));
            m.Erase();
            Assert.AreEqual(RadioState.Typing, m.Radio);
            Assert.IsFalse(m.Items.Any(i => i.Label.StartsWith("AUCUNE")));
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Home, m.Page);
        }

        /// <summary>Sur l'afficheur, chaque signe d'un code a son dessin à lui (le 5 et le S surtout).</summary>
        [Test]
        public void Radio_DrawsEverySignDifferently()
        {
            var drawn = RadioKeys.Signs.Select(c => string.Concat(VRFPS.Shop.SegmentPanel.Codes[c].OrderBy(s => s))).ToArray();
            Assert.AreEqual(drawn.Length, drawn.Distinct().Count());
        }

        [Test]
        public void Busy_CanBeCancelled_AndMessagesGoBackHome()
        {
            var m = new StartMenuModel();
            m.ShowBusy("Recherche…");
            Assert.AreEqual(StartOrder.Cancel, Press(m, StartAction.Cancel));
            Assert.AreEqual(StartPage.Home, m.Page);
            m.ShowMessage("Complète");
            Press(m, StartAction.Back);
            Assert.AreEqual(StartPage.Home, m.Page);
        }
    }
}
