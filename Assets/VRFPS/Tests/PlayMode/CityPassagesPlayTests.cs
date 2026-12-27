using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Portes, fenêtres et ciel, en ville, dans la vraie scène.</summary>
    public class CityPassagesPlayTests
    {
        const string SceneName = "Range";
        const int Seed = 1561293967;
        DesktopPlayer _p;
        float _speed;

        IEnumerator Open(int bots = 0)
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), bots, city: Seed);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => City.Playing && (_p = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>()) && _p.Ready, 40f, "en ville");
            yield return new WaitForSeconds(0.5f);
        }

        [SetUp] public void Remember() => _speed = Time.timeScale;

        [UnityTearDown]
        public IEnumerator Close()
        {
            Time.timeScale = _speed;
            CitySky.Forced = SkyEventKind.None;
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
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        static Vector3 World(CityPassage p, float x, float y, float z) => City.Center + p.At(x, y - p.Sill, z);

        /// <summary>Une ouverture de plain-pied dans cet état, rien devant ni derrière.</summary>
        static int Find(OpeningKind kind, LeafState state)
        {
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if (p.Kind != kind || p.Bare || Barricades.Blocks(i) || CityOpenings.StateOf(i) != state || CityOpenings.LostOf(i) != 0 || p.Sill > 1.3f) continue;
                if (!Physics.Raycast(World(p, 0f, 1f, 1.6f), Vector3.down, out var hit, 2f) || hit.distance > 1.5f || hit.distance < 0.7f) continue;
                if (Physics.CheckCapsule(World(p, 0f, 0.9f, 0.9f), World(p, 0f, 1.6f, 2.4f), 0.45f)) continue;
                if (Physics.CheckCapsule(World(p, 0f, 0.6f, -0.9f), World(p, 0f, 1.5f, -1.6f), 0.4f)) continue;
                return i;
            }
            Assert.Fail($"pas de {kind} {state} dans cette ville");
            return -1;
        }

        void Stand(CityPassage p, float z, bool inward = true)
        {
            var rig = UnityEngine.Object.FindAnyObjectByType<PlayerInputs>().transform;
            var cc = rig.GetComponentInChildren<CharacterController>();
            var at = World(p, 0f, 1f, z);
            Physics.Raycast(at, Vector3.down, out var ground, 3f);
            cc.enabled = false;
            var eye = _p.Eye.position;
            rig.position += new Vector3(at.x - eye.x, ground.point.y + 0.03f - rig.position.y, at.z - eye.z);
            Physics.SyncTransforms();
            cc.enabled = true;
            _p.LookAt(World(p, 0f, p.Sill > 0.3f ? p.Sill + 0.5f : 1.1f, 0f));
        }

        float Side(CityPassage p) => p.Local(_p.Eye.position - City.Center).z;

        [UnityTest]
        public IEnumerator Door_OpensAndCloses_ByHand_AndYieldsToBullets()
        {
            yield return Open();
            int i = Find(OpeningKind.Door, LeafState.Closed);
            var p = CityOpenings.Get(i);
            Stand(p, 1.1f);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual("ouvrir", _p.DoorHint);
            Assert.IsTrue(Physics.Raycast(World(p, 0.3f, 1.2f, 1.1f), -p.Out, 1.6f), "fermée : elle arrête");
            _p.Interact();
            yield return Wait(() => CityOpenings.StateOf(i) == LeafState.Open, 2f, "ouverte à la main");
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(Physics.Raycast(World(p, 0f, 1.2f, 1.1f), -p.Out, 1.6f), "ouverte : on passe");
            CityOpenings.Toggle(i);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(LeafState.Closed, CityOpenings.StateOf(i));
            for (int shot = 0; shot < 2; shot++) CityOpenings.ServerPierce(i, 100f, World(p, 0f, 1f, 0f));
            Assert.AreEqual(LeafState.Closed, CityOpenings.StateOf(i), "deux balles ne suffisent pas");
            CityOpenings.ServerPierce(i, 100f, World(p, 0f, 1f, 0f));
            yield return null;
            Assert.AreEqual(LeafState.Broken, CityOpenings.StateOf(i));
            CityOpenings.Toggle(i);
            yield return null;
            Assert.AreEqual(LeafState.Broken, CityOpenings.StateOf(i), "cassée pour de bon");
            CityOpenings.ServerRenew();
            yield return null;
            Assert.AreEqual(p.Start, CityOpenings.StateOf(i), "nouvelle manche : remise en place");
        }

        [UnityTest]
        public IEnumerator Window_RunningGoesThrough_WalkingDoesNot_ClosedOneShatters([Values(LeafState.Open, LeafState.Closed)] LeafState state)
        {
            yield return Open(1); // sans adversaire, personne ne se blesse
            UnityEngine.Object.FindAnyObjectByType<Bot>().Blind = true;
            int i = Find(OpeningKind.Window, state);
            var p = CityOpenings.Get(i);
            Stand(p, 1.8f);
            yield return new WaitForSeconds(0.3f);
            var me = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            float whole = me.Health;
            _p.Move = Vector2.up;
            yield return new WaitForSeconds(1.6f);
            Assert.IsNull(_p.DoorHint == "ouvrir" ? _p.DoorHint : null, "de la rue, on ne l'ouvre pas");
            Assert.Greater(Side(p), 0f, "en marchant, on s'y poste");
            Assert.AreEqual(state, CityOpenings.StateOf(i));
            _p.Move = Vector2.zero;
            Stand(p, 1.8f);
            yield return new WaitForSeconds(0.2f);
            _p.Move = Vector2.up;
            _p.Sprint = true;
            yield return Wait(() => Side(p) < -0.4f, 4f, "passé de l'autre côté");
            _p.Sprint = false;
            _p.Move = Vector2.zero;
            yield return new WaitForSeconds(1f);
            Assert.Less(Side(p), -0.3f);
            Assert.AreEqual(state == LeafState.Open ? LeafState.Open : LeafState.Broken, CityOpenings.StateOf(i));
            Assert.AreEqual(state == LeafState.Open ? whole : whole - VaultRules.Cut, me.Health, 2.5f, "la vitre coupe un peu, une fenêtre ouverte non");
            Assert.IsFalse(UnityEngine.Object.FindAnyObjectByType<RigLocomotion>().Vaulting);
        }

        [UnityTest]
        public IEnumerator Bullet_BreaksTheGlass()
        {
            yield return Open(1);
            UnityEngine.Object.FindAnyObjectByType<Bot>().Blind = true;
            int i = Find(OpeningKind.Window, LeafState.Closed);
            var p = CityOpenings.Get(i);
            CityOpenings.ServerShootGlass(World(p, 0.25f, p.Sill + 0.5f, 5f), -p.Out, 20f);
            yield return null;
            Assert.AreEqual(LeafState.Closed, CityOpenings.StateOf(i), "le châssis tient");
            Assert.AreEqual(CityPassages.RightPane, CityOpenings.LostOf(i), "seule la vitre touchée");
            // Une grenade lancée ne brise que celle qu'elle traverse, et passe.
            var g = ThrownGrenade.Launch(GrenadeKind.Smoke, World(p, -0.3f, p.Sill + 0.6f, 1.5f), -p.Out * 9f + Vector3.up * 0.6f, null);
            yield return Wait(() => CityOpenings.LostOf(i) == CityPassages.BothPanes, 1f, "l'autre vitre");
            yield return new WaitForSeconds(0.3f);
            Assert.Less(p.Local(g.transform.position - City.Center).z, -0.2f, "elle est entrée");
            Assert.AreEqual(LeafState.Closed, CityOpenings.StateOf(i));
            UnityEngine.Object.Destroy(g.gameObject);
            // Vitres déjà brisées : le châssis cède au passage, sans blesser.
            var me = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            float whole = me.Health;
            Stand(p, 1.8f);
            yield return new WaitForSeconds(0.2f);
            (_p.Move, _p.Sprint) = (Vector2.up, true);
            yield return Wait(() => Side(p) < -0.4f, 4f, "passé de l'autre côté");
            (_p.Move, _p.Sprint) = (Vector2.zero, false);
            yield return null;
            Assert.AreEqual(LeafState.Broken, CityOpenings.StateOf(i));
            Assert.AreEqual(whole, me.Health, 0.01f);
            CityOpenings.ServerRenew();
            yield return null;
            Assert.AreEqual((p.Start, p.Lost), (CityOpenings.StateOf(i), CityOpenings.LostOf(i)), "neuve à la manche suivante");
        }

        /// <summary>Voiture : la balle brise la vitre et passe ; plus bas, la portière l'arrête.</summary>
        [UnityTest]
        public IEnumerator Bullet_GoesThroughACar_ByItsWindows()
        {
            yield return Open();
            var pane = UnityEngine.Object.FindObjectsByType<CarPane>(FindObjectsSortMode.None).First(p => p.Look && p.Look.enabled && p.Index % CarShape.Panes >= 2);
            var other = UnityEngine.Object.FindObjectsByType<CarPane>(FindObjectsSortMode.None).Single(p => p.Index == (pane.Index ^ 1));
            var across = (other.transform.position - pane.transform.position).normalized;
            Assert.IsTrue(pane.Look.enabled && other.Look.enabled);
            CityOpenings.ServerShootGlass(pane.transform.position - across * 1f, across, 4f);
            yield return null; yield return null;
            Assert.IsFalse(pane.Look.enabled, "brisée");
            Assert.IsFalse(other.Look.enabled, "l'autre côté aussi : la balle a traversé");
            CityOpenings.ServerRenew();
            yield return null; yield return null;
            Assert.IsTrue(pane.Look.enabled, "neuve à la manche suivante");
        }

        /// <summary>Lampadaires : éteints le jour, allumés la nuit, cassés d'une balle, neufs à la manche suivante ; dessous, un bot voit mieux.</summary>
        [UnityTest]
        public IEnumerator StreetLamps_LightAtNight_AndBreak()
        {
            yield return Open();
            var day = VRFPS.Range.TimeOfDay.Current;
            day.Preset = DayPreset.Noon;
            yield return new WaitForSeconds(0.3f);
            int i = Enumerable.Range(0, CityLights.Count).First(k => CityLights.Get(k).State == LampState.Works);
            var bulb = City.Center + CityLights.Get(i).Bulb;
            var feet = bulb + Vector3.down * 5.1f;
            Assert.AreEqual(0f, CityLights.LitOf(i));
            Assert.AreEqual(1f, CityLights.Seen(feet));
            day.Preset = DayPreset.DarkNight;
            yield return Wait(() => CityLights.LitOf(i) > 0.95f, 8f, "allumé");
            Assert.AreEqual(StreetLamps.Seen, CityLights.Seen(feet), 0.01f);
            Assert.AreEqual(1f, CityLights.Seen(feet + new Vector3(0f, 6f, 0f)), "au-dessus de la lampe");
            CityLights.ServerShoot(bulb + Vector3.forward * 5f, Vector3.back, 20f);
            yield return null; yield return null;
            Assert.AreEqual(0f, CityLights.LitOf(i), "cassé");
            CityOpenings.ServerRenew();
            yield return Wait(() => CityLights.LitOf(i) > 0.95f, 8f, "réparé");
        }

        /// <summary>Coupure : quelques balles dans une armoire électrique, et le quartier s'éteint ; plus loin, non ; puis le courant revient.</summary>
        [UnityTest]
        public IEnumerator PowerCut_DarkensTheDistrict_ThenComesBack()
        {
            yield return Open();
            var day = VRFPS.Range.TimeOfDay.Current;
            day.Preset = DayPreset.DarkNight;
            Assert.Greater(CityLights.Cabinets, 1, "des armoires dans les rues");
            var works = Enumerable.Range(0, CityLights.Count).Where(k => CityLights.Get(k).State == LampState.Works).ToList();
            bool Near(int c, int k) => PowerGrid.Cuts(CityLights.Cabinet(c) - City.Center, CityLights.Get(k).Foot);
            int cab = Enumerable.Range(0, CityLights.Cabinets).First(c => works.Count(k => Near(c, k)) >= 2 && works.Any(k => !Near(c, k)));
            var on = works.Where(k => Near(cab, k)).ToList();
            var off = works.Where(k => !Near(cab, k)).ToList();
            yield return Wait(() => works.All(k => CityLights.LitOf(k) > 0.95f), 10f, "tout allumé");
            var cam = Camera.main.transform;
            var at = CityLights.Cabinet(cab);
            var bulb = City.Center + CityLights.Get(on.OrderBy(k => (CityLights.Get(k).Foot - (at - City.Center)).sqrMagnitude).First()).Bulb;
            var eye = at + ((bulb - at).normalized * -9f) + Vector3.up * 3f;
            eye.y = at.y + 2.6f;
            Snap("courant-0", eye, bulb + Vector3.down * 2.5f);
            // Une vraie balle, de face.
            var hits = Physics.OverlapSphere(at, 0.3f);
            var face = Enumerable.Range(0, 16).Select(k => Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward).First(d => Physics.Raycast(at + d * 1.2f, -d, out var h, 2f) && (h.point - at).magnitude < 0.3f);
            for (int n = 0; n < 12 && CityLights.Powered(cab); n++)
            {
                Combat.Ballistics.Pellet(WeaponCatalog.Get(WeaponId.Rifle), at + face * 1.2f, -face, null, 0, new System.Collections.Generic.List<Vector3>(), new System.Collections.Generic.List<Vector3>(), new System.Collections.Generic.List<byte>());
                Assert.IsTrue(n > 0 || CityLights.Powered(cab), "pas d'une seule balle");
                yield return null;
            }
            Assert.IsFalse(CityLights.Powered(cab), "elle a sauté");
            yield return null;
            Snap("courant-1", eye, bulb + Vector3.down * 2.5f);
            foreach (int k in on) Assert.AreEqual(0f, CityLights.LitOf(k), "éteint");
            Assert.Less(CityLights.Count, 255 - PowerGrid.Squares, "assez de places");
            Assert.AreEqual(0f, CityLights.WindowsOf(PowerGrid.SquareOf(at - City.Center)), "les fenêtres aussi");
            Assert.IsTrue(Enumerable.Range(0, PowerGrid.Squares).Any(s => CityLights.WindowsOf(s) > 0.5f), "pas partout");
            foreach (int k in off) Assert.Greater(CityLights.LitOf(k), 0.95f, "l'autre quartier garde le sien");
            CityOpenings.ServerRepairNow();
            yield return Wait(() => on.All(k => CityLights.LitOf(k) > 0.95f), 10f, "rallumé");
            Assert.IsTrue(CityLights.Powered(cab));
            Combat.Blast.Strike(at + face, null);
            yield return null; yield return null;
            Assert.IsFalse(CityLights.Powered(cab), "une grenade aussi");
            CityOpenings.ServerRenew();
            yield return null; yield return null;
            Assert.IsTrue(CityLights.Powered(cab), "neuf à la manche suivante");
        }

        /// <summary>Haut-parleurs : l'hôte les fait parler, le son vient du poteau, un tir voisin arrête la bande, une balle les fait taire pour de bon.</summary>
        [UnityTest]
        public IEnumerator Loudspeakers_TalkAndFallSilent()
        {
            yield return Open(0);
            VRFPS.Range.TimeOfDay.Current.Preset = DayPreset.Noon;
            var v = StreetVoice.Current;
            Assert.That(v.Count, Is.InRange(2, StreetSpeakers.Most));
            Assert.AreEqual(-1, v.Speaking);
            v.ServerSpeak(0);
            yield return Wait(() => v.Speaking == 0 && v.Mouth.isPlaying, 5f, "il parle");
            Assert.IsTrue(StreetSpeakers.Of(SpeakerMood.Day).Contains(v.Line) || StreetSpeakers.DamagedLines.Contains(v.Line), "un message du jour");
            Assert.Less((v.Mouth.transform.position - StreetVoice.HornOf(0, 0)).magnitude, 0.6f, "le son vient de là");
            v.ServerSpeak(1);
            yield return Wait(() => v.Speaking == 1 && v.Mouth.isPlaying, 5f, "un seul à la fois");
            // On tire juste à côté : la bande s'arrête, mais il marche encore.
            VRFPS.Audio.Sfx.Play(VRFPS.Audio.SoundId.ShotRifle, StreetVoice.HornOf(1, 0) + Vector3.down * 4f);
            StreetVoice.ServerHeard(StreetVoice.HornOf(1, 0) + Vector3.down * 4f);
            yield return Wait(() => v.Speaking < 0, 3f, "coupé par le tir");
            Assert.IsTrue(v.Works(1));
            Assert.AreEqual(SpeakerMood.Fight, v.MoodOf(1), "on se bat tout près");
            // Le courant : la nuit seulement, et il parle quand même.
            v.ServerSpeak(1);
            yield return Wait(() => v.Speaking == 1 && v.Mouth.isPlaying, 5f, "il reprend");
            var horn = StreetVoice.HornOf(1, 0);
            var out_ = (horn - StreetVoice.HornOf(1, 1)).normalized;
            Snap("hautparleur-0", horn + out_ * 1.6f + Vector3.down * 0.9f + Vector3.Cross(out_, Vector3.up) * 1.5f, horn - out_ * 0.4f);
            Combat.Ballistics.Pellet(WeaponCatalog.Get(WeaponId.Rifle), horn + out_ * 6f, -out_, null, 0, new System.Collections.Generic.List<Vector3>(), new System.Collections.Generic.List<Vector3>(), new System.Collections.Generic.List<byte>());
            yield return null; yield return null;
            Assert.IsFalse(v.Works(1), "cassé");
            Assert.Less(v.Speaking, 0, "tu au milieu d'un mot");
            v.ServerSpeak(1);
            yield return null; yield return null;
            Assert.Less(v.Speaking, 0, "il ne parle plus");
            Snap("hautparleur-1", horn + out_ * 1.6f + Vector3.down * 0.9f + Vector3.Cross(out_, Vector3.up) * 1.5f, horn - out_ * 0.4f);
            Snap("hautparleur-2", horn + out_ * 12f + Vector3.down * 2.8f + Vector3.Cross(out_, Vector3.up) * 3f, horn);
            Combat.Blast.Strike(StreetVoice.HornOf(0, 0) + out_ * 2f, null);
            yield return null; yield return null;
            Assert.IsFalse(v.Works(0), "une grenade aussi");
            CityOpenings.ServerRenew();
            yield return null; yield return null;
            Assert.IsTrue(v.Works(0) && v.Works(1), "neufs à la manche suivante");
        }

        static void Snap(string name, Vector3 eye, Vector3 look)
        {
            var cam = Camera.main;
            var was = new Pose(cam.transform.position, cam.transform.rotation);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var rt = new RenderTexture(1280, 720, 24);
            var target = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = target;
            RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes($".superpowers/photos/{name}.png", t.EncodeToPNG());
            UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(rt);
            cam.transform.SetPositionAndRotation(was.position, was.rotation);
        }

        /// <summary>Surveillance : elle filme un soldat devant elle, une balle la casse et finit le passage, la partie est rangée, puis elle est réparée.</summary>
        [UnityTest]
        public IEnumerator StreetCameras_FilmAndBreak()
        {
            string folder = System.IO.Path.Combine(Application.temporaryCachePath, "PartiesEssai"), before = TapeRecorder.Folder;
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            TapeRecorder.Folder = folder;
            try
            {
                yield return Open(1);
                VRFPS.Range.TimeOfDay.Current.Preset = DayPreset.Noon;
                var bot = UnityEngine.Object.FindAnyObjectByType<Bot>();
                bot.Blind = true;
                var watch = StreetWatch.Current;
                var recorder = watch.GetComponent<TapeRecorder>();
                Assert.That(watch.Count, Is.InRange(3, StreetCameras.Most));
                if (!recorder.enabled) Assert.Ignore("sans carte graphique");
                int i = -1;
                var agent = bot.GetComponent<NavMeshAgent>();
                yield return Wait(() =>
                {
                    if (recorder.Filming >= 0) { i = recorder.Filming; return true; }
                    var v = watch.View(0);
                    if (NavMesh.SamplePosition(v.position + Vector3.ProjectOnPlane(v.forward, Vector3.up).normalized * 12f + Vector3.down * 3.5f, out var hit, 4f, NavMesh.AllAreas)) agent.Warp(hit.position);
                    return false;
                }, 15f, "une caméra filme");
                yield return Wait(() => recorder.Taken >= 4, 10f, "des images");
                Assert.IsTrue(watch.Works(i));
                var head = StreetWatch.HeadOf(i);
                StreetWatch.ServerShoot(head + Vector3.forward * 5f, Vector3.back, 20f);
                yield return null; yield return null;
                Assert.IsFalse(watch.Works(i), "cassée");
                yield return Wait(() => recorder.Filming != i, 2f, "elle ne filme plus");
                yield return Wait(() => TapeRecorder.Writing.IsCompleted && VideoTape.Load(folder).Count == 1, 5f, "partie rangée");
                var tape = VideoTape.Load(folder)[0];
                Assert.AreEqual(watch.Get(i).Number, tape.Shots[0].Camera);
                Assert.IsTrue(tape.Shots[0].Cut);
                var image = new Texture2D(2, 2);
                Assert.IsTrue(image.LoadImage(tape.Shots[0].Frames[0]));
                Assert.AreEqual((320, 180), (image.width, image.height));
                UnityEngine.Object.Destroy(image);
                CityOpenings.ServerRenew();
                yield return null; yield return null;
                Assert.IsTrue(watch.Works(i), "réparée");
            }
            finally { TapeRecorder.Folder = before; }
        }

        [UnityTest]
        public IEnumerator Bot_PushesAClosedDoor()
        {
            yield return Open(1);
            var bot = UnityEngine.Object.FindAnyObjectByType<Bot>();
            bot.Blind = true;
            int i = Find(OpeningKind.Door, LeafState.Closed);
            var p = CityOpenings.Get(i);
            Assert.IsTrue(NavMesh.SamplePosition(World(p, 0f, 0.1f, 1.8f), out var from, 1.5f, NavMesh.AllAreas), "sol devant");
            Assert.IsTrue(NavMesh.SamplePosition(World(p, 0f, 0.1f, -1.6f), out var to, 0.8f, NavMesh.AllAreas), "sol dedans");
            var agent = bot.GetComponent<NavMeshAgent>();
            bot.enabled = false; // sinon il va chercher une arme ailleurs
            bot.ServerPlace(from.position, Quaternion.LookRotation(-p.Out).eulerAngles.y);
            Assert.IsTrue(agent.SetDestination(to.position));
            for (float t = 0f; t < 6f && p.Local(bot.transform.position - City.Center).z > -0.8f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(LeafState.Open, CityOpenings.StateOf(i));
            Assert.Less(p.Local(bot.transform.position - City.Center).z, -0.5f, "il est entré");
        }

        [UnityTest]
        public IEnumerator Duel_ThePlaneReallyCrashes_BreaksGlass_WreckStays()
        {
            yield return Open(1); // sans adversaire, personne ne risque rien
            UnityEngine.Object.FindAnyObjectByType<Bot>().Blind = true;
            var sky = CitySky.Current;
            Assert.IsNotNull(sky);
            sky.Launch(SkyEventKind.Duel, SkyPlan.HitAt - 2f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(SkyEventKind.Duel, sky.Playing);
            Assert.IsNull(sky.WreckOnGround);
            var me = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            yield return Wait(() => sky.WreckOnGround, 30f, "chute");
            Assert.Less(Vector3.Distance(sky.WreckOnGround.transform.position, sky.Site), 0.1f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(me.Alive, "au départ, on ne risque rien");
            Assert.IsTrue(Physics.CheckSphere(sky.Site + Vector3.up * 0.8f, 1.5f, 1), "on s'abrite derrière");
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if (p.Kind == OpeningKind.Window && !p.Bare && CityOpenings.StateOf(i) == LeafState.Closed && (City.Center + p.Foot - sky.Site).magnitude < 35f) Assert.AreEqual(CityPassages.BothPanes, CityOpenings.LostOf(i), "vitres soufflées");
            }
            sky.Launch(SkyEventKind.Duel);
            yield return null;
            Assert.AreEqual(SkyEventKind.Patrol, sky.Playing, "un seul avion tombe par ville");
            Assert.IsTrue(sky.WreckOnGround);
        }
    }
}
