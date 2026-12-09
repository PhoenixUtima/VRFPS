using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class SessionRulesTests
    {
        static SessionValues D => SessionValues.Defaults;

        [Test]
        public void Defaults_MatchValidatedValues()
        {
            Assert.AreEqual((int)DayPreset.Afternoon, D.Get(SettingId.Time));
            Assert.AreEqual("45 s", SessionRules.Format(SettingId.Casings, D.Get(SettingId.Casings)));
            Assert.AreEqual((int)GameMode.Real, D.Get(SettingId.Mode));
            Assert.AreEqual(2, D.Get(SettingId.PistolMags));
            Assert.AreEqual(3, D.Get(SettingId.RifleMags));
            Assert.AreEqual(3, D.Get(SettingId.SniperMags));
            Assert.AreEqual(8, D.Get(SettingId.Shells));
            Assert.AreEqual((int)DroppedMagRule.Stay, D.Get(SettingId.DroppedMags));
            Assert.AreEqual("60 s", SessionRules.Format(SettingId.DroppedDelay, D.Get(SettingId.DroppedDelay)));
            Assert.AreEqual(2, D.Get(SettingId.CopiesPerModel));
            Assert.AreEqual(4, D.Get(SettingId.DetachedOptics));
            Assert.AreEqual(0, D.Get(SettingId.LeftHanded), "droitier par défaut");
        }

        [Test]
        public void Step_Numbers_Clamp()
        {
            Assert.AreEqual(5, SessionRules.Step(SettingId.PistolMags, 5, +1));
            Assert.AreEqual(0, SessionRules.Step(SettingId.PistolMags, 0, -1));
            Assert.AreEqual(1, SessionRules.Step(SettingId.CopiesPerModel, 1, -1));
        }

        [Test]
        public void Step_Lists_Cycle()
        {
            Assert.AreEqual((int)DayPreset.Dawn, SessionRules.Step(SettingId.Time, (int)DayPreset.DarkNight, +1));
            Assert.AreEqual(1, SessionRules.Step(SettingId.Mode, 0, -1));
            Assert.AreEqual(1, SessionRules.Step(SettingId.LeftHanded, 0, +1));
        }

        [Test]
        public void With_ClampsOutOfRange()
        {
            Assert.AreEqual(16, D.With(SettingId.Shells, 200).Get(SettingId.Shells));
            int t = D.With(SettingId.Time, 99).Get(SettingId.Time);
            Assert.That(t, Is.InRange(SessionRules.Min(SettingId.Time), SessionRules.Max(SettingId.Time)));
        }

        [Test]
        public void CasingLife_PerChoice()
        {
            Assert.AreEqual(1.5f, SessionRules.CasingLifeSeconds(0));
            Assert.AreEqual(10f, SessionRules.CasingLifeSeconds(1));
            Assert.AreEqual(45f, SessionRules.CasingLifeSeconds(2));
            Assert.AreEqual(120f, SessionRules.CasingLifeSeconds(3));
            Assert.AreEqual(float.PositiveInfinity, SessionRules.CasingLifeSeconds(4));
        }

        [Test]
        public void Inactive_AreFlagged()
        {
            Assert.IsTrue(SessionRules.IsActive(SettingId.Time));
            Assert.IsTrue(SessionRules.IsActive(SettingId.Casings));
            Assert.IsTrue(SessionRules.IsActive(SettingId.LeftHanded));
            Assert.IsFalse(SessionRules.IsActive(SettingId.CopiesPerModel));
            Assert.IsFalse(SessionRules.IsActive(SettingId.Bots));
        }

        static readonly SettingId[] Body =
        {
            SettingId.ChestHeight, SettingId.ChestDistance, SettingId.ChestReach,
            SettingId.ThighHeight, SettingId.ThighSide, SettingId.ThighReach,
            SettingId.BeltHeight, SettingId.BeltSide, SettingId.BeltReach,
        };

        [Test]
        public void Body_Rows_PersonalAndActive()
        {
            foreach (var id in Body)
            {
                Assert.IsTrue(SessionRules.IsActive(id), id.ToString());
                Assert.IsTrue(SessionRules.IsPersonal(id), id + " : chaque joueur règle son corps");
            }
        }

        [Test]
        public void Body_Defaults_KeepTheCurrentLayout()
        {
            var f = BodyFit.Default;
            Assert.IsFalse(f.LeftHanded);
            Assert.AreEqual(Vector3.zero, f.ChestOffset);
            Assert.AreEqual(ChestLayout.PouchReach, f.PouchReach, 1e-5f);
            Assert.AreEqual(0f, f.ThighRaise, 1e-5f);
            Assert.AreEqual(0.2f, f.ThighSide, 1e-5f);
            Assert.AreEqual(HolsterLayout.ThighReach, f.ThighReach, 1e-5f);
            Assert.AreEqual(0f, f.BeltRaise, 1e-5f);
            Assert.AreEqual(0.18f, f.BeltSide, 1e-5f);
            Assert.AreEqual(0.12f, f.BeltReach, 1e-5f);
        }

        [Test]
        public void Body_Format_InCentimetres()
        {
            Assert.AreEqual("0 cm", SessionRules.Format(SettingId.ChestHeight, SessionRules.Default(SettingId.ChestHeight)));
            Assert.AreEqual("+4 cm", SessionRules.Format(SettingId.ChestHeight, SessionRules.Default(SettingId.ChestHeight) + 2));
            Assert.AreEqual("−4 cm", SessionRules.Format(SettingId.ChestDistance, SessionRules.Default(SettingId.ChestDistance) - 2));
            Assert.AreEqual("5 cm", SessionRules.Format(SettingId.ChestReach, SessionRules.Default(SettingId.ChestReach)));
            Assert.AreEqual("20 cm", SessionRules.Format(SettingId.ThighSide, SessionRules.Default(SettingId.ThighSide)));
            Assert.AreEqual("20 cm", SessionRules.Format(SettingId.ThighReach, SessionRules.Default(SettingId.ThighReach)));
            Assert.AreEqual("Plastron : hauteur", SessionRules.Label(SettingId.ChestHeight));
            Assert.AreEqual("Étui : sensibilité", SessionRules.Label(SettingId.ThighReach));
            Assert.AreEqual("Cartouchière : hauteur", SessionRules.Label(SettingId.BeltHeight));
            Assert.AreEqual("Cartouchière : écart", SessionRules.Label(SettingId.BeltSide));
            Assert.AreEqual("Cartouchière : sensibilité", SessionRules.Label(SettingId.BeltReach));
            Assert.AreEqual("12 cm", SessionRules.Format(SettingId.BeltReach, 6));
            Assert.AreEqual("18 cm", SessionRules.Format(SettingId.BeltSide, SessionRules.Default(SettingId.BeltSide)));
            Assert.AreEqual("+2 cm", SessionRules.Format(SettingId.BeltHeight, SessionRules.Default(SettingId.BeltHeight) + 1));
        }

        [Test]
        public void BodyFit_FromValues()
        {
            int Def(SettingId id) => SessionRules.Default(id);
            var v = D.With(SettingId.LeftHanded, 1)
                .With(SettingId.ChestHeight, Def(SettingId.ChestHeight) + 3)
                .With(SettingId.ChestDistance, Def(SettingId.ChestDistance) - 3)
                .With(SettingId.ChestReach, 8)
                .With(SettingId.ThighHeight, Def(SettingId.ThighHeight) - 5)
                .With(SettingId.ThighSide, 25)
                .With(SettingId.ThighReach, Def(SettingId.ThighReach) - 4);
            var f = BodyFit.From(v);
            Assert.IsTrue(f.LeftHanded);
            Assert.AreEqual(0.06f, f.ChestOffset.y, 1e-5f, "plus haut");
            Assert.AreEqual(-0.06f, f.ChestOffset.z, 1e-5f, "plus près");
            Assert.AreEqual(0f, f.ChestOffset.x, 1e-5f);
            Assert.AreEqual(0.08f, f.PouchReach, 1e-5f);
            Assert.AreEqual(-0.10f, f.ThighRaise, 1e-5f, "plus bas");
            Assert.AreEqual(0.25f, f.ThighSide, 1e-5f);
            Assert.AreEqual(0.12f, f.ThighReach, 1e-5f);
        }

        [Test]
        public void Body_Bounds()
        {
            var lo = BodyFit.From(SessionValues.FromRaw(id => -100));
            var hi = BodyFit.From(SessionValues.FromRaw(id => 255));
            Assert.AreEqual(-0.20f, lo.ChestOffset.y, 1e-5f); Assert.AreEqual(0.20f, hi.ChestOffset.y, 1e-5f);
            Assert.AreEqual(0.03f, lo.PouchReach, 1e-5f); Assert.AreEqual(0.10f, hi.PouchReach, 1e-5f);
            Assert.AreEqual(0.10f, lo.ThighSide, 1e-5f); Assert.AreEqual(0.30f, hi.ThighSide, 1e-5f);
            Assert.AreEqual(0.06f, lo.ThighReach, 1e-5f); Assert.AreEqual(0.30f, hi.ThighReach, 1e-5f);
            Assert.AreEqual(-0.20f, lo.BeltRaise, 1e-5f); Assert.AreEqual(0.20f, hi.BeltRaise, 1e-5f);
            Assert.AreEqual(0.10f, lo.BeltSide, 1e-5f); Assert.AreEqual(0.30f, hi.BeltSide, 1e-5f);
            Assert.AreEqual(0.06f, lo.BeltReach, 1e-5f); Assert.AreEqual(0.30f, hi.BeltReach, 1e-5f);
        }

        [Test]
        public void Ammo_Rows_Active()
        {
            foreach (var id in new[] { SettingId.Mode, SettingId.PistolMags, SettingId.RifleMags, SettingId.SniperMags,
                         SettingId.Shells, SettingId.DroppedMags, SettingId.DroppedDelay })
                Assert.IsTrue(SessionRules.IsActive(id), id.ToString());
        }

        [Test]
        public void ToAmmo_MapsEveryField()
        {
            var v = D.With(SettingId.Mode, 1).With(SettingId.PistolMags, 5).With(SettingId.RifleMags, 1).With(SettingId.SniperMags, 0)
                .With(SettingId.Shells, 12).With(SettingId.DroppedMags, (int)DroppedMagRule.VanishAfter).With(SettingId.DroppedDelay, 3);
            var a = SessionRules.ToAmmo(v);
            Assert.AreEqual(GameMode.Creative, a.Mode);
            Assert.AreEqual(5, a.PistolMags);
            Assert.AreEqual(1, a.RifleMags);
            Assert.AreEqual(0, a.SniperMags);
            Assert.AreEqual(12, a.StartShells);
            Assert.AreEqual(DroppedMagRule.VanishAfter, a.DroppedMags);
            Assert.AreEqual(120f, a.DroppedVanishSeconds);
            var d = SessionRules.ToAmmo(D);
            var reference = new AmmoSettings();
            Assert.AreEqual(reference.PistolMags, d.PistolMags);
            Assert.AreEqual(reference.StartShells, d.StartShells);
            Assert.AreEqual(reference.DroppedVanishSeconds, d.DroppedVanishSeconds, "défauts identiques à AmmoSettings");
        }

        [Test]
        public void Personal_OnlyHandedness()
        {
            Assert.IsTrue(SessionRules.IsPersonal(SettingId.LeftHanded));
            Assert.IsFalse(SessionRules.IsPersonal(SettingId.Time));
        }

        [Test]
        public void Format_French()
        {
            Assert.AreEqual("45 s", SessionRules.Format(SettingId.Casings, 2));
            Assert.AreEqual("Réel", SessionRules.Format(SettingId.Mode, 0));
            Assert.AreEqual("Gaucher", SessionRules.Format(SettingId.LeftHanded, 1));
        }

        [Test]
        public void Equality_ByValue()
        {
            Assert.AreNotEqual(D, D.With(SettingId.Shells, 9));
            Assert.AreEqual(D, D.With(SettingId.Shells, 8));
        }
    }
}
