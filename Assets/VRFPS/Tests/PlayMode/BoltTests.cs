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
    /// Verrou du fusil de précision (E9) : la main libre attrape la boule, lève le levier (≥ 45°), tire le verrou
    /// (éjection à 6 cm), le repousse (chambrage) puis le rabaisse (fermé sous 15°). Lâché tout en avant, il retombe.
    /// </summary>
    public class BoltTests : NetcodeIntegrationTest
    {
        public BoltTests() : base(HostOrServer.Host) { }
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
        ItemId Sniper => HostLoadout.Inventory.FindModel(WeaponId.Sniper).Value;
        ChamberState Chamber => HostMags.Mirror.Chamber(Sniper);
        static float Travel(WeaponView v) => -v.ActionMoving.localPosition.z;
        static float Lift(WeaponView v) => Mathf.DeltaAngle(0f, v.BoltLift.localEulerAngles.z);

        IEnumerator HoldAndGrabBolt()
        {
            yield return HoldSniper();
            yield return Grab();
        }

        IEnumerator HoldSniper()
        {
            HostAvatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            HostAvatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            HostAvatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
            Assert.IsTrue(HostLoadout.Equip(Sniper, HandSide.Right));
            yield return null; yield return null;
        }

        /// <summary>Main gauche sur le manchon arrière du verrou, presque sur l'axe du canon.</summary>
        IEnumerator GrabShroud()
        {
            HostAvatar.LeftHand.position = HostRig.Current.BoltLift.TransformPoint(new Vector3(0f, 0.005f, -0.05f));
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.IsTrue(HostAction.Holds(HandSide.Left), "la main gauche tient le manchon");
        }

        /// <summary>Toute la pièce se prend : le manchon fait coulisser le verrou, sans le tourner (trop près de l'axe).</summary>
        [UnityTest]
        public IEnumerator Bolt_GrabbedByShroud_DoesNotTurn_ClosedStaysShut()
        {
            yield return HoldSniper();
            yield return GrabShroud();
            var v = HostRig.Current;
            HostAvatar.LeftHand.position += v.transform.up * 0.03f - v.transform.right * 0.03f;
            yield return null; yield return null;
            Assert.AreEqual(0f, Lift(v), 1f, "le manchon ne lève pas le levier");
            Assert.IsFalse(HostAction.IsOpen(Sniper));
            yield return Pull(0.04f);
            Assert.AreEqual(0f, Travel(v), 0.001f, "fermé : il ne recule pas");
            Assert.IsTrue(Chamber.Chambered);
        }

        [UnityTest]
        public IEnumerator Bolt_OpenedByKnob_SlidByShroud_FallsClosedWhenReleasedForward()
        {
            yield return HoldAndGrabBolt();
            yield return Rotate(55f);
            yield return Pull(0.04f);
            HostHands.GripReleased(HandSide.Left);
            yield return null; yield return null;
            yield return GrabShroud();
            yield return Pull(0.03f);
            Assert.AreEqual(0.07f, Travel(HostRig.Current), 0.006f, "tiré par le manchon");
            Assert.AreEqual(55f, Lift(HostRig.Current), 3f, "le levier reste levé");
            yield return Pull(-0.09f);
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "repoussé par le manchon");
            Assert.AreEqual(55f, Lift(HostRig.Current), 3f, "toujours levé : la main ne le tourne pas");
            HostHands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, Lift(HostRig.Current), 1f, "lâché en avant : retombe");
            Assert.IsFalse(HostAction.IsOpen(Sniper));
        }

        IEnumerator Grab()
        {
            HostAvatar.LeftHand.position = HostRig.Current.ActionZone.bounds.center;
            HostHands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.IsTrue(HostAction.Holds(HandSide.Left), "la main gauche tient le levier");
        }

        /// <summary>La main tourne de <paramref name="deg"/> autour de l'axe du canon (vers le haut : levée), en 5 images (+1).</summary>
        IEnumerator Rotate(float deg)
        {
            var v = HostRig.Current;
            var pivot = v.BoltLift.position;
            var axis = v.transform.forward;
            var from = HostAvatar.LeftHand.position - pivot;
            for (int i = 1; i <= 5; i++)
            {
                HostAvatar.LeftHand.position = pivot + Quaternion.AngleAxis(deg * i / 5f, axis) * from;
                yield return null;
            }
            yield return null; // posé en LateUpdate
        }

        /// <summary>La main recule de <paramref name="d"/> (négatif : avance), en 5 images (+1).</summary>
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

        IEnumerator Shoot()
        {
            HostFiring.RequestFire(Sniper, HostRig.Current.Muzzle.position, HostRig.Current.Muzzle.forward);
            yield return null; yield return null;
        }

        IEnumerator HostReply() { yield return null; yield return null; yield return null; }

        [UnityTest]
        public IEnumerator Bolt_AfterShot_FullCycle_EjectsSpent_ChambersNext()
        {
            yield return HoldAndGrabBolt();
            int loaded = HostMags.Mirror.LoadedRounds(Sniper);
            yield return Shoot();
            Assert.IsTrue(Chamber.Spent, "douille en chambre");
            var casing = FxManager.Instance.LastCasing;
            yield return Rotate(55f);
            Assert.AreEqual(55f, Lift(HostRig.Current), 3f, "levier levé");
            Assert.IsTrue(HostAction.IsOpen(Sniper), "levier levé : gâchette bloquée");
            yield return Pull(0.08f);
            Assert.Greater(Travel(HostRig.Current), 0.06f, "verrou tiré");
            Assert.AreNotSame(casing, FxManager.Instance.LastCasing, "douille éjectée au seuil");
            yield return Pull(-0.08f);
            yield return HostReply();
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "repoussé");
            Assert.IsTrue(Chamber.Chambered, "balle suivante chambrée");
            Assert.AreEqual(loaded - 1, HostMags.Mirror.LoadedRounds(Sniper), "prise dans le chargeur");
            Assert.IsTrue(HostAction.IsOpen(Sniper), "levier encore levé");
            yield return Rotate(-55f);
            Assert.AreEqual(0f, Lift(HostRig.Current), 1f, "rabaissé");
            Assert.IsFalse(HostAction.IsOpen(Sniper), "fermé : la gâchette tire");
        }

        [UnityTest]
        public IEnumerator Bolt_NotLiftedEnough_DoesNotSlide()
        {
            yield return HoldAndGrabBolt();
            yield return Rotate(30f);
            yield return Pull(0.08f);
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f, "levé de 30° seulement : le verrou ne recule pas");
            Assert.IsTrue(HostAction.IsOpen(Sniper), "levier entrouvert : pas de tir");
            Assert.IsTrue(Chamber.Chambered);
        }

        [UnityTest]
        public IEnumerator Bolt_ReleasedAllForward_FallsClosed()
        {
            yield return HoldAndGrabBolt();
            yield return Rotate(55f);
            HostHands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(HostAction.Holds(HandSide.Left));
            Assert.AreEqual(0f, Lift(HostRig.Current), 1f, "retombé seul");
            Assert.IsFalse(HostAction.IsOpen(Sniper));
        }

        [UnityTest]
        public IEnumerator Bolt_ReleasedMidStroke_StaysOpen_ThenPushedHome()
        {
            yield return HoldAndGrabBolt();
            yield return Rotate(55f);
            yield return Pull(0.04f);
            float t = Travel(HostRig.Current);
            Assert.AreEqual(0.04f, t, 0.005f);
            HostHands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(t, Travel(HostRig.Current), 0.001f, "lâché à mi-course : il reste");
            Assert.AreEqual(55f, Lift(HostRig.Current), 3f);
            Assert.IsTrue(HostAction.IsOpen(Sniper), "gâchette bloquée");
            yield return Grab();
            yield return Pull(-0.05f);
            yield return Rotate(-55f);
            Assert.AreEqual(0f, Travel(HostRig.Current), 0.001f);
            Assert.IsFalse(HostAction.IsOpen(Sniper), "repoussé et rabaissé");
        }

        [UnityTest]
        public IEnumerator Bolt_ShortPull_ShowsRound_NoRack()
        {
            yield return HoldAndGrabBolt();
            int loaded = HostMags.Mirror.LoadedRounds(Sniper);
            var casing = FxManager.Instance.LastCasing;
            yield return Rotate(55f);
            yield return Pull(0.03f);
            Assert.IsTrue(HostRig.Current.ChamberRound.activeSelf, "balle visible dans la fenêtre");
            Assert.Greater(-HostRig.Current.EjectionBoltBody.localPosition.z, 0.01f, "le verrou recule et découvre la fenêtre");
            yield return Pull(-0.03f);
            yield return HostReply();
            Assert.IsFalse(HostRig.Current.ChamberRound.activeSelf);
            Assert.AreSame(casing, FxManager.Instance.LastCasing, "rien d'éjecté");
            Assert.IsTrue(Chamber.Chambered);
            Assert.AreEqual(loaded, HostMags.Mirror.LoadedRounds(Sniper));
        }

        [UnityTest]
        public IEnumerator Bolt_StowedOpen_ClosesAndRacks()
        {
            yield return HoldAndGrabBolt();
            yield return Shoot();
            yield return Rotate(55f);
            yield return Pull(0.08f);
            HostLoadout.Stow();
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(HostAction.Holds(HandSide.Left));
            Assert.IsFalse(HostAction.IsOpen(Sniper));
            Assert.IsTrue(Chamber.Chambered, "refermé seul : chambré");
            Assert.IsFalse(Chamber.Spent);
        }

        [UnityTest]
        public IEnumerator Bolt_SeenByClient_LiftAndTravel()
        {
            yield return HoldAndGrabBolt();
            yield return Rotate(55f);
            yield return Pull(0.05f);
            float travel = Travel(HostRig.Current), lift = Lift(HostRig.Current);
            for (float t = 0f; t < 1f && (!ClientViewOfHostRig.Current || Mathf.Abs(Travel(ClientViewOfHostRig.Current) - travel) > 0.005f
                || Mathf.Abs(Lift(ClientViewOfHostRig.Current) - lift) > 2f); t += Time.deltaTime) yield return null;
            Assert.AreEqual(travel, Travel(ClientViewOfHostRig.Current), 0.005f);
            Assert.AreEqual(lift, Lift(ClientViewOfHostRig.Current), 2f);
        }
    }
}
