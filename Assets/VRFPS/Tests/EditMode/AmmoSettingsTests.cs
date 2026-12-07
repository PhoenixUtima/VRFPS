using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Réglages des munitions fixés par l'hôte : mode réel par défaut, dotation de départ.</summary>
    public class AmmoSettingsTests
    {
        [Test]
        public void Defaults_AreReal_332_And8Shells()
        {
            var s = new AmmoSettings();
            Assert.AreEqual(GameMode.Real, s.Mode);
            Assert.AreEqual(3, s.StartMags(AmmoType.Rifle556));
            Assert.AreEqual(3, s.StartMags(AmmoType.Sniper308));
            Assert.AreEqual(2, s.StartMags(AmmoType.Pistol9));
            Assert.AreEqual(0, s.StartMags(AmmoType.Shell12), "les cartouches se comptent dans StartShells");
            Assert.AreEqual(8, s.StartShells);
        }

        [Test]
        public void Creative_OneMagPerType()
        {
            var s = new AmmoSettings { Mode = GameMode.Creative };
            Assert.AreEqual(1, s.StartMags(AmmoType.Rifle556));
            Assert.AreEqual(1, s.StartMags(AmmoType.Sniper308));
            Assert.AreEqual(1, s.StartMags(AmmoType.Pistol9));
            Assert.AreEqual(0, s.StartMags(AmmoType.Shell12));
        }

        [Test]
        public void HostCanChangeAllowance()
        {
            var s = new AmmoSettings { RifleMags = 5, PistolMags = 0, StartShells = 12 };
            Assert.AreEqual(5, s.StartMags(AmmoType.Rifle556));
            Assert.AreEqual(0, s.StartMags(AmmoType.Pistol9));
            Assert.AreEqual(12, s.StartShells);
        }

        /// <summary>Une dotation négative (réglage mal saisi) compte pour zéro.</summary>
        [Test]
        public void NegativeAllowance_CountsAsZero()
        {
            var s = new AmmoSettings { SniperMags = -2 };
            Assert.AreEqual(0, s.StartMags(AmmoType.Sniper308));
        }

        /// <summary>Une poche contient au plus 5 chargeurs : la dotation est bornée à 5 par type.</summary>
        [Test]
        public void StartMags_CappedAt5()
        {
            Assert.AreEqual(5, new AmmoSettings { RifleMags = 9 }.StartMags(AmmoType.Rifle556));
            Assert.AreEqual(AmmoSettings.MaxMagsPerType, ChestLayout.PouchCapacity);
        }

        /// <summary>Chargeurs au sol : restent par défaut, délai de 60 s, plafond de 12 par joueur.</summary>
        [Test]
        public void DroppedMags_DefaultStay_60s_Cap12()
        {
            var s = new AmmoSettings();
            Assert.AreEqual(DroppedMagRule.Stay, s.DroppedMags);
            Assert.AreEqual(60f, s.DroppedVanishSeconds);
            Assert.AreEqual(12, AmmoSettings.MaxDroppedPerPlayer);
        }
    }
}
