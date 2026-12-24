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
        public void Names()
        {
            Assert.AreEqual("Vision nocturne", WeaponCatalog.OpticName(Optic.NightVision));
            Assert.AreEqual("Mire", WeaponCatalog.OpticName(Optic.None));
        }
    }
}
