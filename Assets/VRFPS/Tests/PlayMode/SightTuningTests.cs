using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Boutons du viseur : appui court = réticule, appui long = couleur ; réglage propre à l'exemplaire.</summary>
    public class SightTuningTests : NetcodeIntegrationTest
    {
        public SightTuningTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        GameObject _templates;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
            TestTemplates.AddReflexGlass(m_PlayerPrefab);
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        OpticMount Mount => PlayerObj.GetComponent<OpticMount>();
        SightTuning Tuning => PlayerObj.GetComponent<SightTuning>();

        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        static float Type(OpticView v)
        {
            v.Lens.GetPropertyBlock(Block);
            return Block.GetFloat("_ReticleType");
        }

        static Color Col(OpticView v)
        {
            v.Lens.GetPropertyBlock(Block);
            return Block.GetColor("_ReticleColor");
        }

        static void AssertColor(Color expected, Color actual, string msg = null)
        {
            Assert.Less(Mathf.Abs(expected.r - actual.r) + Mathf.Abs(expected.g - actual.g) + Mathf.Abs(expected.b - actual.b), 1e-3f,
                $"{msg} attendu {expected}, reçu {actual}");
        }

        IEnumerator HoldInRight(WeaponId id)
        {
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.3f, 0.2f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.LeftHand.position = new Vector3(-0.4f, 1f, 0f);
            Assert.IsTrue(Loadout.Equip(id, HandSide.Right));
            yield return null; yield return null;
            Assert.IsNotNull(Mount.Current, "viseur monté");
        }

        IEnumerator LeftOnButton()
        {
            Avatar.LeftHand.position = Mount.Current.Button.position + new Vector3(0.01f, 0.01f, 0f);
            yield return null;
        }

        IEnumerator ShortPress(HandSide hand)
        {
            Assert.IsTrue(Tuning.TriggerPressed(hand), "appui pris par le bouton");
            yield return null;
            Tuning.TriggerReleased(hand);
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator Mounted_RedDot_ShowsDefaultReticle_PerInstance()
        {
            yield return HoldInRight(WeaponId.Rifle);
            var v = Mount.Current;
            Assert.AreEqual(Optic.RedDot, v.Type);
            Assert.AreEqual((float)(int)Reticle.Dot, Type(v));
            AssertColor(SightReticles.Red, Col(v));
        }

        [UnityTest]
        public IEnumerator ShortPress_NextReticle_SharedMaterialUntouched()
        {
            yield return HoldInRight(WeaponId.Rifle);
            float sharedBefore = TestTemplates.ReflexMaterial.GetFloat("_ReticleType");
            yield return LeftOnButton();
            yield return ShortPress(HandSide.Left);
            var v = Mount.Current;
            Assert.AreEqual((float)(int)Reticle.DotCircle, Type(v), "point + cercle");
            v.Lens.GetPropertyBlock(Block);
            Assert.AreEqual(SightReticles.RingRadiusDeg(Reticle.DotCircle), Block.GetFloat("_RingRadiusDeg"), 1e-4f);
            AssertColor(SightReticles.Red, Col(v), "couleur inchangée");
            Assert.AreEqual(sharedBefore, TestTemplates.ReflexMaterial.GetFloat("_ReticleType"), "matériau partagé intact");

            yield return ShortPress(HandSide.Left);
            Assert.AreEqual((float)(int)Reticle.Chevron, Type(v));
            yield return ShortPress(HandSide.Left);
            Assert.AreEqual((float)(int)Reticle.Dot, Type(v), "retour au point");
        }

        [UnityTest]
        public IEnumerator LongPress_NextColor_WithoutWaitingForRelease()
        {
            yield return HoldInRight(WeaponId.Rifle);
            yield return LeftOnButton();
            Assert.IsTrue(Tuning.TriggerPressed(HandSide.Left));
            yield return new WaitForSeconds(PressTimer.LongSeconds + 0.15f);
            var v = Mount.Current;
            AssertColor(SightReticles.Green, Col(v), "vert dès le seuil");
            Tuning.TriggerReleased(HandSide.Left);
            yield return null; yield return null;
            Assert.AreEqual((float)(int)Reticle.Dot, Type(v), "le relâchement ne change pas le réticule");
            AssertColor(SightReticles.Green, Col(v));
        }

        [UnityTest]
        public IEnumerator HandAwayFromButton_NotTaken()
        {
            yield return HoldInRight(WeaponId.Rifle);
            Avatar.LeftHand.position = Mount.Current.Button.position + new Vector3(0f, 0f, -SightTuning.ButtonReach - 0.03f);
            yield return null;
            Assert.IsFalse(Tuning.TriggerPressed(HandSide.Left));
            Tuning.TriggerReleased(HandSide.Left);
            yield return null;
            Assert.AreEqual((float)(int)Reticle.Dot, Type(Mount.Current));
        }

        [UnityTest]
        public IEnumerator BarrelHand_DoesNotTune()
        {
            yield return HoldInRight(WeaponId.Rifle);
            yield return LeftOnButton();
            Loadout.HeldGrip().Set(HandSide.Right, HandSide.Left); // main gauche sur le canon : sa gâchette montre les munitions
            Assert.IsFalse(Tuning.TriggerPressed(HandSide.Left));
            Assert.IsFalse(Tuning.TriggerPressed(HandSide.Right), "la main de la poignée tire");
        }

        [UnityTest]
        public IEnumerator NightVisionButton_ShortPress_TogglesPhosphor()
        {
            yield return HoldInRight(WeaponId.Rifle);
            Loadout.Loadout.Value = Loadout.Loadout.Value.With(WeaponId.Rifle, new WeaponSlotNet(Optic.NightVision, 0.1f, FireMode.Semi));
            yield return null; yield return null;
            var v = Mount.Current;
            Assert.AreEqual(Optic.NightVision, v.Type);
            yield return LeftOnButton();
            yield return ShortPress(HandSide.Left);
            v.Lens.GetPropertyBlock(Block);
            Assert.AreEqual(1f, Block.GetFloat("_Palette"), "phosphore blanc");
            Assert.AreEqual(LensPalette.Alternate, Tuning.Settings.Value.Palette(Optic.NightVision));
            Assert.AreEqual(LensPalette.Normal, Tuning.Settings.Value.Palette(Optic.Thermal));
            yield return ShortPress(HandSide.Left);
            v.Lens.GetPropertyBlock(Block);
            Assert.AreEqual(0f, Block.GetFloat("_Palette"), "retour au vert");
        }

        [UnityTest]
        public IEnumerator EachOptic_KeepsItsOwnSettings()
        {
            yield return HoldInRight(WeaponId.Rifle);
            yield return LeftOnButton();
            yield return ShortPress(HandSide.Left);       // point rouge : point + cercle

            Assert.IsTrue(Loadout.EquipInstead(WeaponId.Shotgun, HandSide.Right));
            yield return null; yield return null;
            Assert.AreEqual(Optic.Holo, Mount.Current.Type);
            Assert.AreEqual((float)(int)Reticle.CircleDot, Type(Mount.Current), "le holo garde son réglage");
            yield return LeftOnButton();
            yield return ShortPress(HandSide.Left);
            Assert.AreEqual((float)(int)Reticle.CircleCross, Type(Mount.Current));

            Assert.IsTrue(Loadout.EquipInstead(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            Assert.AreEqual((float)(int)Reticle.DotCircle, Type(Mount.Current), "le point rouge a gardé le sien");
            Assert.AreEqual(Reticle.CircleCross, Tuning.Settings.Value.Get(Optic.Holo).Reticle, "publié");
        }
    }
}
