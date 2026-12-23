using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Joueur clavier-souris : choix au lancement, et pose de l'arme d'après le regard.</summary>
    public class DesktopRulesTests
    {
        static LaunchOptions Parse(string line, bool virtualPlayer = false, params string[] tags) =>
            LaunchOptions.Parse(line.Split(' '), virtualPlayer, tags);

        [TestCase("jeu.exe -heberger -ouvrir internet", MatchAccess.Internet)]
        [TestCase("jeu.exe -heberger -ouvrir local", MatchAccess.Lan)]
        [TestCase("jeu.exe -heberger", MatchAccess.Solo)]
        public void Launch_OpenTo(string line, MatchAccess access) =>
            Assert.AreEqual(access, LaunchOptions.Parse(line.Split(' '), false, null).Access);

        [Test]
        public void Launch_City_AskedByNumberOrAtRandom()
        {
            Assert.IsNull(LaunchOptions.Parse(new[] { "-clavier", "-heberger" }, false, null).City);
            Assert.AreEqual(0, LaunchOptions.Parse(new[] { "-heberger", "-ville", "-bots", "3" }, false, null).City);
            Assert.AreEqual(1234, LaunchOptions.Parse(new[] { "-heberger", "-ville", "1234" }, false, null).City);
        }

        [Test]
        public void EditorMenu_ChoosesHeadsetOrKeyboard()
        {
            bool before = VRFPS.Desktop.DesktopMode.EditorKeyboard;
            try
            {
                VRFPS.Desktop.DesktopMode.EditorKeyboard = true;
                var keyboard = VRFPS.Desktop.DesktopMode.ReadLaunch();
                Assert.IsTrue(keyboard.Keyboard);
                Assert.IsFalse(keyboard.Client, "elle héberge : Player 2 peut la rejoindre");
                VRFPS.Desktop.DesktopMode.EditorKeyboard = false;
                Assert.IsFalse(VRFPS.Desktop.DesktopMode.ReadLaunch().Keyboard);
            }
            finally { VRFPS.Desktop.DesktopMode.EditorKeyboard = before; }
        }

        [Test]
        public void HeadsetWait_SlowHeadsetIsNotIgnored()
        {
            Assert.AreEqual(HeadsetState.Waiting, HeadsetWait.Decide(available: true, running: false, waited: 30f, keyboardAsked: false));
            Assert.AreEqual(HeadsetState.Headset, HeadsetWait.Decide(true, true, 30f, false));
        }

        [Test]
        public void HeadsetWait_PlayerCanChooseKeyboard()
        {
            Assert.AreEqual(HeadsetState.Keyboard, HeadsetWait.Decide(true, false, 1f, true));
        }

        [Test]
        public void HeadsetWait_NoHeadsetSoftware_KeyboardAfterAMoment()
        {
            Assert.AreEqual(HeadsetState.Waiting, HeadsetWait.Decide(false, false, 0.1f, false));
            Assert.AreEqual(HeadsetState.Keyboard, HeadsetWait.Decide(false, false, HeadsetWait.StartSeconds, false));
        }

        [Test]
        public void Launch_BotsOnCommandLine()
        {
            Assert.AreEqual(3, Parse("jeu.exe -clavier -heberger -bots 3").Bots);
            Assert.AreEqual(0, Parse("jeu.exe -clavier -heberger").Bots);
            Assert.AreEqual(0, Parse("jeu.exe -bots -heberger").Bots);
            Assert.AreEqual(9, Parse("jeu.exe -heberger -bots 50").Bots);
        }

        [Test]
        public void NothingAsked_HeadsetAndHost()
        {
            var o = Parse("jeu.exe");
            Assert.IsFalse(o.Keyboard);
            Assert.IsFalse(o.Client);
        }

        [Test]
        public void VirtualPlayer_IsAKeyboardClient_UnlessTaggedVr()
        {
            var o = Parse("Unity.exe", true, "Client");
            Assert.IsTrue(o.Keyboard && o.Client);
            o = Parse("Unity.exe", true, "Client", LaunchOptions.VrTag);
            Assert.IsFalse(o.Keyboard);
            Assert.IsTrue(o.Client);
        }

        [Test]
        public void CommandLine_KeyboardJoins_UnlessHosting()
        {
            var o = Parse("jeu.exe -clavier");
            Assert.IsTrue(o.Keyboard && o.Client);
            Assert.IsNull(o.Address);
            Assert.IsNull(o.Port);
            o = Parse("jeu.exe -clavier -rejoindre 192.168.1.20 -port 7780");
            Assert.AreEqual("192.168.1.20", o.Address);
            Assert.AreEqual((ushort)7780, o.Port);
            Assert.IsFalse(Parse("jeu.exe -clavier -heberger").Client);
        }

        [Test]
        public void CommandLine_BadValues_AreIgnored()
        {
            var o = Parse("jeu.exe -rejoindre -clavier -port abc");
            Assert.IsNull(o.Address);
            Assert.IsNull(o.Port);
            Assert.IsNull(Parse("jeu.exe -clavier -port 70000").Port);
        }

        [Test]
        public void TenPlayers_EachTheirOwnSpot()
        {
            Assert.AreEqual(Vector3.zero, SpawnSpots.Offset(0));
            for (int i = 0; i < MatchRules.MaxPlaces; i++)
                for (int j = 0; j < i; j++)
                    Assert.Greater(Vector3.Distance(SpawnSpots.Offset(i), SpawnSpots.Offset(j)), 1.2f, i + " et " + j);
        }

        [Test]
        public void ASpotLeft_IsGivenAgain()
        {
            Assert.AreEqual(2, SpawnSpots.FirstFree(i => i < 2 || i == 3));
            Assert.AreEqual(SpawnSpots.Count - 1, SpawnSpots.FirstFree(_ => true));
        }

        [Test]
        public void CommandLine_NothingAsked_OpensTheMenu()
        {
            Assert.IsTrue(Parse("jeu.exe").Menu);
            Assert.IsFalse(Parse("jeu.exe").Keyboard);
            var o = Parse("jeu.exe -clavier -menu");
            Assert.IsTrue(o.Menu && o.Keyboard && !o.Client);
            foreach (var line in new[] { "jeu.exe -clavier", "jeu.exe -heberger", "jeu.exe -rejoindre 1.2.3.4" })
                Assert.IsFalse(Parse(line).Menu, line);
        }

        [Test]
        public void CommandLine_Code()
        {
            Assert.AreEqual("ABC234", Parse("jeu.exe -heberger -code abc234").Code);
            Assert.IsNull(Parse("jeu.exe -heberger -code abc").Code);
        }

        static readonly Vector3 Grip = new Vector3(0f, -0.05f, 0.02f), Muzzle = new Vector3(0f, 0.04f, 0.55f), Sight = new Vector3(0f, 0.09f, 0.05f);

        static Pose Eye(float pitch, float yaw) => new Pose(new Vector3(1f, 1.65f, -2f), Quaternion.Euler(pitch, yaw, 0f));

        [Test]
        public void Raise_BarrelGoesUp_GripStaysInFront([Values(-80f, 0f, 35f, 85f)] float pitch, [Values(false, true)] bool right)
        {
            var eye = new Pose(new Vector3(1f, 1.65f, 2f), Quaternion.Euler(pitch, 90f, 0f));
            var grip = new Vector3(0f, -0.05f, -0.1f);
            var weapon = new Pose(new Vector3(1.4f, 1.4f, 2f), eye.rotation);
            var none = DesktopAim.Raise(eye, weapon, grip, right, 0f);
            Assert.Less((none.position - weapon.position).magnitude, 1e-4f);
            var up = DesktopAim.Raise(eye, weapon, grip, right, 1f);
            Assert.Greater((up.rotation * Vector3.forward).y, 0.95f, "canon vers le haut");
            var at = up.position + up.rotation * grip - eye.position;
            Assert.Greater(at.x, 0.1f, "devant le corps");
            Assert.AreEqual(right ? -1f : 1f, Mathf.Sign(at.z), "du côté de la main");
        }

        [Test]
        public void Hip_MuzzlePointsAtTheCrosshair([Values(-60f, 0f, 45f)] float pitch, [Values(true, false)] bool right, [Values(1.5f, 60f)] float distance)
        {
            var eye = Eye(pitch, 130f);
            var target = eye.position + eye.rotation * Vector3.forward * distance;
            var w = DesktopAim.Hip(eye, Grip, Muzzle, right, target);
            var muzzle = w.position + w.rotation * Muzzle;
            Assert.Less(Vector3.Angle(w.rotation * Vector3.forward, target - muzzle), 0.1f);
            var grip = Quaternion.Inverse(eye.rotation) * (w.position + w.rotation * Grip - eye.position);
            Assert.AreEqual(right ? DesktopAim.HipGrip.x : -DesktopAim.HipGrip.x, grip.x, 1e-3f, "du côté de la main de tir");
        }

        [Test]
        public void Hip_CloseScreen_MuzzleStaysInFrontOfIt()
        {
            var eye = Eye(0f, 0f);
            var target = eye.position + Vector3.forward * 0.45f;
            var w = DesktopAim.Hip(eye, Grip, Muzzle, true, target);
            Assert.Less((w.position + w.rotation * Muzzle).z, target.z - 0.03f);
            Assert.Less(Vector3.Angle(w.rotation * Vector3.forward, target - (w.position + w.rotation * Muzzle)), 1f);
        }

        [Test]
        public void Sights_OnTheLineOfSight([Values(-50f, 20f)] float pitch)
        {
            var eye = Eye(pitch, 75f);
            var w = DesktopAim.Sights(eye, Sight, Vector3.forward, 0.1f);
            var sight = w.position + w.rotation * Sight;
            Assert.Less(Vector3.Distance(sight, eye.position + eye.rotation * Vector3.forward * 0.1f), 1e-4f);
            Assert.Less(Quaternion.Angle(w.rotation, eye.rotation), 0.01f);
        }

        [Test]
        public void SightDistance_ScopeAtItsEyeRelief_IronsAtArmsReach()
        {
            Assert.AreEqual(EyeBoxParams.Scope.EyeRelief, DesktopAim.SightDistance(Optic.Scope8x, true, Sight, Grip), 1e-5f);
            Assert.AreEqual(DesktopAim.LongGunReach + 0.03f, DesktopAim.SightDistance(Optic.None, true, Sight, Grip), 1e-5f);
            Assert.AreEqual(DesktopAim.MinSightDistance, DesktopAim.SightDistance(Optic.RedDot, true, new Vector3(0f, 0.1f, -0.5f), Grip), 1e-5f);
        }

        [Test]
        public void BoltPalm_TurnsUpThenBack()
        {
            var rest = new Vector3(0.06f, 0f, -0.05f);
            var p = DesktopAim.BoltPalm(rest, Vector3.zero, 90f, 0.09f);
            Assert.Less(Vector3.Distance(p, new Vector3(0f, 0.06f, -0.14f)), 1e-4f);
        }
    }
}
