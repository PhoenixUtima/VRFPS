using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Chaleur du joueur (corps, mains) et du canon de l'arme en main, vue par la lunette thermique.</summary>
    public class PlayerHeatTests : NetcodeIntegrationTest
    {
        public PlayerHeatTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        GameObject _templates;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        WeaponRig Rig => PlayerObj.GetComponent<WeaponRig>();
        PlayerHeat Heat => PlayerObj.GetComponent<PlayerHeat>();

        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        static float HeatOf(Renderer r)
        {
            r.GetPropertyBlock(Block);
            return Block.GetFloat("_Heat");
        }

        IEnumerator HoldRifle()
        {
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            Assert.IsNotNull(Rig.Current);
            // Les armes de test n'ont pas de maillage : un bloc pour le canon.
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(barrel.GetComponent<Collider>());
            barrel.transform.SetParent(Rig.Current.transform, false);
            barrel.transform.localScale = Vector3.one * 0.02f;
            yield return null;
        }

        static Renderer AddBlock(WeaponView v)
        {
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(barrel.GetComponent<Collider>());
            barrel.transform.SetParent(v.transform, false);
            barrel.transform.localScale = Vector3.one * 0.02f;
            return barrel.GetComponent<Renderer>();
        }

        [UnityTest]
        public IEnumerator TwoWeapons_EachViewHeats()
        {
            var pistol = Loadout.Inventory.FindModel(WeaponId.Pistol).Value;
            var rifle = Loadout.Inventory.FindModel(WeaponId.Rifle).Value;
            Assert.IsTrue(Loadout.Equip(pistol, HandSide.Left));
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            yield return null; yield return null;
            var rp = AddBlock(Rig.ViewOf(pistol));
            var rr = AddBlock(Rig.ViewOf(rifle));
            yield return null;
            Heat.Shot(rifle);
            Heat.Shot(rifle);
            yield return null;
            Assert.AreEqual(2f * HeatModel.PerShot, HeatOf(rr), 0.01f, "le fusil chauffe");
            Assert.AreEqual(0f, HeatOf(rp), 1e-4f, "le pistolet reste froid");
            Heat.Shot(pistol);
            yield return null;
            Assert.Greater(HeatOf(rp), 0f, "le pistolet chauffe à son tour");
        }

        [UnityTest]
        public IEnumerator TwoCopiesSameModel_OnlyTheFiringCopyHeats()
        {
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            Assert.IsTrue(Loadout.TakeFromRack(WeaponId.Rifle, HandSide.Left), "second fusil au râtelier");
            yield return null; yield return null;
            var right = Loadout.Loadout.Value.InHand(HandSide.Right).Value;
            var left = Loadout.Loadout.Value.InHand(HandSide.Left).Value;
            var rr = AddBlock(Rig.ViewOf(right));
            var rl = AddBlock(Rig.ViewOf(left));
            yield return null;
            PlayerObj.GetComponent<WeaponFiring>().OwnerTick(h => h == HandSide.Right, Time.time);
            yield return null;
            Assert.AreEqual(HeatModel.PerShot, HeatOf(rr), 0.01f, "le fusil qui tire chauffe");
            Assert.AreEqual(0f, HeatOf(rl), 1e-4f, "l'autre fusil du même modèle reste froid");
        }

        [UnityTest]
        public IEnumerator Body_IsHot_WeaponStartsCold()
        {
            yield return HoldRifle();
            var body = PlayerObj.GetComponentsInChildren<Renderer>()
                .Where(r => !r.GetComponentInParent<WeaponView>() && !r.GetComponentInParent<OpticView>()).ToArray();
            Assert.IsNotEmpty(body);
            foreach (var r in body) Assert.AreEqual(PlayerHeat.Of(r), HeatOf(r), 1e-4f, r.name);
            Assert.Greater(body.Count(r => PlayerHeat.Of(r) == HeatModel.Player), 1);
            var weapon = Rig.Current.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(weapon);
            foreach (var r in weapon) Assert.AreEqual(0f, HeatOf(r), 1e-4f, r.name);
        }

        [UnityTest]
        public IEnumerator Shot_WarmsTheWeaponInHand_Only()
        {
            yield return HoldRifle();
            Heat.Shot(Loadout.Inventory.FindModel(WeaponId.Sniper).Value);
            yield return null;
            var r = Rig.Current.GetComponentInChildren<Renderer>();
            Assert.AreEqual(0f, HeatOf(r), 1e-4f, "une autre arme a tiré");
            Heat.Shot(Rig.Current.Item);
            Heat.Shot(Rig.Current.Item);
            yield return null;
            Assert.AreEqual(2f * HeatModel.PerShot, HeatOf(r), 0.01f);
            Assert.Greater(Heat.HeatOf(Rig.Current.Item), 0f);
        }
    }
}
