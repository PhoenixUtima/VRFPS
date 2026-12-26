using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>R3 : monter et démonter un viseur, sans inventaire de viseurs rangés.</summary>
    public class OpticRulesTests
    {
        static WeaponState New(WeaponId id) => WeaponState.CreateDefault(ItemId.Make(1, ItemCreator.Owner, 70), WeaponCatalog.Get(id));

        [Test]
        public void Attach_Compatible_ClampsRail()
        {
            var rifle = New(WeaponId.Rifle);
            Assert.IsTrue(OpticRules.TryAttach(rifle, Optic.Scope4x, 0.5f));
            Assert.AreEqual(Optic.Scope4x, rifle.Optic);
            Assert.AreEqual(0.18f, rifle.RailPos, 1e-6f);
        }

        [Test]
        public void Attach_ReplacesMounted()
        {
            var rifle = New(WeaponId.Rifle);
            Assert.AreEqual(Optic.RedDot, rifle.Optic);
            Assert.IsTrue(OpticRules.TryAttach(rifle, Optic.Thermal, 0.1f));
            Assert.AreEqual(Optic.Thermal, rifle.Optic);
        }

        [Test]
        public void Attach_None_Refused()
        {
            var pistol = New(WeaponId.Pistol);
            Assert.IsFalse(OpticRules.TryAttach(pistol, Optic.None, 0.01f));
            Assert.IsTrue(OpticRules.TryAttach(pistol, Optic.Scope8x, 0.01f), "toutes les optiques vont sur toutes les armes");
        }

        [Test]
        public void Detach_ReturnsOptic_LeavesNone()
        {
            var sniper = New(WeaponId.Sniper);
            Assert.AreEqual(Optic.Scope8x, OpticRules.Detach(sniper));
            Assert.AreEqual(Optic.None, sniper.Optic);
            Assert.AreEqual(Optic.None, OpticRules.Detach(sniper));
        }

        [Test]
        public void Suppressor_OnTheBarrel_LeavesTheSightAlone()
        {
            var rifle = New(WeaponId.Rifle);
            Assert.IsTrue(OpticRules.Fits(rifle, Optic.Suppressor));
            Assert.IsFalse(OpticRules.Fits(rifle, Optic.Scope4x), "rail déjà pris");
            Assert.IsTrue(OpticRules.TryAttach(rifle, Optic.Suppressor, 0f));
            Assert.IsTrue(rifle.Suppressed);
            Assert.AreEqual(Optic.RedDot, rifle.Optic);
            Assert.IsFalse(OpticRules.Fits(rifle, Optic.Suppressor));
            Assert.AreEqual(Optic.RedDot, OpticRules.Detach(rifle));
            Assert.IsTrue(rifle.Suppressed, "retirer le viseur laisse le silencieux");
            var net = VRFPS.Net.WeaponSlotNet.From(rifle);
            Assert.IsTrue(net.Suppressed);
            Assert.IsTrue(OpticRules.Unscrew(rifle));
            Assert.IsFalse(OpticRules.Unscrew(rifle));
            Assert.AreNotEqual(net, VRFPS.Net.WeaponSlotNet.From(rifle), "les autres joueurs le voient");
            Assert.IsFalse(OpticRules.TryAttach(New(WeaponId.Shotgun), Optic.Suppressor, 0f), "pas sur la pompe");
        }

        [Test]
        public void Side_LampOrLaser_BesideTheSightAndTheSuppressor()
        {
            foreach (var spec in WeaponCatalog.All)
            {
                var w = New(spec.Id);
                var sight = w.Optic;
                Assert.IsFalse(OpticRules.Switch(w), "rien à allumer");
                Assert.IsTrue(OpticRules.Fits(w, Optic.Flashlight), spec.DisplayName);
                Assert.IsTrue(OpticRules.TryAttach(w, Optic.Flashlight, 0f));
                Assert.IsTrue(w.Lit);
                Assert.AreEqual(sight, w.Optic);
                Assert.IsFalse(OpticRules.Fits(w, Optic.Laser), "un seul à la fois");
                var lit = VRFPS.Net.WeaponSlotNet.From(w);
                Assert.IsTrue(OpticRules.Switch(w));
                Assert.AreNotEqual(lit, VRFPS.Net.WeaponSlotNet.From(w), "les autres le voient s'éteindre");
                OpticRules.Switch(w);
                Assert.AreEqual(Optic.Flashlight, OpticRules.TakeOff(w, MountPlace.Side));
                Assert.IsFalse(w.Lit, "retirée : éteinte");
                Assert.AreEqual(Optic.None, VRFPS.Net.WeaponSlotNet.From(w).Side);
            }
        }

        [Test]
        public void Side_KeptInTheBag()
        {
            var item = BagItem.OfWeapon(WeaponId.Rifle, Optic.None, 0f, ItemId.None, true, Optic.Laser);
            Assert.AreEqual(Optic.Laser, item.Side);
            Assert.IsTrue(item.Suppressed);
        }

        [Test]
        public void Names()
        {
            Assert.AreEqual("Vision nocturne", WeaponCatalog.OpticName(Optic.NightVision));
            Assert.AreEqual("Mire", WeaponCatalog.OpticName(Optic.None));
        }
    }
}
