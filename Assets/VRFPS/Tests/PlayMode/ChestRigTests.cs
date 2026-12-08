using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Plaque porte-chargeurs : poches, chargeur affiché, compteurs, chargeur en main, vus chez tous.</summary>
    public class ChestRigTests : NetcodeIntegrationTest
    {
        public ChestRigTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _floor;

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

        protected override IEnumerator OnSetup()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.name = "Floor";
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_floor);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        PlayerMagazines HostMags => HostObj.GetComponent<PlayerMagazines>();
        ChestRig HostChest => HostObj.GetComponent<ChestRig>();
        PlayerAvatar HostAvatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout HostLoadout => HostObj.GetComponent<PlayerLoadout>();
        ChestRig ClientViewOfHostChest => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<ChestRig>();

        /// <summary>Joueur debout à l'origine, tête à 1,6 m regardant vers +Z, mains devant lui.</summary>
        IEnumerator Stand()
        {
            HostAvatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            HostAvatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            HostAvatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        IEnumerator HostEquip(WeaponId model)
        {
            Assert.IsTrue(HostLoadout.Equip(HostLoadout.Inventory.FindModel(model).Value, HandSide.Right));
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator Plate_ThreePouches_WithCounters()
        {
            yield return Stand();
            Assert.IsNotNull(HostChest.PlateView);
            Assert.AreEqual(3, HostChest.PouchViewCount);
            Assert.AreEqual("×3", HostChest.PouchLabel(AmmoType.Rifle556));
            Assert.AreEqual("×2", HostChest.PouchLabel(AmmoType.Pistol9));
            Assert.IsNull(HostChest.PouchView(AmmoType.Shell12), "pas de cartouchière à cette étape");
        }

        [UnityTest]
        public IEnumerator PouchMag_SitsInItsPouch()
        {
            yield return Stand();
            foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 })
                Assert.Less(Vector3.Distance(HostChest.PouchView(t).position, HostChest.PouchMagView(t).transform.position), 0.001f, t.ToString());
        }

        [UnityTest]
        public IEnumerator Client_SeesHostPlateMagsAndCounters()
        {
            yield return Stand();
            yield return WaitForConditionOrTimeOut(() => ClientViewOfHostChest.PouchViewCount == 3
                                                      && ClientViewOfHostChest.PouchLabel(AmmoType.Sniper308) == "×3");
            AssertOnTimeout("plastron de l'hôte invisible chez le client");
        }

        [UnityTest]
        public IEnumerator MagInHand_FollowsHand_SeenByClient()
        {
            yield return Stand();
            HostMags.Server.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
            HostMags.ServerPublish();
            yield return WaitForConditionOrTimeOut(() => ClientViewOfHostChest.HandMagView(HandSide.Left) != null);
            AssertOnTimeout("chargeur en main invisible chez le client");
            yield return null;
            Assert.IsNull(HostChest.PouchLabel(AmmoType.Pistol9), "un seul chargeur restant : pas de compteur");
            Assert.Less(Vector3.Distance(HostChest.HandMagView(HandSide.Left).GripPoint.position,
                HostAvatar.GripFrame(HandSide.Left).position), 0.001f);
        }

        [UnityTest]
        public IEnumerator WeaponToReserve_MagsStayVisible()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return HostEquip(WeaponId.Shotgun); // le fusil d'assaut part en réserve
            Assert.AreEqual(3, HostChest.PouchViewCount, "ses chargeurs restent visibles");
            Assert.IsNotNull(HostChest.PouchMagView(AmmoType.Rifle556));
        }

        [UnityTest]
        public IEnumerator EmptyPouch_OfWeaponNotCarried_Disappears()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Pistol);
            HostLoadout.Inventory.Drop(); // pistolet au sol : plus porté (l'étui de cuisse le reprendrait sinon)
            HostLoadout.Publish();
            yield return null; yield return null;
            for (int i = 0; i < 2; i++)
            {
                HostMags.Server.TakeFromChest(AmmoType.Pistol9, HandSide.Left);
                HostMags.Server.Drop(HandSide.Left);
            }
            HostMags.ServerPublish();
            yield return null; yield return null;
            Assert.AreEqual(2, HostChest.PouchViewCount);
            Assert.IsNull(HostChest.PouchView(AmmoType.Pistol9));
        }
    }
}
