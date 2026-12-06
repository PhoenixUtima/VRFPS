using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class FireControlTests
    {
        static (FireControl fc, AmmoState ammo) Make(WeaponId id)
        {
            var spec = WeaponCatalog.Get(id);
            return (new FireControl(spec), AmmoState.Full(spec));
        }

        [Test]
        public void Full_UsesSpec()
        {
            var a = AmmoState.Full(WeaponCatalog.Get(WeaponId.Rifle));
            Assert.AreEqual(30, a.Magazine);
            Assert.AreEqual(90, a.Reserve);
        }

        [Test]
        public void Semi_RequiresTriggerRelease()
        {
            var (fc, ammo) = Make(WeaponId.Pistol);
            Assert.AreEqual(1, fc.Tick(0f, true, ref ammo));
            Assert.AreEqual(0, fc.Tick(1f, true, ref ammo));
            Assert.AreEqual(0, fc.Tick(1.1f, false, ref ammo));
            Assert.AreEqual(1, fc.Tick(1.2f, true, ref ammo));
            Assert.AreEqual(13, ammo.Magazine);
        }

        [Test]
        public void Auto_RespectsCadence()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            fc.CycleMode(); fc.CycleMode();
            Assert.AreEqual(FireMode.Auto, fc.Mode);
            int shots = 0;
            for (int i = 0; i <= 200; i++) shots += fc.Tick(i * 0.005f, true, ref ammo);
            Assert.That(shots, Is.InRange(11, 12));
        }

        [Test]
        public void Burst_FiresThreeThenStops()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            fc.CycleMode();
            Assert.AreEqual(FireMode.Burst, fc.Mode);
            int shots = 0;
            for (int i = 0; i <= 400; i++) shots += fc.Tick(i * 0.005f, true, ref ammo);
            Assert.AreEqual(3, shots);
            shots += fc.Tick(2.1f, false, ref ammo);
            for (int i = 0; i <= 400; i++) shots += fc.Tick(2.2f + i * 0.005f, true, ref ammo);
            Assert.AreEqual(6, shots);
        }

        [Test]
        public void CycleMode_Rifle()
        {
            var (fc, _) = Make(WeaponId.Rifle);
            Assert.AreEqual(FireMode.Semi, fc.Mode);
            Assert.AreEqual(FireMode.Burst, fc.CycleMode());
            Assert.AreEqual(FireMode.Auto, fc.CycleMode());
            Assert.AreEqual(FireMode.Semi, fc.CycleMode());
        }

        [Test]
        public void CycleMode_Pistol()
        {
            var (fc, _) = Make(WeaponId.Pistol);
            Assert.AreEqual(FireMode.Semi, fc.CycleMode());
        }

        [Test]
        public void NoAmmo_NoShot()
        {
            var (fc, ammo) = Make(WeaponId.Pistol);
            ammo.Magazine = 0;
            Assert.AreEqual(0, fc.Tick(0f, true, ref ammo));
        }

        [Test]
        public void Reload_FullMagazine_Refused()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            Assert.IsFalse(fc.BeginReload(0f, ref ammo));
            Assert.IsFalse(fc.IsReloading);
        }

        [Test]
        public void Reload_NoReserve_Refused()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            ammo.Magazine = 3; ammo.Reserve = 0;
            Assert.IsFalse(fc.BeginReload(0f, ref ammo));
        }

        [Test]
        public void Reload_TransfersMin()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            ammo.Magazine = 10; ammo.Reserve = 5;
            Assert.IsTrue(fc.BeginReload(0f, ref ammo));
            fc.Tick(2.0f, false, ref ammo);
            Assert.IsTrue(fc.IsReloading);
            Assert.AreEqual(10, ammo.Magazine);
            fc.Tick(2.3f, false, ref ammo);
            Assert.IsFalse(fc.IsReloading);
            Assert.AreEqual(15, ammo.Magazine);
            Assert.AreEqual(0, ammo.Reserve);
        }

        [Test]
        public void NoFire_WhileReloading()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            ammo.Magazine = 10;
            fc.BeginReload(0f, ref ammo);
            Assert.AreEqual(0, fc.Tick(0.5f, true, ref ammo));
            Assert.AreEqual(10, ammo.Magazine);
        }

        [Test]
        public void CancelReload_KeepsAmmo()
        {
            var (fc, ammo) = Make(WeaponId.Rifle);
            ammo.Magazine = 10; ammo.Reserve = 40;
            fc.BeginReload(0f, ref ammo);
            fc.CancelReload();
            fc.Tick(3f, false, ref ammo);
            Assert.IsFalse(fc.IsReloading);
            Assert.AreEqual(10, ammo.Magazine);
            Assert.AreEqual(40, ammo.Reserve);
        }
    }
}
