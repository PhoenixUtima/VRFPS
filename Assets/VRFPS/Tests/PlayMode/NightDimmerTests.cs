using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    public class NightDimmerTests
    {
        GameObject _go;
        float _savedDarkness;

        [SetUp]
        public void SetUp() => _savedDarkness = Shader.GetGlobalFloat(TimeOfDay.DarknessId);

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_go);
            Shader.SetGlobalFloat(TimeOfDay.DarknessId, _savedDarkness);
        }

        static void SameColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-3f, what);
            Assert.AreEqual(expected.g, actual.g, 1e-3f, what);
            Assert.AreEqual(expected.b, actual.b, 1e-3f, what);
            Assert.AreEqual(expected.a, actual.a, 1e-3f, what + " (alpha inchangé)");
        }

        [UnityTest]
        public IEnumerator Text_FollowsTheDarkness_AndComesBack()
        {
            var baseColor = new Color(0.4f, 0.9f, 1f, 0.9f);
            Shader.SetGlobalFloat(TimeOfDay.DarknessId, SunMath.Get(DayPreset.Afternoon).Darkness);
            _go = new GameObject("Label");
            var tmp = _go.AddComponent<TextMeshPro>();
            tmp.color = baseColor;
            var dim = _go.AddComponent<NightDimmer>();
            dim.NightScale = 0.4f;
            yield return null;
            SameColor(baseColor, tmp.color, "17 h : couleur d'origine");

            float dark = SunMath.Get(DayPreset.DarkNight).Darkness;
            Shader.SetGlobalFloat(TimeOfDay.DarknessId, dark);
            yield return null;
            float k = SunMath.NightTint(dark, 0.4f);
            SameColor(new Color(baseColor.r * k, baseColor.g * k, baseColor.b * k, baseColor.a), tmp.color, "nuit noire");
            Assert.AreEqual(baseColor.g * 0.4f, tmp.color.g, 1e-3f, "nuit noire : réduit à l'échelle de nuit");

            Shader.SetGlobalFloat(TimeOfDay.DarknessId, SunMath.Get(DayPreset.Noon).Darkness);
            yield return null;
            SameColor(baseColor, tmp.color, "retour au jour");
        }
    }
}
