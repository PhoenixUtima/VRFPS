using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Session;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>Du menu de démarrage à la partie, et retour, dans les vraies scènes.</summary>
    public class StartMenuTests
    {
        StartMenu _menu;

        [UnitySetUp]
        public IEnumerator Open()
        {
            SessionBootstrap.Request = null;
            SessionBootstrap.BackToMenu = null;
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync(SessionBootstrap.MenuScene);
            yield return MenuReady();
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
            // Le menu a remplacé la scène des tests. Ce nom-là est le seul qu'un hôte des tests suivants ne fait pas charger à ses invités.
            var empty = SceneManager.CreateScene("InitTestScene" + Guid.NewGuid());
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.name == SessionBootstrap.MenuScene || s.name == SessionBootstrap.GameScene) yield return SceneManager.UnloadSceneAsync(s);
            }
            SessionBootstrap.Request = null;
            SessionBootstrap.BackToMenu = null;
            DesktopMode.Launch = default;
        }

        static IEnumerator Wait(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        IEnumerator MenuReady() => Wait(() => (_menu = UnityEngine.Object.FindAnyObjectByType<StartMenu>()) && _menu.Ready, 15f, "menu prêt");

        void Press(StartAction action, int index = 0)
        {
            var item = _menu.Model.Items.First(i => i.Action == action && i.Index == index);
            Assert.IsTrue(_menu.PressAt(item.Center), action + " " + index);
        }

        [UnityTest]
        public IEnumerator Panel_FacesThePlayer_AllButtonsInside()
        {
            var eye = _menu.Inputs.Head;
            Assert.Less(Vector3.Angle(eye.forward, _menu.transform.position - eye.position), 10f);
            var half = StartMenuModel.PanelSize * 0.5f;
            foreach (var page in new[] { StartAction.OpenCreate, StartAction.Back, StartAction.OpenJoin })
            {
                Press(page);
                yield return null;
                foreach (var i in _menu.Model.Items)
                    Assert.IsTrue(Mathf.Abs(i.Center.x) + i.Size.x * 0.5f <= half.x && Mathf.Abs(i.Center.y) + i.Size.y * 0.5f <= half.y, i.Label);
            }
        }

        [UnityTest]
        public IEnumerator Create_PlaysWithBots_ThenComesBack()
        {
            Press(StartAction.OpenCreate);
            Press(StartAction.Opposition, (int)Opposition.PlayersVsBots);
            for (int i = MatchRules.MaxPlaces; i > 4; i--) Press(StartAction.Places, -1);
            Press(StartAction.Launch);
            yield return Wait(() => PlayerAvatar.Local && SessionSettings.Current && SessionSettings.Current.IsSpawned
                && SessionSettings.Current.Values.Get(SettingId.Bots) == 3, 20f, "3 bots");
            yield return Wait(() => UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None).Length == 3, 5f, "3 bots apparus");
            Assert.IsTrue(Ballistics.CombatOn);
            SessionSettings.Current.Request(SettingId.Bots, 0);
            Assert.AreEqual(3, SessionSettings.Current.Values.Get(SettingId.Bots), "la partie décide, pas le menu ≡");

            SessionBootstrap.Leave();
            yield return MenuReady();
            Assert.IsFalse(NetworkManager.Singleton);
            Assert.AreEqual(StartPage.Home, _menu.Model.Page);
            Assert.AreEqual(Opposition.Range, SessionSettings.Match.Opposition);
        }

        [UnityTest]
        public IEnumerator Join_HostSilent_ComesBackWithTheReason()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Failed to connect to server"));
            SessionBootstrap.Request = new MatchRequest { Client = true, Address = "127.0.0.1", Port = TestNetwork.FreePort(), Code = "ABC234" };
            SceneManager.LoadScene(SessionBootstrap.GameScene);
            yield return Wait(() => SceneManager.GetActiveScene().name == SessionBootstrap.GameScene, 10f, "scène de jeu");
            yield return Wait(() => (_menu = UnityEngine.Object.FindAnyObjectByType<StartMenu>()) && _menu.Ready, 40f, "retour au menu");
            Assert.AreEqual(StartPage.Message, _menu.Model.Page);
            StringAssert.Contains("ne répond pas", _menu.Model.Text);
        }
    }
}
