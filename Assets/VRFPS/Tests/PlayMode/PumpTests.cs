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
    /// Fusil à pompe (E8) : la main du canon est la pompe. Elle recule vers la main de tir (au-delà de la zone morte),
    /// éjecte la douille ou la cartouche au seuil, et chambre la suivante en revenant. Lâchée, la pompe reste ouverte.
    /// </summary>
    public class PumpTests : NetcodeIntegrationTest
    {
        public PumpTests() : base(HostOrServer.Host) { }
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
        ItemId Shotgun => HostLoadout.Carry(WeaponId.Shotgun);
        ChamberState Chamber => HostMags.Mirror.Chamber(Shotgun);
        static float Travel(WeaponView v) => -v.ActionMoving.localPosition.z;
        /// <summary>Part de la fenêtre couverte par la culasse, qui recule par translation (EjectionBoltBody).</summary>
        static float Cover(WeaponView v) => EjectionPort.BoltCover(-v.EjectionBoltBody.localPosition.z, v.EjectionPortLength);

        IEnumerator Stand()
        {
            HostAvatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            HostAvatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            HostAvatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        /// <summary>Fusil à pompe en main droite, main gauche sur le garde-main (la pompe).</summary>
        IEnumerator HoldTwoHands()
        {
            yield return Stand();
            Assert.IsTrue(HostLoadout.Equip(Shotgun, HandSide.Right));
            yield return null; yield return null;
            HostAvatar.LeftHand.position = HostRig.Current.BarrelZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null; yield return null;
            Assert.AreEqual(HandSide.Left, HostLoadout.HeldGrip().BarrelHand, "main du canon");
            Assert.AreEqual(HandSide.Left, HostAction.PumpHand, "la main du canon tient la pompe");
        }

        /// <summary>La main gauche recule de <paramref name="d"/> vers la main de tir, en 5 images (+1).</summary>
        IEnumerator PullBack(float d)
        {
            var start = HostAvatar.LeftHand.position;
            var back = -HostRig.Current.transform.forward;
            for (int i = 1; i <= 5; i++)
            {
                HostAvatar.LeftHand.position = start + back * (d * i / 5f);
                yield return null;
            }
            yield return null; // la pompe est posée en LateUpdate
        }

        /// <summary>Recule de <paramref name="d"/> puis revient en 5 images.</summary>
        IEnumerator Pump(float d)
        {
            var start = HostAvatar.LeftHand.position;
            yield return PullBack(d);
            var from = HostAvatar.LeftHand.position;
            for (int i = 1; i <= 5; i++)
            {
                HostAvatar.LeftHand.position = Vector3.Lerp(from, start, i / 5f);
                yield return null;
            }
            yield return null; yield return null; yield return null; // réponse de l'hôte (RackRpc)
        }

        IEnumerator Shoot()
        {
            HostFiring.RequestFire(Shotgun, HostRig.Current.Muzzle.position, HostRig.Current.Muzzle.forward);
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator Pump_AfterShot_EjectsSpent_ChambersNext()
        {
            yield return HoldTwoHands();
            yield return Shoot();
            Assert.IsTrue(Chamber.Spent, "douille en chambre");
            Assert.IsFalse(Chamber.Chambered);
            Assert.AreEqual(7, Chamber.TubeRounds);
            var casing = FxManager.Instance.LastCasing;
            yield return PullBack(0.08f);
            Assert.AreNotSame(casing, FxManager.Instance.LastCasing, "douille éjectée au seuil");
            Assert.IsNotNull(FxManager.Instance.LastCasing);
            Assert.Greater(Travel(HostRig.Current), 0.06f, "tirée");
            yield return PullBack(-0.08f); // la main revient vers l'avant
            yield return null; yield return null; yield return null; // réponse de l'hôte (RackRpc)
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "revenue");
            Assert.IsTrue(Chamber.Chambered, "cartouche suivante chambrée");
            Assert.IsFalse(Chamber.Spent);
            Assert.AreEqual(6, Chamber.TubeRounds);
        }

        [UnityTest]
        public IEnumerator Pump_SecondPullWithoutPumping_DryFire()
        {
            yield return HoldTwoHands();
            yield return Shoot();
            Assert.IsFalse(HostMags.View(Shotgun).Chambered, "gâchette suivante : clic à vide (rien en chambre)");
            yield return Shoot();
            Assert.IsTrue(Chamber.Spent, "second tir refusé : douille toujours là");
            Assert.AreEqual(7, Chamber.TubeRounds);
        }

        [UnityTest]
        public IEnumerator Pump_ShortPull_NoRack()
        {
            yield return HoldTwoHands();
            var casing = FxManager.Instance.LastCasing;
            yield return Pump(0.04f);
            Assert.IsTrue(Chamber.Chambered);
            Assert.AreEqual(7, Chamber.TubeRounds);
            Assert.AreSame(casing, FxManager.Instance.LastCasing, "rien d'éjecté");
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f);
        }

        [UnityTest]
        public IEnumerator Pump_AimDrift_DoesNotOpen()
        {
            yield return HoldTwoHands();
            var start = HostAvatar.LeftHand.position;
            for (int i = 0; i < 30; i++)
            {
                HostAvatar.LeftHand.position = start + HostRig.Current.transform.forward * (i % 2 == 0 ? 0.008f : -0.008f);
                yield return null;
                Assert.AreEqual(0f, Travel(HostRig.Current), 1e-4f, "zone morte");
                Assert.IsFalse(HostAction.IsOpen(Shotgun));
            }
        }

        /// <summary>Fenêtre d'éjection : pompe à mi-course (sous le seuil), la culasse découvre la cartouche chambrée.</summary>
        [UnityTest]
        public IEnumerator Pump_HalfOpen_ShowsShellInPort_BoltSlidesBack()
        {
            yield return HoldTwoHands();
            var v = HostRig.Current;
            Assert.IsTrue(Chamber.Chambered);
            Assert.IsFalse(v.ChamberRound.activeSelf, "fermée : rien");
            Assert.AreEqual(1f, Cover(v), 0.001f, "culasse fermée");
            yield return PullBack(0.04f); // course 3 cm (zone morte 1 cm), sous le seuil de 6 cm
            Assert.IsTrue(v.ChamberRound.activeSelf, "cartouche visible dans la fenêtre");
            Assert.AreEqual(Travel(v), -v.EjectionBoltBody.localPosition.z, 0.001f, "la culasse recule de la course de la pompe");
            Assert.AreEqual(Vector3.one, v.EjectionBoltBody.localScale, "par translation, sans se tasser");
            Assert.Less(Cover(v), 0.6f, "la culasse a reculé");
            for (float t = 0f; t < 1f && !(ClientViewOfHostRig.Current && ClientViewOfHostRig.Current.ChamberRound.activeSelf); t += Time.deltaTime) yield return null;
            Assert.IsTrue(ClientViewOfHostRig.Current.ChamberRound.activeSelf, "visible chez le client");
            yield return PullBack(-0.04f);
            yield return null;
            Assert.IsFalse(v.ChamberRound.activeSelf, "refermée");
            Assert.AreEqual(1f, Cover(v), 0.001f);
        }

        [UnityTest]
        public IEnumerator Pump_HalfOpen_AfterShot_ShowsSpentHull()
        {
            yield return HoldTwoHands();
            yield return Shoot();
            Assert.IsTrue(Chamber.Spent, "douille tirée dans la chambre");
            yield return PullBack(0.04f);
            Assert.IsTrue(HostRig.Current.ChamberRound.activeSelf, "douille visible dans la fenêtre");
        }

        [UnityTest]
        public IEnumerator Pump_ReleasedMidStroke_StaysOpen_TriggerBlocked()
        {
            yield return HoldTwoHands();
            yield return PullBack(0.06f);
            Assert.AreEqual(0.05f, Travel(HostRig.Current), 0.005f);
            HostHands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.2f);
            Assert.IsNull(HostLoadout.HeldGrip().BarrelHand);
            Assert.AreEqual(0.05f, Travel(HostRig.Current), 0.005f, "pas de ressort : la pompe reste");
            Assert.IsTrue(HostAction.IsOpen(Shotgun), "gâchette bloquée (WeaponFiring)");
            // Reprise ouverte : on la repousse jusqu'en place.
            HostAvatar.LeftHand.position = HostRig.Current.BarrelZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            HostAvatar.LeftHand.position += HostRig.Current.transform.forward * 0.06f;
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "repoussée");
            Assert.IsFalse(HostAction.IsOpen(Shotgun));
        }

        [UnityTest]
        public IEnumerator Pump_WeaponHolsteredMidStroke_ReturnsAndRacks()
        {
            yield return HoldTwoHands();
            yield return Shoot();
            yield return PullBack(0.075f);
            HostLoadout.Stow();
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(HostAction.PumpHand);
            Assert.IsFalse(HostAction.IsOpen(Shotgun));
            Assert.IsTrue(Chamber.Chambered, "revenue seule : chambrée");
            Assert.IsFalse(Chamber.Spent);
            Assert.AreEqual(6, Chamber.TubeRounds);
        }

        [UnityTest]
        public IEnumerator Pump_SeenByClient()
        {
            yield return HoldTwoHands();
            yield return PullBack(0.05f);
            float host = Travel(HostRig.Current);
            Assert.Greater(host, 0.03f);
            for (float t = 0f; t < 1f && (!ClientViewOfHostRig.Current || Mathf.Abs(Travel(ClientViewOfHostRig.Current) - host) > 0.005f); t += Time.deltaTime) yield return null;
            Assert.AreEqual(host, Travel(ClientViewOfHostRig.Current), 0.005f);
        }

        [UnityTest]
        public IEnumerator Pump_TwoHandAim_DirectionUnchanged()
        {
            yield return HoldTwoHands();
            var before = HostRig.Current.transform.rotation;
            yield return PullBack(0.06f);
            yield return null; yield return null;
            Assert.Less(Quaternion.Angle(before, HostRig.Current.transform.rotation), 1f, "pomper ne dévie pas la visée");
        }
    }
}
