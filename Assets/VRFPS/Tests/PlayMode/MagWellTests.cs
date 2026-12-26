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
    /// E4 : la main libre sort le chargeur de l'arme tenue (SÉCU, ou chargeur vide), puis en approche un autre du puits :
    /// surbrillance à moins de 10 cm, emboîtement à moins de 5 cm et 35°. Vu chez tous, et à l'étui.
    /// </summary>
    public class MagWellTests : NetcodeIntegrationTest
    {
        public MagWellTests() : base(HostOrServer.Host) { }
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
        MagWellHands HostWells => HostObj.GetComponent<MagWellHands>();
        PlayerAvatar HostAvatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout HostLoadout => HostObj.GetComponent<PlayerLoadout>();
        WeaponRig HostRig => HostObj.GetComponent<WeaponRig>();
        HolsterRig HostHolsters => HostObj.GetComponent<HolsterRig>();
        VRFPS.Player.HandInteraction HostHands => HostObj.GetComponent<VRFPS.Player.HandInteraction>();
        WeaponRig ClientViewOfHostRig => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<WeaponRig>();
        ItemId HostRifle => HostLoadout.Inventory.FindModel(WeaponId.Rifle).Value;
        Transform Well => HostRig.Current.MagWell;
        Vector3 Pouch(AmmoType t) => HostChest.PouchView(t).position;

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

        IEnumerator SetMode(FireMode mode)
        {
            HostLoadout.Inventory.Get(HostRifle).Mode = mode;
            HostLoadout.Publish();
            yield return null; yield return null;
        }

        /// <summary>Fusil d'assaut en main, SÉCU, chargeur sorti par l'hôte puis rangé sur la plaque : puits vide.</summary>
        IEnumerator TakeRifleMagOut_AndStoreIt()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return SetMode(FireMode.Safe);
            Assert.IsTrue(HostMags.ServerTakeFromWeapon(HostRifle, HandSide.Left));
            Assert.IsTrue(HostMags.ServerStore(HandSide.Left));
            yield return null; yield return null;
        }

        /// <summary>Place la main pour que le chargeur qu'elle tient arrive à cette pose, puis une image.</summary>
        IEnumerator MoveHeldMagTo(HandSide hand, Vector3 pos, Quaternion rot)
        {
            var v = HostChest.HandMagView(hand);
            Assert.IsNotNull(v, "aucun chargeur en main");
            var root = v.transform;
            var gpPosL = v.GripPoint ? root.InverseTransformPoint(v.GripPoint.position) : Vector3.zero;
            var gpRotL = v.GripPoint ? Quaternion.Inverse(root.rotation) * v.GripPoint.rotation : Quaternion.identity;
            var gpRot = rot * gpRotL;
            var gpPos = pos + rot * gpPosL;
            var handT = HostAvatar.Hand(hand);
            var frame = HostAvatar.GripFrame(hand);
            var fRotL = Quaternion.Inverse(handT.rotation) * frame.rotation;
            var fPosL = handT.InverseTransformPoint(frame.position);
            var hRot = gpRot * Quaternion.Inverse(fRotL);
            handT.SetPositionAndRotation(gpPos - hRot * fPosL, hRot);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Safe_HandOnMag_TakesItOut_WeaponShowsNoMag()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return SetMode(FireMode.Safe);
            HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "affiché tout de suite");
            yield return null;
            Assert.IsFalse(HostRig.Current.Magazine.activeSelf, "le chargeur a quitté l'arme");
            yield return null;
            Assert.IsTrue(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
            Assert.AreEqual("29", HostChest.HeldLabel(HandSide.Left));
        }

        /// <summary>Casque, sans la sûreté : la main posée sur un chargeur garni ne le sort pas ; tirée d'un coup vers le bas, si.</summary>
        [UnityTest]
        public IEnumerator Unsafe_HandOnLoadedMag_NeedsATug()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return SetMode(FireMode.Semi);
            HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
            yield return null; yield return null;
            HostHands.GripPressed(HandSide.Left);
            for (int i = 0; i < 10; i++) { HostAvatar.LeftHand.position += Vector3.down * 0.002f; yield return null; }
            Assert.IsNull(HostChest.HandMagView(HandSide.Left), "appui seulement");
            for (int i = 0; i < 12 && !HostChest.HandMagView(HandSide.Left); i++) { HostAvatar.LeftHand.position += Vector3.down * Mathf.Min(0.03f, 1.5f * Time.deltaTime); yield return null; }
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "sorti d'un coup sec");
            yield return null; yield return null;
            Assert.IsTrue(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
        }

        /// <summary>Juste sorti, le chargeur est encore dans le puits : il ne s'y remet qu'après en être sorti.</summary>
        [UnityTest]
        public IEnumerator TakenOutMag_ReseatsOnlyAfterLeavingTheWell()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return SetMode(FireMode.Safe);
            HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null;
            yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.02f, Well.rotation);
            yield return null;
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "pas réemboîté sur place");
            Assert.IsTrue(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
            Assert.IsFalse(HostWells.IsWellLit);
            yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.15f, Well.rotation);
            yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.03f, Well.rotation);
            Assert.IsNull(HostChest.HandMagView(HandSide.Left), "ressorti puis rapproché : emboîté");
            yield return null; yield return null;
            Assert.IsFalse(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
        }

        [UnityTest]
        public IEnumerator NotSafe_HandOnMag_TakesNothing()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.IsNull(HostChest.HandMagView(HandSide.Left));
            Assert.IsTrue(HostRig.Current.Magazine.activeSelf);
            Assert.IsFalse(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
        }

        [UnityTest]
        public IEnumerator EmptyMag_TakesOut_WithoutSafe()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            HostMags.ServerForceState(HostRifle, 0, false);
            yield return null; yield return null;
            HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.IsNotNull(HostMags.Mirror.InHand(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator MagNearWell_Glows_ThenSeats()
        {
            yield return TakeRifleMagOut_AndStoreIt();
            Assert.IsFalse(HostRig.Current.Magazine.activeSelf, "puits vide");
            HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556);
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.08f, Well.rotation);
            Assert.IsTrue(HostWells.IsWellLit, "8 cm : le puits s'allume");
            Assert.IsTrue(HostRig.Current.MagWellGlow.activeSelf);
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "pas encore emboîté");
            yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.03f, Well.rotation);
            Assert.IsNull(HostChest.HandMagView(HandSide.Left), "main vidée");
            Assert.IsTrue(HostRig.Current.Magazine.activeSelf, "chargeur affiché dans l'arme tout de suite");
            yield return null; yield return null;
            Assert.IsFalse(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
            Assert.IsNull(HostMags.Mirror.InHand(HandSide.Left));
            Assert.IsFalse(HostWells.IsWellLit);
            Assert.IsFalse(HostRig.Current.MagWellGlow.activeSelf);
        }

        [UnityTest]
        public IEnumerator TiltedMag_DoesNotSeat()
        {
            yield return TakeRifleMagOut_AndStoreIt();
            HostAvatar.LeftHand.position = Pouch(AmmoType.Rifle556);
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            yield return MoveHeldMagTo(HandSide.Left, Well.position - Well.up * 0.02f, Well.rotation * Quaternion.Euler(50f, 0f, 0f));
            yield return null;
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left), "50° : refusé");
            Assert.IsTrue(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
        }

        [UnityTest]
        public IEnumerator WrongTypeMag_NearWell_NoGlowNoInsert()
        {
            yield return TakeRifleMagOut_AndStoreIt();
            Assert.IsTrue(HostMags.Server.TakeFromChest(AmmoType.Pistol9, HandSide.Left));
            HostMags.ServerPublish();
            yield return null; yield return null;
            yield return MoveHeldMagTo(HandSide.Left, Well.position, Well.rotation);
            yield return null;
            Assert.IsFalse(HostWells.IsWellLit);
            Assert.IsNotNull(HostChest.HandMagView(HandSide.Left));
            Assert.IsTrue(HostMags.Mirror.Chamber(HostRifle).Inserted.IsNone);
        }

        [UnityTest]
        public IEnumerator Client_SeesHostWeaponWithoutMag()
        {
            yield return Stand();
            yield return HostEquip(WeaponId.Rifle);
            yield return SetMode(FireMode.Safe);
            HostAvatar.LeftHand.position = HostRig.Current.MagZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientViewOfHostRig.Current && !ClientViewOfHostRig.Current.Magazine.activeSelf);
            AssertOnTimeout("le client voit encore le chargeur dans l'arme");
        }

        [UnityTest]
        public IEnumerator HolsteredWeapon_WithoutMag_ShowsNoMag()
        {
            yield return TakeRifleMagOut_AndStoreIt();
            HostLoadout.Stow();
            yield return null; yield return null;
            var holstered = HostHolsters.ViewFor(HostRifle);
            Assert.IsNotNull(holstered, "fusil d'assaut à l'étui");
            Assert.IsFalse(holstered.Magazine.activeSelf);
            var sniper = HostHolsters.ViewFor(HostLoadout.Inventory.FindModel(WeaponId.Sniper).Value);
            Assert.IsTrue(sniper.Magazine.activeSelf, "les autres gardent leur chargeur");
        }
    }
}
