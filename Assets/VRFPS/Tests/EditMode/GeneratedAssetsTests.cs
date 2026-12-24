using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace VRFPS.Tests
{
    public class GeneratedAssetsTests
    {
        /// <summary>La valeur sérialisée sur disque est celle utilisée par une version compilée du jeu.</summary>
        [Test]
        public void PlayerPrefab_HasNetworkHashOnDisk()
        {
            const string path = "Assets/VRFPS/Prefabs/Player.prefab";
            Assert.IsTrue(File.Exists(path), "prefab joueur absent : lancer SceneBuilder.BuildAll");
            var m = Regex.Match(File.ReadAllText(path), @"\n  GlobalObjectIdHash: (\d+)");
            Assert.IsTrue(m.Success);
            Assert.AreNotEqual("0", m.Groups[1].Value);
        }

        /// <summary>
        /// Le prefab sur disque (celui du jeu) porte tout ce que la fabrique ajoute (celle des tests) : sinon un
        /// composant ajouté sans relancer SceneBuilder.BuildAll marche en test et manque au casque.
        /// </summary>
        [Test]
        public void PlayerPrefab_HasEveryComponentOfTheFactory()
        {
            var built = new UnityEngine.GameObject("Factory");
            try
            {
                VRFPS.Net.PlayerPrefabFactory.Populate(built);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
                var have = new System.Collections.Generic.HashSet<System.Type>();
                foreach (var c in prefab.GetComponentsInChildren<UnityEngine.Component>(true)) if (c) have.Add(c.GetType());
                foreach (var c in built.GetComponentsInChildren<UnityEngine.Component>(true))
                    if (c) Assert.IsTrue(have.Contains(c.GetType()), $"{c.GetType().Name} manque à Player.prefab : relancer SceneBuilder.BuildAll");
            }
            finally { UnityEngine.Object.DestroyImmediate(built); }
        }

        /// <summary>HUD de visée : un seul HUD (AimHud), police Overlay générée ; plus de visière ni de HUD dans la lentille.</summary>
        [Test]
        public void PlayerPrefab_HasAimHud_WithOverlayFont()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var hud = prefab.GetComponent<VRFPS.UI.AimHud>();
            Assert.IsNotNull(hud, "relancer SceneBuilder.BuildAll");
            Assert.IsNotNull(hud.OverlayMaterial);
            StringAssert.Contains("Overlay", hud.OverlayMaterial.shader.name);
            Assert.IsNotNull(hud.OverlayMaterial.mainTexture, "atlas de la police");
        }

        /// <summary>Cartouchière (E8) : bande à 8 passants et modèle de cartouche branchés sur le prefab joueur.</summary>
        [Test]
        public void PlayerPrefab_HasBandolierModels()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var b = prefab.GetComponent<VRFPS.Weapons.ShellBandolier>();
            Assert.IsNotNull(b, "relancer SceneBuilder.BuildAll");
            Assert.IsNotNull(b.Belt, "bande");
            Assert.IsNotNull(b.Shell, "cartouche");
            int loops = 0;
            foreach (UnityEngine.Transform t in b.Belt.transform) if (t.name.StartsWith("Loop")) loops++;
            Assert.AreEqual(VRFPS.Core.BandolierLayout.Capacity, loops, "8 passants");
            Assert.IsNotNull(b.Shell.GetComponentInChildren<UnityEngine.MeshFilter>().sharedMesh);
        }

        /// <summary>Cartouche tombée de chaque munition (E11, pompe comprise : cartouche éjectée ramassable).</summary>
        [Test]
        public void PlayerPrefab_HasLooseRoundForEveryAmmo()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var l = prefab.GetComponent<VRFPS.Weapons.LooseRounds>();
            foreach (VRFPS.Core.AmmoType t in System.Enum.GetValues(typeof(VRFPS.Core.AmmoType)))
            {
                if (VRFPS.Core.WeaponCatalog.RoundOf(t) != t) continue; // autre chargeur, même cartouche
                Assert.IsNotNull(l.Rounds[(int)t], t.ToString());
                Assert.IsNotNull(l.Rounds[(int)t].GetComponent<UnityEngine.Rigidbody>(), t + " : tombe");
            }
        }
    }
}

namespace VRFPS.Tests
{
    using System.Linq;
    using UnityEditor;
    using UnityEngine;
    using VRFPS.Core;
    using VRFPS.Weapons;

    public class WeaponPrefabTests
    {
        static WeaponRig Rig() =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<WeaponRig>();

        [Test]
        public void PlayerRig_HasOnePrefabPerWeapon_InIdOrder()
        {
            var rig = Rig();
            Assert.IsNotNull(rig);
            Assert.AreEqual(WeaponCatalog.All.Count, rig.Prefabs.Length);
            for (int i = 0; i < WeaponCatalog.All.Count; i++)
            {
                Assert.IsNotNull(rig.Prefabs[i], $"arme {(WeaponId)i} manquante");
                Assert.AreEqual((WeaponId)i, rig.Prefabs[i].Id);
            }
        }

        [Test]
        public void WeaponPrefabs_HaveAnchorsAndTriggerZones()
        {
            foreach (var v in Rig().Prefabs)
            {
                Assert.IsNotNull(v.GripPoint, v.name);
                Assert.IsNotNull(v.BarrelPoint, v.name);
                Assert.IsNotNull(v.Muzzle, v.name);
                Assert.IsNotNull(v.RailStart, v.name);
                Assert.IsNotNull(v.RailEnd, v.name);
                Assert.IsNotNull(v.MuzzleFlash, v.name);
                Assert.IsTrue(v.GripZone && v.GripZone.isTrigger, v.name);
                Assert.IsTrue(v.BarrelZone && v.BarrelZone.isTrigger, v.name);
                // Le canon pointe vers l'avant (+Z local) depuis la poignée.
                Assert.Greater(v.BarrelPoint.localPosition.z, v.GripPoint.localPosition.z, v.name);
                Assert.Greater(v.Muzzle.localPosition.z, v.BarrelPoint.localPosition.z, v.name);
            }
        }

        [Test]
        public void MagWeapons_HaveWellZoneMagazineAndGlow_ShotgunNone()
        {
            var rig = Rig();
            foreach (var id in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Sniper })
            {
                var v = rig.Prefabs[(int)id];
                Assert.IsNotNull(v.MagWell, id + " puits");
                Assert.IsTrue(v.MagZone && v.MagZone.isTrigger, id + " zone");
                Assert.IsNotNull(v.Magazine, id + " chargeur");
                Assert.IsNotNull(v.Magazine.GetComponent<MeshFilter>().sharedMesh, id + " maillage du chargeur");
                Assert.IsNotNull(v.MagWellGlow, id + " lueur");
                Assert.IsFalse(v.MagWellGlow.activeSelf, id + " lueur éteinte");
            }
            Assert.IsNull(rig.Prefabs[(int)WeaponId.Shotgun].MagWell);
        }

        [Test]
        public void Pistol_HasMovingSlide_WithZoneAndSights_OthersNone()
        {
            var rig = Rig();
            var v = rig.Prefabs[(int)WeaponId.Pistol];
            Assert.IsNotNull(v.ActionMoving, "glissière");
            Assert.AreNotSame(v.transform, v.ActionMoving);
            Assert.AreEqual(Vector3.zero, v.ActionMoving.localPosition, "repos à l'origine");
            Assert.IsNotNull(v.ActionMoving.GetComponent<MeshFilter>().sharedMesh, "maillage de la glissière");
            Assert.Less(v.ActionAxis.z, -0.99f, "recule vers l'arrière");
            Assert.IsTrue(v.ActionZone && v.ActionZone.isTrigger, "zone de prise");
            Assert.IsTrue(v.ActionZone.transform.IsChildOf(v.ActionMoving), "la zone suit la glissière");
            Assert.IsTrue(v.IronSights.transform.IsChildOf(v.ActionMoving), "la mire recule avec la glissière");
            // Distance de la main de soutien à la boîte (prefab hors scène : pas de ClosestPoint).
            var box = (BoxCollider)v.ActionZone;
            var local = box.transform.InverseTransformPoint(v.BarrelPoint.position) - box.center;
            var outside = Vector3.Max(Vector3.zero, new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) - box.size / 2f);
            Assert.Greater(outside.magnitude, GripModel.ContactTolerance, "main de soutien hors de la glissière");
            // Toute la glissière se prend (pas seulement les stries arrière) ; la main de soutien reste loin.
            var zone = (BoxCollider)v.ActionZone;
            foreach (var z in new[] { -0.04f, 0.04f, 0.14f })
            {
                var pz = zone.transform.InverseTransformPoint(v.transform.TransformPoint(new Vector3(0f, 0.055f, z)));
                var half = zone.size * 0.5f;
                var d = pz - zone.center;
                Assert.IsTrue(Mathf.Abs(d.x) <= half.x && Mathf.Abs(d.y) <= half.y && Mathf.Abs(d.z) <= half.z, $"glissière prenable à z = {z}");
            }
            Assert.IsNotNull(v.ChamberRound, "balle chambrée");
            Assert.IsFalse(v.ChamberRound.activeSelf, "cachée au repos");
            Assert.IsFalse(v.ChamberRound.transform.IsChildOf(v.ActionMoving), "dans le canon, fixe");
            Assert.IsNotNull(v.SupportHold, "main de soutien sous la poignée");
            Assert.Less(v.SupportHold.localPosition.y, -0.07f, "sous le talon");
            foreach (var id in new[] { WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Sniper })
                Assert.IsNull(rig.Prefabs[(int)id].SupportHold, id + " : main sur le garde-main");
        }

        /// <summary>Fenêtre d'éjection du fusil à pompe : culasse animée (sur la carcasse, pas sur la pompe) et cartouche de chambre.</summary>
        [Test]
        public void Shotgun_HasEjectionPort_BoltAndChamberShell()
        {
            var v = Rig().Prefabs[(int)WeaponId.Shotgun];
            Assert.IsNotNull(v.EjectionBolt, "culasse");
            Assert.AreEqual(v.transform, v.EjectionBolt.parent, "sur la carcasse");
            Assert.AreEqual(0.05f, v.EjectionPortLength, 1e-4f);
            Assert.Greater(v.EjectionBolt.localPosition.x, 0.01f, "côté droit");
            Assert.IsNotNull(v.ChamberRound, "cartouche de chambre");
            Assert.IsFalse(v.ChamberRound.activeSelf);
        }

        [Test]
        public void Rifle_HasChargingHandle_StaysForward_ZoneBehindRail_EjectionPort()
        {
            var v = Rig().Prefabs[(int)WeaponId.Rifle];
            Assert.IsNotNull(v.ActionMoving, "levier d'armement");
            Assert.AreEqual(Vector3.zero, v.ActionMoving.localPosition);
            Assert.Less(v.ActionAxis.z, -0.99f);
            Assert.IsTrue(v.HandleStaysForward, "le levier ne recule pas au tir");
            Assert.IsNotNull(v.ActionMoving.GetComponent<MeshFilter>().sharedMesh, "maillage du T");
            Assert.IsNotNull(v.ActionZone);
            Assert.IsTrue(v.ActionZone.transform.IsChildOf(v.ActionMoving));
            var box = (BoxCollider)v.ActionZone;
            var c = box.transform.localPosition + box.center;
            Assert.Less(c.z + box.size.z / 2f, v.RailStart.localPosition.z, "zone derrière le rail");
            Assert.Greater(c.y, v.Muzzle.localPosition.y, "au-dessus de l'axe, sous le rail");
            Assert.GreaterOrEqual(box.size.x, 0.039f, "le T se prend des deux côtés (~4 cm)");
            Assert.IsNotNull(v.EjectionBolt, "culasse vue dans la fenêtre");
            Assert.Greater(v.EjectionBolt.localPosition.x, 0.01f, "fenêtre à droite");
            Assert.Greater(v.EjectionPortLength, 0.04f);
            Assert.IsNotNull(v.ChamberRound);
            Assert.IsFalse(v.ChamberRound.activeSelf);
        }

        [Test]
        public void Sniper_HasBolt_LiftOnBoreAxis_ZoneOnKnob_EjectionPort()
        {
            var v = Rig().Prefabs[(int)WeaponId.Sniper];
            Assert.IsNotNull(v.ActionMoving, "verrou");
            Assert.AreEqual(Vector3.zero, v.ActionMoving.localPosition, "repos à l'origine");
            Assert.Less(v.ActionAxis.z, -0.99f, "recule vers l'arrière");
            Assert.IsNotNull(v.ActionMoving.GetComponent<MeshFilter>().sharedMesh, "manchon arrière");
            Assert.IsNotNull(v.BoltLift, "levier et corps du verrou");
            Assert.AreEqual(v.ActionMoving, v.BoltLift.parent, "le levier recule avec le verrou");
            Assert.AreEqual(0f, v.BoltLift.localPosition.x, 1e-4f, "pivot sur l'axe du canon");
            Assert.AreEqual(v.Muzzle.localPosition.y, v.BoltLift.localPosition.y, 1e-4f);
            Assert.IsNotNull(v.BoltLift.GetComponent<MeshFilter>().sharedMesh, "maillage du levier");
            Assert.IsNotNull(v.ActionZone, "zone de la boule");
            Assert.IsTrue(v.ActionZone.transform.IsChildOf(v.BoltLift), "la zone suit le levier");
            var box = (BoxCollider)v.ActionZone;
            var knob = box.transform.localPosition + box.center; // repère du levier (préfabriqué non instancié : pas de bounds)
            Assert.Greater(knob.x, 0.02f, "boule à droite");
            Assert.Less(knob.y, 0f, "boule sous l'axe au repos");
            Assert.GreaterOrEqual(Mathf.Min(box.size.x, box.size.y, box.size.z), 0.039f, "zone large (~4 cm)");
            // Toute la pièce se prend : levier, boule et manchon arrière (repère de l'arme, verrou au repos).
            float by = v.BoltLift.localPosition.y;
            foreach (var p in new[] { new Vector3(0f, by, -0.120f), new Vector3(0.012f, by, -0.115f), new Vector3(0f, by + 0.010f, -0.138f),
                                      new Vector3(0f, by, -0.148f), new Vector3(0.040f, by - 0.023f, -0.090f), new Vector3(0.016f, by, -0.079f) })
            {
                bool inside = false;
                foreach (var c in v.ActionZone.GetComponents<BoxCollider>())
                {
                    var d = c.transform.InverseTransformPoint(v.transform.TransformPoint(p)) - c.center;
                    var h = c.size * 0.5f;
                    if (Mathf.Abs(d.x) <= h.x && Mathf.Abs(d.y) <= h.y && Mathf.Abs(d.z) <= h.z) inside = true;
                }
                Assert.IsTrue(inside, $"verrou prenable en {p}");
            }
            Assert.IsNotNull(v.EjectionBolt, "verrou vu dans la fenêtre");
            Assert.AreEqual(v.transform, v.EjectionBolt.parent);
            Assert.Greater(v.EjectionBolt.localPosition.x, 0.01f, "fenêtre à droite");
            Assert.Greater(v.EjectionPortLength, 0.04f);
            Assert.IsNotNull(v.ChamberRound, "balle de chambre");
            Assert.IsFalse(v.ChamberRound.activeSelf);
        }

        [Test]
        public void Shotgun_HasMovingPump_LoadingPort_NoActionZone()
        {
            var rig = Rig();
            var v = rig.Prefabs[(int)WeaponId.Shotgun];
            Assert.IsNotNull(v.ActionMoving, "pompe");
            Assert.AreEqual(Vector3.zero, v.ActionMoving.localPosition, "repos à l'origine");
            Assert.IsNotNull(v.ActionMoving.GetComponent<MeshFilter>().sharedMesh, "maillage de la pompe");
            Assert.Less(v.ActionAxis.z, -0.99f, "recule vers l'arrière");
            Assert.IsTrue(v.BarrelZone.transform.IsChildOf(v.ActionMoving), "la main du canon suit la pompe");
            Assert.IsTrue(v.BarrelPoint.IsChildOf(v.ActionMoving), "repère du canon sur la pompe");
            Assert.IsNull(v.ActionZone, "la pompe se prend comme le canon");
            Assert.IsNotNull(v.LoadingPort, "fenêtre de chargement");
            var p = v.LoadingPort.localPosition;
            Assert.Less(p.y, 0.035f, "sous la boîte de culasse");
            Assert.Greater(p.z, 0f); Assert.Less(p.z, 0.14f);
            Assert.Greater(Vector3.Dot(v.LoadingPort.up, Vector3.up), 0.9f, "la cartouche entre par-dessous, vers le haut");
            foreach (var id in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Sniper })
                Assert.IsNull(rig.Prefabs[(int)id].LoadingPort, id + " : pas de tube");
        }

        [Test]
        public void WeaponPrefabs_HaveNoSolidCollider_SoTheyNeverBlockTheirOwnShots()
        {
            foreach (var v in Rig().Prefabs)
                Assert.IsFalse(v.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger), v.name);
        }
    }
}

namespace VRFPS.Tests
{
    using System.IO;
    using System.Text.RegularExpressions;

    public class RangeSceneTests
    {
        const string Path = "Assets/VRFPS/Scenes/Range.unity";

        [Test]
        public void Scene_InScenePlacedNetworkObjects_HaveHashOnDisk()
        {
            var text = File.ReadAllText(Path);
            var hashes = Regex.Matches(text, @"\n  GlobalObjectIdHash: (\d+)");
            Assert.GreaterOrEqual(hashes.Count, 9, "7 cibles + tableau + bouton");
            foreach (Match m in hashes) Assert.AreNotEqual("0", m.Groups[1].Value);
        }

        [Test]
        public void Scene_HasRangeContent()
        {
            var text = File.ReadAllText(Path);
            Assert.AreEqual(7, Regex.Matches(text, @"m_Name: Target_").Count, "5 fixes + 2 mobiles");
            StringAssert.Contains("m_Name: Scoreboard", text);
            StringAssert.Contains("m_Name: ResetButton", text);
            Assert.AreEqual(5, Regex.Matches(text, @"m_Name: AmmoCrate").Count, "un bac à munitions par établi");
        }
    }
}

namespace VRFPS.Tests
{
    using UnityEditor;
    using UnityEngine;
    using VRFPS.Core;
    using VRFPS.Weapons;

    public class ChestPrefabTests
    {
        [Test]
        public void PlayerPrefab_HasChestRig_WithPlatePouchAndMagazines()
        {
            var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<ChestRig>();
            Assert.IsNotNull(chest);
            Assert.IsNotNull(chest.Plate);
            Assert.IsNotNull(chest.Pouch.transform.Find("Glow"));
            foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308 })
            {
                Assert.IsNotNull(chest.MagazinePrefabs[(int)t], t.ToString());
                Assert.AreEqual(t, chest.MagazinePrefabs[(int)t].Type);
                Assert.IsNotNull(chest.MagazinePrefabs[(int)t].GripPoint);
            }
        }
    }
}
