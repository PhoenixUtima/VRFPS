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
        public IEnumerator Run_GoesTwiceAsFast_ButNotWhileAiming()
        {
            var loco = _p.GetComponentInChildren<VRFPS.Player.RigLocomotion>();
            _p.Look(new Vector2(-90f, 0f)); // le long du stand, dos au râtelier
            _p.Move = Vector2.up;
            _p.Sprint = true;
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(loco.Running);
            var from = _p.transform.position;
            float t0 = Time.time;
            yield return new WaitForSeconds(0.25f);
            float speed = Vector3.ProjectOnPlane(_p.transform.position - from, Vector3.up).magnitude / (Time.time - t0);
            Assert.AreEqual(RunRules.Run, speed, 0.4f);
            _p.Aim = true;
            yield return null; yield return null;
            Assert.IsFalse(loco.Running, "en visant, on marche");
            _p.Aim = _p.Sprint = false;
            _p.Move = Vector2.zero;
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
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W, Key.Digit3, Key.LeftShift));
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(100f, 0f) }.WithButton(MouseButton.Right));
                InputSystem.Update();
                float yaw = _p.Eye.rotation.eulerAngles.y;
                Assert.IsTrue(keys.wKey.isPressed, "clavier de test lu");
                controls.Read(keys, mouse);
                Assert.AreEqual(Vector2.up, _p.Move);
                Assert.IsTrue(_p.Sprint, "Maj : court");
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

        /// <summary>Fusil de précision prêt à tirer, regard au-dessus des écrans.</summary>
        IEnumerator SniperReady()
        {
            yield return Draw(WeaponId.Sniper);
            _p.Look(new Vector2(0f, 20f));
            yield return new WaitForSeconds(0.2f);
            yield return MakeReady();
        }

        [UnityTest]
        public IEnumerator Sniper_BoltWorksItself_WithoutLeavingTheSight()
        {
            yield return SniperReady();
            _p.Aim = true;
            yield return new WaitForSeconds(0.6f);
            yield return Click();
            float least = 1f;
            yield return Wait(() => { least = Mathf.Min(least, _p.Aiming); return Chamber.ReadyToFire && !_p.Busy; }, 5f, "réarmé en joue");
            Assert.Greater(least, 0.99f, "reste en joue pendant le verrou");
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "main de soutien revenue");
        }

        [UnityTest]
        public IEnumerator Sniper_BoltWorksItself_WhileTurningAndWalking([Values(false, true)] bool aim)
        {
            yield return SniperReady();
            _p.Aim = aim;
            yield return new WaitForSeconds(0.4f);
            for (int shot = 0; shot < 3; shot++)
            {
                yield return Click();
                int gestures = 0;
                bool was = false;
                float t = 0f;
                yield return Wait(() =>
                {
                    t += Time.deltaTime;
                    _p.Look(new Vector2(240f * Time.deltaTime, 0f));
                    _p.Move = new Vector2(Mathf.Sin(t * 6f), 0f);
                    if (_p.Busy && !was) gestures++;
                    was = _p.Busy;
                    return Chamber.ReadyToFire && !_p.Busy;
                }, 5f, "réarmé en bougeant (" + _p.Toast + ")");
                _p.Move = Vector2.zero;
                Assert.AreEqual(1, gestures, "un seul geste par tir : " + _p.Toast);
            }
        }

        [UnityTest]
        public IEnumerator Sniper_HandTaken_BoltWaits_ThenWorks()
        {
            yield return SniperReady();
            yield return Do(_p.RemoveOptic); // le viseur occupe la main libre
            yield return Click();
            int gestures = 0;
            bool was = false;
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                if (_p.Busy && !was) gestures++;
                was = _p.Busy;
                yield return null;
            }
            Assert.IsTrue(Chamber.Spent, "main prise : pas de verrou");
            Assert.LessOrEqual(gestures, 1, "ne recommence pas sans fin");
            yield return Do(_p.Interact); // remonte le viseur
            yield return Wait(() => Chamber.ReadyToFire, 4f, "verrou manœuvré une fois la main libre (" + _p.Toast + ")");
        }

        [UnityTest]
        public IEnumerator Sniper_KeyDuringTheBolt_IsNotLost()
        {
            yield return SniperReady();
            var gun = Item;
            yield return Click();
            yield return Wait(() => _p.Busy, 2f, "verrou commencé");
            yield return new WaitForSeconds(0.1f);
            _p.Slot(WeaponLocation.Thigh);
            yield return Wait(() => _loadout.SoleModel == WeaponId.Pistol, 6f, "pistolet demandé pendant le verrou (" + _p.Toast + ")");
            Assert.IsTrue(_mags.Mirror.Chamber(gun).ReadyToFire, "le verrou a fini avant");
        }

        /// <summary>Contre une séparation, le râtelier ou l'armoire : l'arme se relève, elle n'entre jamais dans le joueur.</summary>
        [UnityTest]
        public IEnumerator NearAnObstacle_WeaponRises_InsteadOfEnteringTheBody([Values(WeaponId.Rifle, WeaponId.Sniper)] WeaponId model)
        {
            yield return Draw(model);
            var rig = PlayerAvatar.Local.GetComponent<WeaponRig>();
            var start = _p.transform.position;
            // (x, z depuis le départ, cap, inclinaison) : là où l'arme reculait de 24 à 34 cm avant la correction.
            var spots = new[]
            {
                new Vector4(-1.4f, 2.4f, 270f, 35f), new Vector4(-2.2f, 2.4f, 45f, 0f), new Vector4(0.2f, -0.8f, 135f, 0f),
                new Vector4(0.6f, 0.4f, 90f, 35f), new Vector4(0.6f, 2.4f, 90f, 35f), new Vector4(-1f, 2.4f, 270f, 0f),
            };
            foreach (var aim in new[] { false, true })
            foreach (var s in spots)
            {
                yield return GoTo(start + new Vector3(s.x, 0f, s.y), start + new Vector3(s.x, 1.65f, s.y) + Vector3.forward);
                _p.Aim = aim;
                _p.LookAt(_p.Eye.position + Quaternion.Euler(s.w, s.z, 0f) * Vector3.forward * 5f);
                for (float t = 0f; t < 0.5f; t += Time.deltaTime)
                {
                    yield return null;
                    Assert.LessOrEqual(rig.WallPush, DesktopPlayer.MaxWallPush + 0.001f, "recul borné " + s);
                }
                Assert.Less(rig.WallPush, 0.06f, "arme dégagée, ou presque dans un coin de 30 cm " + s + (aim ? " en joue" : ""));
                Assert.Greater(Vector3.Dot(View.GripPoint.position - _p.Eye.position, Quaternion.Euler(0f, s.z, 0f) * Vector3.forward), 0.12f, "poignée devant le corps " + s);
            }
            _p.Aim = false;
            yield return GoTo(start, start + new Vector3(0f, 2.2f, 5f));
            yield return new WaitForSeconds(0.4f);
            Assert.Less(Vector3.Angle(View.Muzzle.forward, _p.LookPoint() - View.Muzzle.position), 1.5f, "redescend quand il y a la place");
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

        /// <summary>Arme vue de près : un clic sur le viseur le range, un clic sur sa case le remonte.</summary>
        [UnityTest]
        public IEnumerator Inspect_ClickTheOptic_ThenTheOneInTheBag()
        {
            yield return Draw(WeaponId.Sniper);
            var optic = _loadout.Inventory.Get(Item).Optic;
            _p.Inspect();
            Assert.IsTrue(_p.Inspecting);
            yield return new WaitForSeconds(0.6f);
            var cam = Camera.main;
            float w = cam.pixelWidth, h = cam.pixelHeight;
            var gun = _loadout.GetComponent<WeaponRig>().Current.transform;
            Assert.Less(Mathf.Abs(Vector3.Dot(gun.forward, _p.Eye.rotation * Vector3.forward)), 0.2f, "de profil");
            var at = _p.MountedRect();
            Assert.IsTrue(at.HasValue && new Rect(0f, 0f, w, h).Contains(at.Value.center), "viseur à l'écran");
            _p.ClickInspect(at.Value.center, w, h);
            yield return null;
            Assert.AreEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "rangé : " + _p.Toast);
            var choices = _p.InspectChoices();
            int i = choices.FindIndex(c => c.optic == optic);
            Assert.GreaterOrEqual(i, 0, "dans l'inventaire");
            _p.ClickInspect(DesktopPlayer.ChoiceRect(i, choices.Count, w, h).center, w, h);
            yield return null;
            Assert.AreEqual(optic, _loadout.Inventory.Get(Item).Optic, "remonté");
            _p.Inspect();
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Vector3.Dot(gun.forward, _p.Eye.rotation * Vector3.forward), 0.9f, "reprise en main");
        }

        /// <summary>Mains vides, regard au sol : les mains restent devant soi, poignets droits.</summary>
        [UnityTest]
        public IEnumerator EmptyHands_LookingDown_StayInFront()
        {
            _p.Look(new Vector2(0f, -80f));
            yield return new WaitForSeconds(0.4f);
            foreach (var side in new[] { HandSide.Left, HandSide.Right })
            {
                var hand = _loadout.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>().First(v => v.Side == side).transform; // le gant affiché
                var ahead = Vector3.ProjectOnPlane(_p.Eye.rotation * Vector3.up, Vector3.up).normalized;
                Assert.Greater(Vector3.Dot(hand.position - _p.Eye.position, ahead), 0.15f, "devant la poitrine");
                Assert.Greater(Vector3.Angle(hand.forward, Vector3.down), 50f, "pas vers le sol");
                Assert.Greater(Vector3.Dot(hand.forward, ahead), 0.7f, "doigts vers l'avant");
            }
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
