using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Pluie, brouillard et orage dans une vraie ville.</summary>
    public class CityWeatherTests : CityPlay
    {
        [TearDown]
        public void Dry() => LensRain.Forced = null;

        [UnityTest]
        public IEnumerator Rain_StopsAtRoofs_AndWetsTheLens()
        {
            yield return Open(MatchMode.LastStanding, 1, weather: WeatherKind.Rain);
            Assert.AreEqual(WeatherKind.Rain, CityWeather.Now);
            Assert.AreEqual(300f, RenderSettings.fogEndDistance, 0.1f);
            Clearing(12f, out var at, out var way);
            Stand(at);
            _p.LookAt(at + way * 12f + Vector3.up * 1.7f);
            var lens = _p.GetComponent<LensRain>();
            yield return new WaitForSeconds(4f);
            Assert.Greater(lens.Water.Count, 20, "gouttes sur l'objectif");
            Shoot("pluie-1");
            _p.LookAt(at + way * 3f);
            yield return null; yield return null;
            Shoot("pluie-sol");

            // Sous un toit : plus une goutte nouvelle, et l'objectif sèche.
            var roofed = City.Current.Plan.Buildings.Count > 0 ? Inside() : Vector3.zero;
            Stand(roofed);
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(CityWeather.UnderRoof(Camera.main.transform.position));
            Shoot("pluie-abri");
            yield return Wait(() => lens.Water.Count < 8, 30f, "objectif presque sec");
        }

        static Vector3 Inside()
        {
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if (p.Kind != OpeningKind.Door) continue;
                var at = City.Center + p.At(0f, 0.1f, -1.6f);
                if (CityWeather.UnderRoof(at + Vector3.up * 1.7f) && !Physics.CheckCapsule(at + Vector3.up * 0.7f, at + Vector3.up * 1.6f, 0.35f)) return at;
            }
            Assert.Fail("pas d'intérieur");
            return default;
        }

        [UnityTest]
        public IEnumerator Fog_HidesFromBots_LikeFromPlayers()
        {
            yield return Open(MatchMode.LastStanding, 1, weather: WeatherKind.Fog);
            Assert.AreEqual(0f, CityWeather.Current.Rain);
            Clearing(50f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            float far = WeatherRules.Sight(WeatherKind.Fog) + 6f;
            bot.ServerPlace(at + way * far, 0f);
            bot.transform.rotation = Quaternion.LookRotation(-way);
            _p.LookAt(bot.Eyes.position);
            bot.Blind = false;
            yield return new WaitForSeconds(0.3f);
            Shoot("brouillard");
            var nearest = typeof(Bot).GetMethod("Nearest", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsTrue(Ballistics.Clear(bot.Eyes.position, _health.Eyes.position), "rien entre eux");
            Assert.IsNull(nearest.Invoke(bot, null), "caché par le brouillard");
        }

        [UnityTest]
        public IEnumerator Storm_LightsTheSky_ThenReturnsToClear()
        {
            yield return Open(MatchMode.LastStanding, 1, weather: WeatherKind.Storm);
            Clearing(12f, out var at, out var way);
            Stand(at);
            _p.LookAt(at + way * 12f + Vector3.up * 5f);
            yield return new WaitForSeconds(2f);
            Shoot("orage-0");
            var time = TimeOfDay.Current;
            float dark = RenderSettings.fogColor.b, best = 0f;
            for (float end = Time.time + 32f; Time.time < end && best < 0.45f;)
            {
                best = Mathf.Max(best, time.Lightning);
                yield return null;
            }
            Assert.Greater(best, 0.3f, "un éclair en deux tranches");
            Assert.Greater(RenderSettings.fogColor.b, dark + 0.05f);
            Shoot("orage-1");
            yield return Wait(() => time.Lightning == 0f, 3f, "éclair éteint");
            yield return null;
            Assert.AreEqual(dark, RenderSettings.fogColor.b, 0.01f);
        }

        [UnityTest]
        public IEnumerator LensDrops_FlyOff_WhenTurningFast()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(12f, out var at, out var way);
            Stand(at);
            _p.LookAt(at + way * 12f + Vector3.up * 1.7f);
            LensRain.Forced = 1f; // une vraie averse sous un ciel clair : on voit bien les gouttes
            var lens = _p.GetComponent<LensRain>();
            yield return new WaitForSeconds(5f);
            Shoot("gouttes-1");
            LensRain.Forced = 0f;
            yield return null;
            float Mean() => Enumerable.Range(0, lens.Water.Count).Where(i => lens.Water[i].Radius > 0.006f).Select(i => lens.Water[i].Speed.x).DefaultIfEmpty(0f).Average();
            for (int i = 0; i < 12; i++)
            {
                way = Quaternion.Euler(0f, 9f, 0f) * way; // vers la droite, vite
                _p.LookAt(at + way * 12f + Vector3.up * 1.7f);
                yield return null;
            }
            Assert.Less(Mean(), -0.02f, "l'eau part à gauche");
            Shoot("gouttes-2");
        }

        /// <summary>Le réglage du casque, vu sans casque : coupé au départ, puis les deux forces.</summary>
        [UnityTest]
        public IEnumerator HeadsetLook_OnlyWhenAsked()
        {
            var was = Weapons.HolsterRig.PrefsPrefix;
            Weapons.HolsterRig.PrefsPrefix = "VRFPS.Essai.";
            Weapons.HolsterRig.DeleteSavedPersonal();
            HeadsetLook.Always = true;
            try
            {
                yield return Open(MatchMode.LastStanding, 1);
                var look = PlayerAvatar.Local.GetComponent<HeadsetLook>();
                var rig = PlayerAvatar.Local.GetComponent<Weapons.HolsterRig>();
                yield return null;
                Assert.AreEqual(0f, look.Weight, "rien sans l'avoir demandé");
                Object.Destroy(_p.GetComponent<FilmLook>()); // sinon les deux s'ajoutent
                Clearing(12f, out var at, out var way);
                Stand(at);
                _p.LookAt(at + way * 12f + Vector3.up * 1.7f);
                for (int level = 0; level < 3; level++)
                {
                    rig.SetPersonal(SettingId.Immersion, level);
                    yield return new WaitForSeconds(0.6f);
                    Assert.AreEqual(level, HeadsetLook.Level);
                    Assert.AreEqual(level > 0 ? 1f : 0f, look.Weight, 0.01f);
                    Shoot("casque-" + level);
                }
                rig.SetPersonal(SettingId.Immersion, 0);
                yield return Wait(() => look.Weight == 0f, 2f, "coupé");
            }
            finally
            {
                HeadsetLook.Always = false;
                Weapons.HolsterRig.DeleteSavedPersonal();
                Weapons.HolsterRig.PrefsPrefix = was;
            }
        }
    }
}
