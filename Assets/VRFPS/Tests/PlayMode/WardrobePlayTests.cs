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
using VRFPS.Session;
using VRFPS.Shop;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>La penderie dans la scène de l'accueil : on touche, ça bouge dans l'ordre, et la tenue suit. Suppose HomeShop branché.</summary>
    public class WardrobePlayTests
    {
        WardrobeBoard _board;
        ShopScreen _screen;
        int _kit, _figure, _wasKit, _wasFigure;
        static string Key(SettingId id) => VRFPS.Weapons.HolsterRig.PrefKey(id);

        [UnitySetUp]
        public IEnumerator Open()
        {
            _wasKit = PlayerPrefs.GetInt(Key(SettingId.OutfitColor), Wardrobe.Default);
            _wasFigure = PlayerPrefs.GetInt(Key(SettingId.Figure), 0);
            SessionBootstrap.Request = null;
            SessionBootstrap.BackToMenu = null;
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync(SessionBootstrap.MenuScene);
            StartMenu menu = null;
            yield return Wait(() => (menu = UnityEngine.Object.FindAnyObjectByType<StartMenu>()) && menu.Ready, 15f, "menu prêt");
            Assert.IsTrue(menu.PressAt(menu.Model.Items.First(i => i.Action == StartAction.Shop).Center), "le magasin");
            yield return Wait(() => _board = UnityEngine.Object.FindAnyObjectByType<WardrobeBoard>(), 5f, "penderie dans la pièce");
            yield return null;
            _screen = _board.Fill();
            _board.Changed += (kit, figure) => { _kit = kit; _figure = figure; };
            _kit = _board.Moves.Worn;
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
                if (SceneManager.GetSceneAt(i).name == SessionBootstrap.MenuScene) yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));
            DesktopMode.Launch = default;
            PlayerPrefs.SetInt(Key(SettingId.OutfitColor), _wasKit);
            PlayerPrefs.SetInt(Key(SettingId.Figure), _wasFigure);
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

        [UnityTest]
        public IEnumerator Arrow_MovesTheJacket_ArmStaysBehindTheWall()
        {
            int was = _kit;
            var tip = _board.Helmet.transform.parent;
            Assert.IsTrue(_screen.Press("Veste >"));
            Assert.AreEqual(was, _kit, "pas encore dans la glace");
            yield return null;
            yield return null;
            Assert.IsTrue(_board.Red.Fire > 0f, "gyrophare rouge");
            yield return Wait(() => _board.Moves.Of(OutfitPiece.Top).Running, 3f, "le rail part");
            for (float end = Time.realtimeSinceStartup + 8f; _board.Moves.Of(OutfitPiece.Top).Time < WardrobeMoves.Rail && Time.realtimeSinceStartup < end;)
            {
                Assert.Less(_board.transform.InverseTransformPoint(tip.position).z, 0f, "bras derrière le mur");
                yield return null;
            }
            Assert.AreEqual(Wardrobe.Turn(was, OutfitPiece.Top), _kit, "la glace montre la nouvelle veste");
            yield return Wait(() => !_board.Moves.Moving, 5f, "tout est arrêté");
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(_board.Red.Fire <= 0f && _board.Green.Fire > 0.9f, "gyrophare vert");
            Assert.IsTrue(_board.Top.Here.Shown && !_board.Top.Spare.Shown, "une seule veste");
            Assert.Less(Mathf.Abs(_board.transform.InverseTransformPoint(_board.Top.Here.Carriage.position).x), 0.01f, "à sa place");
            _screen.Press("Veste <"); // remise comme avant
            yield return Wait(() => !_board.Moves.Moving, 12f, "revenue");
            Assert.AreEqual(was, _kit);
        }

        [UnityTest]
        public IEnumerator Plates_ChangeCampAndFigure_LeavingKeepsThem()
        {
            byte camp = Wardrobe.Camp(_kit);
            int other = 1 - camp;
            _screen.Press("Homme");
            Assert.IsTrue(_screen.Press("Femme"));
            Assert.AreEqual(1, _figure, "tout de suite");
            Assert.IsTrue(_screen.Press(other == Camps.Garde ? "Garde" : "Veilleurs"));
            yield return null;
            Assert.AreEqual(camp, Wardrobe.Camp(_kit));
            _board.gameObject.SetActive(false);
            Assert.AreEqual(other, Wardrobe.Camp(_kit), "parti en plein mouvement : porté quand même");
            _board.gameObject.SetActive(true);
            yield return null;
            Assert.IsFalse(_board.Moves.Moving);
            _screen.Press(camp == Camps.Garde ? "Garde" : "Veilleurs");
            _screen.Press("Homme");
            _board.gameObject.SetActive(false);
        }

        /// <summary>Rien n'est alloué pendant un mouvement.</summary>
        [UnityTest]
        public IEnumerator Moving_MakesNoGarbage()
        {
            _board.enabled = false; // avancé ici à la main
            var step = typeof(WardrobeBoard).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var update = (Action)Delegate.CreateDelegate(typeof(Action), _board, step);
            _screen.Press("Pantalon <");
            for (float end = Time.realtimeSinceStartup + 6f; _board.Moves.Of(OutfitPiece.Legs).Time < 0.5f && Time.realtimeSinceStartup < end;) { update(); yield return null; }
            Assert.Greater(_board.Moves.Of(OutfitPiece.Legs).Time, 0.4f, "en plein mouvement");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) update();
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
            _screen.Press("Pantalon <");
            _board.enabled = true;
        }
    }
}
