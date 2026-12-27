using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Player.Hands;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Outils communs des tests du corps de l'avatar.</summary>
    static class BodyTestTools
    {
        public static readonly Vector3 Eyes = new Vector3(0f, 1.65f, 0f);

        /// <summary>Bout de l'avant-bras (poignet) d'après la pièce posée.</summary>
        public static Vector3 ForearmEnd(PlayerBody body, HandSide side)
        {
            var seg = body.Segment(side == HandSide.Left ? PlayerBody.Part.ForearmL : PlayerBody.Part.ForearmR);
            return seg.TransformPoint(new Vector3(0f, -BodyDims.RefForearm, 0f));
        }

        public static float WristGap(GameObject player, HandSide side) =>
            Vector3.Distance(ForearmEnd(player.GetComponent<PlayerBody>(), side),
                PlayerBody.GloveWrist(HandTestWeapons.Hand(player, side)));

        /// <summary>Pièce visible (rendue par la caméra) qui contient ce point, ou null.</summary>
        public static string PartContaining(PlayerBody body, Vector3 point)
        {
            for (int i = 0; i < PlayerBody.PartCount; i++)
            {
                var p = (PlayerBody.Part)i;
                if (!body.IsVisible(p)) continue;
                var r = body.RendererOf(p);
                if (r is SkinnedMeshRenderer)
                {
                    var (c, size) = PlayerBody.FallbackBox(p);
                    if (new Bounds(c, size).Contains(body.Segment(p).InverseTransformPoint(point))) return p.ToString();
                    continue;
                }
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var local = r.transform.InverseTransformPoint(point);
                if (mesh.bounds.Contains(local)) return p.ToString();
            }
            return null;
        }
    }

    /// <summary>
    /// Corps de l'avatar chez le propriétaire (hôte seul) : bras qui rejoignent les gants dans toutes les prises,
    /// caméra jamais dans une pièce, musette cachée sac ouvert.
    /// </summary>
    public class PlayerBodyTests : NetcodeIntegrationTest
    {
        public PlayerBodyTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        GameObject _templates;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = HandTestWeapons.Create(m_PlayerPrefab);
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        GameObject Player => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerAvatar Avatar => Player.GetComponent<PlayerAvatar>();
        PlayerBody Body => Player.GetComponent<PlayerBody>();
        PlayerLoadout Loadout => Player.GetComponent<PlayerLoadout>();

        void Pose(Vector3 left, Vector3 right, float pitch = 0f, float headYaw = 0f)
        {
            Avatar.Head.SetPositionAndRotation(BodyTestTools.Eyes, Quaternion.Euler(pitch, headYaw, 0f));
            Avatar.LeftHand.SetPositionAndRotation(BodyTestTools.Eyes + left, HandTestWeapons.AimingForward);
            Avatar.RightHand.SetPositionAndRotation(BodyTestTools.Eyes + right, HandTestWeapons.AimingForward);
        }

        [UnityTest]
        public IEnumerator Owner_HasBody_HelmetOnlyCastsShadow()
        {
            Pose(new Vector3(-0.22f, -0.7f, 0f), new Vector3(0.22f, -0.7f, 0f));
            yield return null; yield return null;
            Assert.IsTrue(Body.Built, "corps construit");
            for (int i = 0; i < PlayerBody.PartCount; i++)
            {
                var r = Body.RendererOf((PlayerBody.Part)i);
                Assert.IsNotNull(r, ((PlayerBody.Part)i).ToString());
                Assert.IsEmpty(r.GetComponentsInChildren<Collider>(true), "aucun collider");
            }
            Assert.IsFalse(Body.IsVisible(PlayerBody.Part.Helmet), "casque caché chez soi");
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, Body.RendererOf(PlayerBody.Part.Helmet).shadowCastingMode, "mais son ombre reste");
            Assert.AreEqual(ShadowCastingMode.On, Body.RendererOf(PlayerBody.Part.Torso).shadowCastingMode, "ombres projetées");
            Assert.IsTrue(Body.IsVisible(PlayerBody.Part.Torso) && Body.IsVisible(PlayerBody.Part.ForearmL));
        }

        [UnityTest]
        public IEnumerator Forearm_EndsAtGloveWrist_RifleStockAndSupportGrip()
        {
            Pose(new Vector3(0.10f, -0.26f, 0.36f), new Vector3(0.10f, -0.30f, 0.06f));
            Loadout.Loadout.Value = LoadoutNet.Default.WithInHand(WeaponId.Rifle);
            Loadout.SetSoleGrip(new GripNet(HandSide.Right, HandSide.Left));
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(HandPoseMode.Crosse, HandTestWeapons.Hand(Player, HandSide.Right).Mode, "prise crosse");
            Assert.AreEqual(HandPoseMode.Support, HandTestWeapons.Hand(Player, HandSide.Left).Mode, "soutien sur le canon");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Right), 0.01f, "bras droit au gant (crosse)");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Left), 0.01f, "bras gauche au gant (soutien)");
        }

        [UnityTest]
        public IEnumerator Forearm_EndsAtGloveWrist_TwoPistols()
        {
            Pose(new Vector3(-0.22f, -0.32f, 0.25f), new Vector3(0.22f, -0.32f, 0.25f));
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Left));
            var second = WeaponState.CreateDefault(ItemId.Make(Loadout.OwnerClientId, ItemCreator.Owner, 64), WeaponCatalog.Get(WeaponId.Pistol));
            Assert.IsTrue(Loadout.Inventory.TryStore(second), "second pistolet à la cuisse");
            Loadout.Publish();
            Assert.IsTrue(Loadout.Equip(second.Item, HandSide.Right));
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(HandPoseMode.Crosse, HandTestWeapons.Hand(Player, HandSide.Left).Mode);
            Assert.AreEqual(HandPoseMode.Crosse, HandTestWeapons.Hand(Player, HandSide.Right).Mode);
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Left), 0.01f, "bras gauche au pistolet");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Right), 0.01f, "bras droit au pistolet");
        }

        [UnityTest]
        public IEnumerator Forearm_FollowsFreeHand_WhileOtherHoldsWeapon()
        {
            Pose(new Vector3(-0.30f, -0.45f, 0.15f), new Vector3(0.15f, -0.30f, 0.30f));
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Right));
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(HandPoseMode.Free, HandTestWeapons.Hand(Player, HandSide.Left).Mode);
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Left), 0.01f, "main libre");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Right), 0.01f, "pistolet");
        }

        /// <summary>Main libre tendue loin devant, au-delà de la portée du bras : l'avant-bras (étiré) rejoint le gant.</summary>
        [UnityTest]
        public IEnumerator Forearm_ReachesGlove_HandStretchedBeyondArmReach()
        {
            Pose(new Vector3(-0.22f, -0.7f, 0f), new Vector3(0.20f, -0.28f, 0.70f));
            yield return null; yield return null;
            Assert.Greater(Body.Segment(PlayerBody.Part.ForearmR).localScale.y, Body.Segment(PlayerBody.Part.UpperArmR).localScale.y,
                "avant-bras plus étiré que le bras");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Right), 0.01f, "bras droit au gant, main tendue");
        }

        /// <summary>Fusil épaulé : l'épaule forte s'efface devant la crosse, le cou et les bras suivent. Pas au pistolet.</summary>
        [UnityTest]
        public IEnumerator ShoulderedRifle_TurnsTorso_NeckAndArmsFollow_NotWithPistol()
        {
            // Arrière d'arme comme sur les vraies : crosse à 32 cm de la poignée au fusil, 6 cm au pistolet.
            var prefabs = Player.GetComponent<WeaponRig>().Prefabs;
            prefabs[(int)WeaponId.Rifle].BodyParts = new[] { new Bounds(new Vector3(0f, 0.035f, -0.21f), new Vector3(0.04f, 0.13f, 0.22f)) };
            prefabs[(int)WeaponId.Pistol].BodyParts = new[] { new Bounds(new Vector3(0f, 0.035f, 0.04f), new Vector3(0.03f, 0.13f, 0.20f)) };
            Pose(new Vector3(-0.22f, -0.7f, 0f), new Vector3(0.10f, -0.30f, 0.20f));
            Loadout.Loadout.Value = LoadoutNet.Default.WithInHand(WeaponId.Pistol);
            Loadout.SetSoleGrip(new GripNet(HandSide.Right, null));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(WeaponId.Pistol, Player.GetComponent<WeaponRig>().ViewIn(HandSide.Right).Id);
            Assert.AreEqual(0f, ShoulderBack(), 0.001f, "pistolet : buste droit");
            Loadout.Loadout.Value = LoadoutNet.Default.WithInHand(WeaponId.Rifle);
            Loadout.SetSoleGrip(new GripNet(HandSide.Right, null));
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(WeaponId.Rifle, Player.GetComponent<WeaponRig>().ViewIn(HandSide.Right).Id);
            Assert.Greater(ShoulderBack(), 0.03f, "fusil épaulé : l'épaule droite recule");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Right), 0.01f, "bras droit au fusil");
            Assert.Less(BodyTestTools.WristGap(Player, HandSide.Left), 0.01f, "bras gauche au gant");
            var neck = Body.Segment(PlayerBody.Part.Neck);
            Assert.Less(Vector3.Distance(neck.position, Avatar.Head.TransformPoint(Body.Dims.NeckTopFromEyes)), 0.005f, "cou sous la tête");
            Assert.Less(Vector3.Distance(neck.TransformPoint(new Vector3(0f, -BodyDims.RefNeckLength, 0f)),
                Body.Segment(PlayerBody.Part.Torso).position), 0.005f, "cou jusqu'au col");
        }

        /// <summary>De combien l'épaule droite est en arrière du cou (m), tête droite devant.</summary>
        float ShoulderBack()
        {
            var torso = Body.Pose.Torso;
            return -(torso.rotation * new Vector3(BodyDims.RefShoulderFromNeck.x, 0f, 0f)).z;
        }

        [UnityTest]
        public IEnumerator Owner_CameraInNoPart_HeadStraightBentOrTurned()
        {
            foreach (var (pitch, yaw) in new[] { (0f, 0f), (60f, 0f), (60f, 50f), (0f, 90f), (85f, -30f), (-30f, 0f) })
            {
                Pose(new Vector3(-0.15f, -0.30f, 0.30f), new Vector3(0.15f, -0.30f, 0.15f), pitch, yaw);
                yield return null; yield return null;
                var hit = BodyTestTools.PartContaining(Body, Avatar.Head.position);
                Assert.IsNull(hit, $"caméra dans {hit} (tête {pitch}° vers le bas, {yaw}° tournée)");
            }
        }

        [UnityTest]
        public IEnumerator Boots_StayPlanted_WhenHeadMovesLittle_StepBeyond()
        {
            Pose(new Vector3(-0.22f, -0.7f, 0f), new Vector3(0.22f, -0.7f, 0f));
            yield return null; yield return null;
            var boot = Body.Segment(PlayerBody.Part.BootL);
            var start = boot.position;
            Avatar.Head.position = BodyTestTools.Eyes + new Vector3(0.12f, 0f, 0.08f); // on se penche un peu
            for (int i = 0; i < 20; i++) yield return null;
            Assert.Less(Vector3.Distance(boot.position, start), 0.001f, "botte plantée");
            Assert.IsFalse(Body.Feet.Left.Stepping || Body.Feet.Right.Stepping);
            Avatar.Head.position = BodyTestTools.Eyes + new Vector3(0.45f, 0f, 0f); // un vrai pas de côté
            bool bothInAir = false;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                bothInAir |= Body.Feet.Left.Stepping && Body.Feet.Right.Stepping;
                yield return null;
            }
            Assert.IsFalse(bothInAir, "un seul pied en l'air à la fois");
            Assert.Greater(Vector3.Distance(boot.position, start), 0.3f, "la botte a fait un pas");
            Assert.Less(boot.position.y, 0.1f, "reposée au sol");
        }

        [UnityTest]
        public IEnumerator Backpack_HiddenWhileBagOpen()
        {
            Pose(new Vector3(-0.22f, -0.7f, 0f), new Vector3(0.22f, -0.7f, 0f));
            yield return null; yield return null;
            var bag = Player.GetComponent<PlayerBag>();
            var backpack = Body.Segment(PlayerBody.Part.Backpack).gameObject;
            Assert.IsTrue(backpack.activeInHierarchy, "musette au dos, sac fermé");
            bag.Open();
            yield return null;
            Assert.IsTrue(bag.IsOpen);
            Assert.IsFalse(backpack.activeInHierarchy, "musette cachée, sac ouvert");
            bag.Close();
            yield return null;
            Assert.IsTrue(backpack.activeInHierarchy, "musette revenue");
        }
    }

    /// <summary>Corps vu par les autres : un hôte, un client.</summary>
    public class PlayerBodyRemoteTests : NetcodeIntegrationTest
    {
        public PlayerBodyRemoteTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;
        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = HandTestWeapons.Create(m_PlayerPrefab);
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

        [UnityTest]
        public IEnumerator RemotePlayer_HasFullBody_OnClient()
        {
            // Un sol, comme en jeu : sans lui, le corps se croit en l'air et replie les jambes.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(60f, 0.1f, 60f);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            Physics.SyncTransforms();
            ulong hostId = m_ServerNetworkManager.LocalClientId;
            ulong clientId = m_ClientNetworkManagers[0].LocalClientId;
            var hostOnHost = m_PlayerNetworkObjects[hostId][hostId].GetComponent<PlayerAvatar>();
            hostOnHost.Head.SetPositionAndRotation(BodyTestTools.Eyes, Quaternion.identity);
            hostOnHost.LeftHand.SetPositionAndRotation(BodyTestTools.Eyes + new Vector3(-0.2f, -0.4f, 0.3f), HandTestWeapons.AimingForward);
            hostOnHost.RightHand.SetPositionAndRotation(BodyTestTools.Eyes + new Vector3(0.2f, -0.4f, 0.3f), HandTestWeapons.AimingForward);
            var remote = m_PlayerNetworkObjects[clientId][hostId].gameObject;
            var body = remote.GetComponent<PlayerBody>();
            var avatar = remote.GetComponent<PlayerAvatar>();
            yield return WaitForConditionOrTimeOut(() => body.Built && Vector3.Distance(avatar.Head.position, BodyTestTools.Eyes) < 0.01f);
            AssertOnTimeout("le client ne pose pas le corps de l'hôte");
            yield return null; yield return null;
            Assert.IsFalse(avatar.IsOwner);
            for (int i = 0; i < PlayerBody.PartCount; i++)
                Assert.IsTrue(body.IsVisible((PlayerBody.Part)i), $"{(PlayerBody.Part)i} visible chez l'autre");
            Assert.Less(body.Segment(PlayerBody.Part.Torso).position.y, BodyTestTools.Eyes.y - 0.15f, "torse sous la tête");
            Assert.Less(body.Segment(PlayerBody.Part.BootL).position.y, 0.2f, "bottes au sol");
            Assert.Less(BodyTestTools.WristGap(remote, HandSide.Left), 0.01f, "bras gauche au gant");
            Assert.Less(BodyTestTools.WristGap(remote, HandSide.Right), 0.01f, "bras droit au gant");
            Object.Destroy(floor);
        }
    }
}
