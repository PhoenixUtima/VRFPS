using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Les effets sont branchés sur les vrais événements réseau (tir vu par un autre joueur, impact, cible).</summary>
    public class FxNetworkTests : NetcodeIntegrationTest
    {
        public FxNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _targetPrefab, _plate;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            _targetPrefab = CreateNetworkObjectPrefab("FxTarget");
            _targetPrefab.AddComponent<Target>();
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            if (FxManager.Instance) FxManager.Instance.ClearAll();
            Object.Destroy(_templates);
            if (_plate) Object.Destroy(_plate);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HostShot_ClientShowsFlashCasing_BothShowImpactMarks_TargetDust()
        {
            var fx = FxManager.Ensure();
            fx.ClearAll();

            var target = SpawnObject(_targetPrefab, m_ServerNetworkManager).GetComponent<Target>();
            target.transform.position = new Vector3(0f, 0f, 10f);
            _plate = new GameObject("Plate");
            _plate.AddComponent<BoxCollider>().size = new Vector3(0.6f, 0.8f, 0.03f);
            _plate.transform.SetParent(target.transform, false);
            _plate.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            Physics.SyncTransforms();

            ulong hostId = m_ServerNetworkManager.LocalClientId;
            var host = m_PlayerNetworkObjects[hostId][hostId].gameObject;
            var seen = m_PlayerNetworkObjects[m_ClientNetworkManagers[0].LocalClientId][hostId].gameObject;
            host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right);
            yield return WaitForConditionOrTimeOut(() => seen.GetComponent<WeaponRig>().Current);
            AssertOnTimeout("le client ne voit pas l'arme de l'hôte");

            host.GetComponent<WeaponFiring>().RequestFire(WeaponId.Rifle, new Vector3(0f, 1.4f, 0f), Vector3.forward);

            // Chez le client, le tir de l'hôte lève AnyShot : éclair et douille sur l'arme affichée.
            yield return WaitForConditionOrTimeOut(() => fx.ActiveCasings >= 1 && fx.ActiveMarks >= 2);
            AssertOnTimeout("pas de douille chez le client ou pas de marque chez l'hôte et le client");
            Assert.GreaterOrEqual(fx.ActiveFlashes(WeaponId.Rifle) + (fx.LastFlash ? 1 : 0), 1, "éclair joué");
            Assert.AreEqual(ImpactMark.ObjectName, fx.LastMark.name);

            // La cible tombe : bouffée de poussière au pied.
            yield return WaitForConditionOrTimeOut(() => target.Down.Value);
            AssertOnTimeout("la cible n'est pas tombée");
            yield return null;
            Assert.Greater(fx.DustSystem.particleCount, 0, "poussière au pied de la cible");
        }
    }
}
