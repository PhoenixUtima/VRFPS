using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>R4, sac créatif : pages, armes, rappel sans étui libre, passages de mode.</summary>
    public class BagCreativeTests : NetcodeIntegrationTest
    {
        public BagCreativeTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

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

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        PlayerBag Bag => PlayerObj.GetComponent<PlayerBag>();
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerMagazines Mags => PlayerObj.GetComponent<PlayerMagazines>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();
        ulong Me => m_ServerNetworkManager.LocalClientId;

        static readonly Vector3 Head = new Vector3(0f, 1.6f, 0f);
        static IEnumerator Frames(int n = 3) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Stand(GameMode mode = GameMode.Creative)
        {
            Avatar.Head.SetPositionAndRotation(Head, Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(Head + new Vector3(-0.2f, -0.4f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.RightHand.SetPositionAndRotation(Head + new Vector3(0.2f, -0.4f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return WaitForConditionOrTimeOut(() => Mags.Server != null);
            AssertOnTimeout("registre absent");
            if (mode != GameMode.Creative) Mags.ServerApplySettings(new AmmoSettings { Mode = mode });
            yield return WaitForConditionOrTimeOut(() => Bag.Contents.Mode == mode);
            AssertOnTimeout($"sac jamais passé en {mode}");
            Bag.Open();
            yield return Frames(2);
        }

        /// <summary>Main libre sur ce point du fond (repère : x à droite, y vers le bas), gâchette pressée puis relâchée.</summary>
        IEnumerator Press(HandSide hand, Vector3 world)
        {
            Avatar.Hand(hand).position = world + Bag.Grid.up * 0.02f;
            yield return null;
            Hands.GripPressed(hand);
            yield return null;
        }

        IEnumerator Unpress(HandSide hand)
        {
            Hands.GripReleased(hand);
            yield return Frames(2);
        }

        IEnumerator ReleaseHeldWeaponOverBag(HandSide hand)
        {
            Avatar.Hand(hand).position = Bag.Grid.TransformPoint(new Vector3(0.2f, 0.05f, -0.15f));
            yield return Frames(2);
            Hands.GripReleased(hand);
            yield return Frames(2);
        }

        ItemId EquipRifleWithHolo()
        {
            var rifle = WeaponInventory.StarterItem(Me, WeaponId.Rifle);
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            var s = Loadout.Inventory.Get(rifle);
            s.Optic = Optic.Holo;
            s.RailPos = 0.03f;
            Loadout.Publish();
            return rifle;
        }

        [UnityTest]
        public IEnumerator Bag_TakeWeapon_WithFreeHand_KeepsOther()
        {
            yield return Stand();
            var rifle = EquipRifleWithHolo();
            yield return Frames();
            yield return ReleaseHeldWeaponOverBag(HandSide.Right);
            var item = Bag.Contents.Items.Single(i => i.Kind == BagKind.Weapon);
            var pistol = WeaponInventory.StarterItem(Me, WeaponId.Pistol);
            Assert.IsTrue(Loadout.Equip(pistol, HandSide.Right));
            yield return Frames();
            yield return Press(HandSide.Left, Bag.SlotCenter(item.Serial).Value);
            var left = Loadout.Inventory.InHand(HandSide.Left);
            Assert.IsTrue(left.HasValue, "fusil sorti du sac en main gauche");
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.Get(left.Value).Model);
            Assert.AreEqual(pistol, Loadout.Inventory.InHand(HandSide.Right), "le pistolet reste en main droite");
            Assert.AreNotEqual(rifle, left.Value);
        }

        [UnityTest]
        public IEnumerator Creative_StoreWeapon_TakeBackWithOptic()
        {
            yield return Stand();
            var rifle = EquipRifleWithHolo();
            yield return Frames();
            yield return ReleaseHeldWeaponOverBag(HandSide.Right);

            Assert.IsFalse(Loadout.Inventory.Contains(rifle), "rangée");
            Assert.IsFalse(DroppedWeapon.On(m_ServerNetworkManager).Any(w => w.Item == rifle), "pas au sol");
            var item = Bag.Contents.Items.Single(i => i.Kind == BagKind.Weapon);
            Assert.AreEqual(WeaponId.Rifle, item.Model);
            Assert.AreEqual(Optic.Holo, item.Optic);
            Assert.AreEqual(0.03f, item.RailPos, 1e-4f);
            Assert.AreEqual(BagPage.Weapons, Bag.CurrentPage, "la page de l'objet rangé s'affiche");
            Assert.IsTrue(Bag.SlotView(item.Serial), "tuile affichée");

            yield return Press(HandSide.Left, Bag.SlotCenter(item.Serial).Value);
            var held = Loadout.Inventory.Sole;
            Assert.IsTrue(held.HasValue, "en main");
            Assert.AreNotEqual(rifle, held.Value, "exemplaire neuf");
            var s = Loadout.Inventory.Get(held.Value);
            Assert.AreEqual(WeaponId.Rifle, s.Model);
            Assert.AreEqual(Optic.Holo, s.Optic);
            Assert.AreEqual(0.03f, s.RailPos, 1e-4f);
            Assert.IsFalse(Bag.Contents.Items.Any(i => i.Kind == BagKind.Weapon), "sortie du sac");
        }

        [UnityTest]
        public IEnumerator Creative_TakeWeapon_AtLimit_Refused()
        {
            yield return Stand();
            var stored = BagItem.OfWeapon(WeaponId.Rifle, Optic.RedDot, 0.02f, ItemId.None);
            Assert.IsTrue(Bag.Contents.TryAdd(ref stored));
            for (int i = 0; i < 10 && Loadout.CanTakeFromRack(WeaponId.Rifle); i++)
            {
                Assert.IsTrue(Loadout.TakeFromRack(WeaponId.Rifle, HandSide.Right));
                Loadout.Stow();
            }
            Assert.IsFalse(Loadout.CanTakeFromRack(WeaponId.Rifle));
            int count = Loadout.Inventory.CountOf(WeaponId.Rifle);
            yield return Frames();

            yield return Press(HandSide.Left, Bag.SlotCenter(stored.Serial).Value);
            Assert.AreEqual(count, Loadout.Inventory.CountOf(WeaponId.Rifle), "limite d'exemplaires");
            Assert.IsTrue(Bag.Contents.Items.Any(i => i.Serial == stored.Serial), "reste dans le sac");
            Assert.IsFalse(Loadout.Hands.Value.Holds(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator Creative_PagesAndArrows()
        {
            yield return Stand();
            for (int i = 0; i < 13; i++)
            {
                var o = BagItem.OfOptic(Optic.RedDot);
                Assert.IsTrue(Bag.Contents.TryAdd(ref o));
            }
            yield return Press(HandSide.Right, Bag.TabCenter(BagPage.Optics));
            yield return Unpress(HandSide.Right);
            Assert.AreEqual(BagPage.Optics, Bag.CurrentPage);
            Assert.AreEqual(2, Bag.PageCount);
            Assert.AreEqual(0, Bag.PageIndex);
            Assert.AreEqual(12, Bag.ShownCount);

            yield return Press(HandSide.Right, Bag.ArrowCenter(next: true));
            yield return Unpress(HandSide.Right);
            Assert.AreEqual(1, Bag.PageIndex);
            Assert.AreEqual(1, Bag.ShownCount);
            yield return Press(HandSide.Right, Bag.ArrowCenter(next: true));
            yield return Unpress(HandSide.Right);
            Assert.AreEqual(1, Bag.PageIndex, "pas au-delà de la dernière page");

            yield return Press(HandSide.Right, Bag.ArrowCenter(next: false));
            yield return Unpress(HandSide.Right);
            Assert.AreEqual(0, Bag.PageIndex);

            yield return Press(HandSide.Right, Bag.TabCenter(BagPage.Magazines));
            yield return Unpress(HandSide.Right);
            Assert.AreEqual(BagPage.Magazines, Bag.CurrentPage);
            Assert.AreEqual(0, Bag.ShownCount);
        }

        [UnityTest]
        public IEnumerator RealMode_WeaponOverBag_Drops()
        {
            yield return Stand(GameMode.Real);
            var rifle = EquipRifleWithHolo();
            yield return Frames();
            yield return ReleaseHeldWeaponOverBag(HandSide.Right);
            Assert.IsFalse(Bag.Contents.Items.Any(i => i.Kind == BagKind.Weapon), "pas d'arme dans le sac réel");
            Assert.IsFalse(Loadout.Hands.Value.Holds(HandSide.Right), "jamais collée à la main");
            yield return WaitForConditionOrTimeOut(() => DroppedWeapon.On(m_ServerNetworkManager).Any(w => w.Item == rifle));
            AssertOnTimeout("pas tombée");
        }

        [UnityTest]
        public IEnumerator Recall_NoFreeHolster_GoesToBag()
        {
            yield return Stand();
            var rifle = WeaponInventory.StarterItem(Me, WeaponId.Rifle);
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            yield return Frames();
            Loadout.ReleaseHeld(null, new Pose(Head + new Vector3(12f, 0f, 0f), Quaternion.identity), Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => DroppedWeapon.On(m_ServerNetworkManager).Any(w => w.IsSpawned && w.Item == rifle));
            AssertOnTimeout("fusil pas au sol");
            var copy = DroppedWeapon.On(m_ServerNetworkManager).First(w => w.Item == rifle);
            copy.GetComponent<Rigidbody>().isKinematic = true;
            for (int i = 0; i < 10 && Loadout.Inventory.HasFreeHolster(WeaponId.Rifle); i++) // étuis du dos occupés
            {
                Assert.IsTrue(Loadout.TakeFromRack(WeaponId.Rifle, HandSide.Right));
                Loadout.Stow();
            }
            Assert.IsFalse(Loadout.Inventory.HasFreeHolster(WeaponId.Rifle), "aucun étui libre");
            yield return Frames();

            Assert.IsTrue(Loadout.Recall(copy));
            yield return WaitForConditionOrTimeOut(() => !DroppedWeapon.On(m_ServerNetworkManager).Any(w => w.IsSpawned && w.Item == rifle));
            AssertOnTimeout("le fusil est resté au sol");
            Assert.IsFalse(Loadout.Inventory.Contains(rifle));
            var item = Bag.Contents.Items.Single(i => i.Kind == BagKind.Weapon);
            Assert.AreEqual(rifle, item.Source);
            Assert.AreEqual(WeaponId.Rifle, item.Model);
        }

        [UnityTest]
        public IEnumerator CreativeToReal_TrimsAndRelaysOut()
        {
            yield return Stand();
            for (int i = 0; i < 9; i++)
            {
                Assert.IsTrue(Mags.ServerTake(AmmoType.Rifle556, HandSide.Right), $"prise {i}");
                Assert.IsTrue(Mags.ServerStoreInBag(HandSide.Right), $"rangement {i}");
            }
            yield return WaitForConditionOrTimeOut(() => Bag.Contents.Items.Count(i => i.Kind == BagKind.Magazine) == 9);
            AssertOnTimeout("chargeurs jamais vus dans le sac");
            var w = BagItem.OfWeapon(WeaponId.Pistol, Optic.None, 0f, ItemId.None);
            Assert.IsTrue(Bag.Contents.TryAdd(ref w));

            Mags.ServerApplySettings(new AmmoSettings { Mode = GameMode.Real });
            yield return WaitForConditionOrTimeOut(() => Bag.Contents.Mode == GameMode.Real);
            AssertOnTimeout("jamais passé en réel");
            Assert.AreEqual(8, Bag.Contents.Items.Count(i => i.Kind == BagKind.Magazine), "8 chargeurs de 2 × 3 remplissent le sac");
            Assert.IsFalse(Bag.Contents.Items.Any(i => i.Kind == BagKind.Weapon), "les armes sortent");
            var cells = Bag.Contents.Items.Select(i => Bag.Contents.CellOf(i.Serial).Value).ToList();
            for (int a = 0; a < cells.Count; a++)
                for (int b = 0; b < a; b++) Assert.IsFalse(cells[a].Overlaps(cells[b]), "rien ne se chevauche");
            Assert.IsTrue(Bag.Contents.Items.All(i => Bag.SlotView(i.Serial)), "le quadrillage se recompose aussitôt");
            yield return WaitForConditionOrTimeOut(() => Mags.Server.BagMags().Count == 8);
            AssertOnTimeout("l'hôte garde le chargeur en trop");
            yield return Frames(5);
            Assert.AreEqual(8, Bag.Contents.Items.Count(i => i.Kind == BagKind.Magazine), "le réalignement ne le remet pas");
        }

        [UnityTest]
        public IEnumerator RealToCreative_KeepsContents()
        {
            yield return Stand(GameMode.Real);
            Assert.IsTrue(Mags.ServerTake(AmmoType.Pistol9, HandSide.Right));
            Assert.IsTrue(Mags.ServerStoreInBag(HandSide.Right));
            var o = BagItem.OfOptic(Optic.Scope4x);
            Assert.IsTrue(Bag.Contents.TryAdd(ref o));
            yield return WaitForConditionOrTimeOut(() => Bag.Contents.Items.Any(i => i.Kind == BagKind.Magazine));
            AssertOnTimeout("chargeur jamais vu dans le sac");

            Mags.ServerApplySettings(new AmmoSettings { Mode = GameMode.Creative });
            yield return WaitForConditionOrTimeOut(() => Bag.Contents.Mode == GameMode.Creative);
            AssertOnTimeout("jamais passé en créatif");
            yield return Frames(5);
            Assert.AreEqual(2, Bag.Contents.Items.Count);
            Assert.AreEqual(1, Mags.Server.BagMags().Count);
        }
    }
}
