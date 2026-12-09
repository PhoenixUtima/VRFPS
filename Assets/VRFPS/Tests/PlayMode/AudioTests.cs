using System.Collections;
using System.Collections.Generic;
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
    /// <summary>Enregistre les sons réellement lancés (identifiant, position, instant).</summary>
    sealed class PlayedLog : System.IDisposable
    {
        public readonly List<(SoundId id, Vector3 pos, float time)> Items = new List<(SoundId, Vector3, float)>();
        public PlayedLog() => Sfx.Played += OnPlayed;
        void OnPlayed(SoundId id, Vector3 pos) => Items.Add((id, pos, Time.time));
        public void Dispose() => Sfx.Played -= OnPlayed;

        public float? FirstTime(SoundId id)
        {
            foreach (var i in Items) if (i.id == id) return i.time;
            return null;
        }

        public IEnumerator WaitFor(SoundId id, float timeout)
        {
            float end = Time.time + timeout;
            while (!FirstTime(id).HasValue && Time.time < end) yield return null;
        }
    }

    public class AudioPlayerTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Sfx.AmbienceEnabled = false;
            yield return null;
            Sfx.StopAll();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Sfx.AmbienceEnabled = true;
            yield return new WaitForSeconds(0.05f);
        }

        [UnityTest]
        public IEnumerator Player_CreatesItself_WithBankAndPool()
        {
            yield return null;
            var p = SfxPlayer.Instance;
            Assert.IsNotNull(p, "le lecteur doit se créer tout seul au lancement");
            Assert.IsNotNull(p.Bank, "banque chargée depuis Resources");
            Assert.LessOrEqual(p.GetComponentsInChildren<AudioSource>(true).Length, Sfx.MaxVoices);
            Assert.AreEqual(SfxPlayer.PoolSize, p.transform.childCount);
        }

        [UnityTest]
        public IEnumerator Pool_NeverExceedsMaxVoices()
        {
            var p = SfxPlayer.Ensure();
            var ids = (SoundId[])System.Enum.GetValues(typeof(SoundId));
            for (int i = 0; i < 120; i++)
            {
                if (ids[i % ids.Length] == SoundId.WindLoop) continue;
                Sfx.Play(ids[i % ids.Length], new Vector3(i, 0f, 5f));
            }
            Assert.LessOrEqual(p.ActiveVoices, SfxPlayer.PoolSize);
            Assert.AreEqual(SfxPlayer.PoolSize, p.ActiveVoices);
            yield return null;
        }

        /// <summary>Tir automatique : les tirs ne monopolisent pas les voix, le ding passe encore.</summary>
        [UnityTest]
        public IEnumerator AutoFire_IsCappedPerSound_AndLeavesRoomForDings()
        {
            var p = SfxPlayer.Ensure();
            int cap = p.Bank.Get(SoundId.ShotRifle).MaxInstances;
            Assert.That(cap, Is.InRange(1, 8));
            for (int i = 0; i < 30; i++) Sfx.Play(SoundId.ShotRifle, Vector3.zero);
            Assert.AreEqual(cap, p.CountActive(SoundId.ShotRifle));
            using var log = new PlayedLog();
            Sfx.Play(SoundId.SteelDing, Vector3.forward * 50f);
            Assert.IsTrue(log.FirstTime(SoundId.SteelDing).HasValue);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ImportantSound_StealsVoiceFromBirds()
        {
            var p = SfxPlayer.Ensure();
            for (int i = 0; i < SfxPlayer.PoolSize; i++) Sfx.Play(SoundId.BirdCall, new Vector3(0f, 10f, 30f));
            using var log = new PlayedLog();
            Sfx.Play(SoundId.ShotSniper, Vector3.zero);
            Assert.IsTrue(log.FirstTime(SoundId.ShotSniper).HasValue, "un tir passe devant les oiseaux");
            Assert.LessOrEqual(p.ActiveVoices, SfxPlayer.PoolSize);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Play3D_IsSpatial_WithDistanceLowPass_Play2D_IsNot()
        {
            var p = SfxPlayer.Ensure();
            var far = p.ListenerPosition + Vector3.forward * 200f;
            Sfx.Play(SoundId.SteelDing, far);
            var src = p.LastSource;
            Assert.AreEqual(1f, src.spatialBlend);
            Assert.AreEqual(AudioRolloffMode.Logarithmic, src.rolloffMode);
            Assert.AreEqual(0f, src.dopplerLevel);
            var lp = src.GetComponent<AudioLowPassFilter>();
            Assert.IsTrue(lp.enabled);
            Assert.AreEqual(Acoustics.LowPassCutoff(200f), lp.cutoffFrequency, 50f);

            Sfx.Play2D(SoundId.MenuSelect);
            src = p.LastSource;
            Assert.AreEqual(0f, src.spatialBlend);
            Assert.IsFalse(src.GetComponent<AudioLowPassFilter>().enabled);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayPropagated_At200m_ArrivesAboutSixTenthsLater()
        {
            var p = SfxPlayer.Ensure();
            var pos = p.ListenerPosition + Vector3.forward * 200f;
            using var log = new PlayedLog();
            float t0 = Time.time;
            Sfx.PlayPropagated(SoundId.SteelDing, pos);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(log.FirstTime(SoundId.SteelDing).HasValue, "trop tôt");
            yield return log.WaitFor(SoundId.SteelDing, 2f);
            var t = log.FirstTime(SoundId.SteelDing);
            Assert.IsTrue(t.HasValue);
            Assert.AreEqual(200f / 343f, t.Value - t0, 0.1f);
        }

        [UnityTest]
        public IEnumerator Variants_DoNotRepeatTwiceInARow()
        {
            var p = SfxPlayer.Ensure();
            AudioClip last = null;
            for (int i = 0; i < 12; i++)
            {
                Sfx.Play(SoundId.FootstepGravel, Vector3.zero);
                var clip = p.LastSource.clip;
                Assert.AreNotSame(last, clip);
                last = clip;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Wind_LoopsInTheBackground_WhenAmbienceEnabled()
        {
            Sfx.AmbienceEnabled = true;
            yield return null;
            yield return null;
            var wind = SfxPlayer.Ensure().GetComponent<AudioSource>();
            Assert.IsNotNull(wind.clip);
            Assert.IsTrue(wind.loop);
            Assert.AreEqual(0f, wind.spatialBlend);
            StringAssert.StartsWith("WindLoop", wind.clip.name);
        }
    }

    /// <summary>Branchements sur les événements du jeu (hôte réel, joueur généré par la fabrique).</summary>
    public class AudioEventsTests : NetcodeIntegrationTest
    {
        public AudioEventsTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        static readonly Vector3 Origin = new Vector3(0f, 1.5f, 0f);
        GameObject _target;

        PlayerLoadout Loadout => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerLoadout>();
        WeaponFiring Firing => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<WeaponFiring>();

        protected override IEnumerator OnSetup()
        {
            Sfx.AmbienceEnabled = false;
            Sfx.StopAll();
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            if (_target) Object.Destroy(_target);
            Sfx.AmbienceEnabled = true;
            yield return null;
        }

        void SpawnSteelTarget()
        {
            _target = new GameObject("FakeTarget");
            _target.transform.position = Origin + Vector3.forward * 10f;
            _target.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.2f);
            _target.AddComponent<FakeShootable>();
            Physics.SyncTransforms();
        }

        IEnumerator Equip(WeaponId id)
        {
            Loadout.Loadout.Value = LoadoutNet.Default.WithInHand(id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SteelImpact_PlaysDing_AfterPropagationDelay()
        {
            SpawnSteelTarget();
            yield return Equip(WeaponId.Rifle);
            using var log = new PlayedLog();
            float t0 = Time.time;
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return log.WaitFor(SoundId.SteelDing, 1.5f);
            var t = log.FirstTime(SoundId.SteelDing);
            Assert.IsTrue(t.HasValue, "ding joué");
            var item = log.Items.Find(i => i.id == SoundId.SteelDing);
            float expected = Acoustics.PropagationDelay(item.pos, SfxPlayer.Instance.ListenerPosition);
            Assert.AreEqual(expected, t.Value - t0, 0.1f);
        }

        [UnityTest]
        public IEnumerator OpticChange_OnLeftWeapon_PlaysAttachSound()
        {
            yield return null; yield return null;
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            for (int i = 0; i < 3; i++) yield return null;
            var n = Loadout.Loadout.Value;
            var slot = n.Get(WeaponId.Pistol);
            Loadout.Loadout.Value = n.With(WeaponId.Pistol, new WeaponSlotNet(Optic.None, slot.RailPos, slot.Mode));
            for (int i = 0; i < 3; i++) yield return null;
            using var log = new PlayedLog();
            n = Loadout.Loadout.Value;
            Loadout.Loadout.Value = n.With(WeaponId.Pistol, new WeaponSlotNet(Optic.RedDot, slot.RailPos, slot.Mode));
            yield return log.WaitFor(SoundId.OpticAttach, 0.5f);
            Assert.IsTrue(log.FirstTime(SoundId.OpticAttach).HasValue, "optique posée sur l'arme de gauche : son");
        }

        [UnityTest]
        public IEnumerator Grabbing_TheWeapon_PlaysGrab()
        {
            yield return null; yield return null;
            using var log = new PlayedLog();
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Right));
            yield return log.WaitFor(SoundId.WeaponGrab, 0.5f);
            Assert.IsTrue(log.FirstTime(SoundId.WeaponGrab).HasValue);
        }
    }
}
