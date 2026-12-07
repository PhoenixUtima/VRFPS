using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Tests
{
    /// <summary>Sauvegarde et rétablit l'éclairage global touché par TimeOfDay.</summary>
    struct RenderSettingsBackup
    {
        AmbientMode _mode; Color _sky, _eq, _ground, _fog; Material _skybox;

        public static RenderSettingsBackup Take() => new RenderSettingsBackup
        {
            _mode = RenderSettings.ambientMode, _sky = RenderSettings.ambientSkyColor, _eq = RenderSettings.ambientEquatorColor,
            _ground = RenderSettings.ambientGroundColor, _fog = RenderSettings.fogColor, _skybox = RenderSettings.skybox,
        };

        public void Restore()
        {
            RenderSettings.ambientMode = _mode; RenderSettings.ambientSkyColor = _sky; RenderSettings.ambientEquatorColor = _eq;
            RenderSettings.ambientGroundColor = _ground; RenderSettings.fogColor = _fog; RenderSettings.skybox = _skybox;
        }
    }

    public class TimeOfDayTests
    {
        GameObject _root;
        TimeOfDay _time;
        Light _sun;
        GameObject _flood;
        RenderSettingsBackup _backup;

        [SetUp]
        public void SetUp()
        {
            _backup = RenderSettingsBackup.Take();
            _root = new GameObject("TimeOfDay");
            _root.AddComponent<NetworkObject>();
            _sun = new GameObject("Sun").AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.transform.SetParent(_root.transform, false);
            _flood = new GameObject("Floodlights");
            _flood.transform.SetParent(_root.transform, false);
            new GameObject("Lamp").AddComponent<Light>().transform.SetParent(_flood.transform, false);
            _flood.SetActive(false);
            _time = _root.AddComponent<TimeOfDay>();
            _time.Sun = _sun;
            _time.Floodlights = _flood;
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_root);
            _backup.Restore();
        }

        static void SameColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-3f, what);
            Assert.AreEqual(expected.g, actual.g, 1e-3f, what);
            Assert.AreEqual(expected.b, actual.b, 1e-3f, what);
        }

        void AssertApplied(DayPreset p)
        {
            var s = SunMath.Get(p);
            Assert.AreEqual(p, _time.Applied);
            SameColor(s.AmbientSky, RenderSettings.ambientSkyColor, p + " : ambiance ciel");
            SameColor(s.AmbientGround, RenderSettings.ambientGroundColor, p + " : ambiance sol");
            SameColor(s.FogColor, RenderSettings.fogColor, p + " : brouillard");
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            Assert.AreEqual(s.LightIntensity, _sun.intensity, 1e-4f, p + " : intensité");
            SameColor(s.LightColor, _sun.color, p + " : couleur");
            Assert.Less(Quaternion.Angle(s.LightRotation, _sun.transform.rotation), 0.01f, p + " : direction");
            Assert.AreEqual(s.Shadows ? LightShadows.Soft : LightShadows.None, _sun.shadows, p + " : ombres");
            Assert.AreEqual(s.FloodLights, _flood.activeSelf, p + " : projecteurs");
            Assert.AreEqual(s.Darkness, _time.Darkness, 1e-4f);
            Assert.AreEqual(s.Darkness, Shader.GetGlobalFloat(TimeOfDay.DarknessId), 1e-4f, "variable globale pour les réticules");
        }

        [UnityTest]
        public IEnumerator Offline_InspectorPreset_IsApplied()
        {
            yield return null;
            AssertApplied(DayPreset.Afternoon);

            _time.Preset = DayPreset.MoonNight;
            yield return null;
            AssertApplied(DayPreset.MoonNight);

            _time.Preset = DayPreset.DarkNight;
            yield return null;
            AssertApplied(DayPreset.DarkNight);

            _time.Preset = DayPreset.Afternoon;
            yield return null;
            AssertApplied(DayPreset.Afternoon);
        }

        [UnityTest]
        public IEnumerator Skybox_IsACopy_SunDiskOffAtNight()
        {
            var shader = Shader.Find("Skybox/Procedural");
            Assume.That(shader, Is.Not.Null);
            var original = new Material(shader);
            original.SetFloat("_Exposure", 1.2f);
            RenderSettings.skybox = original;
            _time.Preset = DayPreset.MoonNight;
            yield return null;
            Assert.AreNotSame(original, RenderSettings.skybox, "copie : l'asset du ciel n'est jamais modifié");
            Assert.AreEqual(1.2f, original.GetFloat("_Exposure"), 1e-4f);
            Assert.AreEqual(SunMath.Get(DayPreset.MoonNight).SkyExposure, RenderSettings.skybox.GetFloat("_Exposure"), 1e-4f);
            Assert.IsTrue(RenderSettings.skybox.IsKeywordEnabled("_SUNDISK_NONE"), "pas de soleil dans le ciel la nuit");
            _time.Preset = DayPreset.Afternoon;
            yield return null;
            Assert.IsFalse(RenderSettings.skybox.IsKeywordEnabled("_SUNDISK_NONE"));
            Assert.IsTrue(RenderSettings.skybox.IsKeywordEnabled("_SUNDISK_HIGH_QUALITY"));
            Object.Destroy(original);
        }
    }

    public class TimeOfDayNetworkTests : NetcodeIntegrationTest
    {
        public TimeOfDayNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _prefab;
        RenderSettingsBackup _backup;

        protected override void OnServerAndClientsCreated()
        {
            _backup = RenderSettingsBackup.Take();
            _prefab = CreateNetworkObjectPrefab("TimeOfDay");
            _prefab.AddComponent<TimeOfDay>();
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            _backup.Restore();
            yield return base.OnTearDown();
        }

        [UnityTest]
        public IEnumerator HostPreset_ReachesTheClient_ClientInspectorIgnored()
        {
            var host = SpawnObject(_prefab, m_ServerNetworkManager).GetComponent<TimeOfDay>();
            ulong id = host.NetworkObjectId;
            yield return WaitForConditionOrTimeOut(() => m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects.ContainsKey(id));
            Assert.IsFalse(s_GlobalTimeoutHelper.TimedOut, "objet reçu par le client");
            var client = m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[id].GetComponent<TimeOfDay>();

            host.Preset = DayPreset.DarkNight;
            yield return WaitForConditionOrTimeOut(() => client.Applied == DayPreset.DarkNight && host.Applied == DayPreset.DarkNight);
            Assert.IsFalse(s_GlobalTimeoutHelper.TimedOut, "nuit noire chez l'hôte et chez le client");

            client.Preset = DayPreset.Noon; // l'inspecteur du client ne fait pas foi
            yield return null; yield return null; yield return null;
            Assert.AreEqual(DayPreset.DarkNight, client.Applied);
        }
    }
}
