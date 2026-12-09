using System.Collections;
using NUnit.Framework;
using TMPro;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// HUD de visée (accroché à la tête) : apparaît quand on met en joue, à la mire comme avec une optique, sans
    /// alignement précis ; dessiné par-dessus tout ; disparaît quand on baisse l'arme.
    /// </summary>
    public class AimHudTests : NetcodeIntegrationTest
    {
        public AimHudTests() : base(HostOrServer.Host) { }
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
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        AimHud Hud => HostObj.GetComponent<AimHud>();
        PlayerAvatar Avatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout Loadout => HostObj.GetComponent<PlayerLoadout>();
        WeaponRig Rig => HostObj.GetComponent<WeaponRig>();

        IEnumerator Hold(WeaponId model)
        {
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.15f, 1.35f, 0.25f), Quaternion.identity);
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.identity);
            Assert.IsTrue(Loadout.Equip(Loadout.Inventory.FindModel(model).Value, HandSide.Right));
            for (int i = 0; i < 3; i++) yield return null;
        }

        /// <summary>Œil directeur placé à <paramref name="behind"/> derrière la mire, décalé de <paramref name="offset"/>.</summary>
        IEnumerator EyeOnSightLine(float behind, Vector3 offset)
        {
            var v = Rig.Current;
            var fwd = v.transform.forward;
            var sight = v.RailStart.position + v.transform.up * 0.01f;
            var rot = Quaternion.LookRotation(fwd, v.transform.up);
            var eye = sight - fwd * behind + offset;
            Avatar.Head.SetPositionAndRotation(eye - rot * Vector3.right * HudEye.HalfIpd, rot);
            yield return new WaitForSeconds(0.3f); // fondu de 0,15 s
        }

        [UnityTest]
        public IEnumerator TwoWeapons_ShowsAimedWeaponAmmo()
        {
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.35f, 0.25f), Quaternion.identity);
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.35f, 0.25f), Quaternion.identity);
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.Euler(-80f, 0f, 0f));
            var pistol = Loadout.Inventory.FindModel(WeaponId.Pistol).Value;
            var rifle = Loadout.Inventory.FindModel(WeaponId.Rifle).Value;
            Assert.IsTrue(Loadout.Equip(pistol, HandSide.Left));
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            for (int i = 0; i < 3; i++) yield return null;
            Loadout.Inventory.Get(rifle).Ammo = new AmmoState(7, true, 60);
            foreach (var (item, other) in new[] { (pistol, rifle), (rifle, pistol) })
            {
                var v = Rig.ViewOf(item);
                Assert.IsTrue(Rig.SightLine(v, out var p, out var f));
                var rot = Quaternion.LookRotation(f, v.transform.up);
                Avatar.Head.SetPositionAndRotation(p - f * 0.2f - rot * Vector3.right * HudEye.HalfIpd, rot);
                yield return new WaitForSeconds(0.3f);
                Assert.AreEqual(item, Rig.Aimed);
                Assert.Greater(Hud.Opacity, 0.9f);
                var state = Loadout.Inventory.Get(item);
                StringAssert.Contains(WeaponCatalog.Get(state.Model).DisplayName, Texts());
                StringAssert.Contains(HudText.Ammo(state.Ammo), Texts());
                StringAssert.DoesNotContain(WeaponCatalog.Get(Loadout.Inventory.Get(other).Model).DisplayName, Texts());
            }
        }

        string Texts() => string.Join("|", System.Array.ConvertAll(Hud.Root.GetComponentsInChildren<TextMeshPro>(), t => t.text));

        [UnityTest]
        public IEnumerator IronSights_Shouldered_HudShown_LoweredHidden()
        {
            yield return Hold(WeaponId.Pistol);
            yield return EyeOnSightLine(0.25f, Vector3.zero);
            Assert.Greater(Hud.Opacity, 0.9f, "en joue à la mire : HUD affiché");
            Assert.IsTrue(Hud.Root && Hud.Root.gameObject.activeSelf);
            StringAssert.Contains("Mire", Texts(), "pistolet sans optique : mire");
            yield return EyeOnSightLine(0.25f, new Vector3(0f, 0.04f, 0f));
            Assert.Greater(Hud.Opacity, 0.9f, "4 cm au-dessus : toujours affiché (pas d'alignement précis)");
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.Euler(0f, 90f, 0f));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, Hud.Opacity, "arme baissée, regard ailleurs : caché");
        }

        [UnityTest]
        public IEnumerator Optic_Shouldered_HudFollowsHead_DrawnOnTop()
        {
            yield return Hold(WeaponId.Rifle);
            yield return EyeOnSightLine(0.25f, Vector3.zero);
            var head = Avatar.Head;
            foreach (var t in Hud.Root.GetComponentsInChildren<TextMeshPro>())
            {
                var local = Quaternion.Inverse(head.rotation) * (t.transform.position - head.position);
                Assert.Greater(local.z, 0.5f, $"{t.name} devant les yeux");
                StringAssert.Contains("Overlay", t.fontSharedMaterial.shader.name, $"{t.name} dessiné par-dessus tout");
            }
            Assert.Greater(Hud.Opacity, 0.9f, "en joue avec le point rouge : HUD affiché");
            StringAssert.Contains(WeaponCatalog.Get(WeaponId.Rifle).DisplayName, Texts());
            StringAssert.Contains("Point rouge", Texts());
        }
    }
}
