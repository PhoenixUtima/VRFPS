using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>
    /// Apparence de l'avatar (étape 3b, tâche D) : couleur de la tenue, casque, corps affiché chez soi. Réglages personnels
    /// ajoutés à la fin de <see cref="SettingId"/>, bornés, réglables à la page Joueur.
    /// </summary>
    public class AppearanceSettingsTests
    {
        static readonly SettingId[] Appearance = { SettingId.OutfitColor, SettingId.Helmet, SettingId.BodyShown, SettingId.Figure };

        [Test]
        public void AddedAtTheEnd_PersonalActive_Listed()
        {
            Assert.AreEqual((int)SettingId.BeltReach + 1, (int)SettingId.OutfitColor, "après les anciens réglages");
            Assert.AreEqual((int)SettingId.OutfitColor + 1, (int)SettingId.Helmet);
            Assert.AreEqual((int)SettingId.Helmet + 1, (int)SettingId.BodyShown);
            Assert.AreEqual((int)SettingId.BodyShown + 1, (int)SettingId.Figure);
            Assert.AreEqual((int)SettingId.BotLevel + 1, SessionValues.Count);
            Assert.IsFalse(VoiceRules.OpensMic((VoiceChoice)SessionValues.Defaults.Get(SettingId.Voice)), "micro éteint tant qu'on ne l'allume pas");
            Assert.IsTrue(SessionRules.IsPersonal(SettingId.Immersion));
            Assert.AreEqual(0, SessionValues.Defaults.Get(SettingId.Immersion), "rien au casque sans l'avoir demandé");
            Assert.IsFalse(SessionRules.IsPersonal(SettingId.Weather), "la météo est à l'hôte");
            foreach (var id in Appearance)
            {
                Assert.IsTrue(SessionRules.IsPersonal(id), id + " personnel");
                Assert.IsTrue(SessionRules.IsActive(id), id + " actif");
                Assert.IsTrue(SessionRules.Cycles(id), id + " liste");
            }
        }

        [Test]
        public void Bounds_Defaults_Labels()
        {
            Assert.AreEqual(0, SessionRules.Min(SettingId.OutfitColor));
            Assert.AreEqual(7, SessionRules.Max(SettingId.OutfitColor), "8 couleurs");
            Assert.AreEqual(0, SessionRules.Default(SettingId.OutfitColor));
            Assert.AreEqual("Kaki", SessionRules.Format(SettingId.OutfitColor, 0), "kaki par défaut");
            Assert.AreEqual("Rouge brique", SessionRules.Format(SettingId.OutfitColor, 7));
            Assert.AreEqual(1, SessionRules.Max(SettingId.Helmet));
            Assert.AreEqual(1, SessionRules.Default(SettingId.Helmet), "casque par défaut");
            Assert.AreEqual("Oui", SessionRules.Format(SettingId.Helmet, 1));
            Assert.AreEqual(1, SessionRules.Max(SettingId.BodyShown));
            Assert.AreEqual(0, SessionRules.Default(SettingId.BodyShown), "corps entier par défaut");
            Assert.AreEqual("Corps entier", SessionRules.Format(SettingId.BodyShown, 0));
            Assert.AreEqual("Mains seules", SessionRules.Format(SettingId.BodyShown, 1));
            Assert.AreEqual("Tenue", SessionRules.Label(SettingId.OutfitColor));
            Assert.AreEqual("Casque", SessionRules.Label(SettingId.Helmet));
            Assert.AreEqual("Corps (chez soi)", SessionRules.Label(SettingId.BodyShown));
        }

        [Test]
        public void Values_AreBounded_AndCycle()
        {
            var v = SessionValues.Defaults.With(SettingId.OutfitColor, 99).With(SettingId.Helmet, -3).With(SettingId.BodyShown, 7);
            Assert.AreEqual(7, v.Get(SettingId.OutfitColor));
            Assert.AreEqual(0, v.Get(SettingId.Helmet));
            Assert.AreEqual(1, v.Get(SettingId.BodyShown));
            Assert.AreEqual(0, SessionRules.Step(SettingId.OutfitColor, 7, +1), "la palette tourne en boucle");
            Assert.AreEqual(7, SessionRules.Step(SettingId.OutfitColor, 0, -1));
            Assert.AreEqual(0, SessionRules.Step(SettingId.Helmet, 1, +1));
            var d = SessionValues.Defaults;
            Assert.AreEqual(0, d.Get(SettingId.OutfitColor));
            Assert.AreEqual(1, d.Get(SettingId.Helmet));
            Assert.AreEqual(0, d.Get(SettingId.BodyShown));
        }

        [Test]
        public void OldSavedSettings_ReadWithoutError_NewOnesTakeTheirDefault()
        {
            // Réglages gardés avant l'étape 3b : rien pour les trois nouveaux (comme PlayerPrefs.GetInt(clé, défaut)).
            var saved = new System.Collections.Generic.Dictionary<SettingId, int>
            {
                { SettingId.LeftHanded, 1 }, { SettingId.ChestHeight, 13 }, { SettingId.BeltReach, 9 },
            };
            var v = SessionValues.FromRaw(id => saved.TryGetValue(id, out var x) ? x : SessionRules.Default(id));
            Assert.AreEqual(1, v.Get(SettingId.LeftHanded));
            Assert.AreEqual(13, v.Get(SettingId.ChestHeight));
            Assert.AreEqual(9, v.Get(SettingId.BeltReach));
            Assert.AreEqual(0, v.Get(SettingId.OutfitColor));
            Assert.AreEqual(1, v.Get(SettingId.Helmet));
            Assert.AreEqual(0, v.Get(SettingId.BodyShown));
            // Une valeur gardée hors bornes (fichier abîmé) est ramenée dans les bornes.
            var bad = SessionValues.FromRaw(id => id == SettingId.OutfitColor ? 250 : SessionRules.Default(id));
            Assert.AreEqual(7, bad.Get(SettingId.OutfitColor));
        }

        /// <summary>Garde : brassard noir ; Veilleurs : ocre. Jamais de brassard rouge, à cause de l'histoire réelle.</summary>
        [Test]
        public void Camps_HaveTheirArmband_NeverRed()
        {
            CollectionAssert.AreEqual(new[] { "Garde", "Veilleurs" }, Camps.Names);
            Assert.Less(Camps.Armband(Camps.Garde).maxColorComponent, 0.05f, "noir");
            foreach (byte side in new[] { Camps.Garde, Camps.Veilleurs })
            {
                foreach (var c in new[] { Camps.Armband(side), Camps.Sign(side), Camps.Outfit(side, 0), Camps.Outfit(side, 2) })
                {
                    Color.RGBToHSV(c, out float hue, out float strong, out float light);
                    Assert.IsFalse(strong > 0.4f && light > 0.2f && (hue < 0.055f || hue > 0.93f), "rouge : " + c);
                }
                Assert.AreNotEqual(Camps.Outfit(side, 0), Camps.Outfit(side, 2), "deux tenues par camp");
            }
        }

        [Test]
        public void JoueurPage_ListsTheAppearanceSettings()
        {
            CollectionAssert.AreEqual(new[] { SettingId.LeftHanded, SettingId.ChestHeight, SettingId.ChestDistance, SettingId.ChestReach,
                SettingId.OutfitColor, SettingId.BodyShown }, TabletMenuModel.RowsOf(MenuPage.Joueur));
            var m = new TabletMenuModel(false); // invité : réglages personnels quand même
            m.Press(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Joueur), SessionValues.Defaults, out _, out _);
            Assert.IsTrue(m.Press(new TabletButton(TabletButtonKind.Plus, 4), SessionValues.Defaults, out var id, out var value));
            Assert.AreEqual(SettingId.OutfitColor, id);
            Assert.AreEqual(1, value);
        }

        [Test]
        public void Palette_EightDistinctColors_KhakiFirst()
        {
            Assert.AreEqual(8, OutfitPalette.Count);
            Assert.AreEqual(PlayerBody.DefaultOutfit, OutfitPalette.Color(0), "kaki = teinte d'origine");
            for (int i = 0; i < OutfitPalette.Count; i++)
                for (int j = i + 1; j < OutfitPalette.Count; j++)
                {
                    var a = OutfitPalette.Color(i);
                    var b = OutfitPalette.Color(j);
                    Assert.Greater(Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b), 0.08f, $"{i} et {j} se distinguent");
                }
            Assert.AreEqual(OutfitPalette.Color(7), OutfitPalette.Color(42), "bornée");
        }
    }
}
