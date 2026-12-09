using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Équivalent automatique du test Multiplayer Play Mode : un hôte, un client.</summary>
    public class TwoPlayerTests : NetcodeIntegrationTest
    {
        public TwoPlayerTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _targetPrefab;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
            TestTemplates.AddReflexGlass(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            _targetPrefab = CreateNetworkObjectPrefab("Target");
            _targetPrefab.AddComponent<Target>();
            var dropped = CreateNetworkObjectPrefab("DroppedWeapon");
            m_PlayerPrefab.GetComponent<PlayerLoadout>().DroppedPrefab = DroppedWeapon.Configure(dropped);
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            foreach (var go in GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Where(g => g.name == "Impact"))
                Object.Destroy(go);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        GameObject HostPlayerOnHost => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        GameObject HostPlayerOnClient => m_PlayerNetworkObjects[m_ClientNetworkManagers[0].LocalClientId][HostId].gameObject;

        [UnityTest]
        public IEnumerator EachPlayer_HasOwnItemIds()
        {
            var client = m_ClientNetworkManagers[0];
            ulong clientId = client.LocalClientId;
            var inv = m_PlayerNetworkObjects[clientId][clientId].GetComponent<PlayerLoadout>().Inventory;
            Assert.IsTrue(inv.All.All(i => i.CreatedFor(clientId) && i.Creator == ItemCreator.Owner), "numéros du client");
            CollectionAssert.AreEqual(new uint[] { 1, 2, 4 }, inv.All.Select(i => i.Serial).ToArray());
            var hostInv = HostPlayerOnHost.GetComponent<PlayerLoadout>().Inventory;
            Assert.IsTrue(hostInv.All.All(i => i.CreatedFor(HostId)), "numéros de l'hôte");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Remote_HolsterViews_FollowOwnerIds()
        {
            ulong clientId = m_ClientNetworkManagers[0].LocalClientId;
            var holsters = m_PlayerNetworkObjects[HostId][clientId].GetComponent<HolsterRig>();
            var rifle = WeaponInventory.StarterItem(clientId, WeaponId.Rifle);
            yield return WaitForConditionOrTimeOut(() => holsters.ShownCount == 3 && holsters.ViewFor(rifle));
            AssertOnTimeout("l'hôte n'affiche pas les armes rangées du client sous ses numéros");
            foreach (var model in new[] { WeaponId.Rifle, WeaponId.Sniper, WeaponId.Pistol })
            {
                var item = WeaponInventory.StarterItem(clientId, model);
                var view = holsters.ViewFor(item);
                Assert.IsNotNull(view, model.ToString());
                Assert.AreEqual(item, view.Item);
            }
            Assert.IsNull(holsters.ViewFor(WeaponInventory.StarterItem(clientId, WeaponId.Shotgun)), "pompe en réserve");
        }

        static void InvokeRpc(object target, string name, params object[] first)
        {
            var m = target.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var args = new object[m.GetParameters().Length];
            for (int i = 0; i < args.Length; i++) args[i] = i < first.Length ? first[i] : System.Type.Missing;
            m.Invoke(target, args);
        }

        IEnumerator HostHandsStill()
        {
            var avatar = HostPlayerOnHost.GetComponent<PlayerAvatar>();
            avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.25f, 1.25f, 0.35f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.25f, 1.25f, 0.35f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null;
        }

        static void AssertSamePose(WeaponView a, WeaponView b, string what)
        {
            Assert.IsNotNull(a, what + " (hôte)");
            Assert.IsNotNull(b, what + " (client)");
            Assert.AreEqual(a.Id, b.Id, what);
            Assert.Less(Vector3.Distance(a.transform.position, b.transform.position), 0.02f, what);
        }

        [UnityTest]
        public IEnumerator Client_SeesHostTwoWeapons()
        {
            yield return HostHandsStill();
            var hostLoadout = HostPlayerOnHost.GetComponent<PlayerLoadout>();
            Assert.IsTrue(hostLoadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(hostLoadout.Equip(WeaponId.Rifle, HandSide.Right));
            var seen = HostPlayerOnClient.GetComponent<WeaponRig>();
            yield return WaitForConditionOrTimeOut(() => seen.Views.Count == 2);
            AssertOnTimeout("le client ne voit pas les deux armes de l'hôte");
            yield return new WaitForSeconds(0.5f);
            var host = HostPlayerOnHost.GetComponent<WeaponRig>();
            AssertSamePose(host.ViewIn(HandSide.Left), seen.ViewIn(HandSide.Left), "pistolet main gauche");
            AssertSamePose(host.ViewIn(HandSide.Right), seen.ViewIn(HandSide.Right), "fusil main droite");
            Assert.AreEqual(WeaponId.Pistol, seen.ViewIn(HandSide.Left).Id);
        }

        [UnityTest]
        public IEnumerator Remote_SeesHandoff_SamePose()
        {
            yield return HostHandsStill();
            var hostLoadout = HostPlayerOnHost.GetComponent<PlayerLoadout>();
            var hostHands = HostPlayerOnHost.GetComponent<VRFPS.Player.HandInteraction>();
            var hostAvatar = HostPlayerOnHost.GetComponent<PlayerAvatar>();
            var host = HostPlayerOnHost.GetComponent<WeaponRig>();
            Assert.IsTrue(hostLoadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            hostAvatar.LeftHand.position = host.Current.BarrelPoint.position;
            hostHands.GripPressed(HandSide.Left);
            yield return null;
            hostHands.GripReleased(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponLocation.HandLeft, hostLoadout.Loadout.Value.Location(WeaponId.Rifle));
            var seen = HostPlayerOnClient.GetComponent<WeaponRig>();
            yield return WaitForConditionOrTimeOut(() => seen.ViewIn(HandSide.Left));
            AssertOnTimeout("le client ne voit pas le relais vers la main gauche");
            yield return new WaitForSeconds(0.5f);
            AssertSamePose(host.ViewIn(HandSide.Left), seen.ViewIn(HandSide.Left), "fusil tenu par le canon");
            Assert.IsTrue(seen.ViewIn(HandSide.Left).gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator Client_CannotFireOrReloadWithHostWeapon()
        {
            var hostLoadout = HostPlayerOnHost.GetComponent<PlayerLoadout>();
            Assert.IsTrue(hostLoadout.Equip(WeaponId.Rifle, HandSide.Right));
            var item = hostLoadout.SoleItem.Value;
            var hostOnClient = HostPlayerOnClient;
            yield return WaitForConditionOrTimeOut(() => hostOnClient.GetComponent<PlayerLoadout>().SoleItem == item);
            AssertOnTimeout("le client ne voit pas l'arme en main de l'hôte");

            // Le client appelle les demandes de tir et de rechargement sur l'objet joueur de l'hôte.
            var firing = hostOnClient.GetComponent<WeaponFiring>();
            InvokeRpc(firing, "FireRpc", item.Value, new Vector3(0f, 1.4f, 0f), Vector3.forward, 1u);
            for (int i = 0; i < 6; i++) yield return null;
            Assert.AreEqual(29, HostPlayerOnHost.GetComponent<PlayerMagazines>().View(item).Magazine, "tir refusé : seul le propriétaire tire");
        }

        PlayerLoadout ClientLoadoutOnClient
        {
            get { ulong c = m_ClientNetworkManagers[0].LocalClientId; return m_PlayerNetworkObjects[c][c].GetComponent<PlayerLoadout>(); }
        }

        DroppedWeapon DroppedOnHost(ItemId item) =>
            DroppedWeapon.All.FirstOrDefault(w => w && w.NetworkManager == m_ServerNetworkManager && w.Item == item);

        [UnityTest]
        public IEnumerator Client_DropsOwnWeapon_HostSpawnsItWithClientItem()
        {
            ulong clientId = m_ClientNetworkManagers[0].LocalClientId;
            var loadout = ClientLoadoutOnClient;
            var rifle = WeaponInventory.StarterItem(clientId, WeaponId.Rifle);
            Assert.IsTrue(loadout.Equip(rifle, HandSide.Right));
            loadout.ReleaseHeld(null, new Pose(new Vector3(0f, 1.2f, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => DroppedOnHost(rifle));
            AssertOnTimeout("l'hôte n'a pas fait apparaître l'arme lâchée par le client");
            Assert.AreEqual(clientId, DroppedOnHost(rifle).Carrier);
        }

        [UnityTest]
        public IEnumerator Client_DropRefusedByHost_WeaponComesBack()
        {
            var loadout = ClientLoadoutOnClient;
            // Régression simulée : inventaire du client resté aux numéros du joueur 0 → l'hôte refuse le lâcher.
            typeof(PlayerLoadout).GetProperty(nameof(PlayerLoadout.Inventory)).SetValue(loadout, new WeaponInventory(0));
            var rifle = WeaponInventory.StarterItem(0, WeaponId.Rifle);
            Assert.IsTrue(loadout.Equip(rifle, HandSide.Right));
            loadout.ReleaseHeld(null, new Pose(new Vector3(0f, 1.2f, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            Assert.IsFalse(loadout.Inventory.Contains(rifle), "lâchée : sortie de l'inventaire");
            yield return WaitForConditionOrTimeOut(() => loadout.Inventory.Contains(rifle) && loadout.Inventory.Location(rifle) == WeaponLocation.BackRight);
            AssertOnTimeout("arme refusée par l'hôte restée perdue (ni portée ni au sol)");
            Assert.IsNull(DroppedOnHost(rifle));
        }

        [UnityTest]
        public IEnumerator Client_DropRefusedAsDuplicate_StaysOnGround()
        {
            ulong clientId = m_ClientNetworkManagers[0].LocalClientId;
            var rifle = WeaponInventory.StarterItem(clientId, WeaponId.Rifle);
            var ghost = Object.Instantiate(m_PlayerPrefab.GetComponent<PlayerLoadout>().DroppedPrefab, new Vector3(3f, 0.5f, 0f), Quaternion.identity);
            ghost.Init(rifle, WeaponId.Rifle, clientId, default, Vector3.zero, Vector3.zero);
            ghost.GetComponent<Rigidbody>().isKinematic = true;
            ghost.NetworkObject.Spawn(true);
            var loadout = ClientLoadoutOnClient;
            yield return WaitForConditionOrTimeOut(() => DroppedWeapon.All.Any(w => w && w.NetworkManager == m_ClientNetworkManagers[0] && w.Item == rifle));
            AssertOnTimeout("copie au sol pas vue par le client");
            Assert.IsTrue(loadout.Equip(rifle, HandSide.Right));
            loadout.ReleaseHeld(null, new Pose(new Vector3(0f, 1.2f, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsFalse(loadout.Inventory.Contains(rifle), "une copie est au sol : elle reste ramassable, rien ne revient");
            Assert.AreEqual(1, DroppedWeapon.All.Count(w => w && w.NetworkManager == m_ServerNetworkManager && w.Item == rifle));
        }

        [UnityTest]
        public IEnumerator Client_SeesHostWeaponOpticAndHands()
        {
            var host = HostPlayerOnHost;
            host.GetComponent<PlayerAvatar>().RightHand.position = new Vector3(0.3f, 1.3f, 0.4f);
            Assert.IsTrue(host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right));

            var seen = HostPlayerOnClient;
            yield return WaitForConditionOrTimeOut(() =>
                seen.GetComponent<WeaponRig>().Current
                && seen.GetComponent<OpticMount>().Current
                && Vector3.Distance(seen.GetComponent<PlayerAvatar>().RightHand.position, new Vector3(0.3f, 1.3f, 0.4f)) < 0.01f);
            AssertOnTimeout("le client ne voit pas l'arme, le viseur ou la main de l'hôte");

            Assert.AreEqual(WeaponId.Rifle, seen.GetComponent<WeaponRig>().Current.Id);
            Assert.AreEqual(Optic.RedDot, seen.GetComponent<OpticMount>().Current.Type);
            Assert.IsTrue(seen.GetComponent<WeaponRig>().Current.gameObject.activeSelf, "arme tenue → visible");
            // L'arme est posée dans la main synchronisée.
            Assert.Less(Vector3.Distance(seen.GetComponent<WeaponRig>().Current.GripPoint.position, new Vector3(0.3f, 1.3f, 0.4f)), 0.02f);
        }

        [UnityTest]
        public IEnumerator Client_SeesHostFreeHold_AtTheSamePose()
        {
            var host = HostPlayerOnHost;
            var avatar = host.GetComponent<PlayerAvatar>();
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.25f, 0.5f), Quaternion.Euler(20f, -30f, 60f));
            var loadout = host.GetComponent<PlayerLoadout>();
            Assert.IsTrue(loadout.Equip(WeaponId.Rifle, HandSide.Right));
            var anchor = new Pose(new Vector3(0.03f, -0.08f, -0.55f), Quaternion.Euler(-15f, 25f, -70f));
            loadout.HeldGrip().ForceFree(HandSide.Left, anchor);
            loadout.Publish();
            yield return null;
            var hostView = host.GetComponent<WeaponRig>().Current;

            var seen = HostPlayerOnClient;
            yield return WaitForConditionOrTimeOut(() =>
            {
                var v = seen.GetComponent<WeaponRig>().Current;
                return v && v.gameObject.activeSelf && seen.GetComponent<PlayerLoadout>().SoleGrip().FreeHand == HandSide.Left
                       && Vector3.Distance(v.transform.position, hostView.transform.position) < 0.01f;
            });
            AssertOnTimeout("le client ne voit pas l'arme de l'hôte tenue en prise libre au même endroit");
            var seenView = seen.GetComponent<WeaponRig>().Current;
            Assert.Less(Quaternion.Angle(seenView.transform.rotation, hostView.transform.rotation), 1f);
            Assert.IsTrue(seen.GetComponent<PlayerLoadout>().SoleGrip().Anchor.HasValue, "ancre reçue");
        }

        [UnityTest]
        public IEnumerator Client_SeesHostSightSettings()
        {
            var host = HostPlayerOnHost;
            var avatar = host.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.3f, 1.3f, 0.4f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Assert.IsTrue(host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            var mount = host.GetComponent<OpticMount>();
            avatar.LeftHand.position = mount.Current.Button.position;
            yield return null;
            var tuning = host.GetComponent<SightTuning>();
            Assert.IsTrue(tuning.TriggerPressed(HandSide.Left));
            tuning.TriggerReleased(HandSide.Left);              // court : point + cercle
            Assert.IsTrue(tuning.TriggerPressed(HandSide.Left));
            yield return new WaitForSeconds(PressTimer.LongSeconds + 0.15f); // long : vert
            tuning.TriggerReleased(HandSide.Left);

            var seen = HostPlayerOnClient;
            var block = new MaterialPropertyBlock();
            yield return WaitForConditionOrTimeOut(() =>
            {
                var v = seen.GetComponent<OpticMount>().Current;
                if (!v || !v.Lens) return false;
                v.Lens.GetPropertyBlock(block);
                return Mathf.Approximately(block.GetFloat("_ReticleType"), (int)Reticle.DotCircle)
                       && Mathf.Abs(block.GetColor("_ReticleColor").g - SightReticles.Green.g) < 1e-3f;
            });
            AssertOnTimeout("le client ne voit pas le réticule réglé par l'hôte");
        }

        [UnityTest]
        public IEnumerator HostShot_TargetFallsForBoth_AndClientSeesImpact()
        {
            var target = SpawnObject(_targetPrefab, m_ServerNetworkManager).GetComponent<Target>();
            target.transform.position = new Vector3(0f, 0f, 10f);
            var plate = new GameObject("Plate").AddComponent<BoxCollider>();
            plate.transform.SetParent(target.transform, false);
            plate.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            plate.size = new Vector3(0.6f, 0.8f, 0.03f);
            Physics.SyncTransforms();

            var host = HostPlayerOnHost;
            host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right);
            yield return null;
            int impactsBefore = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g.name == "Impact");
            host.GetComponent<WeaponFiring>().RequestFire(WeaponId.Rifle, new Vector3(0f, 1.4f, 0f), Vector3.forward);

            var clientTarget = m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[target.NetworkObjectId].GetComponent<Target>();
            yield return WaitForConditionOrTimeOut(() => target.Down.Value && clientTarget.Down.Value);
            AssertOnTimeout("la cible n'est pas tombée chez les deux");

            yield return WaitForConditionOrTimeOut(() =>
                GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g.name == "Impact") >= impactsBefore + 2);
            AssertOnTimeout("impact non affiché chez l'hôte et le client");
            var hostRifle = host.GetComponent<PlayerLoadout>().SoleItem.Value;
            yield return WaitForConditionOrTimeOut(() => m_ClientNetworkManagers[0].SpawnManager.SpawnedObjects[host.GetComponent<NetworkObject>().NetworkObjectId]
                .GetComponent<PlayerMagazines>().View(hostRifle).Magazine == 28);
            AssertOnTimeout("munitions de l'hôte vues par le client");
        }
    }
}
