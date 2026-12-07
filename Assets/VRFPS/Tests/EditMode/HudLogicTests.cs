using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Tests
{
    public class HudLogicTests
    {
        static float Run(float start, bool visible, float seconds, float dt = 1f / 90f)
        {
            float v = start;
            for (float t = 0f; t < seconds - 1e-6f; t += dt) v = HudFade.Step(v, visible, dt);
            return v;
        }

        [Test]
        public void Fade_ReachesOneIn015s()
        {
            Assert.Less(Run(0f, true, 0.10f), 1f);
            Assert.AreEqual(1f, Run(0f, true, 0.15f), 1e-4f);
        }

        [Test]
        public void Fade_ReachesZeroIn015s()
        {
            Assert.Greater(Run(1f, false, 0.10f), 0f);
            Assert.AreEqual(0f, Run(1f, false, 0.15f), 1e-4f);
        }

        [Test]
        public void Fade_ClampsBetween0And1()
        {
            Assert.AreEqual(1f, HudFade.Step(0.9f, true, 10f));
            Assert.AreEqual(0f, HudFade.Step(0.1f, false, 10f));
            Assert.AreEqual(1f, HudFade.Step(5f, true, 0f));
            Assert.AreEqual(0f, HudFade.Step(-5f, false, 0f));
        }

        [Test]
        public void HelmetElements_NeverInCentral15Degrees()
        {
            foreach (var (az, el) in HelmetHud.Layout)
            {
                float angle = Vector3.Angle(Vector3.forward, HelmetHud.Direction(az, el));
                Assert.GreaterOrEqual(angle, 15f, $"élément à {az}°/{el}°");
            }
            Assert.AreEqual(20f, HelmetHud.SideAzimuth);
            Assert.AreEqual(0.7f, HelmetHud.Radius); // retour casque : HUD rapproché
            Assert.AreEqual(-12f, HelmetHud.Elevation);
        }

        [Test]
        public void AmmoHologram_OnlyWhileBarrelHandTriggerHeld()
        {
            var grip = new GripModel();
            grip.Set(HandSide.Right, HandSide.Left);
            Assert.IsTrue(AmmoHologram.ShouldShow(grip, h => h == HandSide.Left));
            Assert.IsFalse(AmmoHologram.ShouldShow(grip, h => h == HandSide.Right), "la gâchette de la poignée tire");
            Assert.IsFalse(AmmoHologram.ShouldShow(grip, h => false));
            grip.Set(HandSide.Right, null);
            Assert.IsFalse(AmmoHologram.ShouldShow(grip, h => true), "à une main : pas de main de canon");
        }

        [Test]
        public void ReticleHud_NeedsAnOpticAndAlignment()
        {
            Assert.IsFalse(ReticleHud.WantsVisible(Optic.None, 1f), "rien pour les mires");
            Assert.IsFalse(ReticleHud.WantsVisible(Optic.Scope8x, EyeBox.HudThreshold - 0.01f));
            Assert.IsTrue(ReticleHud.WantsVisible(Optic.Scope8x, EyeBox.HudThreshold));
            Assert.IsTrue(ReticleHud.WantsVisible(Optic.RedDot, 0.9f));
        }

        [Test]
        public void HudText_Formats()
        {
            Assert.AreEqual("29+1 / 90", HudText.Ammo(new AmmoState(29, true, 90)));
            Assert.AreEqual("0 / 90", HudText.Ammo(new AmmoState(0, false, 90)));
            Assert.AreEqual("0+1 / 0", HudText.Ammo(new AmmoState(0, true, 0)));
            Assert.AreEqual("SEMI", HudText.Mode(FireMode.Semi));
            Assert.AreEqual("RAFALE", HudText.Mode(FireMode.Burst));
            Assert.AreEqual("AUTO", HudText.Mode(FireMode.Auto));
            Assert.AreEqual("SÛR", HudText.Mode(FireMode.Safe));
            Assert.AreEqual("Lunette ×8", HudText.Optic(Optic.Scope8x));
            Assert.AreEqual("Point rouge ×1", HudText.Optic(Optic.RedDot));
            Assert.AreEqual("Mire", HudText.Optic(Optic.None));
            Assert.AreEqual("123 m", HudText.Distance(123.4f));
            Assert.AreEqual("— m", HudText.Distance(null));
        }

        [Test]
        public void DominantEye_DefaultsToRight_AndOffsetsHalfIpd()
        {
            PlayerPrefs.DeleteKey(HudEye.PrefKey);
            var head = new Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Assert.AreEqual(new Vector3(HudEye.HalfIpd, 1.6f, 0f), HudEye.Position(head));
            PlayerPrefs.SetString(HudEye.PrefKey, "left");
            Assert.AreEqual(new Vector3(-HudEye.HalfIpd, 1.6f, 0f), HudEye.Position(head));
            PlayerPrefs.DeleteKey(HudEye.PrefKey);
        }
    }
}
