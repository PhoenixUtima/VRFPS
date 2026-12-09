using System.Collections;
using System.Linq;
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
    /// <summary>R4, mode réel : ranger (lâcher au-dessus du sac ouvert) et prendre chargeurs, cartouches et viseurs.</summary>
    public class BagRealTests : NetcodeIntegrationTest
    {
        public BagRealTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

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
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;

        /// <summary>Le joueur d'un client vu chez ce client (propriétaire), ou celui de l'hôte chez l'hôte.</summary>
        GameObject Player(ulong id) => m_PlayerNetworkObjects[id][id].gameObject;
        GameObject OnHost(ulong id) => m_PlayerNetworkObjects[HostId][id].gameObject;

        static readonly Vector3 Head = new Vector3(0f, 1.6f, 0f);

        IEnumerator Stand(GameObject p)
        {
            var avatar = p.GetComponent<PlayerAvatar>();
            avatar.Head.SetPositionAndRotation(Head, Quaternion.identity);
            avatar.LeftHand.SetPositionAndRotation(Head + new Vector3(-0.2f, -0.4f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            avatar.RightHand.SetPositionAndRotation(Head + new Vector3(0.2f, -0.4f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return WaitForConditionOrTimeOut(() => OnHost(p.GetComponent<PlayerMagazines>().OwnerClientId).GetComponent<PlayerMagazines>().Server?.PouchMags(AmmoType.Rifle556).Count > 0);
            AssertOnTimeout("plastron jamais rempli");
            p.GetComponent<PlayerBag>().Open();
            yield return null; yield return null;
        }

        /// <summary>Main au-dessus du sac, à 5 cm du fond, puis gâchette relâchée.</summary>
        IEnumerator ReleaseOverBag(GameObject p, HandSide hand, Vector2 gridPoint)
        {
            var bag = p.GetComponent<PlayerBag>();
            p.GetComponent<PlayerAvatar>().Hand(hand).position = bag.Grid.TransformPoint(new Vector3(gridPoint.x, 0.05f, -gridPoint.y));
            yield return null;
            p.GetComponent<HandInteraction>().GripReleased(hand);
            yield return null; yield return null;
        }

        /// <summary>Main libre sur la case de cet objet, gâchette pressée.</summary>
        IEnumerator TakeFromBag(GameObject p, HandSide hand, int serial)
        {
            var bag = p.GetComponent<PlayerBag>();
            p.GetComponent<PlayerAvatar>().Hand(hand).position = bag.SlotCenter(serial).Value + bag.Grid.up * 0.02f;
            yield return null;
            p.GetComponent<HandInteraction>().GripPressed(hand);
            yield return null; yield return null;
        }

        static int SerialOf(PlayerBag bag, BagKind kind) => bag.Contents.Items.First(i => i.Kind == kind).Serial;

        [UnityTest]
        public IEnumerator ReleaseMagOverBag_Stored_HostKeepsRounds()
        {
            var p = Player(HostId);
            yield return Stand(p);
            var mags = p.GetComponent<PlayerMagazines>();
            Assert.IsTrue(mags.ServerTake(AmmoType.Rifle556, HandSide.Right));
            mags.ServerForceMagRounds(HandSide.Right, 17);
            yield return null;
            var id = mags.Mirror.InHand(HandSide.Right).Id;

            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            var bag = p.GetComponent<PlayerBag>();
            Assert.IsFalse(p.GetComponent<ChestRig>().Carries(HandSide.Right), "main vide");
            Assert.IsTrue(bag.Contents.Items.Any(i => i.Kind == BagKind.Magazine && i.Mag == id), "dans le sac");
            Assert.AreEqual(new RectInt(0, 0, 2, 3), bag.Contents.CellOf(SerialOf(bag, BagKind.Magazine)).Value, "première place libre");
            Assert.IsTrue(bag.SlotView(SerialOf(bag, BagKind.Magazine)), "copie affichée");
            yield return WaitForConditionOrTimeOut(() => mags.Server.Magazine(id).Where == MagLocation.Bag);
            AssertOnTimeout("jamais rangé chez l'hôte");
            Assert.AreEqual(17, mags.Server.Magazine(id).Rounds);
            yield return null;
            Assert.AreEqual(1, bag.Contents.Items.Count(i => i.Kind == BagKind.Magazine), "le réalignement ne double pas");
        }

        [UnityTest]
        public IEnumerator ReleaseOverFullBag_Refused_StaysInHand()
        {
            var p = Player(HostId);
            yield return Stand(p);
            var bag = p.GetComponent<PlayerBag>();
            foreach (var o in new[] { Optic.NightVision, Optic.NightVision, Optic.Thermal, Optic.Thermal, Optic.Scope8x })
            {
                var item = BagItem.OfOptic(o);
                Assert.IsTrue(bag.Contents.TryAdd(ref item), o.ToString());
            }
            var mags = p.GetComponent<PlayerMagazines>();
            Assert.IsTrue(mags.ServerTake(AmmoType.Rifle556, HandSide.Right));
            yield return null;
            var id = mags.Mirror.InHand(HandSide.Right).Id;

            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            Assert.IsTrue(p.GetComponent<ChestRig>().Carries(HandSide.Right), "pas de place : reste en main");
            Assert.IsFalse(bag.Contents.Items.Any(i => i.Kind == BagKind.Magazine));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(MagLocation.Hand, mags.Server.Magazine(id).Where, "rien d'envoyé à l'hôte");
        }

        [UnityTest]
        public IEnumerator TakeMagFromBag_InHandWithRounds()
        {
            var p = Player(HostId);
            yield return Stand(p);
            var mags = p.GetComponent<PlayerMagazines>();
            Assert.IsTrue(mags.ServerTake(AmmoType.Pistol9, HandSide.Right));
            mags.ServerForceMagRounds(HandSide.Right, 9);
            yield return null;
            var id = mags.Mirror.InHand(HandSide.Right).Id;
            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            yield return WaitForConditionOrTimeOut(() => mags.Server.Magazine(id).Where == MagLocation.Bag);
            AssertOnTimeout("jamais rangé");

            var bag = p.GetComponent<PlayerBag>();
            yield return TakeFromBag(p, HandSide.Left, SerialOf(bag, BagKind.Magazine));
            Assert.IsTrue(p.GetComponent<ChestRig>().Carries(HandSide.Left), "en main tout de suite");
            Assert.IsFalse(bag.Contents.Items.Any(i => i.Kind == BagKind.Magazine), "sorti du sac tout de suite");
            yield return WaitForConditionOrTimeOut(() => mags.Mirror.InHand(HandSide.Left)?.Id == id);
            AssertOnTimeout("prise jamais confirmée");
            Assert.AreEqual(9, mags.Mirror.InHand(HandSide.Left).Rounds);
            Assert.IsFalse(bag.Contents.Items.Any(i => i.Kind == BagKind.Magazine), "toujours sorti après réalignement");
        }

        [UnityTest]
        public IEnumerator ShellStoreAndTake()
        {
            var p = Player(HostId);
            yield return Stand(p);
            var mags = p.GetComponent<PlayerMagazines>();
            var shells = p.GetComponent<ShellBandolier>();
            Assert.IsTrue(mags.ServerTakeShell(HandSide.Right));
            yield return null;
            Assert.IsTrue(shells.Holds(HandSide.Right));

            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            var bag = p.GetComponent<PlayerBag>();
            Assert.IsFalse(shells.Holds(HandSide.Right), "main vide");
            Assert.AreEqual(1, bag.Contents.Items.Count(i => i.Kind == BagKind.Shell));
            yield return WaitForConditionOrTimeOut(() => mags.Server.BagShells == 1);
            AssertOnTimeout("cartouche jamais rangée chez l'hôte");
            yield return null;
            Assert.AreEqual(1, bag.Contents.Items.Count(i => i.Kind == BagKind.Shell), "le réalignement ne double pas");

            yield return TakeFromBag(p, HandSide.Left, SerialOf(bag, BagKind.Shell));
            Assert.IsTrue(shells.Holds(HandSide.Left), "en main");
            Assert.AreEqual(0, bag.Contents.Items.Count(i => i.Kind == BagKind.Shell));
            yield return WaitForConditionOrTimeOut(() => mags.Mirror.ShellInHand(HandSide.Left) && mags.Server.BagShells == 0);
            AssertOnTimeout("prise jamais confirmée");
            Assert.AreEqual(0, bag.Contents.Items.Count(i => i.Kind == BagKind.Shell));
        }

        [UnityTest]
        public IEnumerator OpticStoreAndTake_InHandAgain()
        {
            var p = Player(HostId);
            yield return Stand(p);
            var rail = p.GetComponent<RailMount>();
            rail.BeginCarry(HandSide.Right, Optic.Holo);
            yield return null;

            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            var bag = p.GetComponent<PlayerBag>();
            Assert.IsFalse(rail.Busy(HandSide.Right), "main vide");
            Assert.AreEqual(0, DroppedOptic.On(m_ServerNetworkManager).Count(), "rien n'est tombé");
            var serial = SerialOf(bag, BagKind.Optic);
            Assert.AreEqual(new RectInt(0, 0, 2, 3), bag.Contents.CellOf(serial).Value);
            Assert.IsTrue(bag.SlotView(serial), "copie affichée");

            yield return TakeFromBag(p, HandSide.Left, serial);
            Assert.AreEqual(Optic.Holo, rail.Carried(HandSide.Left));
            Assert.AreEqual(0, bag.Contents.Items.Count);
            Assert.IsFalse(bag.SlotView(serial), "copie retirée");
        }

        [UnityTest]
        public IEnumerator TakeMag_Refused_HandEmpties()
        {
            var p = Player(ClientId);
            yield return Stand(p);
            var owner = p.GetComponent<PlayerMagazines>();
            var host = OnHost(ClientId).GetComponent<PlayerMagazines>();
            Assert.IsTrue(host.ServerTake(AmmoType.Rifle556, HandSide.Right));
            yield return WaitForConditionOrTimeOut(() => owner.Mirror.InHand(HandSide.Right) != null);
            AssertOnTimeout("chargeur en main jamais vu");
            var id = owner.Mirror.InHand(HandSide.Right).Id;
            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            yield return WaitForConditionOrTimeOut(() => owner.Mirror.BagMags().Any(m => m.Id == id));
            AssertOnTimeout("rangé jamais vu");

            var bag = p.GetComponent<PlayerBag>();
            host.ServerDiscardFromBag(new[] { id }, 0); // l'hôte l'a déjà retiré ; le client ne le sait pas encore
            yield return TakeFromBag(p, HandSide.Left, SerialOf(bag, BagKind.Magazine));
            // Plus vite que l'abandon d'une prise en attente (ChestRig.PendingTimeout) : c'est le refus qui vide la main.
            float until = Time.time + 0.4f;
            while (Time.time < until && p.GetComponent<ChestRig>().Carries(HandSide.Left)) yield return null;
            Assert.IsFalse(p.GetComponent<ChestRig>().Carries(HandSide.Left), "chargeur fantôme dans la main");
            yield return WaitForConditionOrTimeOut(() => owner.Mirror.Magazine(id) == null);
            AssertOnTimeout("toujours au miroir");
            Assert.IsFalse(bag.Contents.Items.Any(i => i.Kind == BagKind.Magazine), "pas revenu dans le sac");
        }

        [UnityTest]
        public IEnumerator LooseRifleRound_NotStored()
        {
            var p = Player(HostId);
            yield return Stand(p);
            var mags = p.GetComponent<PlayerMagazines>();
            Assert.IsTrue(mags.ServerTake(AmmoType.Rifle556, HandSide.Left));
            Assert.IsTrue(mags.ServerStripRound(HandSide.Left, 0, Vector3.zero, Vector3.zero));
            Assert.IsTrue(mags.ServerPickRound(HandSide.Right, AmmoType.Rifle556, 0));
            yield return null;
            var rounds = p.GetComponent<LooseRounds>();
            Assert.IsTrue(rounds.Holds(HandSide.Right));

            yield return ReleaseOverBag(p, HandSide.Right, new Vector2(0.1f, 0.1f));
            var bag = p.GetComponent<PlayerBag>();
            Assert.AreEqual(0, bag.Contents.Items.Count, "une balle d'arme à chargeur ne se range pas");
            Assert.IsFalse(rounds.Holds(HandSide.Right), "elle tombe comme avant");
        }
    }
}
