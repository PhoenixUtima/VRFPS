using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Équivalent automatique du test Multiplayer Play Mode : un hôte, un client.</summary>
    public class TwoPlayerTests : NetcodeIntegrationTest
    {
        public TwoPlayerTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _targetPrefab;

        static Transform Child(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = new GameObject("Templates");
            _templates.transform.position = new Vector3(0f, -100f, 0f);
            Object.DontDestroyOnLoad(_templates);
            var rig = m_PlayerPrefab.GetComponent<WeaponRig>();
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject(((WeaponId)i).ToString());
                go.transform.SetParent(_templates.transform, false);
                var v = go.AddComponent<WeaponView>();
                v.Id = (WeaponId)i;
                v.GripPoint = Child(go.transform, "Grip", Vector3.zero);
                v.BarrelPoint = Child(go.transform, "Barrel", new Vector3(0f, 0.05f, 0.3f));
                v.Muzzle = Child(go.transform, "Muzzle", new Vector3(0f, 0.06f, 0.8f));
                v.RailStart = Child(go.transform, "RailStart", new Vector3(0f, 0.08f, -0.06f));
                v.RailEnd = Child(go.transform, "RailEnd", new Vector3(0f, 0.08f, 0.14f));
                v.IronSights = Child(go.transform, "Irons", Vector3.zero).gameObject;
                rig.Prefabs[i] = v;
            }
            var mount = m_PlayerPrefab.GetComponent<OpticMount>();
            mount.Prefabs = new OpticView[5];
            foreach (Optic o in System.Enum.GetValues(typeof(Optic)))
            {
                if (o == Optic.None) continue;
                var go = new GameObject(o.ToString());
                go.transform.SetParent(_templates.transform, false);
                var ov = go.AddComponent<OpticView>();
                ov.Type = o;
                ov.LensCenter = Child(go.transform, "Lens", new Vector3(0f, 0.03f, 0f));
                mount.Prefabs[(int)o] = ov;
            }
        }

        protected override void OnServerAndClientsCreated()
        {
            _targetPrefab = CreateNetworkObjectPrefab("Target");
            _targetPrefab.AddComponent<Target>();
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            foreach (var go in GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Where(g => g.name == "Impact"))
                Object.Destroy(go);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        GameObject HostPlayerOnHost => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        GameObject HostPlayerOnClient => m_PlayerNetworkObjects[m_ClientNetworkManagers[0].LocalClientId][HostId].gameObject;

        [UnityTest]
        public IEnumerator Client_SeesHostWeaponOpticAndHands()
        {
            var host = HostPlayerOnHost;
            host.GetComponent<PlayerAvatar>().RightHand.position = new Vector3(0.3f, 1.3f, 0.4f);
            Assert.IsTrue(host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right));

            var seen = HostPlayerOnClient;
            yield return WaitForConditionOrTimeOut(() =>
                seen.GetComponent<WeaponRig>().Current
                && seen.GetComponent<OpticMount>().Current
                && Vector3.Distance(seen.GetComponent<PlayerAvatar>().RightHand.position, new Vector3(0.3f, 1.3f, 0.4f)) < 0.01f);
            AssertOnTimeout("le client ne voit pas l'arme, le viseur ou la main de l'hôte");

            Assert.AreEqual(WeaponId.Rifle, seen.GetComponent<WeaponRig>().Current.Id);
            Assert.AreEqual(Optic.RedDot, seen.GetComponent<OpticMount>().Current.Type);
            Assert.IsTrue(seen.GetComponent<WeaponRig>().Current.gameObject.activeSelf, "arme tenue → visible");
            // L'arme est posée dans la main synchronisée.
            Assert.Less(Vector3.Distance(seen.GetComponent<WeaponRig>().Current.GripPoint.position, new Vector3(0.3f, 1.3f, 0.4f)), 0.02f);
        }

        [UnityTest]
        public IEnumerator HostShot_TargetFallsForBoth_AndClientSeesImpact()
        {
            var target = SpawnObject(_targetPrefab, m_ServerNetworkManager).GetComponent<Target>();
            target.transform.position = new Vector3(0f, 0f, 10f);
            var plate = new GameObject("Plate").AddComponent<BoxCollider>();
            plate.transform.SetParent(target.transform, false);
            plate.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            plate.size = new Vector3(0.6f, 0.8f, 0.03f);
            Physics.SyncTransforms();

            var host = HostPlayerOnHost;
            host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right);
            yield return null;
            int impactsBefore = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g.name == "Impact");
            host.GetComponent<WeaponFiring>().RequestFire(WeaponId.Rifle, new Vector3(0f, 1.4f, 0f), Vector3.forward);

            var clientTarget = m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[target.NetworkObjectId].GetComponent<Target>();
            yield return WaitForConditionOrTimeOut(() => target.Down.Value && clientTarget.Down.Value);
            AssertOnTimeout("la cible n'est pas tombée chez les deux");

            yield return WaitForConditionOrTimeOut(() =>
                GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g.name == "Impact") >= impactsBefore + 2);
            AssertOnTimeout("impact non affiché chez l'hôte et le client");
            Assert.AreEqual(29, m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[host.GetComponent<NetworkObject>().NetworkObjectId]
                .GetComponent<PlayerLoadout>().Ammo.Value.Get(WeaponId.Rifle).Magazine, "munitions de l'hôte vues par le client");
        }
    }
}
