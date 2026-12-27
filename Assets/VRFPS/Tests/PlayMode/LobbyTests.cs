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
using VRFPS.Range;
using VRFPS.UI;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Salle de préparation : on s'arme au stand, la ville naît au lancement, on revient après la manche.</summary>
    public class LobbyTests
    {
        const string SceneName = "Range";

        [UnityTearDown]
        public IEnumerator Close()
        {
            Time.timeScale = 1f;
            LoadingScreen.Close();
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

        static Bot[] Bots => UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None);
        static Transform Rig => UnityEngine.Object.FindAnyObjectByType<Player.PlayerInputs>().transform;

        IEnumerator Open(MatchMode mode, int bots)
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), bots, city: 1561293967, mode: mode, lobby: 0);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => City.InLobby && PlayerAvatar.Local && MatchDirector.Current.LobbyPlayers.Count == 1, 20f, "salle de préparation");
        }

        [UnityTest]
        public IEnumerator Prepare_ThenTheCity_ThenBack()
        {
            yield return Open(MatchMode.Teams, 3);
            yield return new WaitForSeconds(0.5f);
            var board = UnityEngine.Object.FindAnyObjectByType<LobbyBoard>();
            Assert.IsTrue(board.Wall.activeSelf && board.Desk.activeSelf);
            Assert.IsEmpty(Bots, "pas de bot au stand");
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<Target>(FindObjectsSortMode.None).Length > 0, "on peut tirer sur les cibles");
            Assert.IsTrue(WeaponRack.All.Any(r => r && r.gameObject.activeInHierarchy), "râtelier");
            var cam = Camera.main;
            foreach (var corner in new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, 0.5f) })
            {
                var at = cam.WorldToViewportPoint(board.Wall.transform.TransformPoint(Vector3.Scale(corner, LobbyBoard.WallSize)));
                Assert.IsTrue(at.z > 0f && at.y > 0f && at.y < 1f, "grand écran en vue : " + at);
            }
            var eye = cam.transform.position;
            bool hidden = Physics.Linecast(eye, board.Wall.transform.position, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.IsFalse(hidden, "rien devant le grand écran : " + (hidden ? hit.collider.name + " " + hit.point + " depuis " + eye : ""));
            Assert.Less(Vector3.Distance(eye, board.Desk.transform.position), 2f, "pupitre à portée");

            // Rien de coupé ni d'effacé faute de place, le code surtout.
            foreach (var status in new[] { "ABC234", null })
            {
                MatchStatus.Show(status);
                yield return new WaitForSeconds(0.4f);
                var texts = board.GetComponentsInChildren<TMPro.TextMeshPro>();
                if (status != null) Assert.IsTrue(texts.Any(t => t.text == JoinCode.Pretty(status) && t.fontSize > 5f), "code en grand");
                foreach (var t in texts)
                {
                    t.ForceMeshUpdate();
                    int wanted = t.GetParsedText().Count(c => !char.IsWhiteSpace(c));
                    int shown = t.textInfo.characterInfo.Take(t.textInfo.characterCount).Count(c => c.isVisible);
                    Assert.AreEqual(wanted, shown, "affiché en entier : " + t.text);
                }
            }
            MatchStatus.Clear();

            // Une seule arme longue : celle qu'on porte, avec son viseur.
            var loadout = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            CollectionAssert.AreEquivalent(new[] { WeaponId.Pistol, MatchDirector.FirstArm }, loadout.Inventory.All.Select(i => loadout.Inventory.Get(i).Model));
            var rifle = loadout.Inventory.Get(loadout.Inventory.FindModel(MatchDirector.FirstArm).Value);
            OpticRules.TryAttach(rifle, Optic.RedDot, WeaponCatalog.Get(MatchDirector.FirstArm).RailDefault);
            loadout.Publish();
            Assert.IsTrue(board.Press("Veilleurs"));
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(MatchDirector.Current.LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me) && me.Side == 1 && me.Host);
            // La feuille d'affectation : son nom et les bots, répartis dans les deux camps.
            var written = board.Screen.GetComponentsInChildren<TMPro.TextMeshPro>().Select(t => t.text).ToArray();
            Assert.AreEqual(3, written.Count(t => t == "Bot"));
            Assert.AreEqual(1, written.Count(t => t.StartsWith("Joueur ")));
            Assert.IsTrue(board.Plank.activeInHierarchy);

            var stand = Rig.position;
            Assert.IsTrue(board.Press("Lancer"));
            yield return Wait(() => City.Playing, 60f, "ville debout");
            Assert.Less(Vector3.Distance(Rig.position, City.Current.Spawn(PlayerAvatar.Local.Spot).position), 1f, "à l'abri dès qu'elle est là");
            yield return Wait(() => MatchDirector.Fighting, 60f, "manche commencée");
            Assert.IsFalse(board.isActiveAndEnabled, "écran éteint avec le stand");
            Assert.AreEqual(3, Bots.Length);
            foreach (var b in Bots) b.Blind = true;
            Assert.IsTrue(MatchDirector.Current.Find(PlayerAvatar.Local.NetworkObjectId, out var f) && f.Side == 1, "équipe choisie");
            var kept = loadout.Inventory.Get(loadout.Inventory.FindModel(MatchDirector.FirstArm).Value);
            Assert.AreEqual(Optic.RedDot, kept.Optic, "son viseur l'a suivi");
            Assert.AreEqual(2, loadout.Inventory.All.Count(), "un pistolet, une arme");

            // Fin de la manche, le joueur à terre : il se relève au stand, et on peut repartir.
            foreach (var b in Bots) if (MatchDirector.Current.Game.Find(b.Id).Side == 1) b.ServerHit(500f, b.Eyes.position + Vector3.back * 3f);
            var health = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            health.ServerHit(500f, health.Eyes.position + Vector3.back * 3f);
            yield return Wait(() => MatchDirector.Current.State.Phase == GamePhase.Over, 5f, "manche finie");
            Time.timeScale = 4f;
            yield return Wait(() => City.InLobby, 30f, "retour");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(health.Out, "debout");
            Assert.Less(Vector3.Distance(Rig.position, stand), 1f, "à son poste");
            Assert.IsTrue(board.isActiveAndEnabled && board.Wall.activeSelf);
            var result = RoundResult.Last;
            Assert.IsNotNull(result, "score de la manche gardé");
            Assert.AreEqual((MatchMode.Teams, true, 4), (result.Mode, result.Teams, result.Rows.Count));
            yield return Wait(() => board.Wall.transform.Find("Score") is Transform chalk && chalk.gameObject.activeInHierarchy, 5f, "score au tableau");
            Assert.IsTrue(board.Wall.GetComponentsInChildren<TMPro.TextMeshPro>().Any(t => t.text == "Veilleurs"));
            Assert.IsEmpty(Bots);
            Assert.AreEqual(0, LootDirector.Current.Items.Count);
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<Target>(FindObjectsSortMode.None).Length > 0, "cibles revenues");
            Assert.IsFalse(MatchDirector.Active);
            Assert.AreEqual(1, MatchDirector.Current.LobbyPlayers.Count);

            Assert.IsTrue(board.Press("Lancer"));
            yield return Wait(() => MatchDirector.Fighting, 90f, "deuxième manche");
            Assert.AreEqual(3, Bots.Length);
            Assert.AreEqual(Optic.RedDot, loadout.Inventory.Get(loadout.Inventory.FindModel(MatchDirector.FirstArm).Value).Optic);
        }

        [UnityTest]
        public IEnumerator Survival_StartsWithThePistol()
        {
            yield return Open(MatchMode.Survival, 2);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(UnityEngine.Object.FindAnyObjectByType<LobbyBoard>().Press("Veilleurs"), "pas d'équipe à choisir");
            MatchDirector.Current.Launch();
            yield return Wait(() => MatchDirector.Active, 60f, "manche ouverte");
            yield return new WaitForSeconds(0.5f);
            var loadout = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            Assert.AreEqual(WeaponId.Pistol, loadout.Inventory.Get(loadout.Inventory.All.Single()).Model);
        }
    }
}
