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
        public IEnumerator AwayFromScreen_NoLaser_ShotFiresNormally()
        {
            yield return Ready();
            yield return AimAt(new Vector3(3f, 1.4f, 2f));
            Assert.IsFalse(Pointer.LaserVisible);
            Assert.IsFalse(Pointer.ConsumeTrigger(true), "tir normal");
        }

        [UnityTest]
        public IEnumerator Unarmed_NoLaser()
        {
            yield return Ready(armed: false);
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
