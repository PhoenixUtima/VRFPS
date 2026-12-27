using System;
using System.Collections;
using System.Collections.Generic;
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
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Bots et santé dans la vraie scène, en hôte : le réglage du menu, la marche, les tirs, la chute, le retour.</summary>
    public class BotTests
    {
        const string SceneName = "Range";
        DesktopPlayer _p;
        PlayerHealth _health;

        [UnitySetUp]
        public IEnumerator LoadRange()
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => (_p = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>()) && _p.Ready, 10f, "joueur prêt");
            _health = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            yield return new WaitForSeconds(0.2f);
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
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        static Bot[] Bots => UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None);

        static IEnumerator SetBots(int n, bool blind = false)
        {
            SessionSettings.Current.Request(SettingId.Bots, n);
            yield return Wait(() => Bots.Length == n, 5f, n + " bots");
            foreach (var b in Bots) b.Blind = blind;
            yield return null;
            yield return null;
        }

        static List<byte> Fire(WeaponId weapon, Vector3 from, Vector3 at)
        {
            var kinds = new List<byte>();
            Ballistics.Pellet(WeaponCatalog.Get(weapon), from, (at - from).normalized, null, 0, new List<Vector3>(), new List<Vector3>(), kinds);
            return kinds;
        }

        /// <summary>Au milieu du terrain : là où il apparaît, au hasard, une cible peut se trouver entre le tireur et lui.</summary>
        Bot InTheOpen(Bot bot)
        {
            bot.ServerPlace(_p.transform.position + new Vector3(0f, 0f, 14f), 180f);
            return bot;
        }

        static Vector3 Chest(Vector3 eyes) => eyes + Vector3.down * 0.45f;

        [UnityTest]
        public IEnumerator Menu_AddsAndRemovesBots()
        {
            Assert.AreEqual(0, Bots.Length, "aucun par défaut");
            yield return SetBots(3, true);
            foreach (var b in Bots) Assert.Greater(Vector3.Distance(b.transform.position, _p.transform.position), 8f, "pas sur le joueur");
            yield return SetBots(1);
            yield return SetBots(0);
        }

        [UnityTest]
        public IEnumerator Menu_ChangesTheirLevel_RightAway()
        {
            yield return SetBots(1, true);
            float before = Bots[0].Skill.Reaction;
            SessionSettings.Current.Request(SettingId.BotLevel, (int)BotLevel.Hard);
            yield return null;
            yield return null;
            Assert.Less(Bots[0].Skill.Reaction, before);
        }

        [UnityTest]
        public IEnumerator Bot_HasABody_AGun_AndWalks()
        {
            yield return SetBots(1, true);
            var bot = Bots[0];
            var body = bot.GetComponentInChildren<PlayerBody>();
            Assert.IsTrue(body.Built);
            Assert.IsTrue(body.IsVisible(PlayerBody.Part.Torso));
            Assert.IsTrue(bot.Gun, "arme en main");
            Assert.IsEmpty(bot.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray(), "rien à attraper ni à heurter");
            foreach (var g in bot.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>())
                Assert.Less(Vector3.Distance(g.transform.position, bot.Gun.transform.position), 0.6f, "gant sur l'arme");
            var from = bot.transform.position;
            yield return Wait(() => Vector3.Distance(bot.transform.position, from) > 1.5f, 8f, "il marche");
            Assert.AreEqual(0f, bot.transform.position.y, 0.35f, "au sol");
        }

        [UnityTest]
        public IEnumerator Bot_IsWarm_InTheThermalScope_ItsGunIsNot()
        {
            yield return SetBots(1, true);
            var bot = Bots[0];
            var id = Shader.PropertyToID("_Heat");
            var block = new MaterialPropertyBlock();
            var torso = bot.GetComponentInChildren<PlayerBody>().RendererOf(PlayerBody.Part.Torso);
            for (int i = 0; i < torso.sharedMaterials.Length; i++)
            {
                torso.GetPropertyBlock(block, i); // un bloc par matière (couleur de la tenue) cache celui de la pièce
                if (block.isEmpty) torso.GetPropertyBlock(block);
                Assert.AreEqual(HeatModel.Player, block.GetFloat(id), "matière " + i);
            }
            bot.Gun.GetComponentInChildren<MeshRenderer>().GetPropertyBlock(block);
            Assert.AreEqual(0f, block.GetFloat(id), "arme");
        }

        [UnityTest]
        public IEnumerator Bot_TakesHits_Falls_AndComesBack()
        {
            yield return SetBots(1, true);
            var bot = InTheOpen(Bots[0]);
            var chest = Chest(bot.Eyes.position);
            Assert.AreEqual((byte)ImpactSurface.Body, Fire(WeaponId.Sniper, chest + Vector3.back * 1.5f, chest).Single());
            yield return null;
            Assert.IsFalse(bot.Down, "au corps, une balle ne suffit pas");
            Fire(WeaponId.Sniper, chest + Vector3.back * 1.5f, chest);
            yield return null;
            Assert.IsTrue(bot.Down);
            Assert.IsFalse(bot.Alive);
            Assert.IsFalse(Fire(WeaponId.Sniper, chest + Vector3.back * 1.5f, chest).Contains((byte)ImpactSurface.Body), "à terre, il ne compte plus");
            Assert.IsFalse(bot.Visual.gameObject.activeSelf, "le bot debout a disparu");
            yield return new WaitForSeconds(2.5f);
            Assert.Less(bot.Fallen.Torso.position.y, 0.75f, "son corps s'est écroulé");
            Assert.Greater(bot.Fallen.Torso.position.y, -0.1f);
            yield return Wait(() => !bot.Down, Bot.DownSeconds + 2f, "revenu");
            yield return null;
            Assert.IsTrue(bot.Alive);
            Assert.IsTrue(bot.Visual.gameObject.activeSelf, "de nouveau debout");
        }

        [UnityTest]
        public IEnumerator Strike_HurtsWhoeverIsAhead_TwoBlowsDown_AndSaysSo()
        {
            yield return SetBots(1, true);
            var bot = Bots[0];
            float full = bot.Health;
            _p.LookAt(_p.Eye.position + Vector3.forward * 5f);
            bot.ServerPlace(_p.transform.position + new Vector3(0f, 0f, 3.5f), 180f);
            yield return null;
            _p.Strike();
            yield return new WaitForSeconds(MeleeRules.Every + 0.1f);
            Assert.AreEqual(full, bot.Health, 1e-3f, "hors de portée");
            bot.ServerPlace(_p.transform.position + new Vector3(0f, 0f, 1.2f), 180f);
            yield return null;
            _p.LookAt(_p.Eye.position + Vector3.back * 5f);
            _p.Strike();
            yield return new WaitForSeconds(MeleeRules.Every + 0.1f);
            Assert.AreEqual(full, bot.Health, 1e-3f, "dans le dos");
            bot.ServerPlace(_p.transform.position + new Vector3(0f, 0f, 1.2f), 180f);
            yield return null;
            _p.LookAt(Chest(bot.Eyes.position));
            _p.Strike();
            Assert.IsTrue(_p.Striking);
            yield return new WaitForSeconds(MeleeRules.Every + 0.1f);
            Assert.AreEqual(full - MeleeRules.Damage, bot.Health, 1e-3f, "un coup blesse fort");
            Assert.IsNull(_p.DownedLine, "toucher sans abattre ne dit rien");
            bot.ServerPlace(_p.transform.position + new Vector3(0f, 0f, 1.2f), 180f);
            yield return null;
            _p.LookAt(Chest(bot.Eyes.position));
            _p.Strike();
            yield return Wait(() => bot.Down, 1f, "à terre au second");
            yield return Wait(() => _p.DownedLine == "Ennemi abattu", 1f, "confirmé");
            yield return Wait(() => _p.DownedShown == "Ennemi abattu", 0.5f, "montré après le premier grésillement");
            yield return Wait(() => _p.DownedCrackle == 0f, 0.5f, "puis immobile");
            Assert.IsNotNull(_p.DownedShown);
            Assert.AreEqual(_health.Id, KillRadio.Last.who, "sa radio le dit");
            yield return new WaitForSeconds(PlayerHealth.DownedSeconds + 0.1f);
            Assert.IsNull(_p.DownedLine, "la ligne s'en va");
        }

        [UnityTest]
        public IEnumerator SomeoneElsesKill_IsNotAnnounced()
        {
            yield return SetBots(1, true);
            Bots[0].ServerHit(1000f, _p.Eye.position);
            yield return Wait(() => Bots[0].Down, 1f, "à terre");
            yield return null;
            Assert.IsNull(_p.DownedLine);
        }

        [UnityTest]
        public IEnumerator Mark_ShowsAPlace_ThenGoes_TheNewOneReplacesIt()
        {
            _p.LookAt(_p.transform.position + new Vector3(0f, 0f, 12f));
            yield return null;
            _p.MarkPlace();
            yield return Wait(() => _p.MarkedPlaces.Count == 1, 1f, "repère");
            var first = _p.MarkedPlaces[0];
            Assert.Less(Vector3.Angle(first - _p.Eye.position, _p.Eye.rotation * Vector3.forward), 1f, "là où il regarde");
            yield return new WaitForSeconds(PlaceMarks.Every + 0.05f);
            _p.LookAt(_p.transform.position + new Vector3(4f, 0f, 9f));
            yield return null;
            _p.MarkPlace();
            yield return Wait(() => _p.MarkedPlaces.Count == 1 && _p.MarkedPlaces[0] != first, 1f, "le nouveau remplace l'ancien");
            yield return new WaitForSeconds(PlaceMarks.Seconds + 0.2f);
            Assert.AreEqual(0, _p.MarkedPlaces.Count);
        }

        [UnityTest]
        public IEnumerator Wall_StopsTheShot()
        {
            yield return SetBots(1, true);
            var bot = InTheOpen(Bots[0]);
            var chest = Chest(bot.Eyes.position);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = chest + Vector3.back * 0.8f;
            wall.transform.localScale = new Vector3(2f, 2f, 0.1f);
            Physics.SyncTransforms();
            var kinds = Fire(WeaponId.Sniper, chest + Vector3.back * 1.5f, chest);
            UnityEngine.Object.Destroy(wall);
            Assert.AreEqual((byte)ImpactSurface.Ground, kinds.Single());
            Assert.IsTrue(bot.Alive);
        }

        [UnityTest]
        public IEnumerator Bot_SeesThePlayer_AndShoots()
        {
            yield return SetBots(1);
            var bot = Bots[0];
            int shots = 0;
            bot.Fired += () => shots++;
            bot.ServerPlace(_p.transform.position + new Vector3(0f, 0f, 14f), 180f);
            yield return Wait(() => shots >= 3, 12f, "il tire");
            Assert.Less(Vector3.Angle(bot.Eyes.rotation * Vector3.forward, _p.Eye.position - bot.Eyes.position), 15f, "tourné vers le joueur");
            // Il vise vraiment : l'arme est épaulée, l'œil derrière la mire, à l'écart près que lui donne son poids.
            var eye = bot.Eyes;
            var rail = Quaternion.Inverse(eye.rotation) * (bot.Gun.RailStart.position - eye.position) - CheekWeld.Eye(true, true); // la tête s'est penchée sur la crosse
            Assert.Less(new Vector2(rail.x, rail.y).magnitude, 0.10f, "mire devant l'œil");
            Assert.Less(Vector3.Angle(bot.Gun.transform.forward, eye.rotation * Vector3.forward), WeaponWeight.MaxAngle + 6f, "canon vers ce qu'il regarde");
        }

        [UnityTest]
        public IEnumerator Player_WithoutBots_IsNotHurt()
        {
            var chest = Chest(_p.Eye.position);
            Assert.IsFalse(Fire(WeaponId.Sniper, chest + Vector3.back * 0.35f, chest).Contains((byte)ImpactSurface.Body));
            yield return null;
            Assert.AreEqual(Vitality.Max, _health.Health);
        }

        List<byte> HitFromBehind()
        {
            var chest = Chest(_p.Eye.position);
            return Fire(WeaponId.Pistol, chest + _p.Eye.rotation * Vector3.back * 0.35f, chest);
        }

        /// <summary>Places des taches visibles, vues par la tête : x à droite, y en haut.</summary>
        Vector2[] MarksInView() => _health.Marks.GetComponentsInChildren<MeshRenderer>()
            .Select(r => Quaternion.Inverse(PlayerAvatar.Local.Head.rotation) * (r.transform.position - PlayerAvatar.Local.Head.position))
            .Select(v => new Vector2(v.x, v.y)).ToArray();

        [UnityTest]
        public IEnumerator Player_HitFromBehind_SeesBloodBelow_AndItStaysThere()
        {
            yield return SetBots(1, true);
            Assert.Contains((byte)ImpactSurface.Body, HitFromBehind());
            yield return null; yield return null;
            Assert.AreEqual(1, _health.Marks.Count);
            var at = MarksInView().Single();
            Assert.Less(at.y, -0.1f, "derrière : en bas");
            Assert.Less(Mathf.Abs(at.x), 0.1f);
            _p.Look(new Vector2(90f, 0f));
            yield return null; yield return null;
            Assert.Less(Vector2.Distance(at, MarksInView().Single()), 0.01f, "il se tourne : la tache ne bouge pas");
            Fire(WeaponId.Pistol, Chest(_p.Eye.position) + Quaternion.Euler(0f, 90f, 0f) * (_p.Eye.rotation * Vector3.forward) * 0.35f, Chest(_p.Eye.position));
            yield return null; yield return null;
            Assert.AreEqual(2, _health.Marks.Count, "un tir d'ailleurs : une autre tache");
            Assert.IsTrue(MarksInView().Any(m => m.x > 0.1f), "celle-ci à droite");
            yield return Wait(() => _health.Marks.Count == 0, HurtMarks.Hold + HurtMarks.Fade + 0.5f, "effacées");
        }

        [UnityTest]
        public IEnumerator Player_HitToZero_GoesBackToTheLane_WithFullHealth()
        {
            yield return SetBots(1, true);
            var home = _p.transform.position;
            var capsule = _p.GetComponent<CharacterController>();
            capsule.enabled = false;
            _p.transform.position = home + Vector3.back * 0.6f;
            capsule.enabled = true;
            yield return new WaitForSeconds(0.3f);
            var chest = Chest(_p.Eye.position);
            Fire(WeaponId.Rifle, chest + Vector3.back * 0.35f, chest);
            yield return null;
            Assert.That(_health.Health, Is.InRange(1f, 99f));
            Assert.IsFalse(_health.Out);
            Fire(WeaponId.Sniper, chest + Vector3.back * 0.35f, chest);
            yield return null;
            Assert.IsTrue(_health.Out);
            Assert.IsTrue(CameraBreak.Active, "d'abord par sa caméra");
            Assert.IsFalse(_health.View);
            var held = PlayerAvatar.Local.GetComponent<PlayerLoadout>().Loadout.Value;
            var foot = new Vector3(_health.Fallen.Torso.position.x, 0f, _health.Fallen.Torso.position.z);
            yield return Wait(() => _health.View, BreakRules.Whole + 0.5f, "vue extérieure");
            yield return null;
            Assert.That(Vector3.Distance(_p.Eye.position, _health.Fallen.Torso.position), Is.InRange(1f, 4.5f));
            Assert.Less(Vector3.Angle(_p.Eye.rotation * Vector3.forward, _health.Fallen.Torso.position - _p.Eye.position), 30f, "il voit son corps");
            Assert.IsTrue(PlayerAvatar.Local.GetComponentsInChildren<Renderer>().All(r => r.forceRenderingOff), "le personnage debout a disparu");
            var eye = _p.Eye.position;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                foreach (var b in _health.Fallen.Bones)
                {
                    Assert.Greater(b.position.y, -0.15f, b.name + " sous le sol");
                    Assert.Less(Vector3.Distance(b.position, foot), 3.5f, b.name + " projeté");
                }
                foreach (var h in _health.Fallen.Hinges)
                {
                    var (u, l) = (h.connectedBody.rotation * Vector3.down, h.GetComponent<Rigidbody>().rotation * Vector3.down);
                    Assert.Greater(Vector3.Dot(Vector3.Cross(u, l), h.GetComponent<Rigidbody>().rotation * h.axis), -0.45f, h.name + " plié à l'envers");
                }
                yield return null;
            }
            Assert.Less(_health.Fallen.Torso.position.y, 0.75f, "à terre");
            Assert.Less(_health.Fallen.Head.position.y, 0.75f, "à terre");
            Assert.AreEqual(eye.y, _p.Eye.position.y, 0.01f, "la vue ne monte ni ne tombe");
            Assert.Less(Vector3.Distance(eye, _p.Eye.position), 1.2f, "elle tourne lentement autour du corps");
            Assert.Less(_health.Veil, 0.3f, "image claire");
            yield return Wait(() => !_health.Out, PlayerHealth.OutSeconds + 1f, "revenu");
            yield return null;
            Assert.IsFalse(_health.View);
            Assert.IsFalse(PlayerAvatar.Local.GetComponentsInChildren<Renderer>().Any(r => r.forceRenderingOff));
            Assert.AreEqual(held, PlayerAvatar.Local.GetComponent<PlayerLoadout>().Loadout.Value, "avec ses armes");
            Assert.AreEqual(Vitality.Max, _health.Health);
            Assert.Less(Vector3.Distance(home, _p.transform.position), 0.15f, "à son poste");
        }

        [UnityTest]
        public IEnumerator Bot_OffTheGround_ComesBack()
        {
            yield return SetBots(1, true);
            var bot = Bots[0];
            var agent = bot.GetComponent<UnityEngine.AI.NavMeshAgent>();
            agent.enabled = false;
            bot.transform.position = new Vector3(0f, 40f, 20f);
            agent.enabled = true;
            Assert.IsFalse(agent.isOnNavMesh, "en l'air, hors du sol");
            yield return Wait(() => agent.isOnNavMesh && bot.transform.position.y < 5f, 6f, "revenu au sol");
            var from = bot.transform.position;
            yield return Wait(() => Vector3.Distance(from, bot.transform.position) > 1f, 15f, "il remarche");
        }

        [UnityTest]
        public IEnumerator Bot_HeldInPlace_FreesItself()
        {
            yield return SetBots(1, true);
            var bot = InTheOpen(Bots[0]);
            var agent = bot.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var here = bot.transform.position;
            // Retenu quoi qu'il fasse, comme par un coin de mur : il doit le remarquer.
            for (float t = 0f; t < 25f && bot.Freed == 0; t += Time.deltaTime)
            {
                if (agent.isOnNavMesh) agent.Warp(here);
                if (!agent.hasPath && agent.isOnNavMesh) agent.SetDestination(here + new Vector3(0f, 0f, 12f));
                yield return null;
            }
            Assert.Greater(bot.Freed, 0, "il s'aperçoit qu'il n'avance pas");
        }

        [UnityTest]
        public IEnumerator Bots_FightEachOther()
        {
            yield return SetBots(2, true);
            var (a, b) = (Bots[0], Bots[1]);
            int shots = 0;
            a.Fired += () => shots++;
            var spot = new Vector3(0f, 0f, 60f);
            a.ServerPlace(spot, 0f);
            b.ServerPlace(spot + new Vector3(0f, 0f, 10f), 0f);
            a.Blind = false;
            yield return Wait(() => shots > 0, 10f, "il tire sur l'autre");
            yield return Wait(() => b.Down || b.Health < Vitality.Max, 30f, "touché");
        }
    }
}
