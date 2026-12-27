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
            _p.Look(new Vector2(-90f, 0f)); // le long du stand : passage libre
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

        /// <summary>Rendu caméra : plein en jeu, éteint quand on montre des objets à la souris (l'image courbée fausserait le pointeur).</summary>
        [UnityTest]
        public IEnumerator FilmLook_On_ExceptWhilePointing()
        {
            var film = _p.GetComponent<FilmLook>();
            Assert.IsTrue(film, "posé avec le joueur clavier, jamais au casque");
            yield return Wait(() => film.Weight == 1f, 2f, "rendu caméra");
            Assert.AreEqual(0f, film.Pain, "léger tant qu'il va bien");
            yield return Do(() => _p.Slot(HolsterOf(WeaponId.Rifle)));
            _p.ReloadByHand();
            yield return Wait(() => _p.Pointing, 3f, "rechargement à la main");
            yield return Wait(() => film.Weight == 0f, 2f, "image nette pour pointer");
            _p.StopReload();
            yield return Wait(() => film.Weight == 1f, 6f, "retour du rendu caméra");
        }

        /// <summary>En joue, l'image se resserre ; la caméra portée penche dans les virages sans déplacer le point visé.</summary>
        [UnityTest]
        public IEnumerator Aiming_NarrowsTheView_AndLeaningKeepsTheAim()
        {
            var cam = Camera.main;
            yield return Do(() => _p.Slot(HolsterOf(WeaponId.Rifle)));
            yield return Wait(() => Mathf.Abs(cam.fieldOfView - DesktopPlayer.FilmFov) < 0.1f, 2f, "champ au repos");
            var ahead = _p.Eye.rotation * Vector3.forward;
            _p.Move = Vector2.right;
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(Vector3.Angle(_p.Eye.rotation * Vector3.up, Quaternion.LookRotation(ahead) * Vector3.up), 0.8f, "la vue penche");
            Assert.Less(Vector3.Angle(ahead, _p.Eye.rotation * Vector3.forward), 0.05f, "le point visé ne bouge pas");
            _p.Move = Vector2.zero;
            _p.Aim = true;
            yield return Wait(() => cam.fieldOfView < DesktopPlayer.SightFov + 0.1f, 2f, "champ en joue");
            _p.Aim = false;
            yield return Wait(() => Mathf.Abs(cam.fieldOfView - DesktopPlayer.FilmFov) < 0.1f, 2f, "champ rendu");
        }

        /// <summary>Même touche : un appui accroupit, tenue elle allonge, un appui relève ; un mur derrière l'en empêche.</summary>
        [UnityTest]
        public IEnumerator Prone_HoldTheCrouchKey_Crawl_ShootAndReload_StandUp()
        {
            float Height() => _p.Eye.position.y - _p.transform.position.y;
            IEnumerator Press(float seconds)
            {
                _p.CrouchKey(true, true);
                for (float t = Time.time; Time.time < t + seconds;) { yield return null; _p.CrouchKey(false, true); }
                _p.CrouchKey(false, false);
            }
            var rig = PlayerAvatar.Local.GetComponent<HolsterRig>();
            var body = PlayerAvatar.Local.GetComponent<PlayerBody>();
            yield return Draw(WeaponId.Rifle);
            yield return MakeReady();
            var cc = UnityEngine.Object.FindAnyObjectByType<CharacterController>(); // au large, derrière lui rien
            cc.enabled = false;
            cc.transform.position += new Vector3(0f, 0.05f, 14f);
            cc.enabled = true;
            yield return new WaitForSeconds(0.3f);
            yield return Press(0.1f);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(_p.Crouch && !_p.Prone, "accroupi");
            yield return Press(0.1f);
            Assert.IsFalse(_p.Crouch, "debout");
            yield return Press(DesktopPlayer.ProneHold + 0.15f);
            Assert.IsTrue(_p.Prone, "allongé : " + _p.Toast);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(DesktopPlayer.ProneEyes, Height(), 0.05f);
            Assert.AreEqual(1f, rig.Lying.Amount, 1e-3f);
            Assert.Less(body.Pose.Pelvis.position.y - _p.transform.position.y, 0.35f, "bassin au sol");
            Assert.Greater(Vector3.Dot(_p.Eye.position - body.Pose.LeftLeg.Ankle, _p.Eye.rotation * Vector3.forward), 1f, "les pieds derrière");
            var life = PlayerAvatar.Local.GetComponent<VRFPS.Combat.PlayerHealth>();
            Assert.Less(Vector3.Angle(life.Lying, body.Pose.LeftLeg.Ankle - _p.Eye.position), 25f, "les tirs le trouvent où il est");
            var from = _p.transform.position;
            _p.Sprint = true;
            _p.Move = Vector2.up;
            yield return new WaitForSeconds(1f);
            _p.Move = Vector2.zero;
            _p.Sprint = false;
            Assert.That(Vector3.Distance(from, _p.transform.position), Is.InRange(0.3f, 1.1f), "il rampe");
            int rounds = Rounds;
            yield return Click();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(rounds - 1, Rounds, "il tire : " + _p.Toast);
            yield return Do(_p.Reload);
            Assert.Greater(Rounds, rounds - 1, "il recharge : " + _p.Toast);
            _p.Peek = 1;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, _p.Peeking, 0.01f, "couché, on ne se penche pas");
            _p.Peek = 0;
            yield return Press(0.1f);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(DesktopPlayer.StandingEyes, Height(), 0.05f, "debout d'un appui");
            Assert.AreEqual(0f, rig.Lying.Amount, 1e-3f);

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(3f, 3f, 0.1f);
            wall.transform.position = _p.transform.position - Vector3.ProjectOnPlane(_p.Eye.rotation * Vector3.forward, Vector3.up).normalized * 0.7f + Vector3.up * 1.4f;
            wall.transform.rotation = Quaternion.Euler(0f, _p.Eye.rotation.eulerAngles.y, 0f);
            Physics.SyncTransforms();
            yield return Press(DesktopPlayer.ProneHold + 0.15f);
            Assert.IsFalse(_p.Prone, "un mur derrière");
            Assert.IsTrue(_p.Crouch, "il reste accroupi");
            UnityEngine.Object.Destroy(wall);
        }

        /// <summary>Penché : la tête va de côté, les pieds restent, les autres le sauront ; courir redresse, un mur arrête.</summary>
        /// <summary>L'entraînement entier, avec les vrais gestes : chaque consigne se valide d'elle-même.</summary>
        [UnityTest]
        public IEnumerator Training_EveryStep_IsDoable()
        {
            var t = Training.Begin();
            IEnumerator Next(LessonStep from) => Wait(() => t.Lesson.Step > from, 12f, "étape " + from + " (" + _p.Toast + ")");
            Assert.AreEqual(LessonStep.Look, t.Lesson.Step);
            StringAssert.Contains("marcher", t.Words().line);
            _p.Move = Vector2.up;
            for (int i = 0; i < 45; i++) { _p.Look(new Vector2(-2f, 0f)); yield return null; } // le long du stand : la place de courir
            yield return Next(LessonStep.Look);
            _p.Sprint = true;
            yield return Next(LessonStep.Run);
            _p.Sprint = false;
            _p.Move = Vector2.zero;
            _p.CrouchKey(true, true);
            yield return null;
            _p.CrouchKey(false, false);
            yield return Next(LessonStep.Crouch);
            _p.LieDown();
            yield return Next(LessonStep.Prone);
            for (int i = 0; i < 2 && (_p.Prone || _p.Crouch); i++)
            {
                _p.CrouchKey(true, true);
                yield return null;
                _p.CrouchKey(false, false);
                yield return new WaitForSeconds(0.8f);
            }
            yield return Next(LessonStep.Stand);
            _p.Peek = 1;
            yield return Next(LessonStep.Lean);
            _p.Peek = 0;
            yield return Wait(() => _p.MarkedPlaces.Count == 1, 2f, "le râtelier est montré");
            yield return Do(() => _p.Slot(WeaponLocation.BackRight));
            Assert.IsTrue(_p.Armed, _p.Toast);
            yield return Next(LessonStep.Take);
            _p.Aim = true;
            yield return Wait(() => _p.Aiming > 0.95f, 3f, "en joue");
            for (int i = 0; i < Lesson.Shots; i++) { yield return Click(); yield return new WaitForSeconds(0.4f); }
            yield return Next(LessonStep.Shoot);
            _p.Aim = false;
            yield return Do(() => _p.Reload());
            yield return Next(LessonStep.Reload);
            _p.Strike();
            yield return Next(LessonStep.Strike);
            _p.Look(new Vector2(0f, 20f));
            yield return Wait(() => { _p.MarkPlace(); return _p.MarkedPlaces.Count > 0; }, 3f, "lieu signalé");
            yield return Next(LessonStep.Mark);
            t.Lesson.Skip();
            yield return Wait(() => !Training.Current, 2f, "fini");
        }

        [UnityTest]
        public IEnumerator Lean_MovesTheHead_NotTheFeet()
        {
            var rig = PlayerAvatar.Local.GetComponent<HolsterRig>();
            var body = PlayerAvatar.Local.GetComponent<PlayerBody>();
            var cc = UnityEngine.Object.FindAnyObjectByType<CharacterController>();
            yield return new WaitForSeconds(0.3f);
            var eye = _p.Eye.position;
            var feet = body.Pose.LeftLeg.Ankle;
            var center = cc.transform.TransformPoint(cc.center);
            var right = Vector3.ProjectOnPlane(_p.Eye.rotation * Vector3.right, Vector3.up).normalized;
            foreach (int side in new[] { 1, -1 })
            {
                _p.Peek = side;
                yield return new WaitForSeconds(0.6f);
                Assert.AreEqual(DesktopPlayer.LeanOut * side, Vector3.Dot(_p.Eye.position - eye, right), 0.03f, "tête de côté");
                Assert.AreEqual(DesktopPlayer.LeanOut * side, rig.Aside, 0.01f);
                Assert.Less(Vector3.ProjectOnPlane(cc.transform.TransformPoint(cc.center) - center, Vector3.up).magnitude, 0.03f, "corps sur place");
                Assert.Less(Vector3.ProjectOnPlane(body.Pose.LeftLeg.Ankle - feet, Vector3.up).magnitude, 0.12f, "pied sur place");
            }
            _p.Move = Vector2.up;
            _p.Sprint = true;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0f, _p.Peeking, 0.01f, "courir redresse");
            _p.Move = Vector2.zero;
            _p.Sprint = false;
            yield return new WaitForSeconds(0.4f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(0.1f, 3f, 3f);
            wall.transform.SetPositionAndRotation(_p.Eye.position + right * (_p.Peeking * -DesktopPlayer.LeanOut + 0.30f), Quaternion.LookRotation(Vector3.Cross(right, Vector3.up)));
            Physics.SyncTransforms();
            _p.Peek = 1;
            yield return new WaitForSeconds(0.5f);
            // Le mur repousse aussi un peu le corps : seule compte la place gardée devant lui.
            Assert.Less(_p.Peeking, 0.95f, "le mur arrête la tête");
            Assert.Greater(Vector3.Dot(wall.transform.position - _p.Eye.position, right) - 0.05f, 0.13f, "jamais dans le mur");
            UnityEngine.Object.Destroy(wall);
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
            yield return new WaitForSeconds(WeaponWeight.AimSeconds(model) + 0.4f);
            var rig = PlayerAvatar.Local.GetComponent<WeaponRig>();
            Assert.IsTrue(rig.SightLine(View, out var point, out var forward));
            Assert.Less(Vector3.Angle(forward, _p.Eye.rotation * Vector3.forward), 1f, "ligne de visée = regard");
            Assert.Less(Vector3.Cross(point - _p.Eye.position, forward).magnitude, 0.008f, "œil dans l'axe");
            Assert.AreEqual(Item, rig.Aimed, "le jeu le voit en joue");
        }

        /// <summary>Écart (degrés) entre le canon et le regard.</summary>
        float OffAxis()
        {
            PlayerAvatar.Local.GetComponent<WeaponRig>().SightLine(View, out _, out var forward);
            return Vector3.Angle(forward, _p.Eye.rotation * Vector3.forward);
        }

        /// <summary>L'arme a du poids : en joue elle sort de l'axe quand on part et quand on marche, et y revient à l'arrêt.</summary>
        [UnityTest]
        public IEnumerator Aimed_Moving_TheWeaponLagsBehindTheEye_ThenSettles([Values(WeaponId.Rifle, WeaponId.Sniper, WeaponId.Pistol)] WeaponId model)
        {
            yield return Draw(model);
            _p.Look(new Vector2(-90f, 0f)); // le long du stand
            _p.Aim = true;
            yield return new WaitForSeconds(0.9f);
            Assert.Less(OffAxis(), 0.5f, "immobile : alignée");
            _p.Move = Vector2.up;
            float worst = 0f, walking = 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                yield return null;
                worst = Mathf.Max(worst, OffAxis());
                if (t > 0.7f) walking = Mathf.Max(walking, OffAxis());
            }
            Debug.Log($"[poids] {model} : départ {worst:0.00}°, en marchant {walking:0.00}°");
            Assert.That(walking, Is.InRange(0.25f, 2.5f), "bouge avec les pas");
            Assert.Less(worst, 4.5f, "sans tourner, jamais n'importe où");
            Assert.AreEqual(0f, PlayerAvatar.Local.GetComponent<WeaponFiring>().Scatter, 0.01f, "la balle va où pointe le canon");
            _p.Move = Vector2.zero;
            yield return new WaitForSeconds(0.9f);
            Assert.Less(OffAxis(), 0.5f, "arrêté : de nouveau alignée");
        }

        /// <summary>En joue, la touche de course fait presser le pas sans baisser l'arme.</summary>
        [UnityTest]
        public IEnumerator Aimed_WithRunHeld_WalksFaster()
        {
            yield return Draw(WeaponId.Rifle);
            _p.Look(new Vector2(-90f, 0f));
            _p.Aim = true;
            yield return new WaitForSeconds(0.6f);
            var walk = UnityEngine.Object.FindAnyObjectByType<VRFPS.Player.RigLocomotion>();
            Assert.AreEqual(RunRules.Walk, walk.Speed, 0.01f);
            _p.Sprint = true;
            yield return null;
            yield return null;
            Assert.AreEqual(RunRules.AimedHurry, walk.Speed, 0.01f);
            Assert.AreEqual(1f, _p.Aiming, 0.01f, "toujours en joue");
            Assert.IsFalse(walk.Running);
            _p.Sprint = false;
            yield return null;
            yield return null;
            Assert.AreEqual(RunRules.Walk, walk.Speed, 0.01f);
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
            yield return new WaitForSeconds(WeaponWeight.AimSeconds(model) + 0.3f);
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

        /// <summary>Une arme par main : la gauche sort la sienne, chaque gâchette tire la bonne, chacune se range.</summary>
        [UnityTest]
        public IEnumerator EachHand_DrawsItsOwnGun_FiresIt_AndPutsItAway()
        {
            yield return Draw(WeaponId.Pistol);
            var right = Item;
            var free = new[] { WeaponLocation.BackLeft, WeaponLocation.BackRight }.First(l => _loadout.Inventory.At(l).HasValue);
            var left = _loadout.Inventory.At(free).Value;
            yield return Do(() => _p.DrawWith(HandSide.Left, free));
            Assert.IsTrue(_p.TwoGuns, "deux armes : " + _p.Toast);
            Assert.AreEqual(right, _loadout.Held.GrippedBy(HandSide.Right));
            Assert.AreEqual(left, _loadout.Held.GrippedBy(HandSide.Left));
            _p.Aim = true;
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, _p.Aiming, "pas de visée à deux armes");
            _p.Aim = false;
            var fired = new System.Collections.Generic.List<ItemId>();
            var firing = PlayerAvatar.Local.GetComponent<WeaponFiring>();
            Action<ItemId, WeaponId> heard = (i, _) => fired.Add(i);
            firing.LocalShot += heard;
            foreach (var h in new[] { HandSide.Left, HandSide.Right })
                for (int i = 0; i < 4 && _loadout.Inventory.Get(_loadout.Held.GrippedBy(h).Value).Mode == FireMode.Safe; i++) { firing.OwnerCycleMode(h); yield return null; }
            bool Ready(ItemId i) => _mags.Mirror.Chamber(i).ReadyToFire;
            bool l0 = Ready(left), r0 = Ready(right);
            _p.FireOther = true; yield return null; yield return null; _p.FireOther = false; yield return null;
            CollectionAssert.AreEqual(l0 ? new[] { left } : new ItemId[0], fired.Distinct(), "gâchette gauche");
            fired.Clear();
            yield return Click();
            CollectionAssert.AreEqual(r0 ? new[] { right } : new ItemId[0], fired.Distinct(), "gâchette droite");
            firing.LocalShot -= heard;
            Assert.IsTrue(l0 || r0, "au moins une était prête");
            yield return Do(() => _p.TakeWith(HandSide.Left));
            Assert.IsFalse(_p.TwoGuns);
            Assert.AreEqual(free, _loadout.Inventory.Location(left), "rangée : " + _p.Toast);
            Assert.AreEqual(right, _loadout.SoleItem);
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "la gauche soutient de nouveau");
        }

        /// <summary>Un bras déplacé bouge seul : ni le regard ni l'autre main ; relâché, il revient tenir l'arme.</summary>
        [UnityTest]
        public IEnumerator Arm_MovesAlone_ThenComesBack()
        {
            yield return Draw(WeaponId.Rifle);
            Vector3 Hand(HandSide h) => Quaternion.Inverse(_p.Eye.rotation) * (PlayerAvatar.Local.Hand(h).position - _p.Eye.position);
            Vector3 left = Hand(HandSide.Left), right = Hand(HandSide.Right);
            var look = _p.Eye.rotation;
            _p.Arms[0] = new Vector2(-0.2f, 0.1f);
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(Vector3.Distance(left, Hand(HandSide.Left)), 0.15f, "le bras gauche bouge");
            Assert.Less(Vector3.Distance(right, Hand(HandSide.Right)), 0.05f, "pas le droit");
            Assert.Less(Quaternion.Angle(look, _p.Eye.rotation), 1f);
            Assert.IsFalse(_loadout.SoleGrip.TwoHanded, "il a lâché le garde-main");
            _p.Arms[0] = null;
            yield return new WaitForSeconds(0.3f);
            yield return Idle();
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "revenu sur l'arme");
            _p.Arms[1] = new Vector2(0.2f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(Hand(HandSide.Right).x - right.x, 0.15f, "l'arme passe à côté du mur");
            Assert.IsTrue(_loadout.SoleItem.HasValue);
            _p.Arms[1] = null;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Vector3.Distance(right, Hand(HandSide.Right)), 0.05f, "revenue");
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

        /// <summary>La souris attrape à un endroit de l'image, glisse et lâche à un autre.</summary>
        IEnumerator Drag(Vector2 from, Vector2 to, float seconds = 0.35f)
        {
            _p.Pointer = from;
            yield return null;
            _p.PointerHeld = true;
            yield return null;
            yield return new WaitForSeconds(0.3f); // la main arrive
            for (float t = 0f; t < seconds; t += Time.deltaTime) { _p.Pointer = Vector2.Lerp(from, to, t / seconds); yield return null; }
            _p.Pointer = to;
            yield return new WaitForSeconds(0.35f);
            _p.PointerHeld = false;
            yield return null;
        }

        /// <summary>Volet de la fenêtre d'éjection : fermé tant qu'on n'a pas manœuvré, ouvert ensuite, même arme rangée puis reprise.</summary>
        [UnityTest]
        public IEnumerator PortCover_OpensWithTheBolt_AndStaysOpen()
        {
            yield return Draw(WeaponId.Rifle);
            var state = _loadout.Inventory.Get(Item);
            state.PortOpen = false;
            _loadout.Publish();
            Assert.IsFalse(state.PortOpen);
            yield return Do(_p.Cycle);
            Assert.IsTrue(View.Cover.Open, "culasse tirée : ouvert");
            Assert.IsTrue(state.PortOpen);
            Assert.IsTrue(_loadout.Loadout.Value.Get(Item).PortOpen, "vu par tous");
            yield return new WaitForSeconds(0.2f);
            Assert.Less(Quaternion.Angle(View.Cover.Moving.localRotation, Quaternion.Euler(0f, 0f, PortCover.OpenDegrees)), 1f, "il pend dehors");
            yield return Draw(WeaponId.Pistol);
            yield return Draw(WeaponId.Rifle);
            Assert.IsTrue(View.Cover.Open, "il le reste");
        }

        /// <summary>Rechargement à la souris : le chargeur sort et tombe, un autre entre, la culasse se tire, puis l'arme reprend sa place.</summary>
        [UnityTest]
        public IEnumerator Reload_ByHand_StepByStep([Values(WeaponId.Rifle, WeaponId.Sniper, WeaponId.Pistol)] WeaponId model)
        {
            yield return Draw(model);
            yield return MakeReady();
            _p.Look(new Vector2(0f, 20f));
            yield return null;
            for (int i = 0; i < 60 && Rounds > 0 && Chamber.Chambered; i++) { yield return Click(); yield return new WaitForSeconds(0.12f); yield return Idle(); if (i >= 2 && model != WeaponId.Pistol) break; }
            var mode = _loadout.Inventory.Get(Item).Mode;
            var old = Chamber.Inserted;
            int spare = _p.Stock().Count;
            _p.ReloadByHand();
            yield return Wait(() => _p.Step == ReloadStep.TakeOut, 2f, "vue ouverte");
            yield return new WaitForSeconds(0.3f);
            var gun = View.transform;
            AssertTilted(gun);
            var cam = Camera.main;
            float w = cam.pixelWidth, h = cam.pixelHeight;
            var mag = _p.StepRect().Value;
            Assert.IsTrue(new Rect(0f, 0f, w, h).Contains(mag.center), "chargeur à l'écran : " + mag);
            yield return Drag(mag.center, mag.center + new Vector2(0f, h * 0.3f));
            yield return Wait(() => _p.Step == ReloadStep.Insert, 3f, "chargeur sorti (" + _p.Toast + ")");
            bool empty = DroppedMagazine.On(NetworkManager.Singleton).Any(m => m.Mag == old);
            Assert.AreEqual(model == WeaponId.Pistol, empty, "vide, il tombe ; garni, il reste en main");
            Assert.AreEqual(spare, _p.Stock().Count, "les autres attendent");
            if (!empty)
            {
                // On voit ses balles, puis on remet le même : rien de perdu.
                yield return Wait(() => _p.HeldMagRect().HasValue, 2f, "chargeur en main");
                yield return new WaitForSeconds(0.5f);
                int left = _loadout.GetComponent<PlayerMagazines>().Mirror.InHand(HandSide.Left).Rounds;
                var shown = _p.HeldMagRect().Value;
                Assert.IsTrue(new Rect(0f, 0f, w, h).Contains(shown.center), "devant soi : " + shown);
                yield return Drag(shown.center, shown.center, 0.05f);
                yield return Wait(() => Chamber.Inserted == old, 3f, "le même est revenu (" + _p.Toast + ")");
                Assert.AreEqual(left, Rounds);
                yield return null; yield return null;
                if (!Chamber.ReadyToFire) _p.StopReload(); // verrou : la culasse reste à tirer, on s'arrête là
                yield return Wait(() => !_p.Reloading, 4f, "fini");
                yield return Idle();
                // De nouveau dehors, et arrêté là : il revient tout seul.
                _p.ReloadByHand();
                yield return Wait(() => _p.Step == ReloadStep.TakeOut, 2f, "rouvert");
                yield return new WaitForSeconds(0.3f);
                mag = _p.StepRect().Value;
                yield return Drag(mag.center, mag.center, 0.05f);
                yield return Wait(() => _p.HeldMagRect().HasValue, 2f, "de nouveau en main");
                _p.StopReload();
                yield return Wait(() => !_p.Reloading, 4f, "arrêté");
                Assert.AreEqual(old, Chamber.Inserted, "revenu dans l'arme");
                yield return Idle();
                // Et pour de bon : l'ancien va au plastron, un autre le remplace.
                _p.ReloadByHand();
                yield return Wait(() => _p.Step == ReloadStep.TakeOut, 2f, "rouvert");
                yield return new WaitForSeconds(0.3f);
                mag = _p.StepRect().Value;
                yield return Drag(mag.center, mag.center, 0.05f);
                yield return Wait(() => _p.HeldMagRect().HasValue, 2f, "encore en main");
                yield return new WaitForSeconds(0.3f);
            }
            yield return Drag(DesktopPlayer.StockRect(0, spare, w, h).center, _p.StepRect().Value.center);
            yield return Wait(() => !Chamber.Inserted.IsNone && Chamber.Inserted != old, 3f, "chargeur neuf (" + _p.Toast + ")");
            yield return null; yield return null;
            if (!Chamber.ReadyToFire)
            {
                yield return Wait(() => _p.Step == ReloadStep.Action, 2f, "culasse à tirer");
                yield return new WaitForSeconds(0.2f);
                var at = _p.StepRect().Value.center;
                var back = cam.WorldToScreenPoint(gun.position - gun.forward * 0.1f) - cam.WorldToScreenPoint(gun.position);
                yield return Drag(at, at + new Vector2(back.x, -back.y).normalized * (h * 0.2f));
            }
            yield return Wait(() => !_p.Reloading, 4f, "revenue d'elle-même (" + _p.Step + ", " + _p.Toast + ")");
            yield return Idle();
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Chamber.ReadyToFire);
            Assert.AreEqual(mode, _loadout.Inventory.Get(Item).Mode, "mode de tir rendu");
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded);
            Assert.Greater(Vector3.Dot(gun.forward, _p.Eye.rotation * Vector3.forward), 0.9f, "de nouveau devant");
        }

        [UnityTest]
        public IEnumerator Reload_ByHand_Shells_ThenThePump()
        {
            yield return TakeShotgun();
            _p.Look(new Vector2(180f, 40f));
            yield return new WaitForSeconds(0.3f);
            yield return MakeReady();
            for (int i = 0; i < 12 && (Chamber.TubeRounds > 0 || Chamber.ReadyToFire); i++)
            {
                yield return Click();
                yield return new WaitForSeconds(0.4f);
                yield return Idle();
            }
            Assert.AreEqual(0, Chamber.TubeRounds, "vidé");
            _p.ReloadByHand();
            yield return Wait(() => _p.Step == ReloadStep.Insert, 2f, "vue ouverte (" + _p.Toast + ")");
            yield return new WaitForSeconds(0.3f);
            var cam = Camera.main;
            float w = cam.pixelWidth, h = cam.pixelHeight;
            int full = MagazineLedger.TubeCapacity(WeaponId.Shotgun);
            for (int before = Chamber.TubeRounds; before < full; before++)
            {
                yield return Drag(DesktopPlayer.StockRect(0, _p.Stock().Count, w, h).center, _p.StepRect().Value.center, 0.2f);
                yield return Wait(() => Chamber.TubeRounds == before + 1, 2f, "cartouche " + before + " (" + _p.Toast + ")");
                yield return new WaitForSeconds(0.1f);
            }
            if (!Chamber.Chambered)
            {
                yield return Wait(() => _p.Step == ReloadStep.Action, 2f, "pompe");
                yield return new WaitForSeconds(0.2f);
                var gun = View.transform;
                var at = _p.StepRect().Value.center;
                var back = cam.WorldToScreenPoint(gun.position - gun.forward * 0.1f) - cam.WorldToScreenPoint(gun.position);
                yield return Drag(at, at + new Vector2(back.x, -back.y).normalized * (h * 0.2f));
            }
            yield return Wait(() => !_p.Reloading, 4f, "fini (" + _p.Step + ", " + _p.Toast + ")");
            yield return Idle();
            Assert.IsTrue(Chamber.Chambered);
        }

        /// <summary>Inclinée dans la main droite : à droite de l'image, canon devant à gauche et levé, flanc gauche visible.</summary>
        void AssertTilted(Transform gun)
        {
            var eye = _p.Eye;
            var ahead = Quaternion.Inverse(eye.rotation) * gun.forward;
            var grip = Quaternion.Inverse(eye.rotation) * (View.GripPoint.position - eye.position);
            Assert.Greater(ahead.z, 0.4f, "toujours vers l'avant, pas présentée devant soi");
            Assert.Less(ahead.x, -0.4f, "canon vers la main libre");
            Assert.Greater(ahead.y, 0.1f, "canon levé");
            Assert.Greater(grip.x, 0.08f, "du côté de la main droite");
        }

        /// <summary>Arme de l'épaule gauche : le bras gauche la sort et la passe à la main droite ; au retour, l'inverse.</summary>
        [UnityTest]
        public IEnumerator LeftShoulder_LeftArmTakes_ThenPassesToTheRight()
        {
            Assert.IsTrue(_loadout.Inventory.At(WeaponLocation.BackLeft).HasValue, "arme à gauche");
            IEnumerator Follow(System.Collections.Generic.List<HandSide> hands)
            {
                _p.Slot(WeaponLocation.BackLeft);
                for (float t = 0f; t < 5f && _p.Busy; t += Time.deltaTime)
                {
                    if (_loadout.SoleGrip?.GripHand is HandSide h && (hands.Count == 0 || hands[hands.Count - 1] != h)) hands.Add(h);
                    yield return null;
                }
            }
            var seen = new System.Collections.Generic.List<HandSide>();
            yield return Follow(seen);
            CollectionAssert.AreEqual(new[] { HandSide.Left, HandSide.Right }, seen, "sortie : " + _p.Toast);
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "puis la gauche soutient");
            yield return new WaitForSeconds(0.3f);
            seen.Clear();
            yield return Follow(seen);
            CollectionAssert.AreEqual(new[] { HandSide.Right, HandSide.Left }, seen, "rangée : " + _p.Toast);
            Assert.IsTrue(_loadout.Inventory.At(WeaponLocation.BackLeft).HasValue, "à sa place");
        }

        /// <summary>Tourner la caméra, bras ballants, n'ouvre plus l'inventaire ; la touche l'ouvre devant soi et le ferme.</summary>
        [UnityTest]
        public IEnumerator Bag_OnlyOpensWithItsKey()
        {
            var bag = _loadout.GetComponent<VRFPS.Player.PlayerBag>();
            bag.HoldSeconds = 0.1f;
            for (int i = 0; i < 8; i++)
            {
                _p.Look(new Vector2(i < 4 ? 50f : -50f, i % 2 == 0 ? -40f : 40f));
                for (float t = 0f; t < 0.25f; t += Time.deltaTime) { Assert.IsFalse(bag.IsOpen, "ouvert tout seul"); yield return null; }
            }
            _p.ToggleBag();
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(_p.Bagging);
            var cam = Camera.main;
            foreach (var corner in new[] { Vector3.zero, new Vector3(VRFPS.Player.PlayerBag.GridSize.x, 0f, -VRFPS.Player.PlayerBag.GridSize.y) })
            {
                var v = cam.WorldToViewportPoint(bag.Grid.TransformPoint(corner));
                Assert.IsTrue(v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f, "entier à l'écran : " + v);
            }
            _p.Look(new Vector2(60f, 0f));
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(_p.Bagging, "tourner ne le ferme pas");
            _p.ToggleBag();
            yield return Idle();
            Assert.IsFalse(_p.Bagging);
        }

        Vector2 OnScreen(Vector3 world)
        {
            var p = Camera.main.WorldToScreenPoint(world);
            return new Vector2(p.x, Camera.main.pixelHeight - p.y);
        }

        /// <summary>Un tambour en poche : R le prend d'abord (le plus garni), il se voit sur l'arme, puis retourne en poche.</summary>
        [UnityTest]
        public IEnumerator Reload_WithADrum_LoadsSixtyRounds_AndShowsIt()
        {
            yield return Draw(WeaponId.Rifle);
            yield return new WaitForSeconds(0.3f);
            var mags = _loadout.GetComponent<PlayerMagazines>();
            var view = _loadout.GetComponent<WeaponRig>().ViewOf(Item);
            Assert.AreEqual(2, view.OtherMagazines.Length, "petit chargeur et tambour");
            Assert.IsTrue(view.Magazine.activeSelf);
            if (mags.Mirror.Settings.Mode == GameMode.Creative) Assert.Ignore("créatif : au choix");
            Assert.IsTrue(mags.ServerGiveMag(AmmoType.RifleDrum));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual((AmmoType.RifleDrum, 60), _p.StockMags()[0]);
            _p.Reload();
            yield return Idle();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(60, mags.Mirror.LoadedRounds(Item));
            Assert.IsFalse(view.Magazine.activeSelf);
            Assert.IsTrue(view.OtherMagazines.First(m => m.Type == AmmoType.RifleDrum).Model.activeSelf);
        }

        /// <summary>Arme vue de près : le silencieux de l'inventaire va au bout du canon, puis en revient ; le viseur reste.</summary>
        [UnityTest]
        public IEnumerator Suppressor_GoesOnAndOff_FromTheInventory()
        {
            yield return Draw(WeaponId.Rifle);
            yield return new WaitForSeconds(0.3f);
            var optic = _loadout.Inventory.Get(Item).Optic;
            Assert.IsTrue(_loadout.GetComponent<VRFPS.Player.PlayerBag>().StoreOptic(Optic.Suppressor));
            Assert.IsTrue(_p.InspectChoices().Any(c => c.optic == Optic.Suppressor));
            _p.MountOptic(Optic.Suppressor);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(_loadout.Inventory.Get(Item).Suppressed);
            Assert.AreEqual(optic, _loadout.Inventory.Get(Item).Optic);
            _p.Inspect();
            yield return new WaitForSeconds(0.5f);
            Assert.IsNotNull(_p.MufflerRect(), "à l'écran");
            var at = _p.MufflerRect().Value;
            yield return Drag(new Vector2(at.xMax - 0.2f * at.width, at.center.y), new Vector2(20f, 20f));
            Assert.IsFalse(_loadout.Inventory.Get(Item).Suppressed, "glissé hors de l'arme");
            Assert.AreEqual(optic, _loadout.Inventory.Get(Item).Optic);
            Assert.IsTrue(_p.InspectChoices().Any(c => c.optic == Optic.Suppressor), "revenu dans l'inventaire");
        }

        /// <summary>Lampe prise au casier : montée sur l'arme sans toucher au viseur, puis la touche l'éteint et la rallume.</summary>
        [UnityTest]
        public IEnumerator Lamp_FromTheLocker_GoesOnTheSide_AndTheKeySwitchesIt()
        {
            yield return Draw(WeaponId.Rifle);
            var optic = _loadout.Inventory.Get(Item).Optic;
            var locker = OpticLocker.All.First(l => l.gameObject.scene.name == SceneName && l.Holds.Contains(Optic.Flashlight));
            var slot = locker.Slots[System.Array.IndexOf(locker.Holds, Optic.Flashlight)].position;
            yield return GoTo(slot - locker.transform.forward * 0.9f, slot);
            yield return Do(_p.Interact);
            var state = _loadout.Inventory.Get(Item);
            Assert.AreEqual(Optic.Flashlight, state.Side, "montée : " + _p.Toast);
            Assert.AreEqual(optic, state.Optic, "le viseur reste");
            Assert.IsTrue(state.Lit && _p.HasSide);
            yield return null;
            var beam = _loadout.GetComponent<WeaponRig>().Current.Side.GetComponent<VRFPS.Sights.SideBeam>();
            Assert.IsTrue(beam.Lamp.enabled, "elle éclaire");
            _p.SwitchSide();
            yield return null;
            yield return null;
            Assert.IsFalse(state.Lit || beam.Lamp.enabled, "éteinte");
            _p.Inspect();
            yield return new WaitForSeconds(0.5f);
            var at = _p.SideRect().Value;
            yield return Drag(at.center, new Vector2(20f, 20f));
            Assert.AreEqual(Optic.None, state.Side, "glissée hors de l'arme");
            Assert.IsTrue(_p.InspectChoices().Any(c => c.optic == Optic.Flashlight), "dans l'inventaire");
        }

        /// <summary>Chargeur pris à son râtelier : il va dans sa poche.</summary>
        [UnityTest]
        public IEnumerator Magazine_FromItsRack_GoesInThePouch()
        {
            yield return Draw(WeaponId.Rifle);
            var mags = _loadout.GetComponent<PlayerMagazines>();
            var type = WeaponCatalog.Get(WeaponId.Rifle).Ammo;
            if (mags.Mirror.PouchCount(type) >= ChestLayout.PouchCapacity) Assert.Ignore("poche déjà pleine");
            int had = mags.Mirror.PouchCount(type);
            var rack = MagazineRack.All.First(r => r.gameObject.scene.name == SceneName);
            var slot = rack.Slots[System.Array.IndexOf(MagazineRack.Types, type)].position;
            yield return GoTo(slot - rack.transform.forward * 0.9f, slot);
            yield return Do(_p.Interact);
            yield return new WaitForSeconds(0.2f);
            bool creative = mags.Mirror.Settings.Mode == GameMode.Creative;
            Assert.AreEqual(creative ? had : had + 1, mags.Mirror.PouchCount(type), _p.Toast);
            Assert.IsNull(mags.Mirror.InHand(HandSide.Left));
            Assert.IsNull(mags.Mirror.InHand(HandSide.Right));
        }

        /// <summary>À la souris : un clic monte le viseur du sac sur l'arme ; glissé et relâché sur le sac, il y reste.</summary>
        [UnityTest]
        public IEnumerator Bag_ClickEquipsTheOptic_DragKeepsIt()
        {
            yield return Draw(WeaponId.Rifle);
            yield return new WaitForSeconds(0.3f);
            if (_loadout.Inventory.Get(Item).Optic != Optic.None) Assert.IsTrue(_p.StowOptic());
            var bag = _loadout.GetComponent<VRFPS.Player.PlayerBag>();
            if (!_p.InspectChoices().Any()) Assert.IsTrue(bag.StoreOptic(Optic.RedDot));
            _p.ToggleBag();
            yield return new WaitForSeconds(0.4f);
            if (bag.Contents.Mode == GameMode.Creative)
            {
                yield return Drag(OnScreen(bag.TabCenter(BagPage.Optics)), OnScreen(bag.TabCenter(BagPage.Optics)), 0.02f);
                Assert.AreEqual(BagPage.Optics, bag.CurrentPage, "onglet");
            }
            var item = bag.Contents.Items.First(i => i.Kind == BagKind.Optic && WeaponCatalog.IsCompatible(WeaponId.Rifle, i.Optic));
            var at = OnScreen(bag.SlotCenter(item.Serial).Value);
            _p.Pointer = at;
            yield return null;
            Assert.IsNotNull(_p.BagLabel, "nommé sous la souris");
            yield return Drag(at, at + new Vector2(0f, Camera.main.pixelHeight * 0.06f));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "relâché sur le sac : rangé");
            item = bag.Contents.Items.First(i => i.Kind == BagKind.Optic && i.Optic == item.Optic);
            _p.Pointer = OnScreen(bag.SlotCenter(item.Serial).Value);
            _p.PointerHeld = true;
            yield return new WaitForSeconds(0.1f);
            _p.PointerHeld = false;
            yield return Wait(() => _loadout.Inventory.Get(Item).Optic == item.Optic, 2f, "monté (" + _p.Toast + ")");
            _p.ToggleBag();
            yield return Idle();
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded, "main de soutien revenue");
        }

        /// <summary>L'arme du dos passe par-dessus l'épaule, dans la vue, jamais à travers la tête ni le buste.</summary>
        [UnityTest]
        public IEnumerator Draw_FromTheBack_GoesOverTheShoulder([Values(WeaponLocation.BackRight, WeaponLocation.BackLeft)] WeaponLocation from)
        {
            if (!_loadout.Inventory.At(from).HasValue) Assert.Ignore("rien à cet étui");
            _p.Slot(from);
            bool seen = false;
            float nearest = 9f;
            for (float t = 0f; t < 3f && _p.Busy; t += Time.deltaTime)
            {
                yield return null;
                if (!_loadout.SoleItem.HasValue || !View) continue;
                var eye = _p.Eye;
                var grip = Quaternion.Inverse(eye.rotation) * (View.GripPoint.position - eye.position);
                seen |= grip.y > 0f && grip.z > 0.2f && Mathf.Abs(grip.x) < grip.z * 1.2f;
                // La ligne poignée-bouche ne coupe pas la tête (boule de 11 cm un peu derrière les yeux).
                Vector3 a = View.GripPoint.position, ab = View.Muzzle.position - a, head = eye.position - eye.rotation * Vector3.forward * 0.06f;
                nearest = Mathf.Min(nearest, Vector3.Distance(head, a + ab * Mathf.Clamp01(Vector3.Dot(head - a, ab) / ab.sqrMagnitude)));
            }
            Assert.IsTrue(seen, "poignée vue en haut de l'image");
            Assert.Greater(nearest, 0.11f, "pas à travers la tête");
        }

        /// <summary>Pas de tir précis en marchant ; à l'arrêt et en joue, la balle va où l'arme pointe.</summary>
        [UnityTest]
        public IEnumerator Walking_WidensTheShots()
        {
            yield return Draw(WeaponId.Rifle);
            yield return new WaitForSeconds(0.6f);
            var firing = PlayerAvatar.Local.GetComponent<WeaponFiring>();
            float still = firing.Scatter;
            Assert.GreaterOrEqual(still, 2.5f, "au juger, même immobile");
            _p.Look(new Vector2(-90f, 0f));
            _p.Move = Vector2.up;
            yield return new WaitForSeconds(0.7f);
            Assert.Greater(firing.Scatter, still + 2f, "pire en marchant");
            _p.Move = Vector2.zero;
            _p.Aim = true;
            yield return new WaitForSeconds(0.8f);
            Assert.Less(firing.Scatter, 0.01f, "en joue, immobile");
            _p.Aim = false;
        }

        /// <summary>Arme vue de près : son viseur se glisse dehors, un viseur de l'inventaire se glisse dessus.</summary>
        [UnityTest]
        public IEnumerator Inspect_DragTheOpticOff_ThenBackOn()
        {
            yield return Draw(WeaponId.Sniper);
            var optic = _loadout.Inventory.Get(Item).Optic;
            _p.Inspect();
            Assert.IsTrue(_p.Inspecting);
            yield return new WaitForSeconds(0.6f);
            var cam = Camera.main;
            float w = cam.pixelWidth, h = cam.pixelHeight;
            var gun = _loadout.GetComponent<WeaponRig>().Current.transform;
            AssertTilted(gun);
            var at = _p.MountedRect();
            Assert.IsTrue(at.HasValue && new Rect(0f, 0f, w, h).Contains(at.Value.center), "viseur à l'écran");
            yield return Drag(at.Value.center, new Vector2(w * 0.1f, h * 0.15f));
            Assert.IsNull(_p.Dragged);
            Assert.AreEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "rangé : " + _p.Toast);
            var choices = _p.InspectChoices();
            int i = choices.FindIndex(c => c.optic == optic);
            Assert.GreaterOrEqual(i, 0, "dans l'inventaire");
            var box = DesktopPlayer.ChoiceRect(i, choices.Count, w, h).center;
            yield return Drag(box, new Vector2(w * 0.1f, h * 0.15f));
            Assert.AreEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "lâché à côté : pas monté");
            yield return Drag(box, _p.WeaponRect().Value.center);
            Assert.AreEqual(optic, _loadout.Inventory.Get(Item).Optic, "remonté");
            _p.Inspect();
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Vector3.Dot(gun.forward, _p.Eye.rotation * Vector3.forward), 0.9f, "reprise en main");
        }

        /// <summary>Mains vides : les bras pendent de chaque côté du corps, où que l'on regarde.</summary>
        [UnityTest]
        public IEnumerator EmptyHands_HangAtTheSides()
        {
            _p.Look(new Vector2(0f, -80f));
            yield return new WaitForSeconds(0.4f);
            foreach (var side in new[] { HandSide.Left, HandSide.Right })
            {
                var hand = _loadout.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>().First(v => v.Side == side).transform; // le gant affiché
                var ahead = Vector3.ProjectOnPlane(_p.Eye.rotation * Vector3.up, Vector3.up).normalized;
                var right = Vector3.Cross(Vector3.up, ahead) * (side == HandSide.Right ? 1f : -1f);
                Assert.Less(Mathf.Abs(Vector3.Dot(hand.position - _p.Eye.position, ahead)), 0.25f, "pas devant");
                Assert.Greater(Vector3.Dot(hand.position - _p.Eye.position, right), 0.12f, "de son côté");
                Assert.Greater(_p.Eye.position.y - hand.position.y, 0.6f, "bras baissé");
                Assert.Less(Vector3.Angle(hand.forward, Vector3.down), 45f, "doigts vers le sol");
            }
        }

        [UnityTest]
        public IEnumerator Optic_FromTheLocker_GoesOnTheRail()
        {
            yield return Draw(WeaponId.Rifle);
            yield return Do(_p.RemoveOptic);
            yield return Do(_p.Drop); // tout lâcher
            var locker = OpticLocker.All.First(l => l.gameObject.scene.name == SceneName && l.Holds.Contains(Optic.Holo));
            yield return Do(() => _p.Slot(HolsterOf(WeaponId.Sniper)));
            yield return Do(() => _p.Slot(WeaponLocation.BackLeft));
            var rifle = DroppedWeapon.On(NetworkManager.Singleton).First(w => w.Id == WeaponId.Rifle);
            _p.LookAt(rifle.View.GripPoint.position);
            yield return Do(_p.Interact);
            Assert.AreEqual(WeaponId.Rifle, _loadout.SoleModel, "ramassé : " + _p.Toast);
            var slot = locker.Slots[System.Array.IndexOf(locker.Holds, Optic.Holo)].position;
            yield return GoTo(slot - locker.transform.forward * 0.9f, slot);
            yield return Do(_p.Interact);
            Assert.AreNotEqual(Optic.None, _loadout.Inventory.Get(Item).Optic, "monté : " + _p.Toast);
        }

        [UnityTest]
        public IEnumerator Selector_TurnsUnderTheThumb()
        {
            yield return Draw(WeaponId.Rifle);
            var view = PlayerAvatar.Local.GetComponent<WeaponRig>().ViewOf(Item);
            var s = view.Selector;
            Assert.IsNotNull(s, "sélecteur");
            Assert.AreEqual(s.Id == WeaponId.Rifle ? 4 * 4 : 0, view.HandFit.ThumbModes.Length, "pouce calé pour chaque mode");
            for (int n = 0; n < 4; n++)
            {
                var was = s.Moving.localRotation;
                float hold = 0f;
                _p.FireMode();
                yield return Wait(() => { hold = Mathf.Max(hold, s.Hold); return hold > 0.9f && s.Hold == 0f; }, 2f, "le pouce y va, tourne, revient");
                Assert.Greater(Quaternion.Angle(was, s.Moving.localRotation), 30f, "le sélecteur a tourné");
                Assert.AreEqual(SelectorRules.IndexOf(WeaponId.Rifle, _loadout.Inventory.Get(Item).Mode), s.At, 1e-3f);
            }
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
            Assert.IsTrue(FlatMenu.IsOpen, "à plat, devant l'image");
            int shots = armed ? Rounds : 0;
            FlatMenu.Current.Click(close);
            yield return null;
            yield return null;
            Assert.IsFalse(FlatMenu.IsOpen);
            Assert.AreEqual(shots, armed ? Rounds : 0, "aucun tir");
            Assert.IsFalse(tablet.Tablet.IsOpen, "le clic ferme la tablette");
            yield return Wait(() => !tablet.Tablet.gameObject.activeSelf, 1f, "puis elle disparaît");
        }

        /// <summary>Une touche pour deux commandes « sans gêne » : la situation choisit. Culasse ouverte et chargeur garni, on la ferme ; sinon, on recharge.</summary>
        [UnityTest]
        public IEnumerator SharedKeys_TheSituationChooses()
        {
            var controls = _p.GetComponent<DesktopControls>();
            var keys = InputSystem.AddDevice<Keyboard>("clavier de test");
            var mouse = InputSystem.AddDevice<Mouse>("souris de test");
            controls.enabled = false;
            var background = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.EnableDevice(keys);
            InputSystem.EnableDevice(mouse);
            int bolt = KeyMap.Now[GameKey.BoltCatch], second = KeyMap.Now[GameKey.Slot2];
            void Tap(int code)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState((Key)code));
                InputSystem.Update();
                controls.Read(keys, mouse);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                InputSystem.Update();
                controls.Read(keys, mouse);
            }
            try
            {
                KeyMap.Set(GameKey.BoltCatch, KeyMap.Now[GameKey.Reload]);
                KeyMap.Set(GameKey.Slot2, KeyMap.Now[GameKey.Slot1]);
                Assert.AreEqual(KeyClash.Fine, KeyMap.ClashOf(GameKey.Reload).clash);
                yield return Draw(WeaponId.Rifle);
                yield return MakeReady();
                Assert.IsFalse(_p.BoltOpen);
                Tap(KeyMap.Now[GameKey.Reload]);
                yield return Wait(() => _p.Reloading, 2f, "culasse fermée : on recharge");
                _p.StopReload();
                yield return Wait(() => !_p.Reloading, 4f, "fini");
                yield return Idle();
            }
            finally
            {
                KeyMap.Set(GameKey.BoltCatch, bolt);
                KeyMap.Set(GameKey.Slot2, second);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(mouse);
                controls.enabled = true;
            }
        }

        /// <summary>Changer une touche sans quitter la partie : la même page, les mêmes touches qu'à l'accueil.</summary>
        [UnityTest]
        public IEnumerator Menu_ChangesAKey_InGame()
        {
            var tablet = PlayerAvatar.Local.GetComponent<VRFPS.Player.MenuHands>();
            int was = KeyMap.Now[GameKey.Reload], other = (int)UnityEngine.InputSystem.Key.F7;
            try
            {
                _p.Menu();
                yield return new WaitForSeconds(0.3f);
                void Click(TabletButtonKind kind, int i) => FlatMenu.Current.Click(tablet.Tablet.ButtonCenter(new TabletButton(kind, i)));
                Click(TabletButtonKind.Tab, (int)MenuPage.Reglages);
                Click(TabletButtonKind.Keys, 0);
                Assert.IsTrue(tablet.Tablet.Model.KeysShown);
                Click(TabletButtonKind.Bind, (int)GameKey.Reload);
                Assert.IsTrue(tablet.Tablet.Hear(other, null));
                Assert.AreEqual(other, KeyMap.Now[GameKey.Reload]);
                Click(TabletButtonKind.Bind, (int)GameKey.Reload);
                FlatMenu.Current.Back();
                Assert.AreEqual(-1, tablet.Tablet.Model.Listening, "Échap renonce d'abord");
                Assert.IsTrue(FlatMenu.IsOpen && tablet.Tablet.Model.KeysShown);
                Assert.AreEqual(other, KeyMap.Now[GameKey.Reload]);
                FlatMenu.Current.Back();
                Assert.IsTrue(FlatMenu.IsOpen && !tablet.Tablet.Model.KeysShown, "puis quitte la page");
                FlatMenu.Current.Back();
                Assert.IsFalse(FlatMenu.IsOpen, "puis ferme");
            }
            finally { KeyMap.Set(GameKey.Reload, was); }
        }

        /// <summary>Le menu grandit au lieu d'apparaître d'un coup ; ses boutons répondent déjà.</summary>
        [UnityTest]
        public IEnumerator Menu_Grows_InsteadOfAppearingAtOnce()
        {
            var tablet = PlayerAvatar.Local.GetComponent<VRFPS.Player.MenuHands>();
            _p.Menu();
            yield return null;
            var window = tablet.Tablet.transform.Find("Window");
            Assert.Less(window.localScale.x, 0.7f, "encore petite");
            float most = 0f, start = Time.unscaledTime;
            yield return Wait(() => { most = Mathf.Max(most, window.localScale.x); return Time.unscaledTime - start > 0.8f; }, 3f, "ouverture");
            Assert.AreEqual(1f, window.localScale.x, 1e-3f);
            Assert.That(most, Is.InRange(1.005f, 1.15f), "dépasse à peine, puis se pose");
            _p.Menu();
            yield return Wait(() => !tablet.Tablet.gameObject.activeSelf, 1f, "refermé");
        }
    }
}
