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
            Assert.AreEqual(4, rig.Prefabs.Length);
            for (int i = 0; i < 4; i++)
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
