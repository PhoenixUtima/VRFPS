using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.UI;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Menu du casque : le recul vers le poste de l'opérateur, dans une vraie partie.</summary>
    public class OperatorDeskTests
    {
        static IEnumerator Wait(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            { if (done()) yield break; yield return null; }
            Assert.Fail("pas à temps : " + what);
        }
        [UnityTest]
        public IEnumerator Menu_StepsBackToTheDesk_AndComesBackToTheSameView()
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), 0, city: 1561293967);
            bool centered = HudEye.Centered;
            try
            {
                yield return SceneManager.LoadSceneAsync("Range", LoadSceneMode.Additive);
                SceneManager.SetActiveScene(SceneManager.GetSceneByName("Range"));
                yield return Wait(() => PlayerAvatar.Local && LootDirector.Current && LootDirector.Current.Placed, 60f, "partie");
                yield return Wait(() => !LoadingScreen.Covering, 30f, "écran de chargement parti");
                yield return new WaitForSeconds(0.5f);
                // Comme au casque : plus de page à plat, la tête et les mains sont celles du simulateur.
                HudEye.Centered = false;
                UnityEngine.Object.DestroyImmediate(FlatMenu.Current);
                var hands = PlayerAvatar.Local.GetComponent<MenuHands>();
                var pointer = PlayerAvatar.Local.GetComponent<ScreenPointer>();
                var inputs = UnityEngine.Object.FindAnyObjectByType<PlayerInputs>();
                var eye = inputs.Head.GetComponentInChildren<Camera>();
                int mask = eye.cullingMask;
                var sky = eye.clearFlags;
                hands.Toggle();
                Assert.IsTrue(inputs.Suspended && !inputs.Cut, "son corps ne bouge plus et ne tire plus");
                yield return Wait(() => hands.Desk.Shown && hands.Tablet.IsOpen, 2f, "au poste");
                yield return new WaitForSeconds(0.8f);
                Assert.AreEqual(1 << OperatorDesk.Layer, eye.cullingMask, "que la pièce");
                var room = hands.Desk.transform;
                Assert.Less(Vector3.Distance(room.TransformPoint(OperatorDesk.Eye), inputs.Head.position), 0.25f, "assis à sa place");
                Assert.Greater(Vector3.Dot(-room.forward, Vector3.ProjectOnPlane(inputs.Head.forward, Vector3.up).normalized), 0.95f, "face aux écrans");
                // On vise de la main et la gâchette choisit la page.
                inputs.enabled = true;
                var side = pointer.LaserHand.Value;
                var tab = new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Reglages);
                var hand = inputs.Hand(side);
                var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
                if (player) player.enabled = false; // il tient les mains
                hand.rotation = Quaternion.LookRotation(hands.Tablet.ButtonCenter(tab) - hand.position);
                yield return null;
                inputs.Virtual.SetTrigger(side, true);
                yield return null;
                yield return null;
                inputs.Virtual.SetTrigger(side, false);
                yield return null;
                Assert.AreEqual(MenuPage.Reglages, hands.Tablet.Model.Page, "page choisie au laser");
                Assert.IsTrue(pointer.LaserVisible, "le trait se voit");
                hands.Toggle();
                yield return Wait(() => !hands.AtDesk && !inputs.Suspended, 2f, "revenu");
                Assert.AreEqual(mask, eye.cullingMask);
                Assert.AreEqual(sky, eye.clearFlags);
                Assert.IsFalse(hands.Tablet.gameObject.activeSelf);
                Assert.AreEqual(0, hands.Tablet.gameObject.layer);
                // Mort pendant qu'il est au poste : il en sort d'un coup.
                hands.Toggle();
                yield return Wait(() => hands.Desk.Shown, 2f, "au poste");
                inputs.Suspended = true;
                yield return null;
                yield return null;
                Assert.IsFalse(hands.Desk.Shown);
                Assert.AreEqual(mask, eye.cullingMask);
                inputs.Suspended = false;
                Assert.IsFalse(inputs.Suspended);
            }
            finally { HudEye.Centered = centered; }
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            var nm = NetworkManager.Singleton;
            if (nm)
            {
                nm.Shutdown();
                yield return Wait(() => !nm.ShutdownInProgress && !nm.IsListening, 5f, "arrêt du réseau");
                UnityEngine.Object.Destroy(nm.gameObject);
            }
            var empty = SceneManager.CreateScene("InitTestScene" + Guid.NewGuid());
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i).name == "Range") yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            DesktopMode.Launch = default;
        }
    }
}
