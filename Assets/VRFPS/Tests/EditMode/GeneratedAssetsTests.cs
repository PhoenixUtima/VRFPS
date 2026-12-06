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
    }
}
