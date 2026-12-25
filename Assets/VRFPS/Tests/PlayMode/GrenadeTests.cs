using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Grenades, fumigènes, souffle et ouïe des bots, dans une vraie ville avec un joueur au clavier.</summary>
    public class GrenadeTests
    {
        const string SceneName = "Range";
        const int Seed = 1561293967;
        DesktopPlayer _p;
        PlayerGrenades _g;
        PlayerHealth _health;
        Transform _rig;

        IEnumerator Open(MatchMode mode, int bots, int seed = Seed)
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), bots, city: seed, mode: mode);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => LootDirector.Current && LootDirector.Current.Placed && MatchDirector.Active, 60f, "manche ouverte");
            foreach (var b in Bots) b.Blind = true;
            yield return Wait(() => (_p = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>()) && _p.Ready && !_p.Frozen, 10f, "joueur prêt");
            _g = PlayerAvatar.Local.GetComponent<PlayerGrenades>();
            _health = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            _rig = UnityEngine.Object.FindAnyObjectByType<PlayerInputs>().transform;
            yield return Wait(() => MatchDirector.Fighting, 30f, "début du combat"); // avant, personne n'est ennemi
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

        void Stand(Vector3 at)
        {
            var body = _rig.GetComponent<CharacterController>();
            body.enabled = false;
            _rig.position = at + Vector3.up * 0.05f;
            body.enabled = true;
        }

        static void Shoot(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24);
            var was = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = was;
            RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            System.IO.Directory.CreateDirectory(".superpowers/photos");
            System.IO.File.WriteAllBytes($".superpowers/photos/{name}.png", t.EncodeToPNG());
            UnityEngine.Object.Destroy(t);
            UnityEngine.Object.Destroy(rt);
        }

        /// <summary>Un endroit dégagé de la ville et une direction libre sur tant de mètres.</summary>
        static void Clearing(float far, out Vector3 at, out Vector3 way)
        {
            for (int i = 0; i < 600; i++)
            {
                var a = i * 2.39996f;
                var p = City.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (4f + i * 0.2f);
                if (!Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out var g, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || g.normal.y < 0.97f) continue;
                if (!UnityEngine.AI.NavMesh.SamplePosition(g.point, out var nav, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                for (int k = 0; k < 8; k++)
                {
                    var w = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                    if (Physics.CapsuleCast(nav.position + Vector3.up * 0.8f, nav.position + Vector3.up * 1.7f, 0.5f, w, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(nav.position + w * far + Vector3.up, Vector3.down, out var end, 2f) || Mathf.Abs(end.point.y - nav.position.y) > 0.4f) continue;
                    at = nav.position;
                    way = w;
                    return;
                }
            }
            throw new Exception("pas d'endroit dégagé");
        }

        [UnityTest]
        public IEnumerator Keyboard_ThrowsAGrenade_ItHurts_AndLeavesTraces()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Assert.AreEqual(1, _g.Left(GrenadeKind.Frag));
            Assert.AreEqual(1, _g.Left(GrenadeKind.Smoke));
            Clearing(26f, out var at, out var way);
            Stand(at);
            yield return new WaitForSeconds(0.3f);
            _p.LookAt(at + way * 4f + Vector3.up * 0.1f);
            yield return null;
            Shoot("grenade-0");
            _p.LookAt(at + way * 20f + Vector3.up * 1.6f);
            _p.Throw = GrenadeKind.Frag;
            var h = HandSide.Left;
            yield return Wait(() => _g.Holds(h) && _g.Armed(h), 3f, "goupille ôtée (" + _p.Toast + ")");
            Shoot("grenade-1");
            yield return new WaitForSeconds(0.45f);
            Shoot("grenade-1b");
            Assert.AreEqual(0, ThrownGrenade.All.Count, "elle attend la main");
            _p.Throw = null;
            yield return Wait(() => ThrownGrenade.All.Count == 1, 2f, "partie");
            var flying = ThrownGrenade.All[0];
            Assert.AreEqual(0, _g.Left(GrenadeKind.Frag));
            yield return new WaitForSeconds(2.6f);
            var landed = flying.transform.position;
            Assert.That(Vector3.Dot(landed - at, way), Is.InRange(9f, 32f), "tombée devant : " + (landed - at));
            var bot = Bots[0];
            int before = Traces.Count;
            yield return Wait(() => !flying, 3f, "explosion");
            yield return null;
            Shoot("grenade-2");
            yield return new WaitForSeconds(0.25f);
            Shoot("grenade-3");
            Assert.AreEqual(before + 1, Traces.Count);
            Assert.AreEqual(Vitality.Max, _health.Health, "pas moi, au loin");
            yield return new WaitForSeconds(5f);
            Stand(landed - way * 4f);
            yield return null;
            _p.LookAt(landed);
            yield return new WaitForSeconds(0.3f);
            Shoot("grenade-4");
            Assert.AreEqual(before + 1, Traces.Count, "la trace reste");

            // Un bot tout près, à découvert ; puis un autre lancer dont il a le temps de s'éloigner.
            var open = at + way * 10f;
            bot.ServerPlace(open, 0f);
            Blast.Strike(open + way * 1.5f, _health);
            Assert.IsTrue(bot.Down, "le bot à côté tombe");
            bot.ServerReturn(new Pose(open, Quaternion.identity));
            ThrownGrenade.Launch(GrenadeKind.Frag, open + way * 1.5f + Vector3.up * 0.5f, Vector3.zero, _health);
            yield return new WaitForSeconds(3f);
            Assert.Greater(Vector3.Distance(bot.transform.position, open + way * 1.5f), 5f, "il s'est éloigné");
        }

        [UnityTest]
        public IEnumerator Grenade_InARoom_MarksTheWalls_TipsFurniture_AndWallsProtect()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var all = City.Current.Furnishing;
            int chair = Enumerable.Range(0, all.Inside).First(i => all.Get(i).Kind == FurnitureKind.DiningTable);
            var home = all.Home(chair);
            var at = home.position + home.rotation * new Vector3(0f, 0.1f, 1.2f);
            ThrownGrenade.Launch(GrenadeKind.Frag, at, Vector3.zero, _health);
            yield return Wait(() => Traces.Count > 0, 6f, "explosion");
            yield return new WaitForSeconds(4f);
            Assert.IsTrue(Enumerable.Range(0, all.Inside).Any(i => Vector3.Distance(all.Home(i).position, at) < 3.5f && FurnitureMover.Where(i).tip != FurnitureTip.Up), "un meuble renversé");
            // Regardé de l'autre bout de la pièce.
            var eye = at + Vector3.up * 1.5f;
            Vector3 best = Vector3.forward;
            float far = 0f;
            for (int k = 0; k < 16; k++)
            {
                var w = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                float d = Ballistics.Scenery(eye, w, 6f, out var hit) ? hit.distance : 0f; // 6 m sans mur : une ouverture
                if (d > far) { far = d; best = w; }
            }
            Stand(at + best * Mathf.Max(0.3f, Mathf.Min(4f, far - 0.5f)));
            yield return null;
            _p.LookAt(at + Vector3.up * 0.3f);
            yield return new WaitForSeconds(0.4f);
            Shoot("grenade-5");
            yield return new WaitForSeconds(2f);
            Shoot("grenade-6");
        }

        [UnityTest]
        public IEnumerator Smoke_HidesFromABot_ThenClears()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(24f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            var there = at + way * 22f;
            bot.ServerPlace(there, 0f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(SmokeCloud.Hides(bot.Eyes.position, _health.Eyes.position));
            ThrownGrenade.Launch(GrenadeKind.Smoke, at + way * 11f + Vector3.up, Vector3.zero, _health);
            yield return Wait(() => SmokeCloud.Count == 1, 4f, "fumée");
            yield return new WaitForSeconds(4f);
            Assert.IsTrue(SmokeCloud.Hides(there + Vector3.up * 1.6f, _health.Eyes.position), "caché");
            _p.LookAt(there + Vector3.up * 1.3f);
            yield return null;
            Shoot("fumee-1");
            Stand(at + way * 4f);
            yield return new WaitForSeconds(0.8f);
            Shoot("fumee-2");
            Blast.Show(at + way * 11f + Vector3.Cross(way, Vector3.up) * -4.5f + way * -3f);
            yield return null; yield return null;
            Shoot("feu-1");
            yield return new WaitForSeconds(0.12f);
            Shoot("feu-2");
            yield return new WaitForSeconds(0.6f);
            Shoot("feu-3");
            Stand(at);
            // Un bot qui voit, tourné vers moi : rien tant que la fumée tient.
            float facing = Quaternion.LookRotation(-way).eulerAngles.y;
            int shots = 0;
            bot.Fired += () => shots++;
            bot.Blind = false;
            IEnumerator Watch(float seconds)
            {
                for (float t = 0f; t < seconds && shots == 0; t += Time.deltaTime)
                {
                    if (Vector3.Distance(bot.transform.position, there) > 1f) bot.ServerPlace(there, facing);
                    yield return null;
                }
            }
            bot.ServerPlace(there, facing);
            yield return Watch(4f);
            Assert.AreEqual(0, shots, "il ne tire pas à travers");
            bot.Blind = true;
            yield return Wait(() => SmokeCloud.Count == 0, 25f, "dissipée");
            Assert.IsFalse(SmokeCloud.Hides(at + Vector3.up * 1.6f, there + Vector3.up * 1.6f));
            bot.ServerPlace(there, facing);
            bot.Blind = false;
            yield return Watch(8f);
            Assert.Greater(shots, 0, "sans fumée, il tire");
        }

        [UnityTest]
        public IEnumerator Running_MakesBreathHeard_AndABotTurns()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var noise = PlayerAvatar.Local.GetComponent<BodyNoise>();
            Assert.IsNotNull(noise);
            Assert.AreEqual(0f, noise.Breath.Loud);
            Clearing(24f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            bot.ServerPlace(at + way * 10f, Quaternion.LookRotation(way).eulerAngles.y);
            bot.Blind = false;
            yield return null;
            float back = Vector3.Angle(bot.Eyes.rotation * Vector3.forward, -way);
            Assert.Greater(back, 120f, "il me tourne le dos");
            Bot.Noise(_health, _health.Eyes.position, Breath.RunStep);
            yield return Wait(() => Vector3.Angle(bot.Eyes.rotation * Vector3.forward, _health.Eyes.position - bot.Eyes.position) < 40f, 2f, "il se tourne vers le bruit");
            bot.Blind = true;
            _p.LookAt(at + way * 20f + Vector3.up * 1.6f);
            _p.Sprint = true;
            float effort = 0f;
            for (float t = 0f; t < 7f; t += Time.deltaTime)
            {
                _p.Move = Vector2.up;
                if (Vector3.Dot(_rig.position - at, way) > 7f) Stand(at); // sur place, sans fin
                effort = Mathf.Max(effort, noise.Breath.Effort);
                yield return null;
            }
            _p.Move = Vector2.zero;
            _p.Sprint = false;
            Assert.Greater(effort, 0.3f, "essoufflé");
            Assert.IsTrue(noise.transform.GetComponentsInChildren<AudioSource>().Any(s => s.name == "Souffle"), "on l'entend");
        }
    }
}
