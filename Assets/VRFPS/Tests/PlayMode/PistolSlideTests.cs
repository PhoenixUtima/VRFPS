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
    /// Culasse du pistolet : la main libre attrape la glissière, la tire, la relâche. Au-delà de 4 cm, la balle chambrée
    /// est éjectée (perdue) et une balle du chargeur est chambrée. Recul au tir, ouverte à vide, vue par tous.
    /// </summary>
    public class PistolSlideTests : NetcodeIntegrationTest
    {
        public PistolSlideTests() : base(HostOrServer.Host) { }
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
        ActionGrip HostSlide => HostObj.GetComponent<ActionGrip>();
        PlayerAvatar HostAvatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout HostLoadout => HostObj.GetComponent<PlayerLoadout>();
        WeaponRig HostRig => HostObj.GetComponent<WeaponRig>();
        WeaponFiring HostFiring => HostObj.GetComponent<WeaponFiring>();
        VRFPS.Player.HandInteraction HostHands => HostObj.GetComponent<VRFPS.Player.HandInteraction>();
        WeaponRig ClientViewOfHostRig => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<WeaponRig>();
        ItemId HostPistol => HostLoadout.Inventory.FindModel(WeaponId.Pistol).Value;
        static float Travel(WeaponView v) => -v.ActionMoving.localPosition.z;

        IEnumerator Stand()
        {
            HostAvatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            HostAvatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            HostAvatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        IEnumerator HoldPistol()
        {
            yield return Stand();
            Assert.IsTrue(HostLoadout.Equip(HostPistol, HandSide.Right));
            yield return null; yield return null;
        }

        /// <summary>Main gauche sur l'arrière de la glissière, gâchette latérale.</summary>
        IEnumerator GrabSlide()
        {
            HostAvatar.LeftHand.position = HostRig.Current.ActionZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null;
            Assert.IsTrue(HostSlide.Holds(HandSide.Left), "glissière attrapée");
        }

        void MountRedDot(float railPos)
        {
            var st = HostLoadout.Inventory.Get(HostPistol);
            st.Optic = Optic.RedDot;
            st.RailPos = railPos;
            HostLoadout.Publish();
        }

        /// <summary>Bug mineur (2026-12-08) : la zone de la glissière recouvre le viseur monté ; la pièce la plus proche gagne.</summary>
        [UnityTest]
        public IEnumerator MountedOptic_CloserThanSlide_GrabsTheOptic()
        {
            yield return HoldPistol();
            MountRedDot(WeaponCatalog.Get(WeaponId.Pistol).RailMin);
            yield return null; yield return null;
            var optic = HostObj.GetComponent<VRFPS.Sights.OpticMount>().Current;
            Assert.IsNotNull(optic, "point rouge monté");
            HostAvatar.LeftHand.position = optic.LensCenter.position;
            Physics.SyncTransforms();
            Assert.LessOrEqual(HostRig.Current.ActionDistance(HostAvatar.LeftHand.position), GripModel.ContactTolerance, "à portée de la glissière aussi");
            HostHands.GripPressed(HandSide.Left);
            yield return null;
            Assert.IsFalse(HostSlide.Holds(HandSide.Left), "pas la glissière");
            Assert.IsTrue(HostObj.GetComponent<VRFPS.Sights.RailMount>().Busy(HandSide.Left), "le viseur");
        }

        [UnityTest]
        public IEnumerator MountedOptic_HandOnSlide_StillGrabsTheSlide()
        {
            yield return HoldPistol();
            MountRedDot(WeaponCatalog.Get(WeaponId.Pistol).RailMax);
            yield return null; yield return null;
            yield return GrabSlide();
        }

        /// <summary>La main gauche recule de <paramref name="d"/> le long de l'axe de la glissière, en 5 images (+1).</summary>
        IEnumerator Pull(float d)
        {
            var v = HostRig.Current;
            var start = HostAvatar.LeftHand.position;
            var axis = v.transform.TransformDirection(v.ActionAxis);
            for (int i = 1; i <= 5; i++)
            {
                HostAvatar.LeftHand.position = start + axis * (d * i / 5f);
                yield return null;
            }
            yield return null; // la glissière est posée en LateUpdate, après la reprise du test
        }

        IEnumerator Release()
        {
            HostHands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.2f);
        }

        [UnityTest]
        public IEnumerator SlideFollowsHand_ThenSpringsBack()
        {
            yield return HoldPistol();
            yield return GrabSlide();
            yield return Pull(0.02f);
            Assert.AreEqual(0.02f, Travel(HostRig.Current), 0.002f);
            Assert.IsTrue(HostSlide.IsOpen(HostPistol));
            yield return Release();
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "ressort");
            Assert.IsFalse(HostSlide.IsOpen(HostPistol));
        }

        [UnityTest]
        public IEnumerator ShortPull_RoundCountUnchanged()
        {
            yield return HoldPistol();
            var before = HostMags.View(HostPistol);
            yield return GrabSlide();
            yield return Pull(0.03f);
            yield return Release();
            Assert.AreEqual(before, HostMags.View(HostPistol));
        }

        [UnityTest]
        public IEnumerator Rack_WithChamberedRound_LosesOne()
        {
            yield return HoldPistol();
            Assert.AreEqual(new AmmoState(14, true, 30), HostMags.View(HostPistol));
            yield return GrabSlide();
            yield return Pull(0.045f);
            Assert.AreEqual(0.045f, Travel(HostRig.Current), 0.002f, "butée");
            yield return Release();
            Assert.AreEqual(new AmmoState(13, true, 30), HostMags.View(HostPistol), "balle éjectée perdue, suivante chambrée");
        }

        [UnityTest]
        public IEnumerator EmptyMag_LockedOpen_InsertThenRack_Chambers()
        {
            yield return HoldPistol();
            HostMags.ServerForceState(HostPistol, 0, true);
            Assert.IsTrue(HostMags.ServerConsumeShot(HostPistol));
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0.045f, Travel(HostRig.Current), 0.002f, "ouverte à vide chez l'hôte");
            Assert.AreEqual(0.045f, Travel(ClientViewOfHostRig.Current), 0.002f, "ouverte à vide chez le client");

            Assert.IsTrue(HostMags.ServerTakeFromWeapon(HostPistol, HandSide.Left));
            Assert.IsTrue(HostMags.ServerStore(HandSide.Left));
            Assert.IsTrue(HostMags.ServerTake(AmmoType.Pistol9, HandSide.Left));
            Assert.IsTrue(HostMags.ServerInsert(HostPistol, HandSide.Left));
            yield return null; yield return null;
            Assert.AreEqual(new AmmoState(15, false, 15), HostMags.View(HostPistol));
            Assert.AreEqual(0.045f, Travel(HostRig.Current), 0.002f, "toujours ouverte");

            yield return GrabSlide();
            yield return Pull(0.005f);
            yield return Release();
            Assert.AreEqual(new AmmoState(14, true, 15), HostMags.View(HostPistol));
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f);
        }

        [UnityTest]
        public IEnumerator Client_SeesSlidePulled()
        {
            yield return HoldPistol();
            yield return GrabSlide();
            yield return Pull(0.03f);
            // Arme et course publiées au tick réseau : on les attend (1 s au plus).
            for (float t = 0f; t < 1f && (!ClientViewOfHostRig.Current || Mathf.Abs(Travel(ClientViewOfHostRig.Current) - 0.03f) > 0.003f); t += Time.deltaTime) yield return null;
            Assert.AreEqual(0.03f, Travel(ClientViewOfHostRig.Current), 0.003f);
            yield return Release();
            Assert.AreEqual(0f, Travel(ClientViewOfHostRig.Current), 0.001f);
        }

        [UnityTest]
        public IEnumerator Shot_SlideKicksBack_OnBothMachines()
        {
            yield return HoldPistol();
            HostFiring.RequestFire(HostPistol, Vector3.up, Vector3.forward);
            yield return null;
            Assert.Greater(Travel(HostRig.Current), 0.02f, "recul chez l'hôte");
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "revenue");
            Assert.AreEqual(0f, Travel(ClientViewOfHostRig.Current), 0.001f);
            Assert.Greater(ClientViewOfHostRig.GetComponent<ActionAnimator>().ShotsSeen, 0, "recul joué chez le client");
        }

        [UnityTest]
        public IEnumerator Holstered_MidPull_SpringsAndRacks()
        {
            yield return HoldPistol();
            yield return GrabSlide();
            yield return Pull(0.045f);
            HostLoadout.Stow();
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(HostSlide.Holds(HandSide.Left));
            Assert.AreEqual(new AmmoState(13, true, 30), HostMags.View(HostPistol));
        }

        [UnityTest]
        public IEnumerator SupportHand_NotTheSlide()
        {
            yield return HoldPistol();
            HostAvatar.LeftHand.position = HostRig.Current.BarrelPoint.position;
            HostHands.GripPressed(HandSide.Left);
            yield return null;
            Assert.IsFalse(HostSlide.Holds(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator PressCheck_ShowsChamberedRound_Only()
        {
            yield return HoldPistol();
            var round = HostRig.Current.ChamberRound;
            Assert.IsFalse(round.activeSelf, "glissière fermée");
            yield return GrabSlide();
            yield return Pull(0.02f);
            Assert.IsTrue(round.activeSelf, "contrôle de chambre : balle visible");
            for (float t = 0f; t < 1f && !(ClientViewOfHostRig.Current && ClientViewOfHostRig.Current.ChamberRound.activeSelf); t += Time.deltaTime) yield return null;
            Assert.IsTrue(ClientViewOfHostRig.Current.ChamberRound.activeSelf, "visible chez le client");
            yield return Pull(0.025f);
            Assert.IsFalse(round.activeSelf, "au-delà de 4 cm : éjectée");
            yield return Release();
            Assert.IsFalse(round.activeSelf);
        }

        [UnityTest]
        public IEnumerator PressCheck_EmptyChamber_NoRound()
        {
            yield return HoldPistol();
            HostMags.ServerForceState(HostPistol, 15, false);
            yield return null; yield return null;
            yield return GrabSlide();
            yield return Pull(0.02f);
            Assert.IsFalse(HostRig.Current.ChamberRound.activeSelf);
            yield return Release();
        }

        /// <summary>Pistolet à deux mains : l'orientation reste celle de la main de tir, la main de soutien ne la change pas.</summary>
        [UnityTest]
        public IEnumerator TwoHands_PistolFollowsFiringHandOnly()
        {
            yield return HoldPistol();
            HostAvatar.LeftHand.position = HostRig.Current.BarrelPoint.position;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.AreEqual(HandSide.Left, HostLoadout.HeldGrip().BarrelHand, "prise de soutien");
            var before = HostRig.Current.transform.rotation;
            HostAvatar.LeftHand.position += new Vector3(0.15f, 0.1f, 0f);
            yield return null; yield return null;
            Assert.Less(Quaternion.Angle(before, HostRig.Current.transform.rotation), 0.5f, "pas de visée entre les mains");
        }

        /// <summary>B (arrêtoir, E10) : glissière tirée + B → bloquée ouverte (balle chambrée éjectée) ; B → libérée.</summary>
        [UnityTest]
        public IEnumerator B_WhilePulled_LocksOpen_ThenB_Releases()
        {
            yield return HoldPistol();
            yield return GrabSlide();
            yield return Pull(0.045f);
            Assert.IsTrue(HostSlide.BoltCatch(), "B accepté glissière tirée");
            yield return null; yield return null; yield return null;
            Assert.IsFalse(HostSlide.Holds(HandSide.Left), "bloquée : la main la lâche");
            yield return Release();
            Assert.AreEqual(0.045f, Travel(HostRig.Current), 0.002f, "reste ouverte");
            Assert.AreEqual(new AmmoState(14, false, 30), HostMags.View(HostPistol), "balle chambrée éjectée, rien ne remonte");
            Assert.IsTrue(HostSlide.IsOpen(HostPistol) || HostMags.Mirror.Chamber(HostPistol).BoltLocked);
            Assert.IsTrue(HostSlide.BoltCatch(), "B accepté culasse bloquée");
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "libérée");
            Assert.AreEqual(new AmmoState(13, true, 30), HostMags.View(HostPistol), "balle suivante chambrée");
        }

        [UnityTest]
        public IEnumerator BoltCatch_TwoWeapons_DoesNothing()
        {
            yield return HoldPistol();
            yield return GrabSlide();
            yield return Pull(0.045f);
            Assert.IsTrue(HostSlide.BoltCatch(), "une arme : B accepté glissière tirée");
            yield return null; yield return null; yield return null;
            yield return Release();
            Assert.IsTrue(HostLoadout.Equip(HostLoadout.Inventory.FindModel(WeaponId.Rifle).Value, HandSide.Left));
            yield return null; yield return null;
            Assert.IsFalse(HostSlide.BoltCatch(), "deux armes : B ne fait rien");
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(HostSlide.IsOpen(HostPistol) || HostMags.Mirror.Chamber(HostPistol).BoltLocked, "reste bloquée ouverte");
        }

        [UnityTest]
        public IEnumerator B_ClosedSlide_DoesNothing()
        {
            yield return HoldPistol();
            Assert.IsFalse(HostSlide.BoltCatch());
            yield return null; yield return null;
            Assert.AreEqual(new AmmoState(14, true, 30), HostMags.View(HostPistol));
            yield return GrabSlide();
            yield return Pull(0.02f);
            Assert.IsFalse(HostSlide.BoltCatch(), "sous le seuil : pas de blocage");
            yield return Release();
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f);
        }

        /// <summary>Une pièce mobile ne sert jamais de prise à deux mains (choix utilisateur 2026-12-09).</summary>
        [UnityTest]
        public IEnumerator MovingPart_NeverSupportGrip()
        {
            yield return HoldPistol();
            HostAvatar.LeftHand.position = HostRig.Current.ActionZone.bounds.center;
            yield return null;
            Assert.IsFalse(HostRig.TryGrabWeapon(HandSide.Left), "main sur la glissière : pas de soutien");
            Assert.IsNull(HostLoadout.HeldGrip().BarrelHand);
        }
    }
}
