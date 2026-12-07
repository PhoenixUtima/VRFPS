using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Entrées simulées : on place les mains de l'avatar et on appelle HandInteraction comme le ferait PlayerInputs.</summary>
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

        WeaponWheel WWheel => PlayerObj.GetComponent<WeaponWheel>();
        OpticWheel OWheel => PlayerObj.GetComponent<OpticWheel>();

        /// <summary>Pousse le joystick gauche vers la case, puis le relâche.</summary>
        static IEnumerator Choose(System.Action<Vector2> step, int index, int count)
        {
            step(RadialMenu.StickToward(index, count));
            yield return null;
            step(Vector2.zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator X_GrabSlot_EquipsInGrabbingHand_AndStowsPrevious()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            Assert.IsTrue(WWheel.IsOpen);
            Assert.AreEqual(4, WWheel.Menu.Count);
            Avatar.LeftHand.position = WWheel.SlotPosition(WeaponId.Pistol);
            Hands.GripPressed(HandSide.Left);
            yield return null;

            Assert.AreEqual(WeaponId.Pistol, Loadout.Inventory.InHandModel);
            Assert.AreEqual(HandSide.Left, Loadout.GripModel.GripHand, "dans la main qui l'a attrapée");
            CollectionAssert.Contains(Loadout.Inventory.Stored, Loadout.Item(WeaponId.Rifle));
            Assert.AreEqual(WeaponId.Pistol, Loadout.Loadout.Value.InHandWeapon);
            Assert.AreEqual(HandSide.Left, Loadout.Grip.Value.GripHand);
            Assert.IsFalse(WWheel.IsOpen);
        }

        [UnityTest]
        public IEnumerator Wheel_SlotsFollowInventoryOrder()
        {
            yield return Setup(WeaponId.Rifle);
            WWheel.Toggle();
            Assert.AreEqual(Loadout.Inventory.All.Count, WWheel.Count);
            for (int i = 0; i < WWheel.Count; i++) Assert.AreEqual(i, WWheel.IndexOf(Loadout.Inventory.All[i]));
            Assert.AreEqual(0, WWheel.IndexOf(WeaponId.Pistol), "le pistolet reste en première case");
        }

        [UnityTest]
        public IEnumerator X_GrabSlot_FlashesTheSlot_WithoutDenial()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            var sounds = new System.Collections.Generic.List<RadialSound>();
            void Record(RadialMenu m, RadialSound s) => sounds.Add(s);
            RadialMenu.AnySound += Record;
            try
            {
                Avatar.LeftHand.position = WWheel.SlotPosition(WeaponId.Pistol);
                Hands.GripPressed(HandSide.Left);
                yield return null;
            }
            finally { RadialMenu.AnySound -= Record; }
            Assert.AreEqual(WeaponId.Pistol, Loadout.Inventory.InHandModel);
            CollectionAssert.Contains(sounds, RadialSound.Select, "la case prise s'éclaire (son de sélection)");
            CollectionAssert.DoesNotContain(sounds, RadialSound.Denied);
        }

        [UnityTest]
        public IEnumerator X_GripInEmptyAir_DoesNothing()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            Avatar.LeftHand.position = new Vector3(-1f, 0.5f, -1f);
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.InHandModel);
            Assert.AreEqual(HandSide.Right, Loadout.GripModel.GripHand);
            Assert.IsNull(Loadout.GripModel.BarrelHand);
            Assert.IsTrue(WWheel.IsOpen);
        }

        [UnityTest]
        public IEnumerator X_GrabWeaponAlreadyInHand_ChangesNothing()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            Avatar.LeftHand.position = WWheel.SlotPosition(WeaponId.Rifle);
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.InHandModel);
            Assert.AreEqual(HandSide.Right, Loadout.GripModel.GripHand);
            Assert.IsTrue(WWheel.IsOpen);
        }

        [UnityTest]
        public IEnumerator X_HandNearSlot_Highlights()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            yield return null;
            Assert.AreEqual(-1, WWheel.Menu.Highlighted);
            Avatar.LeftHand.position = WWheel.SlotPosition(WeaponId.Sniper) + new Vector3(0.02f, 0f, 0f);
            yield return null;
            Assert.AreEqual(WWheel.IndexOf(WeaponId.Sniper), WWheel.Menu.Highlighted);
        }

        [UnityTest]
        public IEnumerator X_WeaponWheel_OpensInFrontOfLeftHand_FixedInWorld_KeepsLocomotion()
        {
            yield return Setup(WeaponId.Rifle);
            var expected = Avatar.LeftHand.position + Vector3.forward * WeaponWheel.Distance + Vector3.up * 0.05f;
            Hands.ToggleWeaponWheel();
            yield return null;
            var menu = WWheel.Menu.transform;
            Assert.Less(Vector3.Distance(menu.position, expected), 1e-3f);
            Assert.IsFalse(RadialMenu.StickMenuOpen, "le joystick gauche reste au déplacement");
            Avatar.LeftHand.position += new Vector3(0.3f, 0.1f, 0f);
            yield return null;
            Assert.Less(Vector3.Distance(menu.position, expected), 1e-3f, "ne suit pas la main");
            Avatar.Head.position += new Vector3(2f, 0f, 0f);
            yield return null;
            Assert.IsFalse(WWheel.IsOpen, "se ferme quand on s'éloigne");
        }

        [UnityTest]
        public IEnumerator X_Again_ClosesWithoutChange_AndAnimatesOut()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            yield return null;
            Hands.ToggleWeaponWheel();
            Assert.IsFalse(WWheel.IsOpen);
            Assert.IsTrue(WWheel.Menu.IsVisible, "animation de fermeture en cours");
            yield return new WaitForSeconds(RadialMenu.CloseSeconds + 0.1f);
            Assert.IsFalse(WWheel.Menu.IsVisible);
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.InHandModel);
        }

        [UnityTest]
        public IEnumerator Y_OpticWheel_OpensAboveLeftHand_FacingHead_StopsLocomotion()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleOpticWheel();
            yield return new WaitForSeconds(RadialMenu.OpenSeconds + 0.05f);
            var menu = OWheel.Menu.transform;
            Assert.AreEqual(1f, OWheel.Menu.Openness, 1e-3f);
            Assert.IsTrue(RadialMenu.StickMenuOpen);
            Assert.Less(Vector3.Distance(menu.position, Avatar.LeftHand.position + Vector3.up * RadialMenu.HeightAboveHand), 0.03f);
            Assert.Greater(Vector3.Dot(menu.forward, (menu.position - Avatar.Head.position).normalized), 0.99f);
        }

        [UnityTest]
        public IEnumerator Y_ChooseOptic_MountsAtDefault_AndStowsPrevious()
        {
            yield return Setup(WeaponId.Rifle); // point rouge monté, lunette ×4 rangée
            Hands.ToggleOpticWheel();
            Assert.IsTrue(OWheel.IsOpen);
            Assert.IsTrue(OWheel.IsSelectable(Optic.Scope4x));
            yield return Choose(OWheel.Step, OpticWheel.IndexOf(Optic.Scope4x), OWheel.Count);

            var slot = Loadout.Loadout.Value.Get(WeaponId.Rifle);
            Assert.AreEqual(Optic.Scope4x, slot.Optic);
            Assert.AreEqual(WeaponCatalog.Get(WeaponId.Rifle).RailDefault, slot.RailPos, 1e-3f);
            Assert.IsTrue(Loadout.Optics.Contains(Optic.RedDot));
            Assert.IsFalse(OWheel.IsOpen);
            yield return null;
            Assert.AreEqual(Optic.Scope4x, Mount.Current ? Mount.Current.Type : Optic.None);
        }

        [UnityTest]
        public IEnumerator Y_ChooseMire_RemovesOptic()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleOpticWheel();
            yield return Choose(OWheel.Step, OpticWheel.IndexOf(Optic.None), OWheel.Count);
            Assert.AreEqual(Optic.None, Loadout.Loadout.Value.Get(WeaponId.Rifle).Optic);
            Assert.IsTrue(Loadout.Optics.Contains(Optic.RedDot));
        }

        [UnityTest]
        public IEnumerator Y_OpticMountedOnAnotherWeapon_IsDenied()
        {
            yield return Setup(WeaponId.Pistol); // la lunette ×8 est sur le fusil de précision
            Hands.ToggleOpticWheel();
            Assert.IsFalse(OWheel.IsSelectable(Optic.Scope8x));
            OWheel.Step(RadialMenu.StickToward(OpticWheel.IndexOf(Optic.Scope8x), OWheel.Count));
            yield return null;
            OWheel.Step(Vector2.zero);
            yield return null;
            Assert.AreEqual(Optic.Scope8x, Loadout.Inventory.Get(WeaponId.Sniper).Optic, "reste sur le fusil de précision");
            Assert.AreNotEqual(Optic.Scope8x, Loadout.Inventory.Get(WeaponId.Pistol).Optic);
            Assert.IsTrue(OWheel.IsOpen, "un refus laisse le menu ouvert");
        }

        [UnityTest]
        public IEnumerator OpeningOneWheel_ClosesTheOther()
        {
            yield return Setup(WeaponId.Rifle);
            Hands.ToggleWeaponWheel();
            Hands.ToggleOpticWheel();
            Assert.IsFalse(WWheel.IsOpen);
            Assert.IsTrue(OWheel.IsOpen);
            Hands.ToggleOpticWheel();
            Assert.IsFalse(RadialMenu.StickMenuOpen);
            Assert.IsFalse(WWheel.IsOpen);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DetachThenDropInAir_ReturnsToInventory()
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

            Assert.IsTrue(Loadout.Optics.Contains(Optic.RedDot));
            Assert.AreEqual(Optic.None, Loadout.Inventory.Get(WeaponId.Rifle).Optic);
            Assert.AreEqual(Optic.None, Loadout.Loadout.Value.Get(WeaponId.Rifle).Optic);
            Assert.AreEqual(Optic.RedDot, PlayerObj.GetComponent<RailMount>().Carried(HandSide.Left));

            Hands.GripReleased(HandSide.Left);
            yield return null;
            Assert.IsNull(PlayerObj.GetComponent<RailMount>().Carried(HandSide.Left));
            Assert.IsTrue(Loadout.Optics.Contains(Optic.RedDot));
            Assert.AreEqual(HandSide.Right, Loadout.GripModel.GripHand, "l'arme reste en main");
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
            Assert.IsFalse(Loadout.Optics.Contains(Optic.RedDot));
        }
    }
}
