using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Bande transparente : une rangée par balle sur chaque chargeur, jamais rien sur la pompe.</summary>
    public class MagazineWindowTests
    {
        [Test]
        public void EveryMagazine_ShowsItsExactRounds([Values] AmmoType type)
        {
            if (WeaponCatalog.RoundOf(type) == AmmoType.Shell12) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Ammo/Magazine_{type}.prefab");
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var window = go.GetComponentInChildren<MagazineWindow>(true);
                Assert.IsNotNull(window, "bande");
                float rows = 0f;
                foreach (var uv in window.GetComponent<MeshFilter>().sharedMesh.uv) rows = Mathf.Max(rows, uv.y);
                Assert.AreEqual(WeaponCatalog.MagazineCapacity(type), rows, 0.001f, "une rangée par balle");
                go.GetComponentInChildren<MagazineView>(true).ShowRounds(3);
                Assert.AreEqual(3, window.Shown);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void ThePump_NeverShowsItsShells()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Shotgun.prefab");
            Assert.IsNull(prefab.GetComponentInChildren<MagazineWindow>(true));
        }
    }
}
