using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Weapons;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace VRFPS.Tests
{
    /// <summary>Le jeu au doigt, avec de vrais appuis sur un écran tactile : ce que fait un joueur sur son téléphone.</summary>
    public class PhoneTests
    {
        Touchscreen _screen;
        TouchControls _touch;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editor;

        DesktopPlayer Player => _touch.Player;
        PlayerLoadout Loadout => PlayerAvatar.Local.GetComponent<PlayerLoadout>();
        ChamberState Chamber => PlayerAvatar.Local.GetComponent<PlayerMagazines>().Mirror.Chamber(Loadout.SoleItem.Value);

        [UnitySetUp]
        public IEnumerator Open()
        {
            TouchControls.Wanted = true;
            _background = InputSystem.settings.backgroundBehavior;
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _screen = InputSystem.AddDevice<Touchscreen>("écran de test");
            InputSystem.EnableDevice(_screen);
            _screen.MakeCurrent();
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync("Range", LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName("Range"));
            yield return Wait(() => (_touch = UnityEngine.Object.FindAnyObjectByType<TouchControls>()) && Player && Player.Ready, 10f, "joueur prêt");
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
            TouchControls.Forget();
            var nm = NetworkManager.Singleton;
            if (nm)
            {
                nm.Shutdown();
                yield return Wait(() => !nm.ShutdownInProgress && !nm.IsListening, 5f, "arrêt du réseau");
                UnityEngine.Object.Destroy(nm.gameObject);
            }
            yield return SceneManager.UnloadSceneAsync("Range");
            DesktopMode.Launch = default;
        }

        static IEnumerator Wait(Func<bool> done, float seconds, string what)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        int _id;
        void Send(TouchPhase phase, Vector2 at) => InputSystem.QueueStateEvent(_screen, new TouchState { touchId = _id, phase = phase, position = at, pressure = 1f });

        Vector2 At(TouchButton b) => _touch.Pad.Spots.First(s => s.Button == b).Center;

        IEnumerator Tap(TouchButton b)
        {
            _id++;
            Send(TouchPhase.Began, At(b));
            for (int i = 0; i < 5; i++) yield return null;
            Send(TouchPhase.Ended, At(b));
            yield return null; yield return null;
        }

        /// <summary>Un doigt posé là, glissé jusque là, puis levé (points de l'image, y vers le bas).</summary>
        IEnumerator Slide(Vector2 from, Vector2 to)
        {
            Vector2 Up(Vector2 p) => new Vector2(p.x, Screen.height - p.y);
            _id++;
            Send(TouchPhase.Began, Up(from));
            yield return new WaitForSeconds(0.3f);
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) { Send(TouchPhase.Moved, Up(Vector2.Lerp(from, to, t / 0.35f))); yield return null; }
            Send(TouchPhase.Moved, Up(to));
            yield return new WaitForSeconds(0.35f);
            Send(TouchPhase.Ended, Up(to));
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator CrouchButton_LowersTheEyes_ThenStandsUp()
        {
            float Height() => Player.Eye.position.y - Player.transform.position.y;
            for (int i = 0; i < 2; i++)
            {
                yield return Tap(TouchButton.Crouch);
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(DesktopPlayer.CrouchedEyes, Height(), 0.05f, "accroupi");
                yield return Tap(TouchButton.Crouch);
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(DesktopPlayer.StandingEyes, Height(), 0.05f, "debout");
            }
        }

        /// <summary>Grenade au doigt : son bouton la sort, puis un seul bouton, GOUPILLE et LANCER. Rien ne part avant.</summary>
        [UnityTest]
        public IEnumerator Grenade_WithAFinger_PinThenThrow()
        {
            var g = PlayerAvatar.Local.GetComponent<PlayerGrenades>();
            yield return Tap(TouchButton.Frag);
            yield return Wait(() => Player.InThrow == GrenadeKind.Frag && !g.Armed(HandSide.Left) && g.Holds(HandSide.Left), 3f, "sortie");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, VRFPS.Combat.ThrownGrenade.All.Count);
            yield return Tap(TouchButton.Fire);
            yield return Wait(() => Player.PinOut, 2f, "goupille ôtée");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, VRFPS.Combat.ThrownGrenade.All.Count, "pas encore lancée");
            yield return Tap(TouchButton.Fire);
            yield return Wait(() => VRFPS.Combat.ThrownGrenade.All.Count == 1, 2f, "lancée");
            yield return Wait(() => !Player.Busy, 3f, "fini");
            Assert.IsNull(Player.InThrow);
        }

        /// <summary>Même rechargement que sur PC : le doigt sort le chargeur, en glisse un autre, tire la culasse.</summary>
        [UnityTest]
        public IEnumerator Reload_WithAFinger_StepByStep([Values(TouchButton.BackLeft, TouchButton.Thigh)] TouchButton slot)
        {
            yield return Tap(slot);
            yield return Wait(() => Loadout.SoleItem.HasValue && !Player.Busy, 6f, "arme en main : " + Player.Toast);
            for (int i = 0; i < 4 && Loadout.Inventory.Get(Loadout.SoleItem.Value).Mode == FireMode.Safe; i++) yield return Tap(TouchButton.Mode);
            var old = Chamber.Inserted;
            var gun = PlayerAvatar.Local.GetComponent<WeaponRig>().Current.transform;
            float h = Screen.height;
            yield return Tap(TouchButton.Reload);
            yield return Wait(() => Player.Step == ReloadStep.TakeOut, 2f, "arme inclinée");
            yield return new WaitForSeconds(0.3f);
            Assert.Less((Quaternion.Inverse(Player.Eye.rotation) * gun.forward).x, -0.4f, "inclinée comme sur PC");
            var mag = Player.StepRect().Value.center;
            yield return Slide(mag, mag + new Vector2(0f, h * 0.25f));
            yield return Wait(() => Player.Step == ReloadStep.Insert, 3f, "chargeur sorti : " + Player.Toast);
            yield return Tap(TouchButton.Thigh); // FERMER
            yield return Wait(() => !Player.Reloading && !Player.Busy, 4f, "fermé par son bouton");
            Assert.AreEqual(old, Chamber.Inserted, "fermé là : il est revenu dans l'arme, rien de perdu");
            yield return Tap(TouchButton.Reload);
            yield return Wait(() => Player.Step == ReloadStep.TakeOut, 2f, "rouvert");
            yield return new WaitForSeconds(0.3f);
            mag = Player.StepRect().Value.center;
            yield return Slide(mag, mag + new Vector2(0f, h * 0.25f));
            yield return Wait(() => Player.HeldMagRect().HasValue, 2f, "en main, ses balles se voient");
            yield return new WaitForSeconds(0.3f);
            yield return Slide(DesktopPlayer.StockRect(0, Player.Stock().Count, Screen.width, h).center, Player.StepRect().Value.center);
            yield return Wait(() => !Chamber.Inserted.IsNone && Chamber.Inserted != old, 3f, "chargeur neuf : " + Player.Toast);
            if (!Chamber.ReadyToFire)
            {
                yield return Wait(() => Player.Step == ReloadStep.Action, 2f, "culasse à tirer");
                yield return new WaitForSeconds(0.4f);
                var at = Player.StepRect().Value.center;
                var back = Camera.main.WorldToScreenPoint(gun.position - gun.forward * 0.1f) - Camera.main.WorldToScreenPoint(gun.position);
                yield return Slide(at, at + new Vector2(back.x, -back.y).normalized * (h * 0.2f));
            }
            yield return Wait(() => !Player.Reloading && !Player.Busy, 5f, "fini : " + Player.Step + " " + Player.Toast);
            Assert.IsTrue(Chamber.ReadyToFire, "prêt à tirer");
        }

        /// <summary>Viseur et inventaire s'ouvrent par leur bouton et se ferment par FERMER ; le pouce gauche marche pendant ce temps.</summary>
        [UnityTest]
        public IEnumerator OpticAndBag_OpenAndClose_WhileTheLeftThumbWalks()
        {
            yield return Tap(TouchButton.Thigh);
            yield return Wait(() => Loadout.SoleItem.HasValue && !Player.Busy, 6f, "pistolet");
            yield return Tap(TouchButton.Optic);
            Assert.IsTrue(Player.Inspecting);
            _id++;
            var thumb = new Vector2(Screen.width * 0.12f, Screen.height * 0.3f);
            Send(TouchPhase.Began, thumb);
            yield return null; yield return null;
            Send(TouchPhase.Moved, thumb + Vector2.up * Screen.height * TouchPad.StickReach);
            yield return null; yield return null;
            Assert.Greater(Player.Move.y, 0.5f, "il marche");
            Send(TouchPhase.Ended, thumb);
            yield return null; yield return null;
            Assert.AreEqual(Vector2.zero, Player.Move);
            yield return Tap(TouchButton.Thigh); // FERMER
            Assert.IsFalse(Player.Inspecting);
            yield return Tap(TouchButton.Bag);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Player.Bagging);
            yield return Tap(TouchButton.Thigh);
            yield return Wait(() => !Player.Bagging && !Player.Busy, 3f, "sac fermé");
        }

        /// <summary>
        /// Pouce levé et doigt posé ailleurs dans la même image : l'écran réutilise la place du pouce et ne dit jamais qu'il s'est levé.
        /// Le manche ne doit pas rester coincé, ni le nouvel appui se perdre.
        /// </summary>
        [UnityTest]
        public IEnumerator ThumbLiftedWhileAnotherFingerLands_DoesNotLeaveTheStickStuck()
        {
            // TIRER n'est à l'écran qu'une arme en main.
            Assert.IsTrue(_touch.Pad.Hidden(TouchButton.Fire), "mains vides");
            yield return Tap(TouchButton.BackLeft);
            yield return Wait(() => Loadout.SoleItem.HasValue && !Player.Busy && !_touch.Pad.Hidden(TouchButton.Fire), 6f, "arme en main : " + Player.Toast);
            var thumb = new Vector2(Screen.width * 0.2f, Screen.height * 0.3f);
            var side = Vector2.right * Screen.height * TouchPad.StickReach;
            for (int round = 0; round < 2; round++)
            {
                _id++;
                Send(TouchPhase.Began, thumb);
                yield return null; yield return null;
                Send(TouchPhase.Moved, thumb + side);
                yield return null; yield return null;
                Assert.Greater(Player.Move.x, 0.5f, "il marche de côté, passage " + round);
                Send(TouchPhase.Ended, thumb + side);
                _id++;
                Send(TouchPhase.Began, At(TouchButton.Fire));
                yield return null; yield return null;
                Assert.AreEqual(Vector2.zero, Player.Move, "le pouce est levé");
                Assert.IsTrue(_touch.Pad.Fire, "l'appui sur TIRER compte");
                Send(TouchPhase.Ended, At(TouchButton.Fire));
                yield return null; yield return null;
                Assert.IsFalse(_touch.Pad.Fire);
            }
        }

        /// <summary>Le téléphone qui rame longtemps allège ses ombres ; un chargement ou un court ralenti, non.</summary>
        [Test]
        public void SlowPhone_LightensShadows_OnlyWhenItLasts()
        {
            var guard = new GameObject("garde").AddComponent<PhoneSmoothness>();
            guard.enabled = false;
            bool Runs(float dt, float seconds) { for (float t = 0f; t < seconds; t += dt) if (guard.Step(dt)) return true; return false; }
            Assert.IsFalse(Runs(1f / 60f, 20f), "fluide");
            Assert.IsFalse(guard.Step(2f), "chargement");
            Assert.IsFalse(Runs(1f / 25f, 4f), "court ralenti");
            Assert.IsFalse(Runs(1f / 60f, 5f), "fluide à nouveau");
            Assert.IsTrue(Runs(1f / 25f, 9f), "il rame");
            UnityEngine.Object.Destroy(guard.gameObject);
        }

        /// <summary>Appui plus court qu'une image (téléphone qui rame) : il compte une fois.</summary>
        [UnityTest]
        public IEnumerator TapShorterThanAFrame_CountsOnce()
        {
            _id++;
            Send(TouchPhase.Began, At(TouchButton.Crouch));
            Send(TouchPhase.Ended, At(TouchButton.Crouch));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(Player.Crouch);
        }
    }
}
