using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Apparence de l'avatar (étape 3b, tâche D) : couleur de la tenue et casque vus par tous, « mains seules » chez soi
    /// seulement, musette cachée chez tous quand le sac est ouvert. Un hôte, un client.
    /// </summary>
    public class AppearanceTests : NetcodeIntegrationTest
    {
        public AppearanceTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;
        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = HandTestWeapons.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            // Réglages gardés par une version d'avant la tâche D : rien pour les nouveaux.
            HolsterRig.DeleteSavedPersonal();
            PlayerPrefs.SetInt(HolsterRig.PrefKey(SettingId.ChestHeight), 13);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            HolsterRig.DeleteSavedPersonal();
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject ClientOnClient => m_PlayerNetworkObjects[ClientId][ClientId].gameObject;
        GameObject ClientOnHost => m_PlayerNetworkObjects[HostId][ClientId].gameObject;

        IEnumerator Ready()
        {
            foreach (var p in new[] { ClientOnClient, m_PlayerNetworkObjects[HostId][HostId].gameObject })
            {
                var a = p.GetComponent<PlayerAvatar>();
                var head = new Vector3(0f, 1.65f, 0f);
                a.Head.SetPositionAndRotation(head, Quaternion.identity);
                a.LeftHand.SetPositionAndRotation(head + new Vector3(-0.2f, -0.45f, 0.3f), HandTestWeapons.AimingForward);
                a.RightHand.SetPositionAndRotation(head + new Vector3(0.2f, -0.45f, 0.3f), HandTestWeapons.AimingForward);
            }
            var mine = ClientOnClient.GetComponent<PlayerBody>();
            var seen = ClientOnHost.GetComponent<PlayerBody>();
            yield return WaitForConditionOrTimeOut(() => mine.Built && seen.Built);
            AssertOnTimeout("corps construits");
        }

        static Color Tint(PlayerBody body, PlayerBody.Part part)
        {
            var block = new MaterialPropertyBlock();
            body.RendererOf(part).GetPropertyBlock(block, 0);
            return block.GetColor("_BaseColor");
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.002f;

        [UnityTest]
        public IEnumerator OldSavedSettings_ReadWithoutError()
        {
            yield return Ready();
            var holsters = ClientOnClient.GetComponent<HolsterRig>();
            Assert.AreEqual(13, holsters.Personal(SettingId.ChestHeight), "ancien réglage relu");
            Assert.AreEqual(0, holsters.Personal(SettingId.OutfitColor), "kaki");
            Assert.AreEqual(1, holsters.Personal(SettingId.Helmet), "casque");
            Assert.AreEqual(0, holsters.Personal(SettingId.BodyShown), "corps entier");
            Assert.IsTrue(Same(OutfitPalette.Color(0), Tint(ClientOnHost.GetComponent<PlayerBody>(), PlayerBody.Part.Torso)), "tenue kaki");
        }

        [UnityTest]
        public IEnumerator OutfitColor_SeenByTheOtherClient()
        {
            yield return Ready();
            ClientOnClient.GetComponent<HolsterRig>().SetPersonal(SettingId.OutfitColor, 5);
            var seen = ClientOnHost.GetComponent<PlayerBody>();
            yield return WaitForConditionOrTimeOut(() => Same(OutfitPalette.Color(5), Tint(seen, PlayerBody.Part.Torso)));
            AssertOnTimeout("couleur de la tenue du client vue par l'hôte");
            Assert.IsTrue(Same(OutfitPalette.Color(5), Tint(seen, PlayerBody.Part.ThighL)), "jambes aussi");
            Assert.IsTrue(Same(OutfitPalette.Color(5), Tint(ClientOnClient.GetComponent<PlayerBody>(), PlayerBody.Part.Torso)), "et chez soi");
            Assert.AreEqual(5, PlayerPrefs.GetInt(HolsterRig.PrefKey(SettingId.OutfitColor), -1), "gardée sur la machine");
        }

        [UnityTest]
        public IEnumerator HandsOnly_HidesTheBodyAtHome_NotForOthers()
        {
            yield return Ready();
            ClientOnClient.GetComponent<HolsterRig>().SetPersonal(SettingId.BodyShown, 1);
            var mine = ClientOnClient.GetComponent<PlayerBody>();
            var seen = ClientOnHost.GetComponent<PlayerBody>();
            yield return WaitForConditionOrTimeOut(() => ClientOnHost.GetComponent<HolsterRig>().Personal(SettingId.BodyShown) == 1);
            yield return null; yield return null;
            for (int i = 0; i < PlayerBody.PartCount; i++)
            {
                var p = (PlayerBody.Part)i;
                Assert.IsFalse(mine.RendererOf(p).enabled, $"{p} caché chez soi, ombre comprise");
                Assert.IsTrue(seen.IsVisible(p), $"{p} visible chez l'autre");
            }
            ClientOnClient.GetComponent<HolsterRig>().SetPersonal(SettingId.BodyShown, 0);
            yield return null; yield return null;
            Assert.IsTrue(mine.IsVisible(PlayerBody.Part.Torso), "corps entier revenu");
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, mine.RendererOf(PlayerBody.Part.Helmet).shadowCastingMode, "casque : ombre seule chez soi");
            Assert.IsTrue(mine.RendererOf(PlayerBody.Part.Helmet).enabled);
        }

        [UnityTest]
        public IEnumerator Helmet_YesOrNo_HeadStays()
        {
            yield return Ready();
            var seen = ClientOnHost.GetComponent<PlayerBody>();
            var mine = ClientOnClient.GetComponent<PlayerBody>();
            Assert.IsTrue(seen.IsVisible(PlayerBody.Part.Helmet) && seen.IsVisible(PlayerBody.Part.Head), "casque et tête");
            ClientOnClient.GetComponent<HolsterRig>().SetPersonal(SettingId.Helmet, 0);
            yield return WaitForConditionOrTimeOut(() => !seen.IsVisible(PlayerBody.Part.Helmet));
            AssertOnTimeout("casque retiré, vu par l'hôte");
            Assert.IsTrue(seen.IsVisible(PlayerBody.Part.Head), "la tête reste");
            Assert.IsFalse(mine.RendererOf(PlayerBody.Part.Helmet).enabled, "chez soi, plus même l'ombre du casque");
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, mine.RendererOf(PlayerBody.Part.Head).shadowCastingMode, "tête : ombre seule chez soi");
            ClientOnClient.GetComponent<HolsterRig>().SetPersonal(SettingId.Helmet, 1);
            yield return WaitForConditionOrTimeOut(() => seen.IsVisible(PlayerBody.Part.Helmet));
            AssertOnTimeout("casque remis");
        }

        [UnityTest]
        public IEnumerator Backpack_HiddenForOthers_WhileTheBagIsOpen()
        {
            yield return Ready();
            var seen = ClientOnHost.GetComponent<PlayerBody>();
            var backpack = seen.Segment(PlayerBody.Part.Backpack).gameObject;
            Assert.IsTrue(backpack.activeInHierarchy, "musette vue au dos, sac fermé");
            var bag = ClientOnClient.GetComponent<PlayerBag>();
            bag.Open();
            yield return WaitForConditionOrTimeOut(() => !backpack.activeInHierarchy);
            AssertOnTimeout("musette cachée chez l'autre, sac ouvert");
            bag.Close();
            yield return WaitForConditionOrTimeOut(() => backpack.activeInHierarchy);
            AssertOnTimeout("musette revenue chez l'autre");
        }
    }
}
