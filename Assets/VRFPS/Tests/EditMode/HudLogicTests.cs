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
        public void AimHud_Elements_AroundCenter_OutsideTheScope()
        {
            foreach (var (az, el) in AimHud.Layout)
            {
                float angle = Vector3.Angle(Vector3.forward, AimHud.Direction(az, el));
                Assert.GreaterOrEqual(angle, 12f, $"élément à {az}°/{el}° : hors de l'image de la lunette");
                Assert.LessOrEqual(angle, 20f, $"élément à {az}°/{el}° : lisible sans tourner les yeux");
            }
            Assert.AreEqual(4, AimHud.Layout.Count);
            Assert.AreEqual(0.7f, AimHud.Radius);
        }

        [Test]
        public void ShellCounter_WhileReloadingShotgun_ThenFades()
        {
            Assert.IsTrue(ShellCounter.ShouldShow(true, true, float.PositiveInfinity), "cartouche en main");
            Assert.IsTrue(ShellCounter.ShouldShow(true, false, ShellCounter.LingerSeconds - 0.1f), "juste après la dernière");
            Assert.IsFalse(ShellCounter.ShouldShow(true, false, ShellCounter.LingerSeconds + 0.1f), "rechargement fini");
            Assert.IsFalse(ShellCounter.ShouldShow(false, true, 0f), "sans fusil à pompe tenu");
        }

        [Test]
        public void ShellCounter_Text_TubeAndChamber()
        {
            Assert.AreEqual("5/7", ShellCounter.Text(5, 7, false), "petit écran : « 5 sur 7 »");
            Assert.AreEqual("7/7 +1", ShellCounter.Text(7, 7, true), "cartouche chambrée en plus");
        }

        [Test]
        public void AimDetect_EyeBehindSightLine_Aiming()
        {
            Assert.IsTrue(AimDetect.Aiming(new Vector3(0f, 0f, -0.3f), Vector3.forward, Vector3.zero, Vector3.forward));
        }

        [Test]
        public void AimDetect_Generous_5cmOff_StillAiming_8cmNot()
        {
            Assert.IsTrue(AimDetect.Aiming(new Vector3(0.05f, 0f, -0.3f), Vector3.forward, Vector3.zero, Vector3.forward), "5 cm à côté : en joue");
            Assert.IsTrue(AimDetect.Aiming(new Vector3(0f, -0.055f, -0.08f), Vector3.forward, Vector3.zero, Vector3.forward), "joue basse, œil près de l'optique");
            Assert.IsFalse(AimDetect.Aiming(new Vector3(0.08f, 0f, -0.3f), Vector3.forward, Vector3.zero, Vector3.forward), "8 cm : arme pas épaulée");
        }

        [Test]
        public void AimDetect_EyeInFrontOrTooFar_NotAiming()
        {
            Assert.IsFalse(AimDetect.Aiming(new Vector3(0f, 0f, 0.1f), Vector3.forward, Vector3.zero, Vector3.forward), "œil devant le viseur");
            Assert.IsFalse(AimDetect.Aiming(new Vector3(0f, 0f, -0.7f), Vector3.forward, Vector3.zero, Vector3.forward), "arme tenue loin devant");
        }

        [Test]
        public void AimDetect_LookingAway_NotAiming()
        {
            var eye = new Vector3(0f, 0f, -0.3f);
            Assert.IsTrue(AimDetect.Aiming(eye, Quaternion.Euler(0f, 15f, 0f) * Vector3.forward, Vector3.zero, Vector3.forward), "15° : en joue");
            Assert.IsFalse(AimDetect.Aiming(eye, Quaternion.Euler(0f, 30f, 0f) * Vector3.forward, Vector3.zero, Vector3.forward), "30° : regarde ailleurs");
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
