using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    /// <summary>Retouches de l'heure : textes du stand qui ne brillent plus la nuit, sol moins clair à midi.</summary>
    public class NightRetouchTests
    {
        static readonly DayPreset[] All = (DayPreset[])System.Enum.GetValues(typeof(DayPreset));

        [Test]
        public void NightTint_FullInDaylight_DimsTowardTheNightScale()
        {
            const float night = 0.4f;
            Assert.AreEqual(1f, SunMath.NightTint(SunMath.Get(DayPreset.Afternoon).Darkness, night), 1e-5f, "17 h : rien ne change");
            Assert.AreEqual(1f, SunMath.NightTint(SunMath.Get(DayPreset.Noon).Darkness, night), 1e-5f);
            Assert.AreEqual(night, SunMath.NightTint(SunMath.Get(DayPreset.DarkNight).Darkness, night), 1e-5f, "nuit noire");
            float prev = 2f;
            foreach (var p in All.OrderBy(p => SunMath.Get(p).Darkness))
            {
                float t = SunMath.NightTint(SunMath.Get(p).Darkness, night);
                Assert.LessOrEqual(t, prev + 1e-5f, p + " : baisse avec l'obscurité");
                Assert.GreaterOrEqual(t, night - 1e-5f);
                prev = t;
            }
            Assert.Less(SunMath.NightTint(SunMath.Get(DayPreset.MoonNight).Darkness, night), 0.6f, "pleine lune : nettement atténué");
        }

        /// <summary>Lumière directe reçue par le sol (intensité × sinus de la hauteur).</summary>
        static float GroundLight(DayPreset p)
        {
            var s = SunMath.Get(p);
            return s.LightIntensity * -(s.LightRotation * Vector3.forward).y;
        }

        [Test]
        public void Noon_GroundIsNotMuchBrighterThanAtFivePm()
        {
            Assert.LessOrEqual(GroundLight(DayPreset.Noon), 2f * GroundLight(DayPreset.Afternoon),
                "midi : le gravier, à plat sous un soleil haut, ne doit pas être éblouissant");
            Assert.Greater(GroundLight(DayPreset.Noon), GroundLight(DayPreset.Afternoon), "midi reste le plus lumineux au sol");
        }

        [Test]
        public void RangeTexts_AllDimAtNight()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Additive);
            try
            {
                var texts = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TextMeshPro>(true)).ToArray();
                Assert.Greater(texts.Length, 10);
                foreach (var t in texts)
                {
                    var d = t.GetComponent<NightDimmer>();
                    Assert.IsNotNull(d, t.name + " : texte non éclairé, doit baisser la nuit");
                    Assert.That(d.NightScale, Is.InRange(0.15f, 0.6f), t.name + " : lisible sans briller");
                }
                foreach (var name in new[] { "Label", "Sign RESET", "Sign MUNITIONS" })
                    Assert.IsTrue(texts.Any(t => t.name == name), name + " présent");
            }
            finally
            {
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
