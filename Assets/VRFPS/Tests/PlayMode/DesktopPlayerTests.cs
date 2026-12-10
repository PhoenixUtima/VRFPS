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
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Joueur clavier-souris dans la vraie scène, en hôte : chaque touche passe par les vraies mains, les vrais étuis,
    /// les vrais chargeurs. Les tests appellent les commandes de <see cref="DesktopPlayer"/>, pas le clavier.
    /// </summary>
    public class DesktopPlayerTests
    {
        const string SceneName = "Range";
        DesktopPlayer _p;
        PlayerLoadout _loadout;
        PlayerMagazines _mags;

        [UnitySetUp]
        public IEnumerator LoadRange()
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => (_p = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>()) && _p.Ready, 10f, "joueur clavier prêt");
            _loadout = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            _mags = PlayerAvatar.Local.GetComponent<PlayerMagazines>();
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            var nm = NetworkManager.Singleton;
            if (nm)
            {
                nm.Shutdown();
                yield return Wait(() => !nm.ShutdownInProgress && !nm.IsListening, 5f, "arrêt du réseau");
                UnityEngine.Object.Destroy(nm.gameObject);
            }
            yield return SceneManager.UnloadSceneAsync(SceneName);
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

        IEnumerator Idle(float timeout = 12f) => Wait(() => !_p.Busy, timeout, "fin du geste (" + _p.Toast + ")");

        IEnumerator Do(Action command)
        {
            command();
            yield return null;
            yield return Idle();
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator Click()
        {
            _p.Fire = true;
            yield return null;
            yield return null;
            _p.Fire = false;
            yield return null;
        }

        WeaponView View => PlayerAvatar.Local.GetComponent<WeaponRig>().Current;
        ItemId Item => _loadout.SoleItem.Value;
        ChamberState Chamber => _mags.Mirror.Chamber(Item);
        int Rounds => _mags.Mirror.LoadedRounds(Item);

        WeaponLocation HolsterOf(WeaponId model) =>
            new[] { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh }
                .First(l => _loadout.Inventory.At(l) is ItemId i && _loadout.Inventory.Get(i).Model == model);

        IEnumerator Draw(WeaponId model)
        {
            var from = HolsterOf(model);
            yield return Do(() => _p.Slot(from));
            Assert.AreEqual(model, _loadout.SoleModel, "dégainé : " + _p.Toast);
        }

        /// <summary>Prêt à tirer, hors sécurité.</summary>
        IEnumerator MakeReady()
        {
            for (int i = 0; i < 4 && _loadout.Inventory.Get(Item).Mode == FireMode.Safe; i++) { _p.FireMode(); yield return null; }
            if (!Chamber.ReadyToFire) yield return Do(_p.Cycle);
            Assert.IsTrue(Chamber.ReadyToFire, "armé : " + _p.Toast);
        }

        [UnityTest]
        public IEnumerator Standing_EyesAtHeadHeight_AndWalks()
        {
            Assert.AreEqual(DesktopPlayer.StandingEyes, _p.Eye.position.y - _p.transform.position.y, 0.02f);
            var from = _p.transform.position;
            _p.Look(new Vector2(90f, 0f));
            _p.Move = Vector2.up;
            yield return new WaitForSeconds(0.5f);
            _p.Move = Vector2.zero;
            var moved = Vector3.ProjectOnPlane(_p.transform.position - from, Vector3.up);
            Assert.Greater(moved.magnitude, 0.5f);
            Assert.Less(Vector3.Angle(moved, _p.Eye.rotation * Vector3.forward), 10f, "avance là où il regarde");
            _p.Crouch = true;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(DesktopPlayer.CrouchedEyes, _p.Eye.position.y - _p.transform.position.y, 0.02f);
        }

        [UnityTest]
        public IEnumerator Keys_DriveThePlayer()
        {
            var controls = _p.GetComponent<DesktopControls>();
            var keys = InputSystem.AddDevice<Keyboard>("clavier de test");
            var mouse = InputSystem.AddDevice<Mouse>("souris de test");
            // Tests en arrière-plan : sans cela, Unity ignore le clavier d'une fenêtre qui n'a pas le focus.
            var background = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keys);
            InputSystem.EnableDevice(mouse);
            try
            {
                var from = HolsterOf(WeaponId.Pistol);
                Assert.AreEqual(WeaponLocation.Thigh, from);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W, Key.Digit3));
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(100f, 0f) }.WithButton(MouseButton.Right));
                InputSystem.Update();
                float yaw = _p.Eye.rotation.eulerAngles.y;
                Assert.IsTrue(keys.wKey.isPressed, "clavier de test lu");
                controls.Read(keys, mouse);
                Assert.AreEqual(Vector2.up, _p.Move);
                Assert.IsTrue(_p.Aim);
                Assert.IsFalse(_p.Fire);
                Assert.IsTrue(_p.Busy, "3 : dégaine");
                yield return null;
                Assert.Greater(Mathf.DeltaAngle(yaw, _p.Eye.rotation.eulerAngles.y), 3f, "souris à droite : regarde à droite");
                _p.Move = Vector2.zero;
                yield return Idle();
                Assert.AreEqual(WeaponId.Pistol, _loadout.SoleModel);
            }
            finally
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator Draw_TwoHands_PointsAtTheCrosshair_ThenStows([Values(WeaponId.Rifle, WeaponId.Sniper, WeaponId.Pistol)] WeaponId model)
        {
            var from = HolsterOf(model);
            yield return Draw(model);
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "main de soutien");
            var muzzle = View.Muzzle;
            Assert.Less(Vector3.Angle(muzzle.forward, _p.LookPoint() - muzzle.position), 1.5f, "bouche vers le réticule");
            yield return Do(() => _p.Slot(from));
            Assert.IsNull(_loadout.SoleItem, "rangé : " + _p.Toast);
            Assert.IsTrue(_loadout.Inventory.At(from).HasValue, "dans le même étui");
        }

        [UnityTest]
        public IEnumerator Aim_PutsTheEyeBehindTheSight([Values(WeaponId.Rifle, WeaponId.Sniper, WeaponId.Pistol)] WeaponId model)
        {
            yield return Draw(model);
            _p.Aim = true;
            yield return new WaitForSeconds(0.6f);
            var rig = PlayerAvatar.Local.GetComponent<WeaponRig>();
            Assert.IsTrue(rig.SightLine(View, out var point, out var forward));
            Assert.Less(Vector3.Angle(forward, _p.Eye.rotation * Vector3.forward), 1f, "ligne de visée = regard");
            Assert.Less(Vector3.Cross(point - _p.Eye.position, forward).magnitude, 0.008f, "œil dans l'axe");
            Assert.AreEqual(Item, rig.Aimed, "le jeu le voit en joue");
        }

        [UnityTest]
        public IEnumerator Shoots_ThenReloads([Values(WeaponId.Rifle, WeaponId.Sniper, WeaponId.Pistol)] WeaponId model)
        {
            yield return Draw(model);
            _p.Look(new Vector2(0f, 20f)); // au-dessus des écrans
            yield return new WaitForSeconds(0.2f);
            yield return MakeReady();
            var mode = _loadout.Inventory.Get(Item).Mode;
            int before = Rounds + 1;
            yield return Click();
            yield return new WaitForSeconds(0.3f);
            yield return Idle();
            yield return Wait(() => Chamber.ReadyToFire, 4f, "réarmé tout seul (" + _p.Toast + ")");
            yield return Idle();
            Assert.AreEqual(before - 1, Rounds + 1, "une balle partie");
            yield return Do(_p.Reload);
            Assert.IsTrue(Chamber.ReadyToFire, "prêt : " + _p.Toast);
            Assert.AreEqual(WeaponCatalog.Get(model).MagazineSize, Rounds, "chargeur plein : " + _p.Toast);
            Assert.AreEqual(mode, _loadout.Inventory.Get(Item).Mode, "mode de tir rendu");
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "main de soutien revenue");
        }

        [UnityTest]
        public IEnumerator EmptyMagazine_ReloadsAndReleasesTheBolt()
        {
            yield return Draw(WeaponId.Pistol);
            _p.Look(new Vector2(0f, 20f));
            yield return new WaitForSeconds(0.2f);
            yield return MakeReady();
            for (int i = 0; i < 20 && Chamber.ReadyToFire; i++)
            {
                yield return Click();
                yield return new WaitForSeconds(0.2f);
            }
            Assert.AreEqual(0, Rounds);
            Assert.IsTrue(Chamber.BoltLocked, "culasse à l'arrière");
            yield return Do(_p.Reload);
            Assert.IsTrue(Chamber.ReadyToFire, "prêt : " + _p.Toast);
            Assert.Greater(Rounds, 0);
        }

        IEnumerator GoTo(Vector3 feet, Vector3 look)
        {
            var body = _p.GetComponent<CharacterController>();
            body.enabled = false;
            _p.transform.position = new Vector3(feet.x, _p.transform.position.y, feet.z);
            body.enabled = true;
            yield return null;
            _p.LookAt(look);
            yield return null;
        }

        IEnumerator TakeShotgun()
        {
            var rack = WeaponRack.All.First(r => r.gameObject.scene.name == SceneName);
            var slot = rack.Slots[(int)WeaponId.Shotgun].position;
            yield return Do(_p.Interact); // rien devant : sans effet
            foreach (var l in new[] { WeaponLocation.BackRight })
            {
                yield return Do(() => _p.Slot(l)); // libère un étui
                yield return Do(_p.Drop);
            }
            yield return GoTo(slot - rack.transform.forward * 0.9f, slot);
            yield return Do(_p.Interact);
            Assert.AreEqual(WeaponId.Shotgun, _loadout.SoleModel, "pris au râtelier : " + _p.Toast);
        }

        [UnityTest]
        public IEnumerator Shotgun_FromTheRack_PumpsAndLoads()
        {
            yield return TakeShotgun();
            _p.Look(new Vector2(180f, 40f));
            yield return new WaitForSeconds(0.3f);
            yield return MakeReady();
            int tube = Chamber.TubeRounds;
            yield return Click();
            yield return new WaitForSeconds(0.4f);
            yield return Idle();
            Assert.IsTrue(Chamber.ReadyToFire, "pompé tout seul : " + _p.Toast);
            Assert.AreEqual(tube - 1, Chamber.TubeRounds);
            yield return Do(_p.Reload);
            Assert.AreEqual(MagazineLedger.TubeCapacity(WeaponId.Shotgun), Chamber.TubeRounds, "tube plein : " + _p.Toast);
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded);
        }

        [UnityTest]
        public IEnumerator Drop_ThenPickUpFromTheFloor()
        {
            yield return Draw(WeaponId.Rifle);
            var item = Item;
            yield return Do(_p.Drop);
            Assert.IsNull(_loadout.SoleItem);
            yield return new WaitForSeconds(1.5f); // posée au sol
            var dropped = DroppedWeapon.On(NetworkManager.Singleton).First(w => w.Item == item);
            _p.LookAt(dropped.View.GripPoint.position);
            yield return Do(_p.Interact);
            Assert.AreEqual(item, _loadout.SoleItem, "ramassée : " + _p.Toast);
        }

        [UnityTest]
        public IEnumerator Optic_TakenOff_ThenMountedBack()
        {
            yield return Draw(WeaponId.Sniper);
            var optic = _loadout.Inventory.Get(Item).Optic;
            Assert.AreNotEqual(Optic.None, optic);
            yield return Do(_p.RemoveOptic);
            Assert.AreEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "retiré : " + _p.Toast);
            yield return Do(_p.Interact);
            Assert.AreEqual(optic, _loadout.Inventory.Get(Item).Optic, "remonté : " + _p.Toast);
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded);
        }

        [UnityTest]
        public IEnumerator Optic_FromTheLocker_GoesOnTheRail()
        {
            yield return Draw(WeaponId.Rifle);
            yield return Do(_p.RemoveOptic);
            yield return Do(_p.Drop); // tout lâcher
            var locker = OpticLocker.All.First(l => l.gameObject.scene.name == SceneName);
            yield return Do(() => _p.Slot(HolsterOf(WeaponId.Sniper)));
            yield return Do(() => _p.Slot(WeaponLocation.BackLeft));
            var rifle = DroppedWeapon.On(NetworkManager.Singleton).First(w => w.Id == WeaponId.Rifle);
            _p.LookAt(rifle.View.GripPoint.position);
            yield return Do(_p.Interact);
            Assert.AreEqual(WeaponId.Rifle, _loadout.SoleModel, "ramassé : " + _p.Toast);
            var slot = locker.Slots[(int)Optic.Holo - 1].position;
            yield return GoTo(slot - locker.transform.forward * 0.9f, slot);
            yield return Do(_p.Interact);
            yield return Do(_p.Interact);
            Assert.AreNotEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "monté : " + _p.Toast);
        }

        [UnityTest]
        public IEnumerator Menu_OpensInFront_AndAClickPressesItsButton([Values(false, true)] bool armed)
        {
            if (armed) yield return Draw(WeaponId.Rifle);
            var tablet = PlayerAvatar.Local.GetComponent<VRFPS.Player.MenuHands>();
            _p.Menu();
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(tablet.Tablet.IsOpen);
            // Le bouton qui ferme la tablette : le seul effet visible de n'importe quelle page.
            var close = tablet.Tablet.ButtonCenter(new TabletButton(TabletButtonKind.Close, 0));
            _p.LookAt(close);
            yield return new WaitForSeconds(0.3f);
            yield return Click();
            yield return null;
            Assert.IsFalse(tablet.Tablet.IsOpen, "le clic ferme la tablette");
        }
    }
}
