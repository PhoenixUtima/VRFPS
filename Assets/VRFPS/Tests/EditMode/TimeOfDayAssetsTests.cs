using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    /// <summary>Heure de la journée dans la scène générée (SceneBuilder.BuildAll).</summary>
    public class TimeOfDayAssetsTests
    {
        const string ScenePath = "Assets/VRFPS/Scenes/Range.unity";
        Scene _scene;

        [OneTimeSetUp]
        public void OpenScene() => _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [OneTimeTearDown]
        public void CloseScene()
        {
            if (_scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(_scene, true);
        }

        T[] InScene<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        [Test]
        public void Scene_HasOneTimeOfDay_AtFivePm_Wired()
        {
            var all = InScene<TimeOfDay>();
            Assert.AreEqual(1, all.Length);
            var t = all[0];
            Assert.AreEqual(DayPreset.Afternoon, t.Preset, "17 h par défaut : rien ne change visuellement");
            Assert.IsNotNull(t.GetComponent<NetworkObject>(), "partagé par l'hôte");
            Assert.IsNotNull(t.Sun, "soleil");
            Assert.AreEqual(LightType.Directional, t.Sun.type);
            Assert.IsNotNull(t.Probe, "sonde de reflets");
            Assert.IsNotNull(t.Volume, "volume de post-traitement");
            Assert.IsNotNull(t.Floodlights, "projecteurs");
        }

        [Test]
        public void ReflectionProbe_IsRenderedByScript_FacesSpreadOverFrames()
        {
            var probe = InScene<ReflectionProbe>().Single();
            Assert.AreEqual(ReflectionProbeMode.Realtime, probe.mode);
            Assert.AreEqual(ReflectionProbeRefreshMode.ViaScripting, probe.refreshMode);
            Assert.AreEqual(ReflectionProbeTimeSlicingMode.IndividualFaces, probe.timeSlicingMode, "pas d'à-coup en VR");
        }

        [Test]
        public void Floodlights_AreShadowless_AndOffAtFivePm()
        {
            var t = InScene<TimeOfDay>().Single();
            Assert.IsFalse(t.Floodlights.activeSelf, "éteints à 17 h");
            var lights = t.Floodlights.GetComponentsInChildren<Light>(true);
            Assert.AreEqual(5 + 7, lights.Length, "un plafonnier par établi + une lampe par cible");
            foreach (var l in lights)
            {
                Assert.AreEqual(LightType.Spot, l.type, l.name);
                Assert.AreEqual(LightShadows.None, l.shadows, l.name + " : sans ombre");
                Assert.LessOrEqual(l.range, 8f, l.name + " : portée courte");
            }
            var shadowed = InScene<Light>().Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.AreEqual(1, shadowed.Length, "toujours une seule lumière ombrée (soleil / lune)");
            Assert.AreSame(t.Sun, shadowed[0]);
        }

        [Test]
        public void TargetLamps_AimAtTheirPlate_FromInFront()
        {
            var t = InScene<TimeOfDay>().Single();
            var targets = InScene<Target>();
            Assert.AreEqual(7, targets.Length);
            var lamps = t.Floodlights.GetComponentsInChildren<Light>(true).Where(l => l.name.StartsWith("TargetLamp")).ToArray();
            Assert.AreEqual(7, lamps.Length);
            foreach (var target in targets)
            {
                var plate = target.transform.position + Vector3.up * 1.4f;
                var lamp = lamps.Single(l => l.name == "TargetLamp " + target.name);
                Assert.Less(lamp.transform.position.z, target.transform.position.z, target.name + " : lampe devant la cible");
                Assert.Less(Vector3.Distance(lamp.transform.position, plate), lamp.range * 0.8f, target.name + " : à portée");
                Assert.Less(Vector3.Angle(lamp.transform.forward, plate - lamp.transform.position), lamp.spotAngle * 0.25f,
                    target.name + " : visée sur la plaque");
            }
        }
    }
}
