using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Cartouches à l'unité (E11) : chargeur en main droite + B → la cartouche du dessus tombe ; la main libre la
    /// ramasse ; approchée de la fenêtre d'une arme sans chargeur elle est chambrée, approchée d'un chargeur tenu elle y
    /// retourne, lâchée ailleurs elle retombe. Haut du chargeur d'après ses balles. Vu par l'autre joueur.
    /// </summary>
    public class LooseRoundPlayTests : NetcodeIntegrationTest
    {
        public LooseRoundPlayTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates, _floor;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedMagazine");
            m_PlayerPrefab.GetComponent<PlayerMagazines>().DroppedPrefab = DroppedMagazine.Configure(dropped);
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnSetup()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.name = "Floor";
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_floor);
            yield return null;
        }

        readonly System.Collections.Generic.List<VRFPS.Audio.SoundId> _heard = new System.Collections.Generic.List<VRFPS.Audio.SoundId>();
        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject HostObj => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        PlayerMagazines Mags => HostObj.GetComponent<PlayerMagazines>();
        LooseRounds Loose => HostObj.GetComponent<LooseRounds>();
        LooseRounds ClientViewOfLoose => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<LooseRounds>();
        ChestRig Chest => HostObj.GetComponent<ChestRig>();
        ActionGrip Action => HostObj.GetComponent<ActionGrip>();
        PlayerAvatar Avatar => HostObj.GetComponent<PlayerAvatar>();
        PlayerLoadout Loadout => HostObj.GetComponent<PlayerLoadout>();
        WeaponRig Rig => HostObj.GetComponent<WeaponRig>();
        VRFPS.Player.HandInteraction Hands => HostObj.GetComponent<VRFPS.Player.HandInteraction>();
        ItemId Rifle => Loadout.Inventory.FindModel(WeaponId.Rifle).Value;
        ItemId Pistol => Loadout.Inventory.FindModel(WeaponId.Pistol).Value;

        IEnumerator Stand()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>Un chargeur de fusil d'assaut dans la main droite.</summary>
        IEnumerator RifleMagInRight()
        {
            Assert.IsTrue(Mags.ServerTake(AmmoType.Rifle556, HandSide.Right));
            yield return Frames(3);
            Assert.IsTrue(Chest.Carries(HandSide.Right));
        }

        /// <summary>Une cartouche de 5,56 dans la main gauche, par le chemin du registre (sortie d'un chargeur rangé ensuite).</summary>
        IEnumerator RoundInLeft()
        {
            Assert.IsTrue(Mags.ServerTake(AmmoType.Rifle556, HandSide.Left));
            Assert.IsTrue(Mags.ServerStripRound(HandSide.Left, 900, Vector3.down * 50f, Vector3.zero));
            Assert.IsTrue(Mags.ServerStore(HandSide.Left));
            Assert.IsTrue(Mags.ServerPickRound(HandSide.Left, AmmoType.Rifle556, 900));
            yield return Frames(3);
            Assert.IsTrue(Loose.Holds(HandSide.Left), "cartouche en main");
        }

        [UnityTest]
        public IEnumerator B_MagInRight_TopRoundFalls()
        {
            yield return Stand();
            yield return RifleMagInRight();
            int before = Mags.Mirror.InHand(HandSide.Right).Rounds;
            Assert.IsTrue(Loose.Strip(), "B accepté");
            yield return Frames(3);
            Assert.AreEqual(before - 1, Mags.Mirror.InHand(HandSide.Right).Rounds);
            Assert.AreEqual(1, Loose.GroundCount);
            float y0 = Loose.LastFallen.transform.position.y;
            yield return new WaitForSeconds(0.25f);
            Assert.Less(Loose.LastFallen.transform.position.y, y0 - 0.1f, "elle tombe");
            Assert.IsFalse(Loose.Holds(HandSide.Left));
            Assert.IsFalse(Loose.Holds(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator B_NoMagOrEmpty_Nothing()
        {
            yield return Stand();
            Assert.IsFalse(Loose.Strip(), "pas de chargeur");
            yield return RifleMagInRight();
            Mags.Server.InHand(HandSide.Right).Rounds = 0;
            Mags.ServerPublish();
            yield return Frames(3);
            Assert.IsFalse(Loose.Strip(), "vide");
            Assert.AreEqual(0, Loose.GroundCount);
        }

        /// <summary>Bug mineur E11 : sortie refusée par l'hôte (état désynchronisé) → la cartouche montrée disparaît.</summary>
        [UnityTest]
        public IEnumerator B_RefusedByHost_ShownRoundRemoved()
        {
            yield return Stand();
            yield return RifleMagInRight();
            Mags.Server.InHand(HandSide.Right).Rounds = 0; // l'hôte sait le chargeur vide, le miroir pas encore
            Assert.IsTrue(Loose.Strip(), "montrée tout de suite");
            yield return Frames(3);
            Assert.AreEqual(0, Loose.GroundCount, "refusée : retirée");
        }

        [UnityTest]
        public IEnumerator B_MagInRight_TakesPrecedenceOverBoltCatch()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(Pistol, HandSide.Left));
            yield return Frames(2);
            Assert.IsTrue(Mags.ServerLockOpen(Pistol));
            yield return RifleMagInRight();
            Assert.IsFalse(Action.BoltCatch(), "main droite avec chargeur : pas d'arrêtoir");
            Assert.IsTrue(Loose.Strip());
            yield return Frames(3);
            Assert.IsTrue(Mags.Mirror.Chamber(Pistol).BoltLocked, "culasse toujours bloquée");
        }

        [UnityTest]
        public IEnumerator Grab_FallenRound_InHand()
        {
            yield return Stand();
            yield return RifleMagInRight();
            Assert.IsTrue(Loose.Strip());
            yield return Frames(2);
            var r = Loose.LastFallen;
            r.GetComponent<Rigidbody>().isKinematic = true; // qu'elle ne file pas pendant le test
            Avatar.LeftHand.position = r.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(3);
            Assert.IsTrue(Loose.Holds(HandSide.Left), "ramassée");
            Assert.AreEqual(AmmoType.Rifle556, Mags.Mirror.RoundInHand(HandSide.Left));
            Assert.AreEqual(0, Loose.GroundCount);
            Assert.IsTrue(Loose.HandRound(HandSide.Left).activeSelf, "affichée en main");
            // Ramassée tout près du chargeur d'où elle sort : elle n'y retourne qu'après s'en être éloignée.
            Avatar.LeftHand.position += Vector3.left * 0.2f;
            yield return Frames(2);
            Avatar.LeftHand.position = Chest.HandMagView(HandSide.Right).transform.position;
            yield return Frames(4);
            Assert.IsFalse(Loose.Holds(HandSide.Left), "rapprochée ensuite : retournée");
        }

        [UnityTest]
        public IEnumerator HeldRound_NearPort_NoMag_Chambers()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(Rifle, HandSide.Right));
            yield return Frames(2);
            Mags.ServerForceState(Rifle, 0, false);
            Assert.IsTrue(Mags.ServerTakeFromWeapon(Rifle, HandSide.Left));
            Assert.IsTrue(Mags.ServerStore(HandSide.Left));
            Assert.IsTrue(Mags.ServerLockOpen(Rifle));
            yield return RoundInLeft();
            Assert.IsTrue(Mags.Mirror.Chamber(Rifle).BoltLocked);
            Avatar.LeftHand.position = Rig.Current.ChamberPort.position;
            yield return Frames(4);
            var c = Mags.Mirror.Chamber(Rifle);
            Assert.IsTrue(c.Chambered, "chambrée");
            Assert.IsTrue(c.BoltLocked, "culasse encore bloquée en arrière (demande 2026-12-10)");
            Assert.IsFalse(c.ReadyToFire, "il faut la relâcher avant de tirer");
            Assert.IsFalse(Loose.Holds(HandSide.Left));
            Assert.IsTrue(Rig.Current.ChamberRound.activeSelf, "balle posée vue dans la fenêtre ouverte");
            Assert.IsTrue(Mags.ServerReleaseLock(Rifle));
            yield return Frames(3);
            Assert.IsTrue(Mags.Mirror.Chamber(Rifle).ReadyToFire, "culasse relâchée sur la balle");
            Assert.IsFalse(Rig.Current.ChamberRound.activeSelf, "culasse fermée : plus vue");
        }

        [UnityTest]
        public IEnumerator HeldRound_NearPort_BoltClosed_StaysInHand()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(Rifle, HandSide.Right));
            yield return Frames(2);
            Mags.ServerForceState(Rifle, 0, false);
            Assert.IsTrue(Mags.ServerTakeFromWeapon(Rifle, HandSide.Left));
            Assert.IsTrue(Mags.ServerStore(HandSide.Left));
            yield return RoundInLeft();
            if (Mags.Mirror.Chamber(Rifle).BoltLocked) Assert.IsTrue(Mags.ServerReleaseLock(Rifle));
            yield return Frames(3);
            Assert.IsFalse(Mags.Mirror.Chamber(Rifle).BoltLocked);
            Avatar.LeftHand.position = Rig.Current.ChamberPort.position;
            yield return Frames(4);
            Assert.IsTrue(Loose.Holds(HandSide.Left), "culasse fermée : la balle reste en main");
            Assert.IsFalse(Mags.Mirror.Chamber(Rifle).Chambered);
        }

        [UnityTest]
        public IEnumerator HeldRound_NearPort_WithMag_StaysInHand()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(Rifle, HandSide.Right));
            yield return Frames(2);
            yield return RoundInLeft();
            Avatar.LeftHand.position = Rig.Current.ChamberPort.position;
            yield return Frames(4);
            Assert.IsTrue(Loose.Holds(HandSide.Left), "chargeur engagé : refusé");
        }

        [UnityTest]
        public IEnumerator HeldRound_NearHeldMag_GoesBack()
        {
            yield return Stand();
            yield return RoundInLeft();
            yield return RifleMagInRight();
            Mags.Server.InHand(HandSide.Right).Rounds = 20; // pas plein
            Mags.ServerPublish();
            yield return Frames(3);
            int before = Mags.Mirror.InHand(HandSide.Right).Rounds;
            Avatar.LeftHand.position = Chest.HandMagView(HandSide.Right).transform.position;
            yield return Frames(4);
            Assert.AreEqual(before + 1, Mags.Mirror.InHand(HandSide.Right).Rounds, "retournée dans le chargeur");
            Assert.IsFalse(Loose.Holds(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator Release_Elsewhere_FallsAgain_Pickable()
        {
            yield return Stand();
            yield return RoundInLeft();
            Assert.IsTrue(Loose.Release(HandSide.Left, Vector3.zero));
            yield return Frames(3);
            Assert.IsFalse(Loose.Holds(HandSide.Left));
            Assert.AreEqual(1, Loose.GroundCount);
            Assert.AreEqual(1, Mags.Server.LooseRounds(AmmoType.Rifle556));
        }

        [UnityTest]
        public IEnumerator MagTop_FollowsRounds()
        {
            yield return Stand();
            yield return RifleMagInRight();
            var v = Chest.HandMagView(HandSide.Right);
            Assert.AreEqual(Mags.Mirror.InHand(HandSide.Right).Rounds, v.ShownRounds);
            Assert.IsTrue(v.TopRounds[0].activeSelf && v.TopRounds[1].activeSelf);
            Mags.Server.InHand(HandSide.Right).Rounds = 1;
            Mags.ServerPublish();
            yield return Frames(3);
            Assert.AreEqual(1, v.ShownRounds);
            Assert.IsTrue(v.TopRounds[1].activeSelf, "une balle : côté 1");
            Assert.IsFalse(v.TopRounds[0].activeSelf);
            Mags.Server.InHand(HandSide.Right).Rounds = 0;
            Mags.ServerPublish();
            yield return Frames(3);
            Assert.IsFalse(v.TopRounds[0].activeSelf || v.TopRounds[1].activeSelf, "vide : rien");
        }

        /// <summary>Fusil d'assaut chambré en main droite, main gauche sur le levier, tiré de 6 cm puis lâché.</summary>
        IEnumerator RackRifleByHand()
        {
            Assert.IsTrue(Loadout.Equip(Rifle, HandSide.Right));
            yield return Frames(2);
            Assert.IsTrue(Mags.Mirror.Chamber(Rifle).Chambered);
            Avatar.LeftHand.position = Rig.Current.ActionZone.bounds.center;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(2);
            Assert.IsTrue(Action.Holds(HandSide.Left), "levier attrapé");
            var start = Avatar.LeftHand.position;
            var back = -Rig.Current.transform.forward;
            for (int i = 1; i <= 5; i++)
            {
                Avatar.LeftHand.position = start + back * (0.06f * i / 5f);
                yield return null;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Rack_EjectedLiveRound_IsPickable_SeenOnce()
        {
            yield return Stand();
            _heard.Clear();
            m_PlayerNetworkObjects[ClientId][HostId].GetComponent<ManeuverSounds>().Heard += id => _heard.Add(id);
            yield return RackRifleByHand();
            Assert.AreEqual(1, Loose.GroundCount, "balle éjectée au seuil : cartouche à l'unité");
            Assert.Greater(_heard.Count, 0, "le client entend la manœuvre (bug mineur E9/E10 : sons chez le tireur seulement)");
            var r = Loose.LastFallen;
            Assert.Less(Vector3.Distance(r.transform.position, Rig.Current.transform.position), 0.3f, "sortie de l'arme");
            Hands.GripReleased(HandSide.Left);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(1, Loose.GroundCount, "pas de doublon quand l'hôte confirme");
            Assert.AreEqual(1, Mags.Server.LooseRounds(AmmoType.Rifle556));
            for (float t = 0f; t < 1f && ClientViewOfLoose.GroundCount == 0; t += Time.deltaTime) yield return null;
            Assert.AreEqual(1, ClientViewOfLoose.GroundCount, "le client la voit");
            r = Loose.LastFallen;
            r.GetComponent<Rigidbody>().isKinematic = true;
            Avatar.LeftHand.position = r.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(3);
            Assert.IsTrue(Loose.Holds(HandSide.Left), "ramassée");
        }

        [UnityTest]
        public IEnumerator HostRack_WithoutOwnerId_ShownEverywhere()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(Rifle, HandSide.Right));
            yield return Frames(2);
            Assert.IsTrue(Mags.ServerRack(Rifle));
            yield return Frames(2);
            Assert.AreEqual(1, Loose.GroundCount, "chez le tireur");
            for (float t = 0f; t < 1f && ClientViewOfLoose.GroundCount == 0; t += Time.deltaTime) yield return null;
            Assert.AreEqual(1, ClientViewOfLoose.GroundCount, "chez l'autre");
        }

        /// <summary>Demande utilisateur : la cartouche pleine éjectée par la pompe tombe, vue de tous, et se ramasse comme une cartouche de la cartouchière.</summary>
        [UnityTest]
        public IEnumerator Pump_EjectedLiveShell_FallsEverywhere_PickedAsHeldShell()
        {
            yield return Stand();
            var shotgun = Loadout.Carry(WeaponId.Shotgun);
            Assert.IsTrue(Loadout.Equip(shotgun, HandSide.Right));
            yield return Frames(2);
            Mags.ServerForceState(shotgun, 3, true);
            yield return Frames(2);
            Assert.IsTrue(Mags.ServerRack(shotgun));
            yield return Frames(2);
            Assert.AreEqual(1, Loose.GroundCount, "chez le tireur");
            Assert.AreEqual(1, Mags.Server.LooseRounds(AmmoType.Shell12));
            for (float t = 0f; t < 1f && ClientViewOfLoose.GroundCount == 0; t += Time.deltaTime) yield return null;
            Assert.AreEqual(1, ClientViewOfLoose.GroundCount, "chez l'autre");

            var r = Loose.LastFallen;
            r.GetComponent<Rigidbody>().isKinematic = true;
            r.transform.position = Rig.Current.transform.position + new Vector3(-0.5f, -0.4f, 0f); // au sol, loin de la pompe
            Avatar.LeftHand.position = r.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(3);
            var shells = HostObj.GetComponent<ShellBandolier>();
            Assert.IsTrue(shells.Holds(HandSide.Left), "tenue comme une cartouche de la cartouchière");
            Assert.IsFalse(Loose.Holds(HandSide.Left));
            Assert.IsTrue(Mags.Mirror.ShellInHand(HandSide.Left));
            Assert.AreEqual(0, Loose.GroundCount);
        }

        /// <summary>Bug mineur E11 : sur un client, le haut du chargeur baisse tout de suite (prédit), une seule fois.</summary>
        [UnityTest]
        public IEnumerator ClientB_MagTopDropsAtOnce_OnlyOnce()
        {
            var clientObj = m_PlayerNetworkObjects[ClientId][ClientId].gameObject;
            var av = clientObj.GetComponent<PlayerAvatar>();
            av.Head.SetPositionAndRotation(new Vector3(1f, 1.6f, 0f), Quaternion.identity);
            av.RightHand.SetPositionAndRotation(new Vector3(1.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Assert.IsTrue(m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>().ServerTake(AmmoType.Rifle556, HandSide.Right));
            var chest = clientObj.GetComponent<ChestRig>();
            for (float t = 0f; t < 1f && !chest.Carries(HandSide.Right); t += Time.deltaTime) yield return null;
            yield return Frames(2);
            var mirror = clientObj.GetComponent<PlayerMagazines>().Mirror;
            int before = mirror.InHand(HandSide.Right).Rounds;
            Assert.AreEqual(before, chest.HandMagView(HandSide.Right).ShownRounds);

            Assert.IsTrue(clientObj.GetComponent<LooseRounds>().Strip(), "B accepté chez le client");
            yield return null;
            bool replied = mirror.InHand(HandSide.Right).Rounds != before;
            Assert.AreEqual(before - 1, chest.HandMagView(HandSide.Right).ShownRounds, $"baissé tout de suite (hôte répondu : {replied})");
            for (float t = 0f; t < 1f && mirror.InHand(HandSide.Right).Rounds == before; t += Time.deltaTime) yield return null;
            yield return Frames(2);
            Assert.AreEqual(before - 1, mirror.InHand(HandSide.Right).Rounds);
            Assert.AreEqual(before - 1, chest.HandMagView(HandSide.Right).ShownRounds, "une seule fois à la réponse");
        }

        [UnityTest]
        public IEnumerator SeenByClient_FallsThenPicked()
        {
            yield return Stand();
            yield return RifleMagInRight();
            Assert.IsTrue(Loose.Strip());
            for (float t = 0f; t < 1f && ClientViewOfLoose.GroundCount == 0; t += Time.deltaTime) yield return null;
            Assert.AreEqual(1, ClientViewOfLoose.GroundCount, "le client la voit tomber");
            var r = Loose.LastFallen;
            r.GetComponent<Rigidbody>().isKinematic = true;
            Avatar.LeftHand.position = r.transform.position;
            Hands.GripPressed(HandSide.Left);
            for (float t = 0f; t < 1f && ClientViewOfLoose.GroundCount > 0; t += Time.deltaTime) yield return null;
            Assert.AreEqual(0, ClientViewOfLoose.GroundCount, "ramassée : disparue chez le client");
            for (float t = 0f; t < 1f && !ClientViewOfLoose.Holds(HandSide.Left); t += Time.deltaTime) yield return null;
            Assert.IsTrue(ClientViewOfLoose.Holds(HandSide.Left), "en main chez le client");
        }
    }
}
