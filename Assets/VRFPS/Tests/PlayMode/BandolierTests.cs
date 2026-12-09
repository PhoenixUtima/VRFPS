using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Cartouchière en jeu (E8) : bande sur la hanche côté main faible, cartouches visibles ; la main y prend une
    /// cartouche (affichée tout de suite), la glisse dans la fenêtre de chargement du fusil à pompe tenu par l'autre main
    /// (entrée automatique à 4 cm), ou la relâche (rendue près de la bande, perdue ailleurs).
    /// </summary>
    public class BandolierTests : NetcodeIntegrationTest
    {
        public BandolierTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            PlayerMagazines.DefaultSettings = new AmmoSettings();
            HolsterRig.DeleteSavedPersonal(); // le test gaucher ne doit pas rendre gauchers les joueurs des tests suivants
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        PlayerMagazines Mags => HostObj.GetComponent<PlayerMagazines>();
        ShellBandolier Belt => HostObj.GetComponent<ShellBandolier>();
        ChestRig Chest => HostObj.GetComponent<ChestRig>();
        HolsterRig Holsters => HostObj.GetComponent<HolsterRig>();
        PlayerAvatar Avatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout Loadout => HostObj.GetComponent<PlayerLoadout>();
        WeaponRig Rig => HostObj.GetComponent<WeaponRig>();
        VRFPS.Player.HandInteraction Hands => HostObj.GetComponent<VRFPS.Player.HandInteraction>();
        ItemId Shotgun => Loadout.Carry(WeaponId.Shotgun);

        int ShownShells() => Belt.BeltView.Cast<Transform>().Count(t => t.name.StartsWith("Loop") && t.gameObject.activeSelf);

        IEnumerator Stand()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null; yield return null;
            Assert.IsNotNull(Belt.BeltView, "bande posée");
        }

        /// <summary>Main gauche sur la bande, gâchette latérale : une cartouche en main.</summary>
        IEnumerator TakeLeft()
        {
            Avatar.LeftHand.position = Belt.BeltView.position;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.IsTrue(Belt.Holds(HandSide.Left), "cartouche en main");
            yield return null; yield return null;
        }

        IEnumerator HoldShotgun(int tube)
        {
            Assert.IsTrue(Loadout.Equip(Shotgun, HandSide.Right));
            Mags.ServerForceState(Shotgun, tube, true);
            yield return null; yield return null;
        }

        IEnumerator NearLoadingPort()
        {
            var port = Rig.Current.LoadingPort;
            Avatar.LeftHand.position = port.position - port.up * 0.03f;
            for (int i = 0; i < 4; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator Belt_OnLeftHip_RightWhenLeftHanded()
        {
            yield return Stand();
            var local = Quaternion.Inverse(Holsters.BodyYaw) * (Belt.BeltView.position - Avatar.Head.position);
            Assert.Less(local.x, -0.1f, "droitier : hanche gauche");
            Assert.Less(local.y, -0.6f, "à la hanche");
            Holsters.SetLeftHanded(true);
            for (int i = 0; i < 4; i++) yield return null;
            local = Quaternion.Inverse(Holsters.BodyYaw) * (Belt.BeltView.position - Avatar.Head.position);
            Assert.Greater(local.x, 0.1f, "gaucher : hanche droite");
        }

        [UnityTest]
        public IEnumerator Belt_ShowsRemainingShells()
        {
            yield return Stand();
            Assert.AreEqual(8, ShownShells());
            yield return TakeLeft();
            Assert.AreEqual(7, ShownShells());
            Assert.AreEqual(7, Mags.Mirror.ChestShells);
        }

        [UnityTest]
        public IEnumerator Grab_AtBelt_ShellInHand_ShownAtOnce()
        {
            yield return Stand();
            Avatar.LeftHand.position = Belt.BeltView.position;
            Hands.GripPressed(HandSide.Left);
            Assert.IsTrue(Belt.Holds(HandSide.Left), "prise en attente : tout de suite");
            yield return null;
            Assert.IsTrue(Belt.HandShell(HandSide.Left) && Belt.HandShell(HandSide.Left).activeSelf, "cartouche visible dans la main");
            Assert.Less(Vector3.Distance(Belt.HandShell(HandSide.Left).transform.position, Avatar.LeftHand.position), 0.1f);
            Assert.IsFalse(Belt.Holds(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator ShellNearLoadingPort_EntersTube()
        {
            yield return Stand();
            yield return HoldShotgun(6);
            yield return TakeLeft();
            using var log = new PlayedLog();
            yield return NearLoadingPort();
            Assert.AreEqual(7, Mags.Mirror.Chamber(Shotgun).TubeRounds, "dans le tube");
            Assert.IsFalse(Belt.Holds(HandSide.Left), "main vide");
            Assert.IsNotNull(log.FirstTime(SoundId.ShellInsert), "son de la cartouche");
            Assert.AreEqual(7, Mags.Mirror.ChestShells);
        }

        [UnityTest]
        public IEnumerator Reloading_ShowsShellCounter_UntilStopped()
        {
            // Choix utilisateur 2026-12-09 : compteur du fusil à pompe pendant qu'on le recharge, qui disparaît après.
            yield return Stand();
            yield return HoldShotgun(5);
            var counter = HostObj.GetComponent<VRFPS.UI.ShellCounter>();
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(counter.Visible, "fusil tenu sans recharger : rien");
            yield return TakeLeft();
            yield return null;
            Assert.IsTrue(counter.Visible, "cartouche en main : compteur");
            int cap = MagazineLedger.TubeCapacity(WeaponId.Shotgun);
            Assert.AreEqual($"5/{cap} +1", counter.Shown);
            // Retour casque 2026-12-10 : petit écran fixé sur le flanc du fusil (côté tête), pas dans l'arme.
            var gun = Rig.Current.transform;
            Assert.IsTrue(counter.Screen && counter.Screen.IsChildOf(gun), "écran fixé sur le fusil");
            Assert.IsNotNull(counter.Screen.GetComponentInChildren<Renderer>(), "fond d'écran");
            var local = gun.InverseTransformPoint(counter.Screen.position);
            Assert.GreaterOrEqual(Mathf.Abs(local.x), VRFPS.UI.ShellCounter.SideOffset - 1e-4f, "hors de la boîte de culasse");
            float headSide = Vector3.Dot(Avatar.Head.position - counter.Screen.position, gun.right);
            Assert.AreEqual(Mathf.Sign(headSide), Mathf.Sign(local.x), "sur le flanc tourné vers la tête");
            Assert.Greater(Vector3.Dot(-counter.Screen.forward, Avatar.Head.position - counter.Screen.position), 0f, "face lisible");
            yield return NearLoadingPort();
            Assert.AreEqual($"6/{cap} +1", counter.Shown, "la cartouche entrée compte");
            Avatar.LeftHand.position = new Vector3(-0.4f, 1.0f, 0.1f);
            yield return null;
            Assert.IsTrue(counter.Visible, "juste après la dernière cartouche : encore là");
            yield return new WaitForSeconds(VRFPS.UI.ShellCounter.LingerSeconds + VRFPS.UI.HudFade.FadeSeconds + 0.2f);
            Assert.IsFalse(counter.Visible, "rechargement arrêté : disparu");
            Object.Destroy(counter.Screen.gameObject); // arme détruite avec l'écran dessus
            yield return null; yield return null;
            Assert.IsNotNull(counter.Screen, "écran refait");
        }

        [UnityTest]
        public IEnumerator ShellNearLoadingPort_TubeFull_StaysInHand()
        {
            yield return Stand();
            yield return HoldShotgun(7);
            yield return TakeLeft();
            using var log = new PlayedLog();
            yield return NearLoadingPort();
            Assert.AreEqual(7, Mags.Mirror.Chamber(Shotgun).TubeRounds);
            Assert.IsTrue(Belt.Holds(HandSide.Left), "tube plein : gardée");
            Assert.IsNull(log.FirstTime(SoundId.ShellInsert));
        }

        [UnityTest]
        public IEnumerator EmptyHandNearLoadingPort_NothingHappens()
        {
            yield return Stand();
            yield return HoldShotgun(6);
            yield return NearLoadingPort();
            Assert.AreEqual(6, Mags.Mirror.Chamber(Shotgun).TubeRounds);
            Assert.AreEqual(8, Mags.Mirror.ChestShells);
        }

        [UnityTest]
        public IEnumerator Release_NearBelt_Returns_Elsewhere_Lost()
        {
            yield return Stand();
            yield return TakeLeft();
            Hands.GripReleased(HandSide.Left);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(Belt.Holds(HandSide.Left));
            Assert.AreEqual(8, Mags.Mirror.ChestShells, "rendue sur la bande");
            yield return TakeLeft();
            Avatar.LeftHand.position += new Vector3(0.3f, 0.4f, 0.3f);
            yield return null;
            Hands.GripReleased(HandSide.Left);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(Belt.Holds(HandSide.Left));
            Assert.AreEqual(7, Mags.Mirror.ChestShells, "lâchée ailleurs : perdue");
            Assert.AreEqual(7, ShownShells());
        }

        [UnityTest]
        public IEnumerator ShellInHand_BlocksChestAndWeaponGrab()
        {
            yield return Stand();
            yield return HoldShotgun(6);
            yield return TakeLeft();
            var pouch = Chest.PouchView(AmmoType.Pistol9);
            Assert.IsNotNull(pouch);
            Assert.IsFalse(Chest.TryTake(HandSide.Left, pouch.position), "pas de chargeur");
            Avatar.LeftHand.position = Rig.Current.BarrelZone.bounds.center;
            yield return null;
            Assert.IsFalse(Rig.TryGrabWeapon(HandSide.Left), "pas d'arme");
            Assert.IsNull(Loadout.HeldGrip().BarrelHand);
            Assert.IsTrue(Belt.Holds(HandSide.Left), "cartouche gardée");
            Assert.IsFalse(Belt.TryTake(HandSide.Left, Belt.BeltView.position), "une seule par main");
        }

        /// <summary>Revue finale : une main qui tient une cartouche ne dégaine pas non plus (aucune autre prise).</summary>
        [UnityTest]
        public IEnumerator ShellInHand_CannotDrawFromHolster()
        {
            yield return Stand();
            yield return TakeLeft();
            Avatar.LeftHand.position = Holsters.GrabPoint(WeaponLocation.BackLeft);
            yield return null;
            Hands.GripPressed(HandSide.Left);
            yield return null; yield return null;
            Assert.IsFalse(Loadout.Hands.Value.Holds(HandSide.Left), "pas d'arme dans la main à la cartouche");
            Assert.IsTrue(Belt.Holds(HandSide.Left), "cartouche gardée");
        }

        [UnityTest]
        public IEnumerator Creative_BeltAlwaysFull()
        {
            Mags.ServerApplySettings(new AmmoSettings { Mode = GameMode.Creative });
            yield return Stand();
            yield return null; yield return null;
            Assert.AreEqual(8, ShownShells());
            yield return TakeLeft();
            Assert.AreEqual(8, ShownShells(), "créatif : toujours pleine");
            Avatar.LeftHand.position += new Vector3(0.3f, 0.4f, 0.3f);
            yield return null;
            Hands.GripReleased(HandSide.Left);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.AreEqual(8, ShownShells());
        }
    }
}
