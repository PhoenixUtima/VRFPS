using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Voice;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>La voix passe d'un joueur à l'autre, seulement micro allumé et assez près. Micro simulé : jamais celui de la machine.</summary>
    public class VoiceNetworkTests : NetcodeIntegrationTest
    {
        public VoiceNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            PlayerVoice.Fake = null;
            HolsterRig.DeleteSavedPersonal();
            UnityEngine.Object.Destroy(_templates);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Voice_ReachesTheOtherPlayer_OnlyWhenOn_AndClose()
        {
            ulong hostId = m_ServerNetworkManager.LocalClientId, guestId = m_ClientNetworkManagers[0].LocalClientId;
            var mine = m_PlayerNetworkObjects[guestId][guestId].GetComponent<PlayerVoice>();
            var heard = m_PlayerNetworkObjects[hostId][guestId].GetComponent<PlayerVoice>();
            var rig = mine.GetComponent<HolsterRig>();
            rig.SetPersonal(SettingId.Voice, (int)VoiceChoice.Listen);
            PlayerVoice.Fake = f => { for (int i = 0; i < f.Length; i++) f[i] = 0.3f * Mathf.Sin(i * 0.2f); };

            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(mine.MicOpen, "micro éteint au départ");
            Assert.AreEqual(0, heard.Received, "rien ne part");

            rig.SetPersonal(SettingId.Voice, (int)VoiceChoice.Always);
            yield return WaitForConditionOrTimeOut(() => heard.Received > 10);
            AssertOnTimeout("la voix n'arrive pas");
            Assert.IsNotNull(heard.GetComponentInChildren<VoiceMouth>(), "elle sort de la bouche de ce joueur");

            // Trop loin : l'hôte ne la donne plus. La position est celle que l'hôte voit.
            var head = heard.GetComponent<PlayerAvatar>().Head;
            var far = new GameObject("Loin").transform;
            far.position = Vector3.right * (VoiceRules.Range + 40f);
            heard.GetComponent<PlayerAvatar>().Head = far;
            yield return new WaitForSeconds(0.3f);
            int before = heard.Received;
            yield return new WaitForSeconds(0.6f);
            Assert.LessOrEqual(heard.Received, before, "trop loin : plus rien");
            heard.GetComponent<PlayerAvatar>().Head = head;
            yield return WaitForConditionOrTimeOut(() => heard.Received > before + 5);
            AssertOnTimeout("revenu près, on l'entend à nouveau");
            UnityEngine.Object.Destroy(far.gameObject);

            rig.SetPersonal(SettingId.Voice, (int)VoiceChoice.Listen);
            yield return new WaitForSeconds(0.4f);
            before = heard.Received;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(before, heard.Received, "éteint : plus rien ne part");
        }
    }
}
