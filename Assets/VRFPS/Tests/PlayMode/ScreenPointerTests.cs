using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Écran des scores : bouton « Menu » cliqué en tirant dessus, laser sur l'écran, aucune balle dépensée.</summary>
    public class ScreenPointerTests : NetcodeIntegrationTest
    {
        public ScreenPointerTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _screen, _settingsPrefab;
        ScreenButton _button;
        PointerScreen _pointerScreen;
        SessionSettings _hostSettings;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            _settingsPrefab = CreateNetworkObjectPrefab("SessionSettings");
            _settingsPrefab.AddComponent<SessionSettings>();
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            foreach (var m in Object.FindObjectsByType<MenuTablet>(FindObjectsInactive.Include)) Object.Destroy(m.gameObject);
            Object.Destroy(_templates);
            if (_screen) Object.Destroy(_screen);
            HolsterRig.DeleteSavedPersonal(); // ne pas rendre gauchers les joueurs des tests suivants
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        ScreenPointer Pointer => HostObj.GetComponent<ScreenPointer>();
        PlayerAvatar Avatar => HostObj.GetComponent<PlayerAvatar>();

        /// <summary>Écran face au joueur à 2 m, bouton « Menu » en bas à droite.</summary>
        IEnumerator Ready(bool armed = true)
        {
            _screen = new GameObject("TestScreen");
            _screen.transform.SetPositionAndRotation(new Vector3(0f, 1.4f, 2f), Quaternion.identity);
            _pointerScreen = _screen.AddComponent<PointerScreen>();
            _pointerScreen.Size = new Vector2(0.7f, 0.35f);
            var b = new GameObject("MenuButton");
            b.transform.SetParent(_screen.transform, false);
            b.transform.localPosition = new Vector3(0.26f, -0.125f, -0.003f);
            _button = b.AddComponent<ScreenButton>();
            _button.Size = new Vector2(0.13f, 0.06f);
            _button.Action = ScreenAction.OpenMenu;
            _pointerScreen.HideWhenMenu = new[] { b };
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.25f, 1.1f, 0.1f), Quaternion.identity);
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.3f, 0.3f), Quaternion.identity);
            if (armed)
            {
                var loadout = HostObj.GetComponent<PlayerLoadout>();
                Assert.IsTrue(loadout.Equip(loadout.Inventory.FindModel(WeaponId.Pistol).Value, HandSide.Right));
            }
            yield return null; yield return null;
        }

        /// <summary>Tourne la main pour que le canon vise ce point.</summary>
        IEnumerator AimAt(Vector3 target)
        {
            var rig = HostObj.GetComponent<WeaponRig>();
            for (int i = 0; i < 90; i++) // l'arme suit la main avec un temps de retard : on corrige jusqu'à viser juste
            {
                var muzzle = rig.Current.Muzzle;
                var want = target - muzzle.position;
                if (Vector3.Angle(muzzle.forward, want) < 0.3f) break;
                Avatar.RightHand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(muzzle.forward, want), 0.5f)
                    * Avatar.RightHand.rotation;
                yield return null;
            }
            yield return null;
            Assert.Less(Vector3.Angle(rig.Current.Muzzle.forward, target - rig.Current.Muzzle.position), 0.6f, "visée du test");
        }

        [UnityTest]
        public IEnumerator OnMenuButton_LaserShown_ShotOpensMenu()
        {
            yield return Ready();
            yield return AimAt(_button.transform.position);
            Assert.AreSame(_button, Pointer.Button, "bouton visé");
            Assert.IsTrue(Pointer.LaserVisible, "laser sur l'écran");
            Assert.Less(Vector3.Distance(Pointer.Point, _button.transform.position), 0.02f, "le point montre où l'on vise");
            Assert.IsTrue(Pointer.ConsumeTrigger(true), "la gâchette clique au lieu de tirer : aucune balle");
            var menu = HostObj.GetComponent<MenuHands>();
            Assert.IsTrue(menu.Tablet.IsOpen, "le menu s'ouvre");
            Assert.AreSame(_screen.transform, menu.Tablet.transform.parent, "à la place de l'écran des scores");
            Assert.Less(Vector3.Distance(_screen.transform.position, menu.Tablet.transform.position), 0.01f);
            Assert.Less(Vector3.Angle(_screen.transform.forward, menu.Tablet.transform.forward), 0.1f);
            Assert.That(menu.Tablet.transform.lossyScale.y * MenuTablet.Height, Is.InRange(0.3f, 0.35f), "occupe la hauteur de l'écran");
            Assert.IsFalse(_button.gameObject.activeSelf, "le score et son bouton laissent la place");
            Assert.IsTrue(Pointer.ConsumeTrigger(true), "gâchette gardée : avalée");
            Pointer.ConsumeTrigger(false);
            Pointer.ConsumeTrigger(true);
            Assert.IsTrue(menu.Tablet.IsOpen, "un second tir ne le referme pas");
        }

        [UnityTest]
        public IEnumerator OnScreenOffButton_ShotSwallowed_NothingOpens()
        {
            yield return Ready();
            yield return AimAt(_screen.transform.TransformPoint(new Vector3(-0.25f, 0.1f, 0f)));
            Assert.IsNull(Pointer.Button);
            Assert.IsTrue(Pointer.LaserVisible);
            Assert.IsTrue(Pointer.ConsumeTrigger(true), "on ne tire pas sur l'écran");
            Assert.IsFalse(HostObj.GetComponent<MenuHands>().Tablet.IsOpen);
        }

        [UnityTest]
        public IEnumerator Unarmed_HandLaser_ClicksMenuButton()
        {
            yield return Ready(armed: false);
            AimHand(HandSide.Right, _button.transform.position);
            yield return null;
            Assert.AreSame(_button, Pointer.Button);
            Assert.IsTrue(Pointer.LaserVisible, "laser de la main vide");
            Assert.IsTrue(Pointer.ConsumeTrigger(true));
            Assert.IsTrue(HostObj.GetComponent<MenuHands>().Tablet.IsOpen);
        }

        [UnityTest]
        public IEnumerator AwayFromScreen_NoLaser_ShotFiresNormally()
        {
            yield return Ready();
            yield return AimAt(new Vector3(3f, 1.4f, 2f));
            Assert.IsFalse(Pointer.LaserVisible);
            Assert.IsFalse(Pointer.ConsumeTrigger(true), "tir normal");
        }

        [UnityTest]
        public IEnumerator Unarmed_AimingAway_NoLaser()
        {
            yield return Ready(armed: false);
            AimHand(HandSide.Right, new Vector3(3f, 1.4f, -2f));
            yield return null;
            Assert.IsFalse(Pointer.LaserVisible);
            Assert.IsFalse(Pointer.ConsumeTrigger(true));
        }

        static readonly TabletButton ObjetsTab = new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Objets);

        MenuTablet OpenFloating()
        {
            var hands = HostObj.GetComponent<MenuHands>();
            hands.Open();
            return hands.Tablet;
        }

        /// <summary>Tourne la main vide pour que son laser vise ce point.</summary>
        void AimHand(HandSide side, Vector3 target)
        {
            var hand = Avatar.Hand(side);
            hand.rotation = Quaternion.LookRotation(target - hand.position) * Quaternion.Inverse(ScreenPointer.HandLaserTilt);
        }

        [UnityTest]
        public IEnumerator EmptyHand_AimsFloatingTablet_TriggerPresses()
        {
            yield return Ready(armed: false);
            var tablet = OpenFloating();
            yield return null;
            Assert.AreEqual(HandSide.Right, Pointer.LaserHand, "main forte par défaut : la droite");
            AimHand(HandSide.Right, tablet.ButtonCenter(ObjetsTab));
            yield return null;
            Assert.IsTrue(Pointer.LaserVisible, "laser sur la tablette");
            Assert.AreSame(tablet, Pointer.Menu);
            Assert.IsNull(Pointer.Screen, "la tablette, plus proche que l'écran des scores, gagne");
            Assert.IsTrue(Pointer.ConsumeTrigger(true));
            Assert.AreEqual(MenuPage.Objets, tablet.Model.Page, "la gâchette valide");
        }

        [UnityTest]
        public IEnumerator Weapon_AimsFloatingTablet_TriggerPresses_NoShot()
        {
            yield return Ready();
            var tablet = OpenFloating();
            tablet.transform.position += Vector3.forward; // le canon de l'avatar de test dépasse 45 cm : on la recule
            yield return null;
            yield return AimAt(tablet.ButtonCenter(ObjetsTab));
            Assert.AreSame(tablet, Pointer.Menu);
            Assert.IsTrue(Pointer.ConsumeTrigger(true), "la gâchette clique au lieu de tirer");
            Assert.AreEqual(MenuPage.Objets, tablet.Model.Page);
        }

        [UnityTest]
        public IEnumerator HeldTrigger_ArrivingOnButton_NoClickUntilReleased()
        {
            yield return Ready(armed: false);
            var tablet = OpenFloating();
            yield return null;
            AimHand(HandSide.Right, tablet.transform.position + Vector3.up);
            Assert.IsFalse(Pointer.ConsumeTrigger(true), "à côté : rien");
            AimHand(HandSide.Right, tablet.ButtonCenter(ObjetsTab));
            Assert.IsTrue(Pointer.ConsumeTrigger(true));
            Assert.AreEqual(MenuPage.Partie, tablet.Model.Page, "gâchette déjà gardée : pas de clic");
            Pointer.ConsumeTrigger(false);
            Pointer.ConsumeTrigger(true);
            Assert.AreEqual(MenuPage.Objets, tablet.Model.Page);
        }

        [UnityTest]
        public IEnumerator LeftHanded_EmptyHands_LaserFromLeftHand()
        {
            yield return Ready(armed: false);
            HostObj.GetComponent<HolsterRig>().SetLeftHanded(true);
            var tablet = OpenFloating();
            yield return null;
            Assert.AreEqual(HandSide.Left, Pointer.LaserHand);
            AimHand(HandSide.Left, tablet.ButtonCenter(ObjetsTab));
            Assert.IsTrue(Pointer.ConsumeTrigger(true));
            Assert.AreEqual(MenuPage.Objets, tablet.Model.Page);
        }

        [UnityTest]
        public IEnumerator StrongHandHoldsShell_NoLaser()
        {
            yield return Ready(armed: false);
            var tablet = OpenFloating();
            yield return null;
            AimHand(HandSide.Right, tablet.ButtonCenter(ObjetsTab));
            Assert.IsTrue(HostObj.GetComponent<PlayerMagazines>().Mirror.TakeShell(HandSide.Right));
            Assert.IsNull(Pointer.LaserHand, "main forte occupée");
            Assert.IsFalse(Pointer.ConsumeTrigger(true));
            Assert.AreEqual(MenuPage.Partie, tablet.Model.Page);
        }

        [UnityTest]
        public IEnumerator TwoWeapons_NoLaser_TriggerFires()
        {
            yield return Ready(armed: false);
            var loadout = HostObj.GetComponent<PlayerLoadout>();
            Assert.IsTrue(loadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(loadout.Equip(WeaponId.Rifle, HandSide.Right));
            var tablet = OpenFloating();
            yield return null; yield return null;
            AimHand(HandSide.Right, tablet.ButtonCenter(ObjetsTab));
            AimHand(HandSide.Left, tablet.ButtonCenter(ObjetsTab));
            yield return null;
            Assert.IsNull(Pointer.LaserHand, "deux armes en main : pas de main pour le laser");
            Assert.IsFalse(Pointer.LaserVisible, "pas de laser");
            Assert.IsFalse(Pointer.ConsumeTrigger(true), "la gâchette n'est pas avalée");
            Pointer.ConsumeTrigger(false);
            var mags = HostObj.GetComponent<PlayerMagazines>();
            var rifle = loadout.Loadout.Value.InHand(HandSide.Right).Value;
            int before = mags.View(rifle).Magazine;
            HostObj.GetComponent<WeaponFiring>().OwnerTick(h => h == HandSide.Right, Time.time);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(before - 1, mags.View(rifle).Magazine, "la gâchette tire normalement");
            Assert.AreEqual(MenuPage.Partie, tablet.Model.Page, "aucun clic sur la tablette");
        }

        [UnityTest]
        public IEnumerator ClosedTablet_NotAimed()
        {
            yield return Ready(armed: false);
            var tablet = OpenFloating();
            yield return null;
            var at = tablet.ButtonCenter(ObjetsTab);
            tablet.Close();
            AimHand(HandSide.Right, at);
            yield return null;
            Assert.IsFalse(Pointer.LaserVisible);
            Assert.IsFalse(Pointer.ConsumeTrigger(true));
        }

        IEnumerator ShootAt(TabletButton b, MenuTablet t)
        {
            yield return AimAt(t.ButtonCenter(b));
            Assert.IsTrue(Pointer.ConsumeTrigger(true), b.Kind + " visé");
            Pointer.ConsumeTrigger(false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MenuOnScreen_ShotsChangeSettings_XGivesBackTheScore()
        {
            var obj = SpawnObject(_settingsPrefab, m_ServerNetworkManager);
            _hostSettings = obj.GetComponent<SessionSettings>();
            yield return Ready();
            yield return AimAt(_button.transform.position);
            Pointer.ConsumeTrigger(true);
            Pointer.ConsumeTrigger(false);
            var tablet = HostObj.GetComponent<MenuHands>().Tablet;
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(tablet.IsOpen, "écran à 2 m : pas de fermeture parce qu'on s'en éloigne");
            yield return ShootAt(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Objets), tablet);
            Assert.AreEqual(MenuPage.Objets, tablet.Model.Page);
            int row = System.Linq.Enumerable.ToList(TabletMenuModel.RowsOf(MenuPage.Objets)).IndexOf(SettingId.Casings);
            yield return ShootAt(new TabletButton(TabletButtonKind.Plus, row), tablet);
            Assert.AreEqual(SessionValues.Defaults.Get(SettingId.Casings) + 1, _hostSettings.Values.Get(SettingId.Casings), "réglé au tir");
            yield return ShootAt(new TabletButton(TabletButtonKind.Close, 0), tablet);
            yield return null;
            Assert.IsFalse(tablet.IsOpen, "X referme");
            Assert.IsTrue(_button.gameObject.activeSelf, "le score revient");
            Assert.IsNull(tablet.transform.parent, "la tablette quitte l'écran");
        }
    }
}
