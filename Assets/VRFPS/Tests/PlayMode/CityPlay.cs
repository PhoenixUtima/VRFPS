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
    /// <summary>De quoi essayer une manche dans une vraie ville, avec un joueur au clavier.</summary>
    public abstract class CityPlay
    {
        const string SceneName = "Range";
        protected const int Seed = 1561293967;
        protected DesktopPlayer _p;
        protected PlayerGrenades _g;
        protected PlayerHealth _health;
        protected Transform _rig;

        protected IEnumerator Open(MatchMode mode, int bots, int seed = Seed, WeatherKind weather = WeatherKind.Clear)
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), bots, city: seed, mode: mode, weather: 1 + (int)weather);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => LootDirector.Current && LootDirector.Current.Placed && MatchDirector.Active, 60f, "manche ouverte");
            foreach (var b in Bots) b.Blind = true;
            yield return Wait(() => (_p = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>()) && _p.Ready && !_p.Frozen, 10f, "joueur prêt");
            _g = PlayerAvatar.Local.GetComponent<PlayerGrenades>();
            _health = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            _rig = UnityEngine.Object.FindAnyObjectByType<PlayerInputs>().transform;
            yield return Wait(() => MatchDirector.Fighting, 60f, "début du combat"); // avant, personne n'est ennemi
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

        protected static IEnumerator Wait(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        protected static Bot[] Bots => UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None);

        protected void Stand(Vector3 at)
        {
            var body = _rig.GetComponent<CharacterController>();
            body.enabled = false;
            _rig.position = at + Vector3.up * 0.05f;
            body.enabled = true;
        }

        protected static void Shoot(string name)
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
        protected static void Clearing(float far, out Vector3 at, out Vector3 way)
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
    }
}
