using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>R3 : un viseur lâché hors du rail tombe ; seul son propriétaire le ramasse ; 4 au sol au plus par joueur.</summary>
    public class OpticDropTests : NetcodeIntegrationTest
    {
        public OpticDropTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _floor;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedOptic");
            m_PlayerPrefab.GetComponent<OpticDrops>().DroppedPrefab = DroppedOptic.Configure(dropped);
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnSetup()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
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
        GameObject ClientObj => m_PlayerNetworkObjects[ClientId][ClientId].gameObject;

        static IEnumerator Frames(int n = 3) { for (int i = 0; i < n; i++) yield return null; }

        DroppedOptic[] OnHost(ulong owner) =>
            DroppedOptic.On(m_ServerNetworkManager).Where(o => o.OwnerPlayer == owner).ToArray();

        /// <summary>Le joueur tient ce viseur (main gauche, à cette position) et le lâche : il doit apparaître chez l'hôte.</summary>
        IEnumerator Drop(GameObject player, Optic optic, Vector3 at)
        {
            ulong owner = player.GetComponent<NetworkObject>().OwnerClientId;
            int before = OnHost(owner).Length;
            ulong[] old = OnHost(owner).Select(o => o.NetworkObjectId).ToArray();
            player.GetComponent<PlayerAvatar>().LeftHand.position = at;
            player.GetComponent<RailMount>().BeginCarry(HandSide.Left, optic);
            yield return Frames(20); // main téléportée : sa vitesse mesurée retombe
            player.GetComponent<HandInteraction>().GripReleased(HandSide.Left);
            Assert.IsNull(player.GetComponent<RailMount>().Carried(HandSide.Left), "main vide après le lâcher");
            yield return WaitForConditionOrTimeOut(() => OnHost(owner).Any(o => !old.Contains(o.NetworkObjectId) && o.Type == optic));
            AssertOnTimeout($"{optic} lâché n'est pas apparu chez l'hôte");
        }

        [UnityTest]
        public IEnumerator Released_FallsAndClientSeesIt()
        {
            yield return Frames();
            yield return Drop(HostObj, Optic.Thermal, new Vector3(1f, 1.2f, 1f));
            var d = OnHost(HostId).Single();
            yield return WaitForConditionOrTimeOut(() => DroppedOptic.On(m_ClientNetworkManagers[0]).Any(o => o.Type == Optic.Thermal));
            AssertOnTimeout("le client ne voit pas le viseur au sol");
            yield return new WaitForSeconds(1f);
            Assert.Less(d.transform.position.y, 0.5f, "il est tombé");
            Assert.Greater(d.transform.position.y, -0.2f, "posé sur le sol");
        }

        [UnityTest]
        public IEnumerator FifthDrop_OldestPlacedVanishes()
        {
            yield return Frames();
            var optics = new[] { Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.NightVision, Optic.Thermal };
            ulong first = 0;
            for (int i = 0; i < optics.Length; i++)
            {
                yield return Drop(HostObj, optics[i], new Vector3(i * 0.3f, 0.3f, 1f));
                if (i == 0) first = OnHost(HostId).Single().NetworkObjectId;
            }
            yield return Frames();
            Assert.AreEqual(4, OnHost(HostId).Length, "4 au sol au plus");
            Assert.IsFalse(OnHost(HostId).Any(o => o.NetworkObjectId == first), "le plus ancien posé a disparu");
        }

        [UnityTest]
        public IEnumerator PickUp_Own_Carried_CopyGone()
        {
            yield return Frames();
            yield return Drop(HostObj, Optic.NightVision, new Vector3(1f, 0.3f, 1f));
            var d = OnHost(HostId).Single();
            yield return new WaitForSeconds(0.6f);
            HostObj.GetComponent<PlayerAvatar>().LeftHand.position = d.Body.bounds.center;
            HostObj.GetComponent<HandInteraction>().GripPressed(HandSide.Left);
            Assert.AreEqual(Optic.NightVision, HostObj.GetComponent<RailMount>().Carried(HandSide.Left));
            yield return WaitForConditionOrTimeOut(() => OnHost(HostId).Length == 0);
            AssertOnTimeout("la copie au sol n'a pas disparu");
        }

        [UnityTest]
        public IEnumerator OtherPlayersOptic_NotPickedUp_ForgedRefused()
        {
            yield return Frames();
            yield return Drop(HostObj, Optic.Scope4x, new Vector3(1f, 0.3f, 1f));
            yield return WaitForConditionOrTimeOut(() => DroppedOptic.On(m_ClientNetworkManagers[0]).Any());
            AssertOnTimeout("le client ne voit pas le viseur");
            var copy = DroppedOptic.On(m_ClientNetworkManagers[0]).Single();
            var drops = ClientObj.GetComponent<OpticDrops>();
            Assert.IsFalse(drops.PickUp(copy, HandSide.Left), "pas le sien");
            Assert.IsNull(ClientObj.GetComponent<RailMount>().Carried(HandSide.Left));
            typeof(OpticDrops).GetMethod("ClaimRpc", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(drops, new object[] { copy.NetworkObjectId, default(RpcParams) });
            yield return Frames(10);
            Assert.AreEqual(1, OnHost(HostId).Length, "l'hôte a refusé : le viseur reste au sol");
        }

        [UnityTest]
        public IEnumerator Claim_Refused_HandEmpties()
        {
            yield return Frames();
            yield return Drop(ClientObj, Optic.Holo, new Vector3(1f, 0.3f, 1f));
            yield return WaitForConditionOrTimeOut(() => DroppedOptic.On(m_ClientNetworkManagers[0]).Any(o => o.OwnerPlayer == ClientId));
            AssertOnTimeout("le client ne voit pas son viseur");
            var copy = DroppedOptic.On(m_ClientNetworkManagers[0]).Single(o => o.OwnerPlayer == ClientId);
            Assert.IsTrue(ClientObj.GetComponent<OpticDrops>().PickUp(copy, HandSide.Left));
            OnHost(ClientId).Single().NetworkObject.Despawn(true); // disparu chez l'hôte avant la demande
            yield return WaitForConditionOrTimeOut(() => ClientObj.GetComponent<RailMount>().Carried(HandSide.Left) == null);
            AssertOnTimeout("prise refusée : la main aurait dû se vider");
        }

        [UnityTest]
        public IEnumerator FellBelowWorld_Vanishes()
        {
            yield return Frames();
            yield return Drop(HostObj, Optic.RedDot, new Vector3(30f, DroppedWeapon.LostBelowY - 2f, 0f));
            yield return WaitForConditionOrTimeOut(() => OnHost(HostId).Length == 0);
            AssertOnTimeout("tombé hors du monde : il aurait dû disparaître");
        }

        [UnityTest]
        public IEnumerator ForgedThrowSpeed_Clamped()
        {
            yield return Frames();
            typeof(OpticDrops).GetMethod("DropRpc", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(HostObj.GetComponent<OpticDrops>(), new object[] { (byte)Optic.Holo, new Vector3(0f, 1f, 2f),
                    Quaternion.identity, new Vector3(0f, 0f, 500f), Vector3.zero, default(RpcParams) });
            yield return WaitForConditionOrTimeOut(() => OnHost(HostId).Length == 1);
            AssertOnTimeout("pas apparu");
            yield return new WaitForFixedUpdate();
            Assert.LessOrEqual(OnHost(HostId)[0].GetComponent<Rigidbody>().linearVelocity.magnitude, OpticDrops.MaxThrowSpeed + 0.5f);
        }

        [UnityTest]
        public IEnumerator DroppedScope_NeverBindsCamera()
        {
            yield return Frames();
            yield return Drop(HostObj, Optic.Scope4x, new Vector3(1f, 0.3f, 1f));
            var d = OnHost(HostId).Single();
            Assert.IsNotNull(d.View, "copie visible");
            foreach (var b in d.View.GetComponentsInChildren<MonoBehaviour>(true))
                Assert.IsFalse(b.enabled, $"{b.GetType().Name} actif sur un viseur au sol");
            foreach (var cam in Object.FindObjectsByType<ScopeCamera>(FindObjectsSortMode.None))
                Assert.AreNotSame(d.View, cam.Bound);
        }
    }
}
