using System.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Session;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Réglages de la partie : l'hôte seul les change, tout le monde les voit, l'heure et les douilles suivent.</summary>
    public class SessionSettingsTests : NetcodeIntegrationTest
    {
        public SessionSettingsTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _settingsPrefab, _timeRoot, _weapon;
        RenderSettingsBackup _backup;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            _settingsPrefab = CreateNetworkObjectPrefab("SessionSettings");
            _settingsPrefab.AddComponent<SessionSettings>();
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override void OnNewClientCreated(NetworkManager networkManager)
        {
            TestNetwork.Follow(m_ServerNetworkManager, networkManager);
            base.OnNewClientCreated(networkManager);
        }

        protected override IEnumerator OnSetup()
        {
            _backup = RenderSettingsBackup.Take();
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            if (FxManager.Instance) FxManager.Instance.ClearAll();
            Object.Destroy(_templates);
            if (_timeRoot) Object.Destroy(_timeRoot);
            if (_weapon) Object.Destroy(_weapon);
            _backup.Restore();
            PlayerMagazines.DefaultSettings = new AmmoSettings(); // réglage statique : ne pas fuir vers les autres tests
            yield return null;
        }

        SessionSettings HostSettings, ClientSettings;

        IEnumerator SpawnSettings()
        {
            var obj = SpawnObject(_settingsPrefab, m_ServerNetworkManager);
            HostSettings = obj.GetComponent<SessionSettings>();
            ulong id = obj.GetComponent<NetworkObject>().NetworkObjectId;
            yield return WaitForConditionOrTimeOut(() => m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects.ContainsKey(id));
            ClientSettings = m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[id].GetComponent<SessionSettings>();
        }

        [UnityTest]
        public IEnumerator Host_Change_ReachesClient()
        {
            yield return SpawnSettings();
            HostSettings.Request(SettingId.Casings, 4);
            yield return WaitForConditionOrTimeOut(() => ClientSettings.Values.Get(SettingId.Casings) == 4);
            Assert.AreEqual(4, ClientSettings.Values.Get(SettingId.Casings));
        }

        [UnityTest]
        public IEnumerator Client_ForgedRpc_Refused()
        {
            yield return SpawnSettings();
            ClientSettings.RequestChangeRpc((byte)SettingId.Casings, 4);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(SessionValues.Defaults.Get(SettingId.Casings), HostSettings.Values.Get(SettingId.Casings));
            ClientSettings.Request(SettingId.Casings, 4); // un invité ne fait rien
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(SessionValues.Defaults.Get(SettingId.Casings), HostSettings.Values.Get(SettingId.Casings));
        }

        [UnityTest]
        public IEnumerator Host_PersonalSetting_NotASessionChange()
        {
            yield return SpawnSettings();
            HostSettings.Request(SettingId.LeftHanded, 1);
            yield return null; yield return null;
            Assert.AreEqual(0, HostSettings.Values.Get(SettingId.LeftHanded), "la main forte n'est pas un réglage de partie");
        }

        [UnityTest]
        public IEnumerator Host_TimeChange_AppliesToTimeOfDay()
        {
            _timeRoot = new GameObject("TestTimeOfDay");
            var tod = _timeRoot.AddComponent<TimeOfDay>();
            tod.Preset = DayPreset.Afternoon;
            yield return null;
            yield return SpawnSettings();
            Assert.AreEqual((int)DayPreset.Afternoon, HostSettings.Values.Get(SettingId.Time), "repris de TimeOfDay");
            HostSettings.Request(SettingId.Time, (int)DayPreset.Noon);
            yield return null; yield return null;
            Assert.AreEqual(DayPreset.Noon, tod.Applied);
            yield return WaitForConditionOrTimeOut(() => ClientSettings.Values.Get(SettingId.Time) == (int)DayPreset.Noon);
            Assert.AreEqual((int)DayPreset.Noon, ClientSettings.Values.Get(SettingId.Time));
        }

        [UnityTest]
        public IEnumerator LateJoiner_SeesCurrentValues()
        {
            yield return SpawnSettings();
            HostSettings.Request(SettingId.Casings, 0);
            yield return null;
            ulong id = HostSettings.NetworkObjectId;
            yield return CreateAndStartNewClient();
            var late = m_ClientNetworkManagers[m_ClientNetworkManagers.Length - 1];
            yield return WaitForConditionOrTimeOut(() => late.SpawnManager.SpawnedObjects.ContainsKey(id));
            Assert.AreEqual(0, late.SpawnManager.SpawnedObjects[id].GetComponent<SessionSettings>().Values.Get(SettingId.Casings));
        }

        [UnityTest]
        public IEnumerator Host_ModeChange_ReachesServerLedger()
        {
            yield return SpawnSettings();
            ulong hostId = m_ServerNetworkManager.LocalClientId, clientId = m_ClientNetworkManagers[0].LocalClientId;
            var clientMagsOnHost = m_PlayerNetworkObjects[hostId][clientId].GetComponent<PlayerMagazines>();
            var clientMagsOnClient = m_PlayerNetworkObjects[clientId][clientId].GetComponent<PlayerMagazines>();
            HostSettings.Request(SettingId.Mode, (int)GameMode.Creative);
            HostSettings.Request(SettingId.PistolMags, 5);
            yield return null;
            Assert.AreEqual(GameMode.Creative, PlayerMagazines.DefaultSettings.Mode, "prochaine dotation");
            Assert.AreEqual(5, PlayerMagazines.DefaultSettings.PistolMags);
            Assert.AreEqual(GameMode.Creative, clientMagsOnHost.Server.Settings.Mode, "joueur déjà là : tout de suite");
            Assert.AreEqual(5, clientMagsOnHost.Server.Settings.PistolMags, "au prochain remplissage");
            yield return WaitForConditionOrTimeOut(() => clientMagsOnClient.Mirror.Settings.Mode == GameMode.Creative);
            Assert.AreEqual(GameMode.Creative, clientMagsOnClient.Mirror.Settings.Mode, "miroir du client");
        }

        [Test]
        public void Serialization_ClampsCorruptValues()
        {
            using var writer = new FastBufferWriter(64, Allocator.Temp);
            for (int i = 0; i < SessionValues.Count; i++)
                writer.WriteValueSafe((byte)(i == (int)SettingId.Shells ? 200 : i == (int)SettingId.Time ? 99 : 0));
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out SessionSettingsNet n);
            Assert.AreEqual(16, n.Values.Get(SettingId.Shells));
            Assert.AreEqual(SessionRules.Max(SettingId.Time), n.Values.Get(SettingId.Time));
        }

        [UnityTest]
        public IEnumerator FxManager_UsesSessionCasingLife()
        {
            yield return SpawnSettings();
            HostSettings.Request(SettingId.Casings, 0); // « Tout de suite » : 1,5 s
            var fx = FxManager.Ensure();
            fx.ClearAll();
            _weapon = new GameObject("TestWeapon");
            var v = _weapon.AddComponent<WeaponView>();
            v.Id = WeaponId.Pistol;
            v.Muzzle = new GameObject("Muzzle").transform;
            v.Muzzle.SetParent(_weapon.transform, false);
            fx.Shot(v, WeaponId.Pistol, Vector3.zero, Vector3.forward);
            var c = fx.LastCasing;
            c.Born = Time.time - 2f;
            yield return null; yield return null;
            Assert.IsFalse(c.gameObject.activeSelf, "rendue au pool après 1,5 s");
        }
    }
}
