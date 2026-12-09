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
    /// <summary>
    /// Cartouchière (E8) : le propriétaire (ici le client) prend une cartouche, la glisse dans le tube du fusil à pompe
    /// tenu par l'autre main, ou la relâche (rendue sur la bande, perdue ailleurs). L'hôte décide, tous voient.
    /// </summary>
    public class ShellNetworkTests : NetcodeIntegrationTest
    {
        public ShellNetworkTests() : base(HostOrServer.Host) { }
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
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject ClientObj => m_PlayerNetworkObjects[ClientId][ClientId].gameObject;
        PlayerMagazines ClientMags => ClientObj.GetComponent<PlayerMagazines>();
        PlayerLoadout ClientLoadout => ClientObj.GetComponent<PlayerLoadout>();
        PlayerMagazines HostViewOfClient => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>();
        ItemId Shotgun => WeaponInventory.StarterItem(ClientId, WeaponId.Shotgun);

        IEnumerator Ready()
        {
            ClientLoadout.Carry(WeaponId.Shotgun); // la pompe est au râtelier : le client la prend
            yield return WaitForConditionOrTimeOut(() => HostViewOfClient.Server?.Chamber(Shotgun) != null && ClientMags.Mirror.Chamber(Shotgun) != null);
            AssertOnTimeout("armes du client jamais chargées");
        }

        IEnumerator TakeLeft()
        {
            ClientMags.RequestTakeShell(HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.ShellInHand(HandSide.Left));
            AssertOnTimeout("cartouche jamais donnée");
        }

        IEnumerator HoldShotgunRight()
        {
            Assert.IsTrue(ClientLoadout.Equip(Shotgun, HandSide.Right));
            yield return WaitForConditionOrTimeOut(() => HostViewOfClient.GetComponent<PlayerLoadout>().Loadout.Value.InHandItem == Shotgun);
            AssertOnTimeout("arme en main jamais vue par l'hôte");
        }

        [UnityTest]
        public IEnumerator TakeShell_SeenByAll()
        {
            yield return Ready();
            Assert.AreEqual(8, ClientMags.ChestShells.Value);
            yield return TakeLeft();
            Assert.AreEqual(7, ClientMags.Mirror.ChestShells, "une de moins sur la bande");
            Assert.IsTrue(HostViewOfClient.Mirror.ShellInHand(HandSide.Left), "vue par l'hôte");
            Assert.IsFalse(HostViewOfClient.Mirror.ShellInHand(HandSide.Right));
            Assert.AreEqual(7, HostViewOfClient.Mirror.ChestShells);
        }

        [UnityTest]
        public IEnumerator LoadShell_HeldShotgun_AddsToTube()
        {
            yield return Ready();
            yield return HoldShotgunRight();
            HostViewOfClient.ServerForceState(Shotgun, 6, true);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.Chamber(Shotgun).TubeRounds == 6);
            yield return TakeLeft();
            ClientMags.RequestLoadShell(Shotgun, HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.Chamber(Shotgun).TubeRounds == 7);
            AssertOnTimeout("cartouche jamais entrée dans le tube");
            Assert.IsFalse(ClientMags.Mirror.ShellInHand(HandSide.Left), "main vide");
        }

        [UnityTest]
        public IEnumerator LoadShell_ShotgunNotInOtherHand_Refused()
        {
            yield return Ready();
            HostViewOfClient.ServerForceState(Shotgun, 6, true);
            yield return TakeLeft();
            ClientMags.RequestLoadShell(Shotgun, HandSide.Left);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(6, HostViewOfClient.Server.Chamber(Shotgun).TubeRounds, "arme rangée : refusé");
            Assert.IsTrue(HostViewOfClient.Server.ShellInHand(HandSide.Left), "cartouche gardée");
            Assert.IsFalse(HostViewOfClient.ServerLoadShell(Shotgun, HandSide.Left));
        }

        [UnityTest]
        public IEnumerator ReleaseShell_OnBelt_Returns_Elsewhere_FallsPickableForAll()
        {
            yield return Ready();
            yield return TakeLeft();
            ClientMags.RequestReleaseShell(HandSide.Left, true, 0, Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => !ClientMags.Mirror.ShellInHand(HandSide.Left));
            AssertOnTimeout("cartouche jamais rendue");
            Assert.AreEqual(8, ClientMags.Mirror.ChestShells, "rendue sur la bande");

            int seenHost = 0, seenClient = 0;
            HostViewOfClient.RoundFell += (id, t, p, v) => { if (id == 77 && t == AmmoType.Shell12) seenHost++; };
            ClientMags.RoundFell += (id, t, p, v) => { if (id == 77 && t == AmmoType.Shell12) seenClient++; };
            yield return TakeLeft();
            ClientMags.RequestReleaseShell(HandSide.Left, false, 77, new Vector3(0.3f, 1f, 0.2f), Vector3.down);
            yield return WaitForConditionOrTimeOut(() => !ClientMags.Mirror.ShellInHand(HandSide.Left) && seenHost > 0 && seenClient > 0);
            AssertOnTimeout("chute jamais vue");
            Assert.AreEqual(7, ClientMags.Mirror.ChestShells, "lâchée ailleurs : pas rendue");
            Assert.AreEqual(1, HostViewOfClient.Server.LooseRounds(AmmoType.Shell12), "au sol, ramassable");
        }
    }
}
