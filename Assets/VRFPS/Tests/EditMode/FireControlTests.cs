using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Modes de tir, cadence et minutage du rechargement. FireControl ne touche plus aux munitions : l'appelant dit
    /// si une cartouche est chambrée et consomme lui-même (MagazineLedger).
    /// </summary>
    public class FireControlTests
    {
        static FireControl Make(WeaponId id) => new FireControl(WeaponCatalog.Get(id));

        [Test]
        public void Semi_RequiresTriggerRelease()
        {
            var fc = Make(WeaponId.Pistol);
            Assert.AreEqual(1, fc.Tick(0f, true, true));
            Assert.AreEqual(0, fc.Tick(1f, true, true));
            Assert.AreEqual(0, fc.Tick(1.1f, false, true));
            Assert.AreEqual(1, fc.Tick(1.2f, true, true));
        }

        [Test]
        public void NotChambered_NoShot()
        {
            Assert.AreEqual(0, Make(WeaponId.Pistol).Tick(0f, true, false));
        }

        [Test]
        public void Auto_RespectsCadence()
        {
            var fc = Make(WeaponId.Rifle);
            fc.CycleMode(); fc.CycleMode();
            Assert.AreEqual(FireMode.Auto, fc.Mode);
            int shots = 0;
            for (int i = 0; i <= 200; i++) shots += fc.Tick(i * 0.005f, true, true);
            Assert.That(shots, Is.InRange(11, 12));
        }

        [Test]
        public void Burst_FiresThreeThenStops()
        {
            var fc = Make(WeaponId.Rifle);
            fc.CycleMode();
            Assert.AreEqual(FireMode.Burst, fc.Mode);
            int shots = 0;
            for (int i = 0; i <= 400; i++) shots += fc.Tick(i * 0.005f, true, true);
            Assert.AreEqual(3, shots);
            shots += fc.Tick(2.1f, false, true);
            for (int i = 0; i <= 400; i++) shots += fc.Tick(2.2f + i * 0.005f, true, true);
            Assert.AreEqual(6, shots);
        }

        [Test]
        public void Burst_StopsWhenChamberEmpties()
        {
            var fc = Make(WeaponId.Rifle);
            fc.CycleMode();
            Assert.AreEqual(1, fc.Tick(0f, true, true));
            Assert.AreEqual(0, fc.Tick(0.2f, true, false));
            Assert.AreEqual(0, fc.Tick(0.4f, true, true), "rafale annulée, il faut relâcher");
        }

        [Test]
        public void StartsInSemi()
        {
            foreach (var spec in WeaponCatalog.All)
                Assert.AreEqual(FireMode.Semi, new FireControl(spec).Mode, spec.Id.ToString());
        }

        /// <summary>Sélecteur A : la SÉCU est un cran du cycle (sécurité → coup par coup → rafale → auto).</summary>
        [Test]
        public void CycleMode_Rifle()
        {
            var fc = Make(WeaponId.Rifle);
            Assert.AreEqual(FireMode.Semi, fc.Mode);
            Assert.AreEqual(FireMode.Burst, fc.CycleMode());
            Assert.AreEqual(FireMode.Auto, fc.CycleMode());
            Assert.AreEqual(FireMode.Safe, fc.CycleMode());
            Assert.AreEqual(FireMode.Semi, fc.CycleMode());
        }

        [Test]
        public void CycleMode_Pistol()
        {
            var fc = Make(WeaponId.Pistol);
            Assert.AreEqual(FireMode.Safe, fc.CycleMode());
            Assert.AreEqual(FireMode.Semi, fc.CycleMode());
        }

        [Test]
        public void Safe_NeverFires()
        {
            var fc = Make(WeaponId.Rifle);
            fc.SetMode(FireMode.Safe);
            Assert.AreEqual(FireMode.Safe, fc.Mode);
            for (int i = 0; i < 50; i++) Assert.AreEqual(0, fc.Tick(i * 0.1f, i % 2 == 0, true));
        }

        /// <summary>Sortie de SÉCU gâchette déjà serrée : pas de tir tant qu'on n'a pas relâché (coup par coup).</summary>
        [Test]
        public void LeavingSafe_TriggerHeld_WaitsForRelease()
        {
            var fc = Make(WeaponId.Pistol);
            fc.SetMode(FireMode.Safe);
            Assert.AreEqual(0, fc.Tick(0f, true, true));
            fc.SetMode(FireMode.Semi);
            Assert.AreEqual(0, fc.Tick(0.1f, true, true));
            Assert.AreEqual(0, fc.Tick(0.2f, false, true));
            Assert.AreEqual(1, fc.Tick(0.3f, true, true));
        }

        [Test]
        public void Reload_Refused_WhenCannotSwap()
        {
            var fc = Make(WeaponId.Rifle);
            Assert.IsFalse(fc.BeginReload(0f, false));
            Assert.IsFalse(fc.IsReloading);
        }

        [Test]
        public void Reload_EndsAfterReloadSeconds_NoFireMeanwhile()
        {
            var fc = Make(WeaponId.Rifle);
            Assert.IsTrue(fc.BeginReload(0f, true));
            Assert.AreEqual(0, fc.Tick(0.5f, true, true));
            Assert.IsTrue(fc.IsReloading);
            fc.Tick(2.0f, false, true);
            Assert.IsTrue(fc.IsReloading);
            fc.Tick(2.3f, false, true);
            Assert.IsFalse(fc.IsReloading);
        }

        [Test]
        public void Reload_Twice_Refused()
        {
            var fc = Make(WeaponId.Rifle);
            Assert.IsTrue(fc.BeginReload(0f, true));
            Assert.IsFalse(fc.BeginReload(0.1f, true));
        }

        [Test]
        public void CancelReload_StopsTimer()
        {
            var fc = Make(WeaponId.Rifle);
            fc.BeginReload(0f, true);
            fc.CancelReload();
            Assert.IsFalse(fc.IsReloading);
            Assert.AreEqual(1, fc.Tick(0.5f, true, true), "tir possible tout de suite");
        }
    }
}
