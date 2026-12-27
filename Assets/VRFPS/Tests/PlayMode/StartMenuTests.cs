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
using VRFPS.Range;
using VRFPS.Urban;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.Shop;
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
        public IEnumerator Hideout_TitleStays_GuardsMove_CameraShowsWhatItFilms()
        {
            var logo = GameObject.Find("Logo").transform;
            var at = logo.position;
            Press(StartAction.OpenCreate);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(logo.gameObject.activeInHierarchy, "le titre reste pendant le trajet");
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(logo.gameObject.activeInHierarchy);
            Assert.Less(Vector3.Distance(at, logo.position), 1e-4f, "à sa place");
            Press(StartAction.Back);
            yield return new WaitForSeconds(1.3f);

            // La ligne visée grésille un court instant, puis redevient nette, sans bouger de sa place.
            _menu.Glow(1);
            var line = GameObject.Find("Texte1").GetComponent<TMPro.TextMeshPro>();
            var place = line.transform.localPosition;
            if (!Preferences.Film) Assert.Ignore("rendu net choisi sur ce PC : pas de grésillement");
            Assert.IsTrue(GameObject.Find("Texte1 rouge").GetComponent<TMPro.TextMeshPro>().enabled, "franges");
            yield return null;
            Assert.AreEqual(place, line.transform.localPosition);
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(GameObject.Find("Texte1 rouge").GetComponent<TMPro.TextMeshPro>().enabled, "plus rien");

            var eye = _menu.Inputs.Head;
            var home = new Pose(eye.position, eye.rotation);
            var film = _menu.Filming;
            var to = film.Body.position - eye.position;
            Assert.IsTrue(film.Pointed(eye.position, to), "un clic dessus");
            Assert.IsFalse(film.Pointed(eye.position, Quaternion.Euler(0f, 9f, 0f) * to), "pas à côté");
            _menu.StartWatching();
            yield return null;
            Assert.Less(Vector3.Distance(film.Eye.position, eye.position), 0.01f, "l'image de la caméra sport");
            Assert.IsFalse(logo.gameObject.activeInHierarchy, "ni titre ni liste dessus");
            _menu.StopWatching();
            yield return null;
            Assert.Less(Vector3.Distance(home.position, eye.position), 0.03f, "retour à sa place");
            Assert.IsTrue(logo.gameObject.activeInHierarchy);

            var guards = UnityEngine.Object.FindObjectsByType<MenuFighter>(FindObjectsSortMode.None);
            Assert.AreEqual(2, guards.Length);
            Time.timeScale = 12f;
            try { yield return Wait(() => guards.All(g => g.Walking || g.At != new Vector2(g.transform.position.x, g.transform.position.z)), 10f, "les gardes changent de place"); }
            finally { Time.timeScale = 1f; }
        }

        /// <summary>La télévision : visible de l'accueil, elle s'ouvre, montre une vraie image, et s'éteint.</summary>
        [UnityTest]
        public IEnumerator Television_ShowsAPlayedTape()
        {
            var eye = _menu.Inputs.Head;
            var tele = _menu.Television;
            var seen = eye.GetComponent<Camera>().WorldToViewportPoint(tele.transform.position);
            Assert.That(seen.z > 0f && seen.x > 0.05f && seen.x < 0.97f && seen.y > 0.05f && seen.y < 0.95f, "à l'image : " + seen);
            Assert.IsTrue(tele.Pointed(eye.position, tele.transform.position - eye.position));
            Assert.IsFalse(tele.Pointed(eye.position, eye.forward));

            var picture = new Texture2D(32, 18);
            var tape = new VideoTape { Map = MatchMap.Dense, Mode = MatchMode.Survival, Played = DateTime.Now };
            var shot = new TapeShot { Camera = 4, At = DateTime.Now, Rate = 6f, Cut = true };
            for (int i = 0; i < 6; i++) shot.Frames.Add(picture.EncodeToJPG());
            tape.Shots.Add(shot);
            UnityEngine.Object.Destroy(picture);
            yield return new WaitForSecondsRealtime(0.5f); // les vraies, s'il y en a, sont lues
            _menu.Model.SetTapes(new[] { tape });
            _menu.Model.OpenTapes();
            yield return new WaitForSecondsRealtime(1.4f);
            Assert.Less(Vector3.Angle(eye.forward, tele.transform.position - eye.position), 10f, "on est devant");
            Press(StartAction.PlayTape);
            yield return null;
            yield return null;
            Assert.AreEqual("CAM 04", GameObject.Find("Caméra").GetComponent<TMPro.TextMeshPro>().text);
            yield return Wait(() => !_menu.Model.Playing, 4f, "la bande finit d'elle-même");
            Press(StartAction.Back);
            yield return new WaitForSecondsRealtime(1.4f);
            Assert.AreEqual(StartPage.Home, _menu.Model.Page);
        }

        /// <summary>Cassette : l'accord d'abord, puis téléchargée d'une adresse de ce PC, écoutée jusqu'au bout, et plus aucun fichier ; la fois d'après, l'autre enregistrement.</summary>
        [UnityTest]
        public IEnumerator Cassette_AskedHeardAndDestroyed()
        {
            string before = VRFPS.Shop.ProgressFile.Folder, folder = System.IO.Path.Combine(Application.temporaryCachePath, "progression-tele");
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            VRFPS.Shop.ProgressFile.Folder = folder;
            string kept = System.IO.Path.Combine(Application.temporaryCachePath, "cassette.ogg");
            var tape = VRFPS.Urban.CassetteHunt.All[0];
            var asked = new System.Collections.Generic.List<string>();
            var listener = new System.Net.HttpListener();
            var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); // Windows réserve des plages de ports
            probe.Start();
            string source = "http://127.0.0.1:" + ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            listener.Prefixes.Add(source + "/");
            listener.Start();
            byte[] give = null, worn = null;
            void Answer(IAsyncResult r)
            {
                try
                {
                    var c = listener.EndGetContext(r);
                    lock (asked) asked.Add(c.Request.Url.AbsolutePath);
                    var send = worn != null && c.Request.Url.AbsolutePath.EndsWith(tape.File(true)) ? worn : give;
                    if (send == null) c.Response.StatusCode = 404; else c.Response.OutputStream.Write(send, 0, send.Length);
                    c.Response.Close();
                    listener.BeginGetContext(Answer, null);
                }
                catch (Exception) { } // fermé
            }
            listener.BeginGetContext(Answer, null);
            VRFPS.Session.Updater.Trial = source;
            var (sizes, prints) = ((long[])tape.Size.Clone(), (string[])tape.Print.Clone());
            try
            {
                VRFPS.Shop.ProgressFile.Do(p => p.Find(tape.Number));
                yield return new WaitForSecondsRealtime(0.5f);
                var eye = _menu.Inputs.Head;
                var tele = _menu.Television;
                _menu.OpenTelevision();
                yield return new WaitForSecondsRealtime(1.4f);
                _menu.Model.Press(_menu.Model.Items.ToList().FindIndex(i => i.Action == StartAction.TapeShelf && i.Index == 1));
                yield return null;
                Snap("tele-0");
                Press(StartAction.Analyse);
                yield return null;
                Snap("tele-1");
                Assert.IsEmpty(asked, "rien sans son accord");
                Press(StartAction.Accept);
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.List, 8f, "rien de publié");
                Assert.AreEqual("PAS DE SIGNAL", _menu.Model.ReelNote);
                Assert.IsFalse(VRFPS.Shop.ProgressFile.Now.Heard(tape.Number), "elle reste à analyser");
                give = System.IO.File.ReadAllBytes("Assets/VRFPS/Resources/VRFPS/Marechal/HP-13.ogg");
                Press(StartAction.Analyse);
                Press(StartAction.Accept);
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.List, 8f, "mauvaise empreinte");
                Assert.AreEqual("BANDE ABÎMÉE", _menu.Model.ReelNote);
                var clear = give;
                var code = VRFPS.Urban.CassetteHunt.CodeOf(tape.Number);
                Assume.That(code, Is.Not.Null, "codes absents : copie publique du projet");
                Assert.IsNull(VRFPS.Urban.CassetteHunt.CodeOf(VRFPS.Urban.CassetteHunt.All[1].Number), "pas de code sans l'avoir trouvée");
                void Publish(byte[] first, byte[] second)
                {
                    (give, worn) = (first, second);
                    using var sha = System.Security.Cryptography.SHA256.Create();
                    for (int k = 0; k < 2; k++)
                    {
                        var b = k == 0 ? first : second;
                        (tape.Size[k], tape.Print[k]) = (b.Length, string.Concat(sha.ComputeHash(b).Select(x => x.ToString("x2"))));
                    }
                }
                Publish(clear, clear); // en clair, ou chiffré pour une autre : refusé
                Press(StartAction.Analyse);
                Press(StartAction.Accept);
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.List, 8f, "mauvais code");
                Assert.AreEqual("CODE REFUSÉ", _menu.Model.ReelNote);
                Publish(TapeCode.Seal(clear, code, tape.Number, false), TapeCode.Seal(clear, code, tape.Number, true));
                Press(StartAction.Analyse);
                Press(StartAction.Accept);
                yield return new WaitForSecondsRealtime(0.8f);
                Snap("tele-2");
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.Listening, 8f, "on l'écoute");
                Assert.IsFalse(System.IO.File.Exists(kept), "le fichier est détruit");
                yield return new WaitForSecondsRealtime(3f);
                Snap("tele-3");
                Assert.IsFalse(VRFPS.Shop.ProgressFile.Now.Heard(tape.Number), "pas encore finie");
                Press(StartAction.StopReel);
                yield return null;
                Assert.IsFalse(VRFPS.Shop.ProgressFile.Now.Heard(tape.Number), "coupée : elle ne compte pas");
                Press(StartAction.Analyse);
                Press(StartAction.Accept);
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.Listening, 8f, "encore");
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.List, 14f, "jusqu'au bout");
                Assert.IsTrue(VRFPS.Shop.ProgressFile.Now.Heard(tape.Number));
                Assert.IsTrue(_menu.Model.Reel.Value.Heard);
                Assert.IsFalse(asked[asked.Count - 1].EndsWith(tape.File(true)));
                Press(StartAction.Analyse);
                Press(StartAction.Accept);
                yield return Wait(() => _menu.Model.Step == StartMenuModel.ReelStep.Listening, 8f, "réécoute");
                Assert.IsTrue(asked[asked.Count - 1].EndsWith(tape.File(true)), "l'enregistrement usé");
                Press(StartAction.StopReel);
                Assert.IsFalse(System.IO.File.Exists(kept));
            }
            finally
            {
                VRFPS.Session.Updater.Trial = null;
                VRFPS.Shop.ProgressFile.Folder = before;
                listener.Close();
                for (int k = 0; k < 2; k++) (tape.Size[k], tape.Print[k]) = (sizes[k], prints[k]);
            }
        }

        void Snap(string name)
        {
            var cam = _menu.Inputs.Head.GetComponent<Camera>();
            var rt = new RenderTexture(1280, 720, 24);
            var was = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            System.IO.Directory.CreateDirectory(".superpowers/photos");
            System.IO.File.WriteAllBytes($".superpowers/photos/{name}.png", t.EncodeToPNG());
            UnityEngine.Object.Destroy(t); UnityEngine.Object.Destroy(rt);
        }

        [UnityTest]
        public IEnumerator Panel_FacesThePlayer_AllButtonsInside()
        {
            var eye = _menu.Inputs.Head;
            var camera = eye.GetComponent<Camera>();
            Assert.Less(Vector3.Angle(eye.forward, _menu.transform.position - eye.position), 25f, "l'accueil est à gauche, la planque à droite");
            var half = StartMenuModel.PanelSize * 0.5f;
            foreach (var page in new[] { StartAction.OpenCreate, StartAction.Back, StartAction.OpenJoin, StartAction.Back, StartAction.OpenSettings, StartAction.OpenControls, StartAction.Back, StartAction.Back,
                StartAction.OpenUpdate, StartAction.Back, StartAction.OpenQuit })
            {
                Press(page);
                yield return new WaitForSecondsRealtime(1.4f); // la caméra y va
                foreach (var i in _menu.Model.Items.Where(i => i.Button))
                    foreach (int s in new[] { -1, 1 })
                    {
                        var at = camera.WorldToViewportPoint(_menu.transform.TransformPoint(i.Center + i.Size * (0.5f * s)));
                        Assert.IsTrue(at.z > 0f && at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f, _menu.Model.Page + " : « " + i.Label + " » hors de l'écran, " + at);
                    }
                foreach (var i in _menu.Model.Items)
                    Assert.IsTrue(Mathf.Abs(i.Center.x) + i.Size.x * 0.5f <= half.x && Mathf.Abs(i.Center.y) + i.Size.y * 0.5f <= half.y, i.Label);
            }
        }

        [UnityTest]
        public IEnumerator EachButton_HasItsOwnPlace_TheViewWidensThenDives()
        {
            var eye = _menu.Inputs.Head.GetComponent<Camera>();
            float rest = eye.fieldOfView;
            var places = new System.Collections.Generic.List<Vector3> { _menu.transform.position };
            foreach (var open in new[] { StartAction.OpenCreate, StartAction.OpenJoin, StartAction.OpenSettings, StartAction.OpenUpdate, StartAction.OpenQuit })
            {
                Press(open);
                float widest = 0f, smallest = 9f;
                for (float end = Time.realtimeSinceStartup + 1.4f; Time.realtimeSinceStartup < end;)
                {
                    yield return null;
                    widest = Mathf.Max(widest, eye.fieldOfView);
                    smallest = Mathf.Min(smallest, _menu.transform.localScale.x);
                }
                Assert.Greater(widest, rest + 5f, open + " : la vue s'élargit en route");
                Assert.AreEqual(rest, eye.fieldOfView, 0.1f, open + " : puis se resserre");
                Assert.Less(smallest, _menu.transform.localScale.x * 0.8f, open + " : la page grandit");
                foreach (var p in places) Assert.Greater(Vector3.Distance(p, _menu.transform.position), 0.5f, open + " : sa propre place");
                places.Add(_menu.transform.position);
                Press(StartAction.Back);
                yield return new WaitForSecondsRealtime(1.3f);
            }
        }

        [UnityTest]
        public IEnumerator Shop_IsWalkedTo_BuysWithoutAMatch_ThenHome()
        {
            string folder = System.IO.Path.Combine(Application.temporaryCachePath, "essai-accueil-magasin");
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            ProgressFile.Folder = folder;
            int outfit = _menu.Model.Outfit, figure = _menu.Model.Figure;
            try
            {
                var eye = _menu.Inputs.Head;
                var home = eye.position;
                Assert.IsFalse(_menu.Annex.Shown, "rien à dessiner tant qu'on n'y va pas");
                Press(StartAction.Shop, 2);
                yield return null;
                Assert.IsTrue(_menu.Annex.Shown);
                bool doorway = false;
                float start = Time.realtimeSinceStartup;
                yield return Wait(() =>
                {
                    var p = eye.position;
                    if (Mathf.Abs(p.z + 2.45f) < 0.25f) { doorway = true; Assert.AreEqual(-1.55f, p.x, 0.35f, "par la porte"); }
                    return p.z < -3f && Vector3.Distance(p, _menu.Stations.First(s => s.Has(StartPage.Counter)).View.position) < 0.03f;
                }, 6f, "au comptoir");
                Assert.IsTrue(doorway);
                Assert.Less(Time.realtimeSinceStartup - start, 4.5f, "trajet court");
                Assert.IsFalse(NetworkManager.Singleton, "ni partie ni réseau");
                Assert.AreEqual(SessionBootstrap.MenuScene, SceneManager.GetActiveScene().name);

                ProgressFile.Do(p => { p.Earn(700); return true; });
                yield return null;
                Assert.IsTrue(_menu.Annex.Counter.Press("Métaux"));
                yield return null;
                Assert.IsTrue(_menu.Annex.Counter.Press("ACHETER"));
                yield return null;
                Assert.Less(ProgressFile.Now.Points, 700, "acheté");

                // Les boutons du bas ne couvrent aucun bouton du plateau.
                var cam = eye.GetComponent<Camera>();
                foreach (var page in new[] { StartPage.Counter, StartPage.Bench })
                {
                    if (_menu.Model.Page != page) { Press(StartAction.Shop, 1); yield return new WaitForSecondsRealtime(2.5f); }
                    var board = page == StartPage.Counter ? _menu.Annex.Counter : _menu.Annex.Bench.Screen;
                    foreach (var b in board.GetComponentsInChildren<ScreenButton>())
                    {
                        var at = cam.WorldToViewportPoint(b.transform.position);
                        Assert.IsTrue(at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f, page + " : " + b.name + " hors de l'image " + at);
                        Assert.AreSame(b, _menu.Annex.Under(new Ray(eye.position, b.transform.position - eye.position)), page + " : " + b.name);
                    }
                }

                Press(StartAction.Shop, 0);
                yield return new WaitForSecondsRealtime(2.5f);
                Assert.IsTrue(_menu.Annex.Rack.Screen.Press("Veste >"));
                yield return Wait(() => outfit != _menu.Model.Outfit, 6f, "la veste passe devant la glace");
                Assert.AreEqual(_menu.Model.Outfit, PlayerPrefs.GetInt(VRFPS.Weapons.HolsterRig.PrefKey(SettingId.OutfitColor)), "gardé pour les parties");
                yield return new WaitForSecondsRealtime(0.5f);

                Press(StartAction.Back);
                yield return Wait(() => Vector3.Distance(eye.position, home) < 0.05f && !_menu.Annex.Shown, 6f, "revenu, porte refermée");
            }
            finally
            {
                _menu.Model.Wear(outfit, figure);
                PlayerPrefs.SetInt(VRFPS.Weapons.HolsterRig.PrefKey(SettingId.OutfitColor), outfit);
                PlayerPrefs.SetInt(VRFPS.Weapons.HolsterRig.PrefKey(SettingId.Figure), figure);
                ProgressFile.Folder = null;
            }
        }

        /// <summary>Page Rejoindre : la touche s'enfonce et remonte, muette ou non ; les lampes vivent pendant l'appel et s'éteignent en cas d'échec.</summary>
        [UnityTest]
        public IEnumerator Radio_KeysMove_LampsFollowTheCall()
        {
            yield return MenuReady();
            Press(StartAction.OpenJoin);
            yield return new WaitForSecondsRealtime(1.5f);
            var radio = _menu.Radio;
            float Deepest() => radio.Keys.sharedMesh.vertices.Max(v => v.z);
            float rest = Deepest();
            foreach (char c in "0K")
            {
                Press(StartAction.Key, RadioKeys.Of(c));
                Assert.Greater(radio.GlowOf(RadioKeys.Of(c)), 0.9f, c + " ne s'éclaire pas");
                float most = rest;
                for (float t = 0f; t < 1f && (t < 0.1f || radio.Moving); t += Time.unscaledDeltaTime) { most = Mathf.Max(most, Deepest()); yield return null; }
                Assert.Greater(most, rest + 0.001f, c + " ne s'enfonce pas");
                Assert.AreEqual(rest, Deepest(), 1e-5f, c + " ne remonte pas");
            }
            Assert.AreEqual("K", _menu.Model.Code, "le 0 n'écrit rien");
            yield return Wait(() => radio.GlowOf(RadioKeys.Of('K')) < 0.01f, 1f, "la touche s'éteint");
            _menu.Model.Call("ABC234");
            yield return Wait(() => radio.GlowOf(RadioKeys.Join) > 0.6f, 1f, "« Rejoindre » allumé");
            yield return Wait(() => radio.GlowOf(RadioKeys.Join) < 0.4f, 1f, "un creux");
            yield return Wait(() => radio.GlowOf(RadioKeys.Join) > 0.95f, 1f, "il revient");
            yield return Wait(() => radio.Lit.Any(l => l >= 0.25f), 6f, "lampes qui s'animent");
            _menu.Model.NoAnswer("Aucune partie à ce code");
            yield return Wait(() => radio.Lit.All(l => l == 0f), 2f, "lampes éteintes");
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(radio.Lit.All(l => l == 0f), "elles restent éteintes");
        }

        /// <summary>Tableau des réglages : le levier bascule, le curseur glisse jusqu'à sa valeur, et tout est rendu comme on l'a trouvé.</summary>
        [UnityTest]
        public IEnumerator Board_LeverAndSliderReallyMove()
        {
            yield return MenuReady();
            Press(StartAction.OpenSettings);
            yield return new WaitForSecondsRealtime(1.5f);
            var before = _menu.Model.Choices;
            float angle = _menu.Board.AngleOf(BoardRow.Steady);
            Press(StartAction.Steady, before.Steady ? 0 : 1);
            yield return Wait(() => Mathf.Abs(_menu.Board.AngleOf(BoardRow.Steady) + angle) < 0.01f, 2f, "levier de l'autre côté");
            Assert.Greater(Mathf.Abs(angle), 20f);
            float part = before.Volume > 5 ? 0.2f : 0.8f;
            Assert.IsTrue(_menu.PressAt(BoardPanel.Point(BoardPanel.TrackLeft + BoardPanel.TrackWide * part, BoardPanel.RowY(0, BoardPanel.Rows(false, _menu.Model.Touch).Length))));
            Assert.AreEqual(Mathf.RoundToInt(part * 10f), _menu.Model.Choices.Volume);
            yield return Wait(() => Mathf.Abs(_menu.Board.PartOf(BoardRow.Volume) - part) < 0.001f, 2f, "curseur en place");
            _menu.Model.Nudge(StartAction.Volume, before.Volume - _menu.Model.Choices.Volume);
            Press(StartAction.Steady, before.Steady ? 1 : 0); // enregistre aussi le volume d'avant
            Assert.AreEqual(before, _menu.Model.Choices);
        }

        /// <summary>Feuille des touches : rayée, gardée (Échap), puis corrigée ; à la fin l'écriture de la case est bien là.</summary>
        [UnityTest]
        public IEnumerator Keys_StruckThenCorrected()
        {
            yield return MenuReady();
            Press(StartAction.OpenSettings);
            Press(StartAction.OpenControls);
            yield return new WaitForSecondsRealtime(1.5f);
            var sheet = _menu.Keysheet;
            int was = VRFPS.Desktop.KeyMap.Now[GameKey.Cycle];
            GameObject Mark(string name) => sheet.transform.Find(name).gameObject;
            try
            {
                Press(StartAction.Bind, (int)GameKey.Cycle);
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.IsTrue(Mark("Rature").activeSelf);
                _menu.Model.StopListening();
                yield return Wait(() => !sheet.Working && !Mark("Rature").activeSelf, 1f, "la rature s'efface");
                Press(StartAction.Bind, (int)GameKey.Cycle);
                yield return new WaitForSecondsRealtime(0.4f);
                VRFPS.Desktop.KeyMap.Set(GameKey.Cycle, (int)UnityEngine.InputSystem.Key.F7);
                _menu.Model.StopListening();
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.IsTrue(Mark("Correcteur").activeSelf);
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.Greater(Mark("Nouvelle touche").GetComponent<TMPro.TextMeshPro>().textInfo.characterInfo.Count(c => c.isVisible), 0, "la nouvelle s'écrit sur le blanc");
                yield return Wait(() => !sheet.Working && !Mark("Correcteur").activeSelf, 3f, "le blanc disparaît");
                var word = _menu.GetComponentsInChildren<TMPro.TextMeshPro>().First(t => t.enabled && t.text == "F7");
                Assert.AreEqual(TapeLook.Hand, word.font, "à la main");
            }
            finally { VRFPS.Desktop.KeyMap.Set(GameKey.Cycle, was); }
        }

        /// <summary>Poste de liaison : l'écran s'écrit, une ligne est choisie d'avance ; ailleurs les écritures reviennent.</summary>
        [UnityTest]
        public IEnumerator Terminal_WritesItself_ThenTheOtherPagesAreIntact()
        {
            yield return MenuReady();
            Press(StartAction.OpenUpdate);
            yield return new WaitForSecondsRealtime(1.5f);
            var texts = _menu.GetComponentsInChildren<TMPro.TextMeshPro>().Where(t => t.name.StartsWith("Texte") && !t.name.Contains(" ")).ToArray();
            Assert.IsTrue(texts.All(t => t.enabled), "tout est écrit");
            Assert.IsTrue(texts.Any(t => t.text == "> CHERCHER"), string.Join(" | ", texts.Select(t => t.text)));
            Press(StartAction.Back);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.IsTrue(_menu.GetComponentsInChildren<TMPro.TextMeshPro>().Where(t => t.name.StartsWith("Texte") && !t.name.Contains(" ")).All(t => t.enabled));
        }

        [UnityTest]
        public IEnumerator Create_PlaysWithBots_ThenComesBack()
        {
            Press(StartAction.OpenCreate);
            Press(StartAction.Map, (int)MatchMap.Dense);
            Press(StartAction.Opposition, (int)Opposition.PlayersVsBots);
            for (int i = MatchRules.MaxPlaces; i > 4; i--) Press(StartAction.Places, -1);
            Press(StartAction.Launch);
            Assert.IsTrue(_menu.Sheet.Striking, "le tampon s'abat d'abord");
            yield return Wait(() => LoadingScreen.Covering, 3f, "écran de chargement");
            yield return Wait(() => PlayerAvatar.Local && SessionSettings.Current && SessionSettings.Current.IsSpawned
                && SessionSettings.Current.Values.Get(SettingId.Bots) == 3, 20f, "3 bots");
            yield return Wait(() => UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None).Length == 3, 30f, "3 bots apparus");
            Assert.IsTrue(Ballistics.CombatOn);

            yield return Wait(() => !LoadingScreen.Covering, 20f, "écran de chargement effacé");
            // La partie se joue en ville : joueur dans un abri de départ, équipement à portée, stand effacé, bots sur le terrain.
            Assert.IsTrue(City.Playing);
            var city = City.Current;
            Assert.AreEqual(CityStyle.Dense, city.Plan.Style, "carte choisie au menu");
            var rig = UnityEngine.Object.FindAnyObjectByType<PlayerInputs>().transform;
            Assert.Less(Vector3.Distance(rig.position, city.Spawn(PlayerAvatar.Local.Spot).position), 0.5f);
            Assert.Less(Vector3.Distance(WeaponRack.All.Single().transform.position, rig.position), 1.2f);
            Assert.AreEqual(2, OpticLocker.All.Count);
            foreach (var l in OpticLocker.All) Assert.Less(Vector3.Distance(l.transform.position, rig.position), 1.6f);
            Assert.Less(Vector3.Distance(MagazineRack.All.Single().transform.position, rig.position), 1.6f);
            Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<Target>(FindObjectsSortMode.None), "cibles effacées");
            var bots = UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None);
            var before = bots.Select(b => b.transform.position).ToArray();
            foreach (var at in before)
                Assert.Greater(at.y, City.Center.y + city.Plan.Terrain.Height(at.x - City.Center.x, at.z - City.Center.z) - 0.3f, "bot sous terre");
            // Munitions : dans l'abri du joueur comme dans le dernier, dédoublé.
            var crate = UnityEngine.Object.FindAnyObjectByType<AmmoCrate>();
            foreach (int spot in new[] { 0, CityPlan.SpawnCount - 1 })
            {
                var home = city.Spawn(spot);
                int had = crate.Refills;
                var hand = PlayerAvatar.Local.LeftHand;
                PlayerAvatar.Local.enabled = false;
                hand.position = home.position + home.rotation * (CityShelter.Crate + Vector3.up * 0.1f);
                yield return Wait(() => crate.Refills == had + 1, 3f, "bac de l'abri " + spot);
                hand.position = Vector3.zero;
                yield return null;
                PlayerAvatar.Local.enabled = true;
            }
            yield return Wait(() => bots.Where((b, i) => b && Vector3.Distance(b.transform.position, before[i]) > 1f).Any(), 15f, "un bot marche");
            SessionSettings.Current.Request(SettingId.Bots, 0);
            Assert.AreEqual(3, SessionSettings.Current.Values.Get(SettingId.Bots), "la partie décide, pas le menu ≡");

            SessionBootstrap.Leave();
            yield return MenuReady();
            Assert.IsFalse(NetworkManager.Singleton);
            Assert.AreEqual(StartPage.Home, _menu.Model.Page);
            Assert.AreEqual(MatchSetup.Range, SessionSettings.Match);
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
