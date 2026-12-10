using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Levier d'armement du fusil d'assaut (E10) : la main libre tire le T vers soi (éjection à 4 cm sur 7), lâché il
    /// revient seul et chambre. Au tir et culasse bloquée, seule la culasse (fenêtre) recule. B bloque ou libère.
    /// </summary>
    public class RifleHandleTests : NetcodeIntegrationTest
    {
        public RifleHandleTests() : base(HostOrServer.Host) { }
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
            FxManager.Ensure();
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
        ActionGrip HostAction => HostObj.GetComponent<ActionGrip>();
        PlayerAvatar HostAvatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout HostLoadout => HostObj.GetComponent<PlayerLoadout>();
        WeaponRig HostRig => HostObj.GetComponent<WeaponRig>();
        WeaponFiring HostFiring => HostObj.GetComponent<WeaponFiring>();
        VRFPS.Player.HandInteraction HostHands => HostObj.GetComponent<VRFPS.Player.HandInteraction>();
        WeaponRig ClientViewOfHostRig => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<WeaponRig>();
        ItemId Rifle => HostLoadout.Inventory.FindModel(WeaponId.Rifle).Value;
        ChamberState Chamber => HostMags.Mirror.Chamber(Rifle);
        static float Handle(WeaponView v) => -v.ActionMoving.localPosition.z;
        /// <summary>Part de la fenêtre couverte par la culasse, qui recule par translation (EjectionBoltBody).</summary>
        static float Cover(WeaponView v) => EjectionPort.BoltCover(-v.EjectionBoltBody.localPosition.z, v.EjectionPortLength);

        IEnumerator Hold()
        {
            HostAvatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            HostAvatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            HostAvatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
            Assert.IsTrue(HostLoadout.Equip(Rifle, HandSide.Right));
            yield return null; yield return null;
        }

        IEnumerator Grab()
        {
            HostAvatar.LeftHand.position = HostRig.Current.ActionZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.IsTrue(HostAction.Holds(HandSide.Left), "levier attrapé");
        }

        IEnumerator Pull(float d)
        {
            var start = HostAvatar.LeftHand.position;
            var back = -HostRig.Current.transform.forward;
            for (int i = 1; i <= 5; i++)
            {
                HostAvatar.LeftHand.position = start + back * (d * i / 5f);
                yield return null;
            }
            yield return null;
        }

        IEnumerator Release()
        {
            HostHands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator EmptyAndLocked()
        {
            HostMags.ServerForceState(Rifle, 0, true);
            Assert.IsTrue(HostMags.ServerConsumeShot(Rifle));
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(Chamber.BoltLocked, "dernière balle : culasse bloquée");
        }

        [UnityTest]
        public IEnumerator Pull_EjectsChambered_ReleaseRacks()
        {
            yield return Hold();
            int loaded = HostMags.Mirror.LoadedRounds(Rifle);
            var loose = HostObj.GetComponent<LooseRounds>();
            yield return Grab();
            yield return Pull(0.06f);
            Assert.AreEqual(0.06f, Handle(HostRig.Current), 0.005f, "le levier suit la main");
            Assert.Less(Cover(HostRig.Current), 0.1f, "la culasse recule avec lui");
            Assert.AreEqual(1, loose.GroundCount, "balle éjectée au seuil : cartouche à l'unité (E11)");
            Assert.IsTrue(HostAction.IsOpen(Rifle), "gâchette bloquée");
            yield return Release();
            Assert.AreEqual(0f, Handle(HostRig.Current), 0.001f, "revenu seul");
            Assert.AreEqual(1f, Cover(HostRig.Current), 0.001f);
            Assert.IsTrue(Chamber.Chambered);
            Assert.AreEqual(loaded - 1, HostMags.Mirror.LoadedRounds(Rifle));
        }

        [UnityTest]
        public IEnumerator ShortPull_ShowsRound_NoRack()
        {
            yield return Hold();
            int loaded = HostMags.Mirror.LoadedRounds(Rifle);
            yield return Grab();
            yield return Pull(0.025f);
            Assert.IsTrue(HostRig.Current.ChamberRound.activeSelf, "contrôle de chambre");
            yield return Release();
            Assert.IsFalse(HostRig.Current.ChamberRound.activeSelf);
            Assert.AreEqual(loaded, HostMags.Mirror.LoadedRounds(Rifle));
            Assert.IsTrue(Chamber.Chambered);
        }

        [UnityTest]
        public IEnumerator Shot_HandleStaysForward_BoltKicks()
        {
            yield return Hold();
            var v = HostRig.Current;
            HostFiring.RequestFire(Rifle, v.Muzzle.position, v.Muzzle.forward);
            bool kicked = false;
            for (int i = 0; i < 6; i++)
            {
                yield return null;
                Assert.AreEqual(0f, Handle(v), 1e-4f, "le levier ne bouge pas au tir");
                if (Cover(v) < 0.5f) kicked = true;
            }
            Assert.IsTrue(kicked, "la culasse recule dans la fenêtre");
        }

        [UnityTest]
        public IEnumerator LastRound_LocksOpen_HandleForward_InsertDoesNotChamber_HandleRacks()
        {
            yield return Hold();
            yield return EmptyAndLocked();
            Assert.AreEqual(0f, Handle(HostRig.Current), 1e-4f, "levier en avant");
            Assert.AreEqual(0f, Cover(HostRig.Current), 1e-4f, "culasse en arrière, fenêtre ouverte");
            Assert.IsTrue(HostMags.ServerTakeFromWeapon(Rifle, HandSide.Left));
            Assert.IsTrue(HostMags.ServerStore(HandSide.Left));
            Assert.IsTrue(HostMags.ServerTake(AmmoType.Rifle556, HandSide.Left));
            Assert.IsTrue(HostMags.ServerInsert(Rifle, HandSide.Left));
            yield return null; yield return null;
            Assert.IsFalse(Chamber.Chambered, "insérer ne chambre pas");
            Assert.IsTrue(Chamber.BoltLocked);
            yield return Grab();
            Assert.AreEqual(0f, Handle(HostRig.Current), 0.002f, "pris en avant");
            Assert.AreEqual(0f, Cover(HostRig.Current), 1e-4f, "culasse toujours en arrière");
            yield return Pull(0.06f);
            yield return Release();
            Assert.IsTrue(Chamber.Chambered, "armé : chambrée");
            Assert.IsFalse(Chamber.BoltLocked);
            Assert.AreEqual(1f, Cover(HostRig.Current), 0.001f);
        }

        [UnityTest]
        public IEnumerator B_LocksWhilePulled_HandleReturns_ThenB_Releases()
        {
            yield return Hold();
            yield return Grab();
            yield return Pull(0.06f);
            Assert.IsTrue(HostAction.BoltCatch());
            yield return null; yield return null; yield return null;
            yield return Release();
            Assert.IsTrue(Chamber.BoltLocked, "bloquée");
            Assert.IsFalse(Chamber.Chambered);
            Assert.AreEqual(0f, Handle(HostRig.Current), 0.001f, "le levier revient, la culasse reste");
            Assert.AreEqual(0f, Cover(HostRig.Current), 1e-4f);
            Assert.IsTrue(HostAction.BoltCatch());
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(Chamber.BoltLocked);
            Assert.IsTrue(Chamber.Chambered, "libérée : chambrée");
            Assert.AreEqual(1f, Cover(HostRig.Current), 0.001f);
        }

        [UnityTest]
        public IEnumerator B_DoesNothing_OnPumpAndBolt()
        {
            yield return Hold();
            Assert.IsFalse(HostAction.BoltCatch(), "fusil d'assaut fermé : rien");
            Assert.IsTrue(HostLoadout.EquipInstead(WeaponId.Sniper, HandSide.Right));
            yield return null; yield return null;
            Assert.IsFalse(HostAction.BoltCatch(), "verrou : pas d'arrêtoir");
        }

        [UnityTest]
        public IEnumerator SeenByClient_HandleAndBolt()
        {
            yield return Hold();
            yield return Grab();
            yield return Pull(0.05f);
            float h = Handle(HostRig.Current);
            for (float t = 0f; t < 1f && (!ClientViewOfHostRig.Current || Mathf.Abs(Handle(ClientViewOfHostRig.Current) - h) > 0.005f); t += Time.deltaTime) yield return null;
            Assert.AreEqual(h, Handle(ClientViewOfHostRig.Current), 0.005f);
            Assert.Less(Cover(ClientViewOfHostRig.Current), 0.5f);
        }

        [UnityTest]
        public IEnumerator Handle_NeverSupportGrip()
        {
            yield return Hold();
            HostAvatar.LeftHand.position = HostRig.Current.ActionZone.bounds.center;
            yield return null;
            Assert.IsFalse(HostRig.TryGrabWeapon(HandSide.Left), "main sur le levier : pas de soutien");
        }
    }
}
