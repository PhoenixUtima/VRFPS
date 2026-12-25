using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class WeatherTests
    {
        [Test]
        public void Weather_ComesWithTheCity_HalfOfThemClear()
        {
            var all = Enumerable.Range(1, 4000).Select(s => WeatherRules.Of(s * 7919, 0)).ToList();
            Assert.That(all.Count(k => k == WeatherKind.Clear) / 4000f, Is.InRange(0.43f, 0.53f));
            foreach (var k in new[] { WeatherKind.Rain, WeatherKind.Fog, WeatherKind.Storm }) Assert.Greater(all.Count(x => x == k), 350, k.ToString());
            Assert.AreEqual(WeatherRules.Of(1234, 0), WeatherRules.Of(1234, 0));
            Assert.AreEqual(WeatherKind.Clear, WeatherRules.Of(1561293967, 0), "la ville des mesures reste dégagée");
            for (int p = 1; p < WeatherRules.Names.Length; p++) Assert.AreEqual((WeatherKind)(p - 1), WeatherRules.Of(1234, p), "choisi par l'hôte");
            Assert.AreEqual(WeatherRules.Names.Length, WeatherRules.Words.Length);
        }

        [Test]
        public void BadWeather_HidesAndMuffles_LikeForAPlayer()
        {
            foreach (var k in new[] { WeatherKind.Rain, WeatherKind.Fog, WeatherKind.Storm })
            {
                var fog = WeatherRules.Fog(k);
                Assert.Less(fog.x, fog.y);
                // Là où le bot cesse de voir, le joueur ne distingue presque plus rien non plus.
                Assert.That(Mathf.InverseLerp(fog.x, fog.y, WeatherRules.Sight(k)), Is.InRange(0.33f, 0.75f), k.ToString());
                var day = SunMath.Get(DayPreset.Noon);
                Assert.Less(WeatherRules.Dress(day, k).LightIntensity, day.LightIntensity * 0.5f);
                Assert.AreEqual(day.Darkness, WeatherRules.Dress(day, k).Darkness, "les réticules ne changent pas");
            }
            Assert.IsTrue(float.IsPositiveInfinity(WeatherRules.Sight(WeatherKind.Clear)));
            Assert.Less(WeatherRules.Hearing(WeatherKind.Storm), WeatherRules.Hearing(WeatherKind.Rain));
            Assert.AreEqual(1f, WeatherRules.Hearing(WeatherKind.Fog));
        }

        [Test]
        public void Lightning_NeverFlickers_ThunderFollows()
        {
            for (int n = 0; n < 200; n++)
            {
                var a = WeatherRules.Bolt(5, n);
                Assert.Greater(WeatherRules.Bolt(5, n + 1).at - a.at, 5f, "éclairs espacés");
                Assert.That(a.distance, Is.InRange(250f, 2200f));
            }
            Assert.AreEqual(0f, WeatherRules.Flash(-0.1f));
            Assert.AreEqual(0f, WeatherRules.Flash(1f));
            Assert.Greater(WeatherRules.Flash(0.05f), 0.9f);
            int peaks = 0;
            for (int i = 1; i < 99; i++)
                if (WeatherRules.Flash(i * 0.01f) > WeatherRules.Flash((i - 1) * 0.01f) && WeatherRules.Flash(i * 0.01f) >= WeatherRules.Flash((i + 1) * 0.01f)) peaks++;
            Assert.LessOrEqual(peaks, 2);
            Assert.AreEqual(3f, WeatherRules.ThunderDelay(1020f), 0.01f);
            Assert.Greater(WeatherRules.ThunderVolume(300f), WeatherRules.ThunderVolume(2000f));
        }

        static readonly Vector2 Down = new Vector2(0f, -1f);

        [Test]
        public void SmallDrop_Stays_BigOneRunsDown_LeavingATrail()
        {
            var small = new LensDrops(20);
            small.Add(new Vector2(0.8f, 0.8f), 0.006f);
            for (int i = 0; i < 60; i++) small.Step(0.016f, 0f, 1.77f, Down, Vector2.zero);
            Assert.AreEqual(0.8f, small[0].At.y, 0.001f);
            var big = new LensDrops(40);
            big.Add(new Vector2(0.8f, 0.9f), 0.026f);
            for (int i = 0; i < 150; i++) big.Step(0.016f, 0f, 1.77f, Down, Vector2.zero);
            Assert.Greater(big.Count, 2, "traînée");
            Assert.Less(Enumerable.Range(0, big.Count).Min(i => big[i].At.y), 0.75f, "elle a coulé");
        }

        [Test]
        public void FastTurn_FlingsDropsTheOtherWay_AimingDoesNot()
        {
            float After(Vector2 turn)
            {
                var d = new LensDrops(20);
                d.Add(new Vector2(0.9f, 0.5f), 0.010f);
                for (int i = 0; i < 20; i++) d.Step(0.016f, 0f, 1.77f, Down, turn);
                return d.Count == 0 ? float.NaN : d[0].At.x;
            }
            Assert.AreEqual(0.9f, After(new Vector2(0.6f, 0f)), 1e-4f, "viser ne chasse pas l'eau");
            Assert.Less(After(new Vector2(5f, 0f)), 0.88f, "tourner à droite : l'eau part à gauche");
            Assert.Greater(After(new Vector2(-5f, 0f)), 0.92f);
        }

        [Test]
        public void Drops_Join_AndDryUnderARoof_AndNeverOverflow()
        {
            var d = new LensDrops(60);
            d.Add(new Vector2(0.5f, 0.5f), 0.008f);
            d.Add(new Vector2(0.508f, 0.5f), 0.008f);
            d.Step(0.016f, 0f, 1.77f, Down, Vector2.zero);
            Assert.AreEqual(1, d.Count);
            Assert.AreEqual(0.008f * Mathf.Pow(2f, 1f / 3f), d[0].Radius, 0.0002f, "même quantité d'eau");
            for (int i = 0; i < 1200; i++) d.Step(0.016f, 1f, 1.77f, Down, Vector2.zero);
            Assert.That(d.Count, Is.InRange(25, 60));
            for (int i = 0; i < 3000; i++) d.Step(0.016f, 0f, 1.77f, Down, Vector2.zero);
            Assert.AreEqual(0, d.Count, "sec");
        }
    }
}
