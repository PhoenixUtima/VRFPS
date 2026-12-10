using System.Collections;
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
    /// <summary>Armes dans le dos / à la cuisse, arme lâchée au sol, arme tenue bloquée par les murs.</summary>
    public class BodyStorageTests : NetcodeIntegrationTest
    {
        public BodyStorageTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

        GameObject _templates, _floor, _wall;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
            var holster = new GameObject("TestHolster");
            holster.transform.SetParent(_templates.transform, false);
            m_PlayerPrefab.GetComponent<HolsterRig>().ThighHolster = holster;
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedWeapon");
            m_PlayerPrefab.GetComponent<PlayerLoadout>().DroppedPrefab = DroppedWeapon.Configure(dropped);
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
            if (_wall) Object.Destroy(_wall);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();
        WeaponRig Rig => PlayerObj.GetComponent<WeaponRig>();
        HolsterRig Holsters => PlayerObj.GetComponent<HolsterRig>();

        /// <summary>Joueur debout à l'origine, tête à 1,6 m regardant vers +Z, mains devant lui.</summary>
        IEnumerator Stand()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        static DroppedWeapon FindDropped(WeaponId id)
        {
            foreach (var w in DroppedWeapon.All) if (w && w.Id == id) return w;
            return null;
        }

        [UnityTest]
        public IEnumerator HolsteredWeapons_AreVisibleOnTheBody()
        {
            yield return Stand();
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Rifle), "fusil dans le dos");
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Sniper), "précision dans le dos");
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Pistol), "pistolet à la cuisse");
            Assert.IsNull(Loadout.Loadout.Value.FindModel(WeaponId.Shotgun), "pompe au râtelier : pas portée");
            var rifle = Holsters.ViewFor(WeaponId.Rifle);
            Assert.AreEqual(WeaponLocation.BackRight, Holsters.HolsterAt(rifle.GripPoint.position), "dans le dos, la main sur la poignée la prend");
        }

        [UnityTest]
        public IEnumerator ThighHolster_IsWorn_AndHoldsThePistol()
        {
            yield return Stand();
            var holster = Holsters.ThighHolsterView;
            Assert.IsNotNull(holster, "étui porté");
            var pistol = Holsters.ViewFor(WeaponId.Pistol);
            Assert.Less(Vector3.Distance(holster.position, pistol.transform.position), 0.001f, "le pistolet est dans l'étui");
            Assert.Less(Quaternion.Angle(holster.rotation, pistol.transform.rotation), 0.5f);
            Assert.Less(Vector3.Distance(pistol.GripPoint.position, Holsters.GrabPoint(WeaponLocation.Thigh)), 0.01f);
        }

        [UnityTest]
        public IEnumerator ThighHolster_StaysOnTheLeg_WhenPistolIsDrawn()
        {
            yield return Stand();
            var before = Holsters.ThighHolsterView.position;
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            Hands.GripPressed(HandSide.Right);
            Avatar.RightHand.position = new Vector3(0.2f, 1.3f, 0.4f);
            yield return null; yield return null;
            Assert.AreEqual(WeaponId.Pistol, Loadout.Inventory.SoleModel);
            var holster = Holsters.ThighHolsterView;
            Assert.IsNotNull(holster);
            Assert.IsTrue(holster.gameObject.activeInHierarchy, "l'étui vide reste visible");
            Assert.Less(Vector3.Distance(holster.position, before), 0.001f, "il ne suit pas la main");
        }

        [UnityTest]
        public IEnumerator ReachOverRightShoulder_DrawsRifle()
        {
            yield return Stand();
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.BackRight);
            Hands.GripPressed(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.SoleModel);
            Assert.AreEqual(HandSide.Right, Loadout.HeldGrip().GripHand);
            Assert.AreEqual(WeaponLocation.HandRight, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            Assert.IsNull(Holsters.ViewFor(WeaponId.Rifle), "n'est plus affiché dans le dos");
            Assert.IsNotNull(Rig.Current);
        }

        [UnityTest]
        public IEnumerator Thigh_DrawsPistol()
        {
            yield return Stand();
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            Hands.GripPressed(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponId.Pistol, Loadout.Inventory.SoleModel);
        }

        [UnityTest]
        public IEnumerator ReleaseBehindShoulder_Holsters()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null;
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.BackRight) + new Vector3(0.02f, 0.03f, 0f);
            yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsNull(Loadout.Inventory.Sole);
            Assert.AreEqual(WeaponLocation.BackRight, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            Assert.IsNull(FindDropped(WeaponId.Rifle), "rangée, pas lâchée");
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Rifle));
        }

        [UnityTest]
        public IEnumerator ReleaseInAir_DropsAndFalls_ThenPickUpByGrip()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;

            Assert.IsNull(Loadout.Inventory.Sole);
            Assert.IsNull(Loadout.Loadout.Value.FindModel(WeaponId.Rifle), "au sol : sortie de l'état partagé");
            var dropped = FindDropped(WeaponId.Rifle);
            Assert.IsNotNull(dropped, "objet au sol créé");
            Assert.IsNotNull(dropped.View, "avec le modèle de l'arme");
            float y0 = dropped.transform.position.y;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(dropped.transform.position.y, y0 - 0.5f, "tombe");
            Assert.Greater(dropped.transform.position.y, -0.2f, "posée sur le sol");

            Avatar.RightHand.position = dropped.View.GripPoint.position;
            Hands.GripPressed(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.SoleModel);
            Assert.AreEqual(HandSide.Right, Loadout.HeldGrip().GripHand);
            Assert.IsNull(FindDropped(WeaponId.Rifle), "l'objet au sol a disparu");
        }

        /// <summary>Retour casque (2026-12-10) : pistolet rangé vide, culasse bloquée → elle reste en arrière à l'étui.</summary>
        [UnityTest]
        public IEnumerator HolsteredPistol_SlideLockedBack()
        {
            yield return Stand();
            var mags = PlayerObj.GetComponent<PlayerMagazines>();
            var pistol = Loadout.Item(WeaponId.Pistol);
            yield return null;
            Assert.AreEqual(0f, Holsters.ViewFor(WeaponId.Pistol).ActionMoving.localPosition.magnitude, 1e-4f, "chargé : en avant");
            mags.ServerForceState(pistol, 0, false);
            yield return null; yield return null;
            Assert.AreEqual(ActionRules.For(WeaponId.Pistol).MaxTravel,
                Holsters.ViewFor(WeaponId.Pistol).ActionMoving.localPosition.magnitude, 1e-4f, "vide : en arrière à l'étui");
        }

        /// <summary>Bug mineur (2026-12-08) : une arme lâchée sans chargeur l'affichait quand même au sol.</summary>
        [UnityTest]
        public IEnumerator DroppedWeapon_ShowsMagazineOnlyWhenInserted()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            var mags = PlayerObj.GetComponent<PlayerMagazines>();
            var rifle = Loadout.Item(WeaponId.Rifle);
            mags.ServerForceState(rifle, 0, false);
            Assert.IsTrue(mags.ServerTakeFromWeapon(rifle, HandSide.Left));
            Assert.IsTrue(mags.ServerStore(HandSide.Left));
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Right));
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(0.5f);

            var noMag = FindDropped(WeaponId.Rifle);
            Assert.IsNotNull(noMag.View.Magazine);
            Assert.IsFalse(noMag.View.Magazine.activeSelf, "sans chargeur : rien dans le puits");
            Assert.IsTrue(FindDropped(WeaponId.Pistol).View.Magazine.activeSelf, "avec son chargeur : visible");
        }

        [UnityTest]
        public IEnumerator Drop_LeavesInventory_DroppedCarriesSlot()
        {
            yield return Stand();
            var rifle = Loadout.Item(WeaponId.Rifle);
            Loadout.Inventory.Get(rifle).Optic = Optic.Scope4x;
            Loadout.Inventory.Get(rifle).RailPos = 0.05f;
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsFalse(Loadout.Inventory.Contains(rifle), "sortie de l'inventaire");
            var dropped = FindDropped(WeaponId.Rifle);
            Assert.AreEqual(Loadout.OwnerClientId, dropped.Carrier);
            Assert.AreEqual(Optic.Scope4x, dropped.Slot.Optic);
            Assert.AreEqual(0.05f, dropped.Slot.RailPos, 1e-4f);
            var back = DroppedWeapon.StateFrom(dropped);
            Assert.AreEqual(rifle, back.Item);
            Assert.AreEqual(Optic.Scope4x, back.Optic);
        }

        [UnityTest]
        public IEnumerator ReleaseInAir_DroppedWeaponCarriesItem()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            var rifle = Loadout.Item(WeaponId.Rifle);
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(1.5f);
            var dropped = FindDropped(WeaponId.Rifle);
            Assert.AreEqual(rifle, dropped.Item);
            Assert.AreSame(dropped, DroppedWeapon.Find(rifle));

            Avatar.RightHand.position = dropped.View.GripPoint.position;
            Hands.GripPressed(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(rifle, Loadout.Inventory.Sole);
        }

        [UnityTest]
        public IEnumerator PickUpByBarrel_HangsFromHand()
        {
            yield return Stand();
            Loadout.Equip(WeaponId.Rifle, HandSide.Right);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(1.5f);
            var dropped = FindDropped(WeaponId.Rifle);
            Avatar.LeftHand.position = dropped.View.BarrelZone.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.SoleModel);
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().BarrelHand);
            Assert.IsNull(Loadout.HeldGrip().GripHand);
        }

        [UnityTest]
        public IEnumerator LongGunReleasedAtThigh_Drops()
        {
            yield return Stand();
            Loadout.Equip(WeaponId.Shotgun, HandSide.Right);
            yield return null;
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsNull(Loadout.Loadout.Value.FindModel(WeaponId.Shotgun), "au sol : sortie de l'état partagé");
            Assert.IsNotNull(FindDropped(WeaponId.Shotgun));
        }

        [UnityTest]
        public IEnumerator HeldWeapon_IsBlockedByWall()
        {
            yield return Stand();
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.name = "Wall";
            _wall.transform.position = new Vector3(0f, 1.5f, 0.95f);   // face avant à z = 0,7
            _wall.transform.localScale = new Vector3(4f, 3f, 0.5f);
            Physics.SyncTransforms();
            Loadout.Equip(WeaponId.Rifle, HandSide.Right);
            yield return null; yield return null;

            var view = Rig.Current;
            Assert.IsTrue(Rig.InWallContact, "contact détecté");
            Assert.Greater(Rig.WallPush, 0.1f, "la bouche (z = 1,1 sans mur) est repoussée");
            var wallCol = _wall.GetComponent<Collider>();
            foreach (var body in view.transform.Find("Body").GetComponents<BoxCollider>())
                Assert.IsFalse(Physics.ComputePenetration(body, view.transform.position, view.transform.rotation,
                    wallCol, _wall.transform.position, _wall.transform.rotation, out _, out var d) && d > 0.005f, "plus d'enfoncement");

            Object.Destroy(_wall); _wall = null;
            yield return null; yield return null;
            Assert.IsFalse(Rig.InWallContact);
            Assert.Greater(Rig.Current.Muzzle.position.z, 1f, "revient dans la main sans mur");
        }

        static Bounds Part(Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); return b; }

        /// <summary>E12 : l'enveloppe épouse l'arme ; un obstacle dans le vide sous le canon ne la repousse plus.</summary>
        [UnityTest]
        public IEnumerator HeldWeapon_Hull_IgnoresObstacleInTheEmptyCorner()
        {
            yield return Stand();
            Rig.Prefabs[(int)WeaponId.Rifle].BodyParts = new[]
            {
                Part(new Vector3(-0.015f, 0.03f, 0f), new Vector3(0.015f, 0.08f, 0.8f)),     // canon
                Part(new Vector3(-0.015f, -0.1f, -0.03f), new Vector3(0.015f, 0f, 0.03f)),  // poignée
            };
            Loadout.Equip(WeaponId.Rifle, HandSide.Right);
            yield return null; yield return null;
            var view = Rig.Current;
            var body = view.transform.Find("Body").GetComponents<BoxCollider>();
            Assert.AreEqual(2, body.Length, "un pavé par élément");
            Assert.Greater(WeaponDisplay.SurfaceDistance(body, view.transform.TransformPoint(new Vector3(0f, -0.07f, 0.5f))),
                GripModel.ContactTolerance, "on n'attrape pas l'arme dans le vide");

            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.name = "Block";
            _wall.transform.SetPositionAndRotation(view.transform.TransformPoint(new Vector3(0f, -0.03f, 0.5f)), view.transform.rotation);
            _wall.transform.localScale = Vector3.one * 0.02f;
            Physics.SyncTransforms();
            yield return null; yield return null;
            Assert.IsFalse(Rig.InWallContact, "rien ne touche : le vide sous le canon ne bute pas");

            _wall.transform.position = view.transform.TransformPoint(new Vector3(0f, 0.05f, 0.5f));
            Physics.SyncTransforms();
            yield return null; yield return null;
            Assert.IsTrue(Rig.InWallContact, "le canon, lui, bute");

            // Témoin : l'ancien pavé unique butait sur le même obstacle sous le canon.
            _wall.transform.position = view.transform.TransformPoint(new Vector3(0f, -0.03f, 0.5f));
            view.BodyParts = null;
            WeaponDisplay.EnsureBody(view, true);
            Physics.SyncTransforms();
            yield return null; yield return null;
            Assert.IsTrue(Rig.InWallContact, "pavé unique : contact dans le vide");
        }

        // --- Une arme dans chaque main ---

        static readonly Vector3 LeftRest = new Vector3(-0.2f, 1.2f, 0.3f), RightRest = new Vector3(0.2f, 1.2f, 0.3f);

        /// <summary>Main gauche à la cuisse (pistolet), main droite par-dessus l'épaule (fusil), puis mains devant.</summary>
        IEnumerator DrawBoth()
        {
            Avatar.LeftHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            Hands.GripPressed(HandSide.Left);
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.BackRight);
            Hands.GripPressed(HandSide.Right);
            Avatar.LeftHand.position = LeftRest;
            Avatar.RightHand.position = RightRest;
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator TwoWeapons_DrawBoth_BothShown()
        {
            yield return Stand();
            yield return DrawBoth();
            Assert.AreEqual(Loadout.Item(WeaponId.Pistol), Loadout.Inventory.InHand(HandSide.Left));
            Assert.AreEqual(Loadout.Item(WeaponId.Rifle), Loadout.Inventory.InHand(HandSide.Right));
            Assert.AreEqual(2, Rig.Views.Count);
            var pistol = Rig.ViewIn(HandSide.Left);
            var rifle = Rig.ViewIn(HandSide.Right);
            Assert.AreEqual(WeaponId.Pistol, pistol.Id);
            Assert.AreEqual(WeaponId.Rifle, rifle.Id);
            Assert.IsTrue(pistol.gameObject.activeInHierarchy && rifle.gameObject.activeInHierarchy, "les deux affichées");
            Assert.Less(Vector3.Distance(pistol.GripPoint.position, Avatar.GripFrame(HandSide.Left).position), 0.01f);
            Assert.Less(Vector3.Distance(rifle.GripPoint.position, Avatar.GripFrame(HandSide.Right).position), 0.01f);
            Assert.IsNull(Holsters.ViewFor(WeaponId.Pistol), "étui de cuisse vide");
            Assert.IsNull(Holsters.ViewFor(WeaponId.Rifle), "dos droit vide");
            Assert.IsNull(Rig.Current, "deux armes : pas d'arme unique");
            Assert.AreSame(rifle, Rig.ViewOf(Loadout.Item(WeaponId.Rifle)));
        }

        [UnityTest]
        public IEnumerator TwoWeapons_ReleaseOne_OtherStays()
        {
            yield return Stand();
            yield return DrawBoth();
            var rifle = Rig.ViewIn(HandSide.Right);
            Hands.GripReleased(HandSide.Left);
            yield return null; yield return null;
            Assert.IsNotNull(FindDropped(WeaponId.Pistol), "pistolet lâché au sol");
            Assert.AreEqual(Loadout.Item(WeaponId.Rifle), Loadout.Inventory.InHand(HandSide.Right));
            Assert.AreSame(rifle, Rig.ViewIn(HandSide.Right), "même vue, pas recréée");
            Assert.AreSame(rifle, Rig.Current);
            Assert.AreEqual(HandSide.Right, Loadout.Held.For(Loadout.Item(WeaponId.Rifle)).GripHand);
        }

        [UnityTest]
        public IEnumerator TwoWeapons_NoFreeHand_PickUpAndDrawRefused()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Sniper, HandSide.Right));
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(0.5f);
            var sniper = FindDropped(WeaponId.Sniper);
            Assert.IsNotNull(sniper);
            yield return DrawBoth();
            Assert.IsFalse(Loadout.PickUp(sniper, HandSide.Right, GripPart.Grip), "main droite prise");
            Assert.IsFalse(Loadout.PickUp(sniper, HandSide.Left, GripPart.Grip), "main gauche prise");
            Assert.IsFalse(Loadout.HandFree(HandSide.Left));
            Hands.GripReleased(HandSide.Left);
            yield return null;
            Assert.IsTrue(Loadout.HandFree(HandSide.Left));
            Assert.IsFalse(Loadout.Equip(Loadout.Item(WeaponId.Rifle), HandSide.Left), "déjà tenue");
            Assert.IsFalse(Loadout.Draw(WeaponLocation.BackRight, HandSide.Right), "étui vide, main prise");
        }

        [UnityTest]
        public IEnumerator ReleaseEmptyHand_OtherWeaponUntouched()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null;
            var view = Rig.Current;
            Avatar.LeftHand.position = new Vector3(-1f, 1.2f, 0.3f);
            Hands.GripPressed(HandSide.Left);
            Hands.GripReleased(HandSide.Left);
            yield return null; yield return null;
            Assert.AreSame(view, Rig.Current);
            Assert.AreEqual(Loadout.Item(WeaponId.Rifle), Loadout.Inventory.InHand(HandSide.Right));
            Assert.AreEqual(HandSide.Right, Loadout.Held.For(Loadout.Item(WeaponId.Rifle)).GripHand);
        }

        [UnityTest]
        public IEnumerator Handoff_MovesPrincipal_KeepsView()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            var view = Rig.Current;
            var rifle = Loadout.Item(WeaponId.Rifle);
            Avatar.LeftHand.position = view.BarrelPoint.position;
            Hands.GripPressed(HandSide.Left);
            Assert.IsTrue(Loadout.Held.For(rifle).TwoHanded, "canon pris par la main gauche");
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(rifle, Loadout.Inventory.InHand(HandSide.Left), "la main du canon porte l'arme");
            Assert.AreEqual(WeaponLocation.HandLeft, Loadout.Loadout.Value.Location(rifle));
            Assert.AreSame(view, Rig.Current, "même vue");
            Assert.IsTrue(view.gameObject.activeInHierarchy);
            Assert.AreSame(view, Rig.ViewIn(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator TrackingLost_OneHand_OnlyThatWeaponStowed()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null;
            Rig.OnTrackingLost(HandSide.Left);
            yield return null; yield return null;
            Assert.AreEqual(WeaponLocation.Thigh, Loadout.Loadout.Value.Location(WeaponId.Pistol), "rangé, pas lâché");
            Assert.IsNull(FindDropped(WeaponId.Pistol));
            Assert.AreEqual(Loadout.Item(WeaponId.Rifle), Loadout.Inventory.InHand(HandSide.Right));
            Assert.AreEqual(1, Rig.Views.Count);
        }

        [UnityTest]
        public IEnumerator TrackingLost_BothHands_BothStowed()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null;
            Rig.OnTrackingLost(HandSide.Left);
            Rig.OnTrackingLost(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(0, Loadout.Inventory.Held.Count);
            Assert.AreEqual(0, Loadout.Held.Items.Count);
            Assert.AreEqual(WeaponLocation.Thigh, Loadout.Loadout.Value.Location(WeaponId.Pistol));
            Assert.AreEqual(WeaponLocation.BackRight, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            Assert.AreEqual(0, Rig.Views.Count);
        }

        [UnityTest]
        public IEnumerator HolsterEach_IntoItsHolster()
        {
            yield return Stand();
            yield return DrawBoth();
            Avatar.LeftHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            yield return null;
            Hands.GripReleased(HandSide.Left);
            yield return null;
            Assert.AreEqual(WeaponLocation.Thigh, Loadout.Loadout.Value.Location(WeaponId.Pistol));
            Assert.AreEqual(Loadout.Item(WeaponId.Rifle), Loadout.Inventory.InHand(HandSide.Right), "le fusil reste en main");
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.BackRight);
            yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponLocation.BackRight, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            Assert.IsNull(FindDropped(WeaponId.Pistol));
            Assert.IsNull(FindDropped(WeaponId.Rifle));
        }
    }
}
