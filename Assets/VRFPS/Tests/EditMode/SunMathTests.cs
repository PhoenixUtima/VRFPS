using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Heure de la journée : course du soleil et préréglages (aube, midi, 17 h, crépuscule, nuits).</summary>
    public class SunMathTests
    {
        static readonly DayPreset[] All = (DayPreset[])Enum.GetValues(typeof(DayPreset));

        static float Elevation(Quaternion q) => Mathf.Asin(Mathf.Clamp(-(q * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;

        static void SameColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-3f, what + " (r)");
            Assert.AreEqual(expected.g, actual.g, 1e-3f, what + " (g)");
            Assert.AreEqual(expected.b, actual.b, 1e-3f, what + " (b)");
        }

        [Test]
        public void Default_IsFivePm()
        {
            Assert.AreEqual(DayPreset.Afternoon, SunMath.Default);
            Assert.AreEqual(17f, SunMath.Get(DayPreset.Afternoon).Hour, 1e-4f);
            Assert.AreEqual(6, All.Length, "aube, midi, 17 h, crépuscule, pleine lune, nuit noire");
        }

        /// <summary>Image de référence : le soleil de 17 h, pâli le 2026-12-27 (choix du joueur : pas de lumière dorée).</summary>
        [Test]
        public void Afternoon_IsTheReferencePicture()
        {
            var s = SunMath.Get(DayPreset.Afternoon);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(17f, 55f, 0f), s.LightRotation), 0.01f, "soleil bas, arrière gauche");
            SameColor(new Color(1f, 0.88f, 0.74f), s.LightColor, "soleil");
            Assert.AreEqual(1.65f, s.LightIntensity, 1e-4f);
            Assert.IsTrue(s.Shadows);
            Assert.AreEqual(0.86f, s.ShadowStrength, 1e-4f);
            Assert.IsFalse(s.IsMoon);
            SameColor(new Color(0.60f, 0.70f, 0.86f), s.AmbientSky, "ciel");
            SameColor(new Color(0.66f, 0.63f, 0.58f), s.AmbientEquator, "horizon");
            SameColor(new Color(0.36f, 0.32f, 0.26f), s.AmbientGround, "sol");
            SameColor(new Color(0.66f, 0.65f, 0.60f), s.FogColor, "brouillard");
            Assert.AreEqual(1.2f, s.SkyExposure, 1e-4f);
            Assert.IsTrue(s.SunDisk);
            Assert.AreEqual(0.02f, s.PostExposure, 1e-4f);
            Assert.IsFalse(s.FloodLights);
        }

        [Test]
        public void Colours_AreMutedAtEveryHour()
        {
            foreach (var p in All) Assert.That(SunMath.Get(p).Muted, Is.InRange(10f, 40f), p.ToString());
        }

        [Test]
        public void SunPath_HighAtNoon_BelowHorizonAtMidnight()
        {
            Assert.AreEqual(17f, SunMath.Elevation(17f), 1e-3f);
            Assert.AreEqual(55f, SunMath.Azimuth(17f), 1e-3f);
            Assert.Greater(SunMath.Elevation(12f), 55f, "midi");
            Assert.Less(SunMath.Elevation(0f), 0f, "minuit");
            Assert.Less(SunMath.Elevation(6f), SunMath.Elevation(9f), "le soleil monte le matin");
            Assert.Greater(SunMath.Elevation(15f), SunMath.Elevation(18f), "il descend le soir");
            Assert.Less(Elevation(SunMath.SunRotation(12f)) - SunMath.Elevation(12f), 0.01f);
        }

        [Test]
        public void EveryPreset_LightsFromAboveTheHorizon()
        {
            foreach (var p in All)
                Assert.Greater(Elevation(SunMath.Get(p).LightRotation), 0f, p + " : soleil ou lune au-dessus de l'horizon");
        }

        [Test]
        public void Nights_AreLitByTheMoon_FromBehindTheShooter()
        {
            foreach (var p in new[] { DayPreset.MoonNight, DayPreset.DarkNight })
            {
                var s = SunMath.Get(p);
                Assert.IsTrue(s.IsMoon, p.ToString());
                Assert.IsFalse(s.SunDisk, p + " : pas de disque solaire");
                Assert.Greater((s.LightRotation * Vector3.forward).z, 0f, p + " : cibles éclairées de face");
                Assert.Greater(s.LightColor.b, s.LightColor.r, p + " : lumière bleutée");
            }
            Assert.IsTrue(SunMath.Get(DayPreset.MoonNight).Shadows, "pleine lune : ombres");
            Assert.IsFalse(SunMath.Get(DayPreset.DarkNight).Shadows, "nuit noire : pas d'ombre");
        }

        [Test]
        public void Darkness_GrowsFromNoonToDarkNight()
        {
            float D(DayPreset p) => SunMath.Get(p).Darkness;
            Assert.AreEqual(0f, D(DayPreset.Noon), 1e-4f);
            Assert.Less(D(DayPreset.Noon), D(DayPreset.Afternoon));
            Assert.Less(D(DayPreset.Afternoon), D(DayPreset.Dusk));
            Assert.Less(D(DayPreset.Dawn), D(DayPreset.Dusk));
            Assert.Less(D(DayPreset.Dusk), D(DayPreset.MoonNight));
            Assert.Less(D(DayPreset.MoonNight), D(DayPreset.DarkNight));
            Assert.AreEqual(1f, D(DayPreset.DarkNight), 1e-4f);
            // L'éclairage suit : lumière directe et ambiance baissent avec l'obscurité.
            var byDark = All.OrderBy(D).ToArray();
            for (int i = 1; i < byDark.Length; i++)
            {
                var a = SunMath.Get(byDark[i - 1]); var b = SunMath.Get(byDark[i]);
                Assert.LessOrEqual(b.AmbientSky.grayscale, a.AmbientSky.grayscale + 1e-4f, $"{byDark[i]} pas plus clair que {byDark[i - 1]}");
            }
        }

        [Test]
        public void FloodLights_OnlyFromDusk()
        {
            foreach (var p in All)
            {
                bool expected = p == DayPreset.Dusk || p == DayPreset.MoonNight || p == DayPreset.DarkNight;
                Assert.AreEqual(expected, SunMath.Get(p).FloodLights, p.ToString());
            }
        }

        [Test]
        public void Presets_HaveFrenchNames()
        {
            Assert.AreEqual("17 h", SunMath.Name(DayPreset.Afternoon));
            Assert.AreEqual("Nuit de pleine lune", SunMath.Name(DayPreset.MoonNight));
            foreach (var p in All) Assert.IsFalse(string.IsNullOrEmpty(SunMath.Name(p)));
        }
    }
}
