using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Les visages gardent leur finesse : texture à eux, assez de triangles de près, peu de loin (téléphone).</summary>
    public class FighterHeadTests
    {
        [TestCase("Player")]
        [TestCase("Bot")]
        public void Heads_HaveTheirOwnTexture_AndEnoughDetail(string prefab)
        {
            var body = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/{prefab}.prefab").GetComponentInChildren<PlayerBody>(true);
            Assert.AreEqual(2, body.Fighters.Length);
            foreach (var f in body.Fighters)
            {
                Assert.IsTrue(f.HeadMaterial, "matière de la tête");
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
                {
                    Assert.IsTrue(f.HeadMaterial.GetTexture(map), map);
                    Assert.AreNotSame(f.Material.GetTexture(map), f.HeadMaterial.GetTexture(map), map);
                }
                Assert.That(f.Head.GetIndexCount(0) / 3, Is.InRange(15000u, 20000u));
                Assert.Less(f.FarHead.GetIndexCount(0) / 3, 3000u);
            }
        }
    }
}
