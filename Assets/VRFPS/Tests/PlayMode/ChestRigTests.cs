using System.Collections;
using System.Linq;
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
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        PlayerMagazines HostMags => HostObj.GetComponent<PlayerMagazines>();
        ChestRig HostChest => HostObj.GetComponent<ChestRig>();
        PlayerAvatar HostAvatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout HostLoadout => HostObj.GetComponent<PlayerLoadout>();
        VRFPS.Player.HandInteraction HostHands => HostObj.GetComponent<VRFPS.Player.HandInteraction>();
        HolsterRig HostHolsters => HostObj.GetComponent<HolsterRig>();
        Vector3 Pouch(AmmoType t) => HostChest.PouchView(t).position;

        /// <summary>Prise sur la poche 5,56, main emmenée loin de la plaque, lâcher.</summary>
        IEnumerator DropRifleMagAway()
        {
            HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556);
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            HostAvatar.LeftHand.position = new Vector3(-0.5f, 1f, 0.6f);
            for (int i = 0; i < 15; i++) yield return null; // main immobile : le chargeur tombe sans être lancé
            HostHands.GripReleased(HandSide.Left);
            yield return null; yield return null;
        }
        ChestRig ClientViewOfHostChest => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<ChestRig>();

        /// <summary>Joueur debout à l'origine, tête à 1,6 m regardant vers +Z, mains devant lui.</summary>
        IEnumerator Stand()
        {
            HostAvatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            HostAvatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            HostAvatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator Reload_TwoWeapons_NoFreeHand()
        {
            yield return Stand();
            Assert.IsTrue(HostLoadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(HostLoadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            var belt = HostObj.GetComponent<ShellBandolier>();
            foreach (var hand in new[] { HandSide.Left, HandSide.Right })
            {
                Assert.IsFalse(HostChest.TryTake(hand, Pouch(AmmoType.Rifle556)), $"plastron : main {hand} prise");
                if (belt && belt.BeltView) Assert.IsFalse(belt.TryTake(hand, belt.BeltView.position), $"cartouchière : main {hand} prise");
            }
            Assert.IsFalse(HostChest.Carries(HandSide.Left) || HostChest.Carries(HandSide.Right));
        }

        IEnumerator HostEquip(WeaponId model)
        {
            Assert.IsTrue(HostLoadout.EquipInstead(model, HandSide.Right));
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
        public IEnumerator WeaponHolstered_MagsStayVisible()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return HostEquip(WeaponId.Shotgun); // le fusil d'assaut retourne dans le dos
            Assert.AreEqual(3, HostChest.PouchViewCount, "ses chargeurs restent visibles");
            Assert.IsNotNull(HostChest.PouchMagView(AmmoType.Rifle556));
        }

        [UnityTest]
        public IEnumerator EmptyPouch_OfWeaponNotCarried_Disappears()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Pistol);
            HostLoadout.Inventory.Remove(HostLoadout.Inventory.Sole.Value); // pistolet au sol : plus porté (l'étui de cuisse le reprendrait sinon)
            HostLoadout.Held.Clear();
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
    
        // ---------- Tâche 5 : gestes à la main et surbrillance ----------

        [UnityTest]
        public IEnumerator HandNearPouch_LightsIt_Others_StayDark()
        {
            yield return Stand();
            HostAvatar.LeftHand.position = Pouch(AmmoType.Sniper308) + new Vector3(0f, 0.02f, 0.02f);
            yield return null;
            Assert.IsTrue(HostChest.IsLit(AmmoType.Sniper308));
            Assert.IsTrue(HostChest.PouchView(AmmoType.Sniper308).Find("Glow").gameObject.activeSelf);
            Assert.IsFalse(HostChest.IsLit(AmmoType.Rifle556));
            Assert.IsFalse(HostChest.PouchView(AmmoType.Rifle556).Find("Glow").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator WithRifleInHand_LightsOnlyThePouchUnderTheHand()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle); // main droite
            HostAvatar.LeftHand.position = Pouch(AmmoType.Pistol9);
            yield return null;
            Assert.IsTrue(HostChest.IsLit(AmmoType.Pistol9), "retour casque : la poche où est la main");
            Assert.IsFalse(HostChest.IsLit(AmmoType.Rifle556));
            HostAvatar.LeftHand.position = Vector3.Lerp(Pouch(AmmoType.Pistol9), Pouch(AmmoType.Rifle556), 0.45f);
            yield return null;
            Assert.IsTrue(HostChest.IsLit(AmmoType.Rifle556), "entre deux poches : celle de l'arme tenue (P6)");
        }

        [UnityTest]
        public IEnumerator GripOnPouch_TakesMag_ShownAtOnce()
        {
            yield return Stand();
            HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556);
            HostHands.GripPressed(HandSide.Left);
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "affiché sans attendre l'hôte");
            yield return null; yield return null;
            Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Left));
            Assert.AreEqual("30", HostChest.HeldLabel(HandSide.Left));
            Assert.AreEqual("×2", HostChest.PouchLabel(AmmoType.Rifle556));
        }

        [UnityTest]
        public IEnumerator ReleaseOnPlate_StoresWithItsRounds()
        {
            yield return Stand();
            HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556);
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            HostMags.ServerForceMagRounds(HandSide.Left, 12);
            yield return null;
            HostAvatar.LeftHand.position = Pouch(AmmoType.Pistol9); // n'importe où sur la plaque
            HostHands.GripReleased(HandSide.Left);
            yield return null; yield return null;
            CollectionAssert.Contains(HostMags.Mirror.PouchMags(AmmoType.Rifle556).Select(m => m.Rounds).ToList(), 12);
            Assert.IsNull(HostChest.HandMagView(HandSide.Left));
            Assert.AreEqual(0, DroppedMagazine.All.Count);
        }

        [UnityTest]
        public IEnumerator ReleaseAwayFromChest_Falls()
        {
            yield return Stand();
            yield return DropRifleMagAway();
            yield return WaitForConditionOrTimeOut(() => DroppedMagazine.All.Count == 2); // copie de l'hôte + du client
            AssertOnTimeout("chargeur au sol absent");
            Assert.AreEqual(2, HostMags.Mirror.PouchMags(AmmoType.Rifle556).Count);
            Assert.IsNull(HostChest.HandMagView(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator GripOnDroppedMag_PicksItUp()
        {
            yield return Stand();
            yield return DropRifleMagAway();
            yield return new WaitForSeconds(1f); // il est tombé sur le sol de test
            var onHost = DroppedMagazine.On(m_ServerNetworkManager).Single();
            HostAvatar.RightHand.position = onHost.Body.bounds.center;
            HostHands.GripPressed(HandSide.Right);
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Right), "affiché sans attendre l'hôte");
            yield return null; yield return null;
            Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Right));
            yield return WaitForConditionOrTimeOut(() => DroppedMagazine.All.Count == 0);
            AssertOnTimeout("le chargeur au sol aurait dû disparaître partout");
        }

        [UnityTest]
        public IEnumerator PickedUpMag_OfWeaponNotCarried_CanBeStored()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Sniper);
            HostLoadout.Inventory.Remove(HostLoadout.Inventory.Sole.Value); // fusil de précision au sol : plus porté
            HostLoadout.Held.Clear();
            HostLoadout.Publish();
            for (int i = 0; i < 3; i++) // poche 7,62 vidée au sol
            {
                HostMags.Server.TakeFromChest(AmmoType.Sniper308, HandSide.Left);
                HostMags.ServerRelease(HandSide.Left, false, new Pose(new Vector3(0.3f * i, 0.2f, 1f), Quaternion.identity),
                    Vector3.zero, Vector3.zero);
            }
            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(HostChest.PouchView(AmmoType.Sniper308));
            HostAvatar.RightHand.position = DroppedMagazine.On(m_ServerNetworkManager).First().Body.bounds.center;
            HostHands.GripPressed(HandSide.Right);
            yield return null; yield return null;
            Assert.IsNotNull(HostChest.PouchView(AmmoType.Sniper308), "sa poche apparaît tant qu'on le tient");
            HostAvatar.RightHand.position = Pouch(AmmoType.Sniper308);
            HostHands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(1, HostMags.Mirror.PouchMags(AmmoType.Sniper308).Count);
        }

        [UnityTest]
        public IEnumerator HandHoldingWeapon_DoesNotTakeMag_NoGlow()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Pistol); // main droite sur la poignée
            HostAvatar.RightHand.position = Pouch(AmmoType.Pistol9);
            Assert.IsFalse(HostChest.TryTake(HandSide.Right, HostAvatar.RightHand.position));
            yield return null;
            Assert.IsFalse(HostChest.IsLit(AmmoType.Pistol9));
        }

        [UnityTest]
        public IEnumerator HolsterReach_StillDraws_ChestDoesNotSteal()
        {
            yield return Stand();
            HostAvatar.RightHand.position = HostHolsters.GrabPoint(WeaponLocation.BackRight);
            HostHands.GripPressed(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, HostLoadout.Inventory.SoleModel);
            Assert.IsNull(HostChest.HandMagView(HandSide.Right));
        }
    }
}
