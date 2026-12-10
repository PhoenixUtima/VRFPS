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
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>R2 : en créatif, une arme à soi à plus de 10 m se rappelle depuis la page « Armes » de la tablette.</summary>
    public class RecallTests : NetcodeIntegrationTest
    {
        public RecallTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;
        AmmoSettings _previous;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedWeapon");
            m_PlayerPrefab.GetComponent<PlayerLoadout>().DroppedPrefab = DroppedWeapon.Configure(dropped);
            TestNetwork.UseFreePort(m_NetworkManagers);
            _previous = PlayerMagazines.DefaultSettings;
            PlayerMagazines.DefaultSettings = new AmmoSettings { Mode = GameMode.Creative };
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            PlayerMagazines.DefaultSettings = _previous;
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        PlayerLoadout HostLoadout => HostObj.GetComponent<PlayerLoadout>();
        PlayerLoadout ClientLoadout => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerLoadout>();

        static IEnumerator Frames(int n = 3) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>L'hôte lâche son fusil d'assaut à <paramref name="x"/> mètres de sa tête ; immobile au sol.</summary>
        IEnumerator HostDropsRifleAt(float x)
        {
            yield return Frames();
            var rifle = WeaponInventory.StarterItem(HostId, WeaponId.Rifle);
            HostLoadout.Equip(rifle, HandSide.Right);
            yield return Frames();
            var head = HostObj.GetComponent<PlayerAvatar>().Head.position;
            HostLoadout.ReleaseHeld(null, new Pose(head + new Vector3(x, 0f, 0f), Quaternion.identity), Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => HostCopy(rifle));
            AssertOnTimeout("fusil pas au sol");
            HostCopy(rifle).GetComponent<Rigidbody>().isKinematic = true;
            yield return WaitForConditionOrTimeOut(() => ClientCopy(rifle));
            AssertOnTimeout("le client ne voit pas le fusil au sol");
        }

        DroppedWeapon HostCopy(ItemId item) =>
            DroppedWeapon.On(m_ServerNetworkManager).FirstOrDefault(w => w.IsSpawned && w.Item == item);

        DroppedWeapon ClientCopy(ItemId item) =>
            DroppedWeapon.On(m_ClientNetworkManagers[0]).FirstOrDefault(w => w.IsSpawned && w.Item == item);

        MenuTablet OpenArmesPage()
        {
            var hands = HostObj.GetComponent<MenuHands>();
            hands.Open();
            var t = hands.Tablet;
            Assert.IsTrue(t.TryPressAt(t.ButtonCenter(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Armes))));
            Assert.AreEqual(MenuPage.Armes, t.Model.Page, "page Armes ouverte (créatif)");
            return t;
        }

        [UnityTest]
        public IEnumerator DroppedAt12m_Recall_BackInHolster()
        {
            yield return HostDropsRifleAt(12f);
            var rifle = WeaponInventory.StarterItem(HostId, WeaponId.Rifle);
            var t = OpenArmesPage();
            var rows = t.Model.Rows(t.Values());
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual("12 m", rows[0].Value);
            Assert.IsTrue(t.TryPressAt(t.ButtonCenter(new TabletButton(TabletButtonKind.Recall, 0))));
            yield return WaitForConditionOrTimeOut(() => !HostCopy(rifle));
            AssertOnTimeout("le fusil est resté au sol");
            Assert.IsTrue(HostLoadout.Inventory.Contains(rifle));
            var at = HostLoadout.Loadout.Value.Location(rifle);
            Assert.IsTrue(at == WeaponLocation.BackLeft || at == WeaponLocation.BackRight, $"dans un étui du dos, pas {at}");
            Assert.IsNotNull(HostObj.GetComponent<PlayerMagazines>().Server.Chamber(rifle), "balles gardées");
        }

        [UnityTest]
        public IEnumerator DroppedAt8m_RowGreyed()
        {
            yield return HostDropsRifleAt(8f);
            var rifle = WeaponInventory.StarterItem(HostId, WeaponId.Rifle);
            var t = OpenArmesPage();
            var rows = t.Model.Rows(t.Values());
            Assert.AreEqual(1, rows.Count);
            Assert.IsFalse(rows[0].Editable);
            Assert.AreEqual("trop près", rows[0].Hint);
            t.TryPressAt(t.ButtonCenter(new TabletButton(TabletButtonKind.Recall, 0)));
            yield return Frames(5);
            Assert.IsTrue(HostCopy(rifle), "toujours au sol");
            Assert.IsFalse(HostLoadout.Inventory.Contains(rifle));
        }

        [UnityTest]
        public IEnumerator ForgedRecall_OtherPlayersWeapon_Refused()
        {
            yield return HostDropsRifleAt(12f);
            var rifle = WeaponInventory.StarterItem(HostId, WeaponId.Rifle);
            var copy = ClientCopy(rifle);
            Assert.IsFalse(ClientLoadout.Recall(copy), "pas la sienne : refus local");
            // Client trafiqué : demande de rappel envoyée quand même.
            typeof(PlayerLoadout).GetMethod("ClaimDroppedRpc", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ClientLoadout, new object[] { copy.NetworkObjectId, rifle.Value, true, (byte)0, default(RpcParams) });
            yield return Frames(10);
            Assert.IsTrue(HostCopy(rifle), "l'hôte a refusé : l'arme reste au sol");
            Assert.AreEqual(HostId, HostCopy(rifle).Carrier);
        }
    }
}
