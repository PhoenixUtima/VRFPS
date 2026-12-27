using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class TabletMenuModelTests
    {
        static SessionValues D => SessionValues.Defaults;

        static int RowOf(TabletMenuModel m, SettingId id) =>
            TabletMenuModel.RowsOf(m.Page).ToList().IndexOf(id);

        [Test]
        public void Tab_ChangesPage_NoRequest()
        {
            var m = new TabletMenuModel(true);
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Tab, 1), D, out _, out _));
            Assert.AreEqual(MenuPage.Munitions, m.Page);
        }

        [Test]
        public void EveryPage_IsOneTouchAway_LeavingToo()
        {
            var m = new TabletMenuModel(true) { CanLeave = true };
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(MenuPage)), TabletMenuModel.Order);
            Assert.AreEqual(MenuPage.Armes, TabletMenuModel.Order.Last(), "cachée hors créatif, sans laisser de trou");
            foreach (var page in new[] { MenuPage.Munitions, MenuPage.Joueur, MenuPage.Reglages })
            {
                m.Press(new TabletButton(TabletButtonKind.Tab, (int)page), D, out _, out _);
                Assert.AreEqual(page, m.Page);
                Assert.IsTrue(m.LeaveShown, "« Retour au menu » depuis chaque page");
            }
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Armes), D, out _, out _);
            Assert.AreEqual(MenuPage.Reglages, m.Page, "page cachée hors créatif");
        }

        [Test]
        public void Settings_AreThoseOfThisMachine_EvenForAGuest()
        {
            var m = new TabletMenuModel(false) { Choices = new MenuChoices(9, 8, 2) };
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Reglages), D, out _, out _);
            CollectionAssert.AreEqual(new[] { "90 %", "8", "Belle", "Plein écran", "Vivante", "Caméra", "Normal", "Non" }, m.Rows(D).Select(r => r.Value));
            Assert.IsTrue(m.Rows(D).All(r => r.Editable));
            Assert.IsTrue(m.PressChoice(new TabletButton(TabletButtonKind.Plus, 0)));
            Assert.AreEqual(10, m.Choices.Volume);
            Assert.IsFalse(m.PressChoice(new TabletButton(TabletButtonKind.Plus, 0)), "déjà au plus fort");
            Assert.IsTrue(m.PressChoice(new TabletButton(TabletButtonKind.Plus, 2)));
            Assert.AreEqual(0, m.Choices.Quality, "une liste tourne en boucle");
            for (int i = 3; i < 6; i++) Assert.IsTrue(m.PressChoice(new TabletButton(TabletButtonKind.Minus, i)));
            Assert.IsTrue(m.Choices.Window && m.Choices.Steady && !m.Choices.Film);
            Assert.IsTrue(m.PressChoice(new TabletButton(TabletButtonKind.Minus, 6)));
            Assert.AreEqual(1, m.Choices.Ears, "oreilles : doux");
            Assert.AreEqual(8, m.Choices.Mouse, "le reste n'a pas bougé");
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Plus, 0), D, out _, out _), "jamais envoyé à la partie");
            Assert.IsFalse(m.PressChoice(new TabletButton(TabletButtonKind.Plus, 9)));
        }

        [Test]
        public void Settings_OnlyWhatWorksHere()
        {
            CollectionAssert.DoesNotContain(MachineRules.Rows(true, false), MachineSetting.Mouse);
            CollectionAssert.DoesNotContain(MachineRules.Rows(true, false), MachineSetting.Quality);
            CollectionAssert.DoesNotContain(MachineRules.Rows(false, true), MachineSetting.Screen);
            CollectionAssert.DoesNotContain(MachineRules.Rows(false, true), MachineSetting.Film);
        }

        [Test]
        public void Keys_TakeTheWholeMenu_OneCommandListensAtATime()
        {
            var m = new TabletMenuModel(false) { CanLeave = true };
            m.Press(new TabletButton(TabletButtonKind.Keys, 0), D, out _, out _);
            Assert.IsFalse(m.KeysShown, "seulement depuis la page Réglages");
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Reglages), D, out _, out _);
            Assert.IsTrue(m.KeysOffered);
            m.Press(new TabletButton(TabletButtonKind.Keys, 0), D, out _, out _);
            Assert.IsTrue(m.KeysShown && !m.LeaveShown && !m.KeysOffered);
            m.Press(new TabletButton(TabletButtonKind.Bind, 4), D, out _, out _);
            m.Press(new TabletButton(TabletButtonKind.Bind, 7), D, out _, out _);
            Assert.AreEqual(7, m.Listening);
            m.Press(new TabletButton(TabletButtonKind.KeysBack, 0), D, out _, out _);
            Assert.IsTrue(!m.KeysShown && m.Listening < 0 && m.Page == MenuPage.Reglages);
            m.InHeadset = true;
            Assert.IsFalse(m.KeysOffered, "au casque, pas de touches à choisir");
        }

        [Test]
        public void Crackle_IsShort_NeverLoops_AndNeverJumpsUnderAClick()
        {
            var c = new TapeCrackle(3);
            Assert.AreEqual(0f, c.Power(0f), "au repos : droit");
            Assert.IsTrue(c.Enter(1f));
            Assert.Greater(c.Power(1.02f), 0.8f);
            Assert.IsFalse(c.Enter(1.3f), "balayer la liste ne crépite pas");
            Assert.AreEqual(0f, c.Power(1f + TapeCrackle.Seconds));
            Assert.LessOrEqual(TapeCrackle.Seconds, 0.25f);
            Assert.IsTrue(c.Enter(1.6f));

            c.Opened(0f);
            int jumps = 0;
            bool was = false;
            for (float t = 0f; t < 600f; t += 0.02f)
            {
                bool now = c.Jumping(t);
                if (now && !was) jumps++;
                was = now;
            }
            Assert.That(jumps, Is.InRange(15, 45), "de temps en temps, rarement");
            for (float t = 600f; t < 700f; t += 0.02f)
            {
                c.Clicked(t);
                Assert.IsFalse(c.Jumping(t), "jamais au moment d'un clic");
            }
        }

        [Test]
        public void Plus_OnEditableRow_RequestsNextValue()
        {
            var m = new TabletMenuModel(true);
            Assert.AreEqual(MenuPage.Partie, m.Page);
            Assert.IsTrue(m.Press(new TabletButton(TabletButtonKind.Plus, RowOf(m, SettingId.Time)), D, out var id, out var value));
            Assert.AreEqual(SettingId.Time, id);
            Assert.AreEqual(SessionRules.Step(SettingId.Time, D.Get(SettingId.Time), +1), value);
        }

        [Test]
        public void Guest_CannotRequest()
        {
            var m = new TabletMenuModel(false);
            int r = RowOf(m, SettingId.Time);
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Plus, r), D, out _, out _));
            Assert.AreEqual("hôte seulement", m.Rows(D)[r].Hint);
            Assert.IsFalse(m.Rows(D)[r].Editable);
        }

        [Test]
        public void Guest_CanChangeOwnHandedness()
        {
            var m = new TabletMenuModel(false);
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Joueur), D, out _, out _);
            int r = RowOf(m, SettingId.LeftHanded);
            Assert.IsTrue(m.Rows(D)[r].Editable);
            Assert.AreEqual("", m.Rows(D)[r].Hint);
            Assert.IsTrue(m.Press(new TabletButton(TabletButtonKind.Plus, r), D, out var id, out var value));
            Assert.AreEqual(SettingId.LeftHanded, id);
            Assert.AreEqual(1, value);
        }

        [Test]
        public void Inactive_Row_GreyedSoon()
        {
            var m = new TabletMenuModel(true);
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Objets), D, out _, out _);
            int r = RowOf(m, SettingId.CopiesPerModel);
            Assert.IsFalse(m.Rows(D)[r].Editable);
            Assert.AreEqual("bientôt", m.Rows(D)[r].Hint);
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Plus, r), D, out _, out _));
        }

        [Test]
        public void Rows_ShowFormattedValues()
        {
            var m = new TabletMenuModel(true);
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Objets), D, out _, out _);
            Assert.AreEqual("45 s", m.Rows(D)[RowOf(m, SettingId.Casings)].Value);
        }

        [Test]
        public void OutOfRangeRowIndex_Ignored()
        {
            var m = new TabletMenuModel(true);
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Plus, 99), D, out _, out _));
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Tab, 99), D, out _, out _));
            Assert.AreEqual(MenuPage.Partie, m.Page);
        }

        [Test]
        public void Close_SetsCloseRequested()
        {
            var m = new TabletMenuModel(true);
            Assert.IsFalse(m.CloseRequested);
            m.Press(new TabletButton(TabletButtonKind.Close, 0), D, out _, out _);
            Assert.IsTrue(m.CloseRequested);
        }

        [Test]
        public void Pages_HoldValidatedRows()
        {
            CollectionAssert.AreEqual(new[] { SettingId.Mode, SettingId.Time, SettingId.Weather, SettingId.Bots, SettingId.BotLevel, SettingId.Immersion, SettingId.Voice }, TabletMenuModel.RowsOf(MenuPage.Partie));
            CollectionAssert.AreEqual(new[] { SettingId.Casings, SettingId.CopiesPerModel, SettingId.DetachedOptics }, TabletMenuModel.RowsOf(MenuPage.Objets));
            Assert.AreEqual(6, TabletMenuModel.RowsOf(MenuPage.Munitions).Count);
            Assert.AreEqual(SettingId.LeftHanded, TabletMenuModel.RowsOf(MenuPage.Joueur)[0]);
            Assert.AreEqual(7, TabletMenuModel.PageCount);
            Assert.AreEqual("Équipement", TabletMenuModel.PageNames[(int)MenuPage.Equipement]);
        }

        [Test]
        public void EquipementPage_HolsterAndBandolier_EditableByAGuest()
        {
            CollectionAssert.AreEqual(new[] { SettingId.ThighHeight, SettingId.ThighSide, SettingId.ThighReach,
                SettingId.BeltHeight, SettingId.BeltSide, SettingId.BeltReach, SettingId.Figure }, TabletMenuModel.RowsOf(MenuPage.Equipement));
            var m = new TabletMenuModel(false);
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Equipement), D, out _, out _);
            foreach (var r in m.Rows(D)) Assert.IsTrue(r.Editable, r.Label);
        }

        [Test]
        public void JoueurPage_BodySettings_EditableByAGuest()
        {
            var m = new TabletMenuModel(false);
            var rows = TabletMenuModel.RowsOf(MenuPage.Joueur);
            CollectionAssert.AreEqual(new[] { SettingId.LeftHanded, SettingId.ChestHeight, SettingId.ChestDistance, SettingId.ChestReach,
                SettingId.OutfitColor, SettingId.BodyShown }, rows);
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Joueur), D, out _, out _);
            foreach (var r in m.Rows(D)) Assert.IsTrue(r.Editable, r.Label);
            Assert.IsTrue(m.Press(new TabletButton(TabletButtonKind.Plus, 1), D, out var id, out var value));
            Assert.AreEqual(SettingId.ChestHeight, id);
            Assert.AreEqual(SessionRules.Default(SettingId.ChestHeight) + 1, value);
        }

        [Test]
        public void RecalibrateButton_OnTheJoueurPageOnly_NotASetting()
        {
            var m = new TabletMenuModel(false);
            Assert.IsFalse(m.RecalibrateShown, "pas sur la première page");
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Joueur), D, out _, out _);
            Assert.IsTrue(m.RecalibrateShown, "page Joueur, avec les réglages du corps");
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Recalibrate, 0), D, out _, out _), "pas un réglage");
            Assert.AreEqual(MenuPage.Joueur, m.Page);
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Equipement), D, out _, out _);
            Assert.IsFalse(m.RecalibrateShown);
            Assert.AreEqual("Recalibrer la taille", TabletMenuModel.RecalibrateLabel);
        }
    
        /// <summary>Toute arme du catalogue a un nom dans la liste des armes perdues (la mitraillette en manquait).</summary>
        [Test]
        public void ArmesPage_NamesEveryWeapon()
        {
            var m = new TabletMenuModel(true) { Creative = true };
            var all = new RecallRow[WeaponCatalog.All.Count];
            for (int i = 0; i < all.Length; i++) all[i] = new RecallRow(WeaponCatalog.All[i].Id, 12f, true);
            m.Weapons = all;
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Armes), D, out _, out _);
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var r in m.Rows(D)) Assert.IsTrue(!string.IsNullOrEmpty(r.Label) && names.Add(r.Label), r.Label);
            Assert.AreEqual(all.Length, names.Count);
        }

        [Test]
        public void ArmesPage_OnlyInCreative()
        {
            var m = new TabletMenuModel(true);
            var tab = new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Armes);
            m.Press(tab, D, out _, out _);
            Assert.AreEqual(MenuPage.Partie, m.Page, "réel : pas de page Armes");
            Assert.IsFalse(m.PageVisible(MenuPage.Armes));
            m.Creative = true;
            m.Weapons = new[] { new RecallRow(WeaponId.Shotgun, 12.4f, true), new RecallRow(WeaponId.Rifle, 8f, true),
                new RecallRow(WeaponId.Sniper, 30f, false) };
            m.Press(tab, D, out _, out _);
            Assert.AreEqual(MenuPage.Armes, m.Page);
            var rows = m.Rows(D);
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual("PHX-12", rows[0].Label);
            Assert.AreEqual("12 m", rows[0].Value);
            Assert.IsTrue(rows[0].Editable);
            Assert.IsTrue(m.RecallEnabled(0));
            Assert.IsFalse(rows[1].Editable, "à moins de 10 m : grisée");
            Assert.AreEqual("trop près", rows[1].Hint);
            Assert.IsFalse(m.RecallEnabled(1));
            Assert.AreEqual("pas d'étui libre", rows[2].Hint);
            Assert.IsFalse(m.Press(new TabletButton(TabletButtonKind.Recall, 0), D, out _, out _), "pas un réglage");
            m.Creative = false;
            m.Rows(D);
            Assert.AreEqual(MenuPage.Partie, m.Page, "repassé en réel : la page se ferme");
        }
    }
}
