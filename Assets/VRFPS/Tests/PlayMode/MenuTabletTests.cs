using System.Collections;
using System.Linq;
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
    /// <summary>Menu ≡ : tablette flottante devant la tête, visée au laser (main forte, ou canon de l'arme), gâchette pour valider.</summary>
    public class MenuTabletTests : NetcodeIntegrationTest
    {
        public MenuTabletTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _settingsPrefab;
        SessionSettings _hostSettings, _clientSettings;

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

        protected override void OnNewClientCreated(NetworkManager networkManager)
        {
            TestNetwork.Follow(m_ServerNetworkManager, networkManager);
            base.OnNewClientCreated(networkManager);
        }

        protected override IEnumerator OnSetup()
        {
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            foreach (var m in Object.FindObjectsByType<MenuTablet>(FindObjectsInactive.Include)) Object.Destroy(m.gameObject);
            Object.Destroy(_templates);
            HolsterRig.DeleteSavedPersonal(); // ne pas rendre gauchers les joueurs des tests suivants
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        GameObject ClientObj => m_PlayerNetworkObjects[ClientId][ClientId].gameObject;

        IEnumerator Ready()
        {
            var obj = SpawnObject(_settingsPrefab, m_ServerNetworkManager);
            _hostSettings = obj.GetComponent<SessionSettings>();
            ulong id = obj.GetComponent<NetworkObject>().NetworkObjectId;
            yield return WaitForConditionOrTimeOut(() => m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects.ContainsKey(id));
            _clientSettings = m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[id].GetComponent<SessionSettings>();
            foreach (var p in new[] { HostObj, ClientObj }) Stand(p.GetComponent<PlayerAvatar>());
            yield return null; yield return null;
        }

        static void Stand(PlayerAvatar a)
        {
            a.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            a.LeftHand.SetPositionAndRotation(new Vector3(-0.25f, 1.1f, 0.1f), Quaternion.identity);
            a.RightHand.SetPositionAndRotation(new Vector3(0.25f, 1.1f, 0.1f), Quaternion.identity);
        }

        /// <summary>Tourne la main du laser (main forte sans arme) pour qu'elle vise ce bouton.</summary>
        static void Aim(GameObject player, TabletButton b)
        {
            var pointer = player.GetComponent<ScreenPointer>();
            Assert.IsTrue(pointer.LaserHand.HasValue, "main du laser libre");
            var hand = player.GetComponent<PlayerAvatar>().Hand(pointer.LaserHand.Value);
            var target = player.GetComponent<MenuHands>().Tablet.ButtonCenter(b);
            hand.rotation = Quaternion.LookRotation(target - hand.position) * Quaternion.Inverse(ScreenPointer.HandLaserTilt);
        }

        /// <summary>Vise ce bouton au laser et donne un coup de gâchette.</summary>
        static IEnumerator Press(GameObject player, TabletButton b)
        {
            // D'une page à l'autre, on repasse par l'écran de départ.
            if (b.Kind == TabletButtonKind.Tab && !player.GetComponent<MenuHands>().Tablet.Model.AtHome) yield return Press(player, new TabletButton(TabletButtonKind.Home, 0));
            Aim(player, b);
            yield return null;
            var pointer = player.GetComponent<ScreenPointer>();
            Assert.IsTrue(pointer.ConsumeTrigger(true), b.Kind + " visé");
            pointer.ConsumeTrigger(false);
            yield return null;
        }

        static int RowOf(SettingId id, MenuPage page) => TabletMenuModel.RowsOf(page).ToList().IndexOf(id);
        static TabletButton Tab(MenuPage p) => new TabletButton(TabletButtonKind.Tab, (int)p);
        static TabletButton Plus(SettingId id, MenuPage p) => new TabletButton(TabletButtonKind.Plus, RowOf(id, p));

        [UnityTest]
        public IEnumerator Menu_OpensInFrontOfHead()
        {
            yield return Ready();
            var hands = HostObj.GetComponent<MenuHands>();
            var head = HostObj.GetComponent<PlayerAvatar>().Head;
            hands.Toggle();
            yield return null;
            Assert.IsTrue(hands.Tablet.IsOpen);
            var t = hands.Tablet.transform;
            var flat = t.position - head.position;
            Assert.AreEqual(0f, flat.y, 0.01f, "hauteur de la tête");
            flat.y = 0f;
            Assert.AreEqual(MenuHands.OpenDistance, flat.magnitude, 0.01f);
            Assert.Less(Vector3.Angle(t.forward, Vector3.forward), 1f, "face au joueur");
            var before = t.position;
            head.rotation = Quaternion.Euler(0f, 70f, 0f);
            yield return null;
            Assert.Less(Vector3.Distance(before, t.position), 1e-4f, "fixe dans le monde");
            hands.Toggle();
            Assert.IsFalse(hands.Tablet.IsOpen, "≡ referme");
        }

        [UnityTest]
        public IEnumerator Page_GrowsFromItsButton_AndGoesBackIntoIt()
        {
            yield return Ready();
            var tablet = OpenHost();
            Transform home = tablet.transform.Find("Window/Home"), page = tablet.transform.Find("Window/Page");
            Assert.IsTrue(home.gameObject.activeSelf && !page.gameObject.activeSelf, "s'ouvre sur l'écran de départ");
            var card = tablet.transform.InverseTransformPoint(tablet.ButtonCenter(Tab(MenuPage.Objets)));
            yield return Press(HostObj, Tab(MenuPage.Objets));
            yield return WaitForConditionOrTimeOut(() => page.gameObject.activeSelf);
            Assert.Less(page.localScale.x, 0.95f, "encore petite");
            Assert.Greater(Vector2.Dot(page.localPosition, card), 0f, "elle sort de son bouton");
            yield return WaitForConditionOrTimeOut(() => page.localScale.x > 0.999f);
            Assert.Less(page.localPosition.magnitude, 1e-3f);
            Assert.IsFalse(home.gameObject.activeSelf);
            yield return Press(HostObj, new TabletButton(TabletButtonKind.Home, 0));
            yield return WaitForConditionOrTimeOut(() => home.gameObject.activeSelf && Mathf.Abs(home.localScale.x - 1f) < 1e-3f);
            Assert.IsFalse(page.gameObject.activeSelf);
            Assert.IsFalse(tablet.TryHit(tablet.ButtonCenter(new TabletButton(TabletButtonKind.Plus, 6)), out var hit, out _) && hit.Kind == TabletButtonKind.Plus, "lignes de la page hors d'atteinte");
        }

        MenuTablet OpenHost()
        {
            var hands = HostObj.GetComponent<MenuHands>();
            hands.Toggle();
            return hands.Tablet;
        }

        [UnityTest]
        public IEnumerator Menu_ClosesWhenWalkingAway()
        {
            yield return Ready();
            var hands = HostObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            HostObj.GetComponent<PlayerAvatar>().Head.position += new Vector3(0f, 0f, -1.6f - MenuHands.OpenDistance);
            yield return null; yield return null;
            Assert.IsFalse(hands.Tablet.IsOpen);
        }

        [UnityTest]
        public IEnumerator Laser_Plus_ChangesSettingOnHost()
        {
            yield return Ready();
            var hands = HostObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            yield return Press(HostObj, Tab(MenuPage.Objets));
            Assert.AreEqual(MenuPage.Objets, hands.Tablet.Model.Page);
            yield return Press(HostObj, Plus(SettingId.Casings, MenuPage.Objets));
            Assert.AreEqual(3, _hostSettings.Values.Get(SettingId.Casings), "45 s → 2 min");
            Assert.AreEqual("2 min", hands.Tablet.RowValueText(RowOf(SettingId.Casings, MenuPage.Objets)));
        }

        [UnityTest]
        public IEnumerator Laser_HeldTrigger_PressesOnce()
        {
            yield return Ready();
            var hands = HostObj.GetComponent<MenuHands>();
            var pointer = HostObj.GetComponent<ScreenPointer>();
            hands.Toggle();
            yield return null;
            yield return Press(HostObj, Tab(MenuPage.Objets));
            Aim(HostObj, Plus(SettingId.Casings, MenuPage.Objets));
            for (int i = 0; i < 30; i++) { pointer.ConsumeTrigger(true); yield return null; }
            Assert.AreEqual(3, _hostSettings.Values.Get(SettingId.Casings), "une seule pression");
            pointer.ConsumeTrigger(false);
            pointer.ConsumeTrigger(true);
            yield return null; yield return null;
            Assert.AreEqual(4, _hostSettings.Values.Get(SettingId.Casings), "relâcher puis appuyer : seconde pression");
        }

        [UnityTest]
        public IEnumerator Finger_NoLongerPresses()
        {
            yield return Ready();
            var hands = HostObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            var hand = HostObj.GetComponent<PlayerAvatar>().Hand(HandSide.Left);
            var target = hands.Tablet.ButtonCenter(Tab(MenuPage.Objets));
            // Bout de l'index de l'ancien toucher : 9 cm devant la paume ; on l'enfonce de 6 cm à 0 devant le bouton.
            var tip = new Vector3(0f, 0f, 0.09f);
            for (int i = 0; i <= 6; i++)
            {
                hand.position = target - hands.Tablet.transform.forward * (0.06f - 0.01f * i) - hand.rotation * tip;
                yield return null;
            }
            yield return null;
            Assert.AreEqual(MenuPage.Partie, hands.Tablet.Model.Page, "le doigt dans la tablette n'appuie plus");
        }

        [UnityTest]
        public IEnumerator Guest_Laser_SendsNothing()
        {
            yield return Ready();
            var hands = ClientObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            Assert.IsTrue(hands.Tablet.IsOpen);
            yield return Press(ClientObj, Tab(MenuPage.Objets));
            yield return Press(ClientObj, Plus(SettingId.Casings, MenuPage.Objets));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(SessionValues.Defaults.Get(SettingId.Casings), _hostSettings.Values.Get(SettingId.Casings));
            StringAssert.Contains("hôte seulement", hands.Tablet.HintText);
        }

        [UnityTest]
        public IEnumerator Menu_RefreshesOnRemoteChange()
        {
            yield return Ready();
            var hands = ClientObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            int row = RowOf(SettingId.Time, MenuPage.Partie);
            Assert.AreEqual("Après-midi", hands.Tablet.RowValueText(row));
            _hostSettings.Request(SettingId.Time, (int)DayPreset.Noon);
            yield return WaitForConditionOrTimeOut(() => hands.Tablet.RowValueText(row) == "Midi");
            Assert.AreEqual("Midi", hands.Tablet.RowValueText(row));
        }

        [UnityTest]
        public IEnumerator LeftHanded_RememberedForTheNextGame()
        {
            yield return Ready();
            Assert.AreNotEqual(HolsterRig.SavedHandednessKey, HolsterRig.HandednessKey, "les tests n'écrivent pas le réglage du joueur");
            ClientObj.GetComponent<HolsterRig>().SetLeftHanded(true);
            Assert.AreEqual(1, PlayerPrefs.GetInt(HolsterRig.HandednessKey, 0), "enregistré sur la machine");
            yield return CreateAndStartNewClient();
            var late = m_ClientNetworkManagers[m_ClientNetworkManagers.Length - 1];
            yield return WaitForConditionOrTimeOut(() => late.LocalClient != null && late.LocalClient.PlayerObject);
            Assert.IsTrue(late.LocalClient.PlayerObject.GetComponent<HolsterRig>().LeftHanded, "partie suivante : déjà gaucher");
        }

        [UnityTest]
        public IEnumerator Guest_LeftHanded_MovesTheirThighHolster()
        {
            yield return Ready();
            var hands = ClientObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            yield return Press(ClientObj, Tab(MenuPage.Joueur));
            yield return Press(ClientObj, Plus(SettingId.LeftHanded, MenuPage.Joueur));
            Assert.IsTrue(ClientObj.GetComponent<HolsterRig>().LeftHanded, "réglage personnel : l'invité le change");
            Assert.AreEqual(SessionRules.Format(SettingId.LeftHanded, 1), hands.Tablet.RowValueText(RowOf(SettingId.LeftHanded, MenuPage.Joueur)));
            StringAssert.DoesNotContain("hôte seulement", hands.Tablet.HintText);
            yield return Press(ClientObj, Tab(MenuPage.Equipement));
            StringAssert.DoesNotContain("hôte seulement", hands.Tablet.HintText, "page Équipement : réglages personnels aussi");
            var onHost = m_PlayerNetworkObjects[HostId][ClientId].GetComponent<HolsterRig>();
            yield return WaitForConditionOrTimeOut(() => onHost.LeftHanded);
            Assert.IsTrue(onHost.LeftHanded, "vu par les autres joueurs");
            var head = onHost.GetComponent<PlayerAvatar>().Head.position;
            var local = Quaternion.Inverse(onHost.BodyYaw) * (onHost.GrabPoint(WeaponLocation.Thigh) - head);
            Assert.Less(local.x, -0.1f, "étui à la cuisse gauche");
            Assert.AreEqual(SessionValues.Defaults, _hostSettings.Values, "pas un réglage de la partie");
        }

        [UnityTest]
        public IEnumerator Guest_BodySettings_MoveChestAndHolster_SeenAndRemembered()
        {
            yield return Ready();
            var onHost = m_PlayerNetworkObjects[HostId][ClientId];
            var chest = onHost.GetComponent<ChestRig>();
            var holsters = onHost.GetComponent<HolsterRig>();
            yield return WaitForConditionOrTimeOut(() => chest.PlateView);
            var head = onHost.GetComponent<PlayerAvatar>().Head;
            Vector3 Local(Vector3 p) => Quaternion.Inverse(holsters.BodyYaw) * (p - head.position);
            var plate0 = Local(chest.PlateView.position);
            var thigh0 = Local(holsters.GrabPoint(WeaponLocation.Thigh));

            var hands = ClientObj.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            yield return Press(ClientObj, Tab(MenuPage.Joueur));
            for (int i = 0; i < 2; i++) yield return Press(ClientObj, Plus(SettingId.ChestHeight, MenuPage.Joueur));
            yield return Press(ClientObj, Plus(SettingId.ChestDistance, MenuPage.Joueur));
            Assert.AreEqual("+4 cm", hands.Tablet.RowValueText(RowOf(SettingId.ChestHeight, MenuPage.Joueur)));
            yield return Press(ClientObj, Tab(MenuPage.Equipement));
            yield return Press(ClientObj, Plus(SettingId.ThighSide, MenuPage.Equipement));
            yield return Press(ClientObj, Plus(SettingId.BeltSide, MenuPage.Equipement));

            yield return WaitForConditionOrTimeOut(() => holsters.Fit.ThighSide > 0.205f && holsters.Fit.BeltSide > 0.185f);
            Assert.Greater(holsters.Fit.BeltSide, 0.185f, "cartouchière 1 cm plus écartée, vue par l'hôte");
            yield return null;
            var plate = Local(chest.PlateView.position);
            Assert.AreEqual(plate0.y + 0.04f, plate.y, 0.003f, "plastron 4 cm plus haut, vu par l'hôte");
            Assert.AreEqual(plate0.z + 0.02f, plate.z, 0.003f, "et 2 cm plus loin");
            Assert.AreEqual(thigh0.x + 0.01f, Local(holsters.GrabPoint(WeaponLocation.Thigh)).x, 0.002f, "étui 1 cm plus écarté");
            Assert.AreEqual(SessionValues.Defaults, _hostSettings.Values, "pas un réglage de la partie");
            Assert.AreEqual(SessionRules.Default(SettingId.ChestHeight) + 2, PlayerPrefs.GetInt(HolsterRig.PrefKey(SettingId.ChestHeight), -1),
                "gardé sur la machine");
        }
    }
}
