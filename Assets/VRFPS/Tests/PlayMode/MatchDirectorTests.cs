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
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.UI;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Modes de jeu dans la vraie scène, en ville, avec des bots.</summary>
    public class MatchDirectorTests
    {
        const string SceneName = "Range";
        const int Seed = 1561293967;
        PlayerHealth _me;
        float _speed;

        IEnumerator Open(MatchMode mode, int bots)
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), bots, city: Seed, mode: mode);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => MatchDirector.Active, 40f, "manche ouverte");
            _me = PlayerAvatar.Local.GetComponent<PlayerHealth>();
        }

        IEnumerator Playing()
        {
            yield return Wait(() => MatchDirector.Fighting, 15f, "manche commencée");
            yield return null;
        }

        [SetUp] public void Remember() => _speed = Time.timeScale;

        [UnityTearDown]
        public IEnumerator Close()
        {
            Time.timeScale = _speed;
            var nm = NetworkManager.Singleton;
            if (nm)
            {
                nm.Shutdown();
                yield return Wait(() => !nm.ShutdownInProgress && !nm.IsListening, 5f, "arrêt du réseau");
                UnityEngine.Object.Destroy(nm.gameObject);
            }
            yield return SceneManager.UnloadSceneAsync(SceneName);
            DesktopMode.Launch = default;
            Assert.AreEqual(MatchMode.Free, SessionSettings.Match.Mode);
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
        static MatchGame Game => MatchDirector.Current.Game;
        static Transform Rig => UnityEngine.Object.FindAnyObjectByType<PlayerInputs>().transform;
        static void Blind() { foreach (var b in Bots) b.Blind = true; }

        [UnityTest]
        public IEnumerator Teams_NobodyHurtBefore_AlliesSafe_TeamDownLoses_NextRound()
        {
            yield return Open(MatchMode.Teams, 3);
            Blind();
            Assert.AreEqual(GamePhase.Prepare, Game.Phase);
            Assert.IsFalse(Ballistics.CombatOn);
            var mine = Game.Find(_me.Id);
            Assert.AreEqual(2, Game.Fighters.Count(f => f.Side == mine.Side));
            Assert.Less(Vector3.Distance(City.Current.Base(Game.Find(_me.Id).Side).position, Rig.position), 5f, "dans la base de son équipe");
            yield return Playing();
            var ally = Bots.Single(b => Game.Find(b.Id).Side == mine.Side);
            var foes = Bots.Where(b => b != ally).ToArray();
            Assert.IsFalse(Ballistics.Enemies(_me, ally));
            Assert.IsTrue(Ballistics.Enemies(_me, foes[0]));
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(Camps.Armband(mine.Side), ally.GetComponentInChildren<PlayerBody>().Armband, "même brassard");
            Assert.AreEqual(ally.GetComponentInChildren<PlayerBody>().Armband, _me.GetComponentInChildren<PlayerBody>().Armband);
            Assert.AreNotEqual(ally.GetComponentInChildren<PlayerBody>().Armband, foes[0].GetComponentInChildren<PlayerBody>().Armband);

            foes[0].ServerHit(500f, _me.Eyes.position, _me);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(foes[0].Down);
            Assert.AreEqual(1, mine.Kills);
            var words = MatchHud.Current;
            Assert.AreEqual("", words.Top + words.Own + words.Left + words.LeftSmall + words.Right + words.RightSmall + words.Under, "vivant : aucun compte");
            Assert.IsEmpty(MatchHud.Current.Goals, "aucun ennemi montré");
            foes[1].ServerHit(500f, _me.Eyes.position, _me);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(GamePhase.Over, Game.Phase);
            Assert.AreEqual("Victoire !", MatchHud.Current.Big);
            yield return Wait(() => Game.Round == 2, 14f, "deuxième manche");
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Bots.All(b => !b.Down), "tous debout");
        }

        [UnityTest]
        public IEnumerator BattleRoyale_Out_WatchesTheOthers_UntilTheNextRound()
        {
            yield return Open(MatchMode.BattleRoyale, 3);
            Blind();
            yield return Playing();
            Assert.IsTrue(MatchDirector.Current.Circle(out var now, out _, out float moves));
            Assert.IsTrue(now.Contains(_me.Eyes.position));
            Assert.Greater(moves, 30f);
            _me.ServerHit(500f, Bots[0].Eyes.position, Bots[0]);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual("Éliminé", MatchHud.Current.Big);
            StringAssert.Contains("Abattus", MatchHud.Current.Under, "à terre : son bilan");
            Assert.IsNotEmpty(MatchHud.Current.Left);
            yield return Wait(() => _me.View && _me.View.Watching, 8f, "il regarde un autre");
            yield return null; // la tête de l'avatar suit à la fin de l'image
            yield return null;
            var watched = _me.View.Watched;
            Assert.IsTrue(watched.Alive);
            Assert.Less(Vector3.Distance(PlayerAvatar.Local.Head.position, watched.Eyes.position), 6f);
            Assert.IsTrue(_me.Out);
            foreach (var b in Bots.Skip(1)) b.ServerHit(500f, b.Eyes.position);
            yield return Wait(() => Game.Round == 2, 14f, "deuxième manche");
            yield return Wait(() => !_me.Out && !_me.View, 3f, "debout");
            yield return new WaitForSeconds(0.3f);
            Assert.Less(Vector3.Distance(City.Current.Base(Game.Find(_me.Id).Side).position, Rig.position), 5f, "dans la base de son équipe");
        }

        [UnityTest]
        public IEnumerator Flag_TakenBroughtHome_Counts()
        {
            yield return Open(MatchMode.FlagTeams, 1);
            Blind();
            yield return Playing();
            var mine = Game.Find(_me.Id);
            var foe = Bots[0];
            foe.ServerHit(500f, _me.Eyes.position, _me); // au calme
            var flag = Game.Flags.Single(f => f.Side != mine.Side);
            Assert.Greater(Vector3.Distance(flag.Home, Game.Base(mine)), 100f, "bases éloignées");
            Assert.Less(Vector3.Distance(flag.Home, City.Current.Base(flag.Side).position), 4f, "le drapeau sur la plateforme");
            var smokes = UnityEngine.Object.FindAnyObjectByType<MatchScenery>();
            Assert.AreEqual(2, smokes.Smokes().Count(x => x.On), "une fumée par drapeau, rien d'écrit sur l'image");
            SessionBootstrap.Settle(new Pose(flag.Home + Vector3.up * 0.05f, Quaternion.identity));
            yield return Wait(() => flag.Carrier == mine, 2f, "drapeau pris");
            yield return new WaitForSeconds(0.4f);
            StringAssert.Contains("Rapporte", MatchHud.Current.Big);
            Assert.Less(Vector3.Distance(MatchHud.Current.Goals.Single(), Game.Base(mine)), 1f, "la boussole montre sa base");
            Assert.IsTrue(smokes.Smokes().Any(x => x.On && Vector3.Distance(x.At, Game.Base(mine)) < 1f), "fumée à sa base");
            Assert.IsFalse(smokes.Smokes().Any(x => x.On && Vector3.Distance(x.At, _me.Eyes.position) < 4f), "pas la sienne dans les yeux");
            SessionBootstrap.Settle(new Pose(Game.Base(mine) + Vector3.up * 0.05f, Quaternion.identity));
            yield return Wait(() => (int)Game.Points(mine.Side) == 1, 2f, "drapeau rapporté");
            Assert.IsTrue(flag.AtHome);
        }

        [UnityTest]
        public IEnumerator Survival_BotsAreBenched_ThenComeForThePlayer()
        {
            yield return Open(MatchMode.Survival, 3);
            yield return null;
            Assert.IsTrue(Bots.All(b => b.Down), "personne avant la première vague");
            Assert.IsTrue(Bots.All(b => !b.Fallen), "et pas de corps");
            Game.Hurry(1f);
            yield return Playing();
            yield return Wait(() => Bots.Count(b => !b.Down) == 3, 8f, "la vague arrive");
            Assert.AreEqual(1, Game.Wave);
            Blind();
            // Tous, et jusqu'au joueur : un détour peut d'abord les éloigner.
            Time.timeScale = 4f;
            for (float end = Time.time + 240f; Time.time < end && !Bots.All(Near);) yield return null; // temps de jeu : un PC chargé avance moins vite
            Assert.IsTrue(Bots.All(Near), "ils viennent vers " + Rig.position + " : " + string.Join(" ; ", Bots.Select(b => b.transform.position + (b.Down ? " à terre" : "") + State(b))));
        }

        /// <summary>De quoi comprendre un bot arrêté en route.</summary>
        static string State(Bot b)
        {
            var a = b.GetComponent<UnityEngine.AI.NavMeshAgent>();
            return $" [terrain {a.isOnNavMesh}, chemin {a.hasPath} {a.pathStatus} en attente {a.pathPending}, but {a.destination}, coin {a.steeringTarget}, vitesse {a.velocity.magnitude:0.0}, cherche {b.Seeking}]";
        }

        static bool Near(Bot b) => Vector3.Distance(b.transform.position, Rig.position) < 25f;

        [UnityTest]
        public IEnumerator FlagSolo_EveryoneStartsAsFarFromTheFlag()
        {
            yield return Open(MatchMode.FlagSolo, 9);
            Blind();
            yield return null;
            var flag = Game.Flags.Single();
            float Far(Vector3 p) => new Vector2(p.x - flag.Home.x, p.z - flag.Home.z).magnitude;
            var far = Bots.Select(b => Far(b.transform.position)).Append(Far(Rig.position)).ToList();
            Assert.AreEqual(10, far.Count);
            Assert.Less(far.Max() - far.Min(), 1f, string.Join(" ; ", far));
        }

        [UnityTest]
        public IEnumerator Teams_StartTogether_OnOnePlatform()
        {
            yield return Open(MatchMode.Teams, 9);
            Blind();
            yield return null;
            foreach (var b in Bots) Assert.Less(Vector3.Distance(City.Current.Base(Game.Find(b.Id).Side).position, b.transform.position), 5f, "avec les siens");
            var all = Bots.Select(b => b.transform.position).Append(Rig.position).ToList();
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++) Assert.Greater(Vector3.Distance(all[i], all[j]), 1f, "chacun sa place");
        }

        [UnityTest]
        public IEnumerator Hold_BotsGoToTheZone()
        {
            yield return Open(MatchMode.Hold, 4);
            Blind();
            float a = Vector3.Distance(Game.Zone, City.Current.Base(0).position), b = Vector3.Distance(Game.Zone, City.Current.Base(1).position);
            Assert.AreEqual(a, b, 4f, "la zone aussi loin d'une base que de l'autre");
            yield return Playing();
            Time.timeScale = 4f;
            yield return Wait(() => Game.Fighters.Any(f => f.Bot && Vector3.Distance(f.At, Game.Zone) < MatchGame.ZoneRadius), 40f, "un bot dans la zone");
        }
    }
}
