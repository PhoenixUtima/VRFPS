using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Chargeurs lâchés : au sol chez tous avec leurs balles, ramassés par leur seul propriétaire, plafond, disparition.</summary>
    public class DroppedMagazineTests : NetcodeIntegrationTest
    {
        public DroppedMagazineTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _floor;
        static readonly Pose AwayPose = new Pose(new Vector3(0f, 1f, 0.5f), Quaternion.identity);

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedMagazine");
            m_PlayerPrefab.GetComponent<PlayerMagazines>().DroppedPrefab = DroppedMagazine.Configure(dropped);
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
        PlayerMagazines HostMags => m_PlayerNetworkObjects[HostId][HostId].GetComponent<PlayerMagazines>();
        PlayerMagazines ClientMags => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerMagazines>();
        PlayerMagazines ServerViewOfClientMags => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>();

        IEnumerator ClientReady()
        {
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count == 3);
            AssertOnTimeout("chargeurs du client jamais publiés");
        }

        IEnumerator ClientTake(AmmoType type, HandSide hand)
        {
            yield return ClientReady();
            ClientMags.RequestTake(type, hand);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(hand) != null);
            AssertOnTimeout("chargeur jamais arrivé en main");
        }

        IEnumerator ClientDrop(AmmoType type)
        {
            yield return ClientTake(type, HandSide.Left);
            ClientMags.RequestRelease(HandSide.Left, false, AwayPose, Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.InHand(HandSide.Left) == null);
            AssertOnTimeout("le chargeur n'a pas quitté la main chez l'hôte");
            yield return null; yield return null;
        }

        DroppedMagazine CopyOn(NetworkManager network, DroppedMagazine d) =>
            DroppedMagazine.On(network).First(x => x.NetworkObjectId == d.NetworkObjectId);
        DroppedMagazine ClientCopyOf(DroppedMagazine d) => CopyOn(m_ClientNetworkManagers[0], d);
        DroppedMagazine ServerCopyOf(DroppedMagazine d) => CopyOn(m_ServerNetworkManager, d);

        /// <summary>Hôte : un chargeur neuf dans la main gauche, aussitôt lâché loin de la plaque.</summary>
        void ServerGiveAndDrop(PlayerMagazines mags, AmmoType type, uint serial)
        {
            var l = mags.Server;
            var m = new MagazineState(ItemId.Make(mags.OwnerClientId, ItemCreator.Host, serial), type, 10)
            { Where = MagLocation.Hand, Slot = (int)HandSide.Left };
            l.Restore(l.Magazines.Append(m).ToList(), l.Chambers.ToList(), l.ChestShells);
            Assert.IsTrue(mags.ServerRelease(HandSide.Left, false, AwayPose, Vector3.zero, Vector3.zero));
        }

        IEnumerator FillRiflePouchTo5_AndHoldSixth(HandSide hand)
        {
            yield return ClientReady();
            var l = ServerViewOfClientMags.Server;
            var mags = l.Magazines.Where(m => !(m.Type == AmmoType.Rifle556 && m.Where == MagLocation.Chest)).ToList();
            for (int i = 0; i < 6; i++)
            {
                var m = new MagazineState(ItemId.Make(ClientId, ItemCreator.Host, 900u + (uint)i), AmmoType.Rifle556, 30);
                if (i < 5) { m.Where = MagLocation.Chest; m.Slot = i; }
                else { m.Where = MagLocation.Hand; m.Slot = (int)hand; }
                mags.Add(m);
            }
            l.Restore(mags, l.Chambers.ToList(), l.ChestShells);
            ServerViewOfClientMags.ServerPublish();
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(hand) != null
                                                      && ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count == 5);
            AssertOnTimeout("miroir du client pas à jour");
        }

        [UnityTest]
        public IEnumerator ReleaseAway_Drops_SeenByAll_KeepsRounds()
        {
            yield return ClientTake(AmmoType.Sniper308, HandSide.Left);
            ServerViewOfClientMags.ServerForceMagRounds(HandSide.Left, 3);
            yield return null; yield return null;
            ClientMags.RequestRelease(HandSide.Left, false, AwayPose, Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => DroppedMagazine.All.Count == 2); // copie de l'hôte + copie du client
            AssertOnTimeout("chargeur au sol absent");
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.Magazines.Any(m => m.Where == MagLocation.Dropped));
            AssertOnTimeout("le miroir du client ignore le chargeur au sol");
            var d = ClientMags.Mirror.Magazines.Single(m => m.Where == MagLocation.Dropped);
            Assert.AreEqual(3, d.Rounds);
            Assert.AreEqual(AmmoType.Sniper308, DroppedMagazine.All[0].Type);
            Assert.AreEqual(ClientId, DroppedMagazine.All[0].OwnerPlayer);
        }

        [UnityTest]
        public IEnumerator ReleaseOnFullPouch_Drops()
        {
            yield return FillRiflePouchTo5_AndHoldSixth(HandSide.Left);
            ClientMags.RequestRelease(HandSide.Left, true, AwayPose, Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.Magazines.Any(m => m.Where == MagLocation.Dropped));
            AssertOnTimeout("le 6ᵉ chargeur aurait dû tomber");
            Assert.AreEqual(5, ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count);
        }

        [UnityTest]
        public IEnumerator PickUp_OwnMag_BackInHand_ObjectGone()
        {
            yield return ClientDrop(AmmoType.Pistol9);
            yield return WaitForConditionOrTimeOut(() => DroppedMagazine.On(m_ClientNetworkManagers[0]).Any());
            AssertOnTimeout("chargeur au sol jamais arrivé chez le client");
            ClientMags.RequestPickUp(ClientCopyOf(DroppedMagazine.All[0]), HandSide.Right);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Right) != null && DroppedMagazine.All.Count == 0);
            AssertOnTimeout("ramassage raté");
        }

        [UnityTest]
        public IEnumerator Server_RefusesPickUp_OfOtherPlayersMag()
        {
            yield return ClientDrop(AmmoType.Pistol9);
            Assert.IsFalse(HostMags.ServerPickUp(ServerCopyOf(DroppedMagazine.All[0]), HandSide.Left), "chargeur du client, ramassé par l'hôte");
            Assert.IsNull(HostMags.Server.InHand(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator Dropped_Cap12_OldestVanishes()
        {
            yield return ClientReady();
            var first = ItemId.None;
            for (int i = 0; i < 13; i++)
            {
                ServerGiveAndDrop(ServerViewOfClientMags, AmmoType.Rifle556, 500u + (uint)i);
                if (i == 0) first = ServerViewOfClientMags.Server.DroppedOldestFirst()[0].Id;
            }
            yield return null;
            Assert.AreEqual(12, ServerViewOfClientMags.Server.DroppedOldestFirst().Count);
            Assert.IsFalse(ServerViewOfClientMags.Server.Magazines.Any(m => m.Id == first), "le plus ancien a disparu");
            Assert.AreEqual(12, DroppedMagazine.On(m_ServerNetworkManager).Count());
            Assert.IsNull(DroppedMagazine.Find(m_ServerNetworkManager, first));
        }

        [UnityTest]
        public IEnumerator Dropped_VanishNow()
        {
            yield return ClientReady();
            ServerViewOfClientMags.Server.Settings.DroppedMags = DroppedMagRule.VanishNow;
            yield return ClientDrop(AmmoType.Pistol9);
            Assert.AreEqual(0, DroppedMagazine.All.Count);
            Assert.IsFalse(ServerViewOfClientMags.Server.Magazines.Any(m => m.Where == MagLocation.Dropped));
            Assert.AreEqual(DroppedMagRule.Stay, PlayerMagazines.DefaultSettings.DroppedMags, "réglage partagé intact");
        }

        [UnityTest]
        public IEnumerator Dropped_VanishAfterDelay()
        {
            yield return ClientReady();
            var s = ServerViewOfClientMags.Server.Settings;
            s.DroppedMags = DroppedMagRule.VanishAfter;
            s.DroppedVanishSeconds = 0.3f;
            yield return ClientDrop(AmmoType.Pistol9);
            Assert.Greater(DroppedMagazine.All.Count, 0);
            yield return new WaitForSeconds(0.5f);
            yield return null; yield return null;
            Assert.AreEqual(0, DroppedMagazine.All.Count);
            Assert.IsFalse(ServerViewOfClientMags.Server.Magazines.Any(m => m.Where == MagLocation.Dropped));
        }
    }
}
