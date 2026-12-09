using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Viseur monté pris à la main (glisser, retirer, remettre). Entrées simulées : on place les mains de l'avatar et on appelle HandInteraction comme le ferait PlayerInputs.</summary>
    public class WheelTests : NetcodeIntegrationTest
    {
        public WheelTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        GameObject _templates;

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();
        WeaponRig Rig => PlayerObj.GetComponent<WeaponRig>();
        OpticMount Mount => PlayerObj.GetComponent<OpticMount>();

        protected override IEnumerator OnSetup()
        {
            _templates = new GameObject("Templates");
            _templates.transform.position = new Vector3(0f, -100f, 0f);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        static Transform Child(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Armes et optiques factices, joueur debout à l'origine, tête à 1,6 m.</summary>
        IEnumerator Setup(WeaponId inHand)
        {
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
                v.RailEnd = Child(go.transform, "RailEnd", new Vector3(0f, 0.08f, -0.06f + WeaponCatalog.Get(v.Id).RailMax));
                v.IronSights = Child(go.transform, "Irons", Vector3.zero).gameObject;
                var gz = Child(go.transform, "GripZone", Vector3.zero).gameObject.AddComponent<CapsuleCollider>();
                gz.isTrigger = true; gz.radius = 0.03f; gz.height = 0.12f;
                var bz = Child(go.transform, "BarrelZone", new Vector3(0f, 0.05f, 0.3f)).gameObject.AddComponent<CapsuleCollider>();
                bz.isTrigger = true; bz.radius = 0.035f; bz.height = 0.2f; bz.direction = 2;
                v.GripZone = gz; v.BarrelZone = bz;
                Rig.Prefabs[i] = v;
            }
            Mount.Prefabs = new OpticView[System.Enum.GetValues(typeof(Optic)).Length];
            foreach (Optic o in System.Enum.GetValues(typeof(Optic)))
            {
                if (o == Optic.None) continue;
                var go = new GameObject(o.ToString());
                go.transform.SetParent(_templates.transform, false);
                var ov = go.AddComponent<OpticView>();
                ov.Type = o;
                ov.LensCenter = Child(go.transform, "Lens", new Vector3(0f, 0.03f, 0f));
                ov.LensRadius = 0.012f;
                Mount.Prefabs[(int)o] = ov;
            }

            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.position = new Vector3(-0.2f, 1.2f, 0.3f);
            Avatar.RightHand.position = new Vector3(0.2f, 1.2f, 0.3f);
            Assert.IsTrue(Loadout.Equip(inHand, HandSide.Right));
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator DetachThenReleaseInAir_HandEmpties()
        {
            yield return Setup(WeaponId.Rifle);
            var optic = Mount.Current;
            Assert.IsNotNull(optic);
            Assert.AreEqual(Optic.RedDot, optic.Type);

            Avatar.LeftHand.position = optic.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Avatar.LeftHand.position += Vector3.up * 0.25f;   // > SnapDistance du rail
            yield return null; yield return null;

            Assert.AreEqual(Optic.None, Loadout.Inventory.Get(WeaponId.Rifle).Optic);
            Assert.AreEqual(Optic.None, Loadout.Loadout.Value.Get(WeaponId.Rifle).Optic);
            Assert.AreEqual(Optic.RedDot, PlayerObj.GetComponent<RailMount>().Carried(HandSide.Left));

            Hands.GripReleased(HandSide.Left);
            yield return null;
            Assert.IsNull(PlayerObj.GetComponent<RailMount>().Carried(HandSide.Left));
            Assert.AreEqual(HandSide.Right, Loadout.HeldGrip().GripHand, "l'arme reste en main");
        }

        [UnityTest]
        public IEnumerator SlideAlongRail_UpdatesRailPos()
        {
            yield return Setup(WeaponId.Rifle);
            var view = Rig.Current;
            var optic = Mount.Current;
            Avatar.LeftHand.position = optic.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            var railDir = (view.RailEnd.position - view.RailStart.position).normalized;
            Avatar.LeftHand.position = optic.transform.position + railDir * 0.05f;
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Left);
            yield return null;
            Assert.AreEqual(Optic.RedDot, Loadout.Loadout.Value.Get(WeaponId.Rifle).Optic);
            Assert.AreEqual(0.13f, Loadout.Loadout.Value.Get(WeaponId.Rifle).RailPos, 0.01f);
        }

        [UnityTest]
        public IEnumerator DetachThenPutBack_UpdatesRailPos()
        {
            yield return Setup(WeaponId.Rifle);
            var view = Rig.Current;
            var optic = Mount.Current;
            var railDir = (view.RailEnd.position - view.RailStart.position).normalized;
            Avatar.LeftHand.position = optic.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Avatar.LeftHand.position += view.transform.up * 0.25f;   // retirée du rail
            yield return null; yield return null;
            Assert.AreEqual(Optic.RedDot, PlayerObj.GetComponent<RailMount>().Carried(HandSide.Left));

            Avatar.LeftHand.position = view.RailStart.position + railDir * 0.12f + view.transform.up * 0.02f;
            yield return null; yield return null;
            Assert.IsTrue(PlayerObj.GetComponent<RailMount>().GhostVisible(HandSide.Left));
            Hands.GripReleased(HandSide.Left);
            yield return null;

            var slot = Loadout.Loadout.Value.Get(WeaponId.Rifle);
            Assert.AreEqual(Optic.RedDot, slot.Optic);
            Assert.AreEqual(0.12f, slot.RailPos, 0.01f);
        }
    }
}
