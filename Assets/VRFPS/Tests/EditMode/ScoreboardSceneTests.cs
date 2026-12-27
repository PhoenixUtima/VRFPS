using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.Range;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>Stand de la scène générée : une tablette et un bouton de remise à zéro par ligne de tir.</summary>
    public class ScoreboardSceneTests
    {
        [Test]
        public void EveryLane_HasItsTabletAndItsButton()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var tablets = roots.SelectMany(g => g.GetComponentsInChildren<LaneTablet>(true)).OrderBy(t => t.Lane).ToArray();
                var buttons = roots.SelectMany(g => g.GetComponentsInChildren<ResetButton>(true)).OrderBy(b => b.Lane).ToArray();
                Assert.AreEqual(SpawnSpots.Lanes, tablets.Length, "relancer SceneBuilder.BuildAll");
                Assert.AreEqual(SpawnSpots.Lanes, buttons.Length);
                Assert.AreEqual(1, roots.SelectMany(g => g.GetComponentsInChildren<Scoreboard>(true)).Count());
                Assert.IsNotNull(roots.SelectMany(g => g.GetComponentsInChildren<Scoreboard>(true)).Single().GetComponent<RangeChallenge>(), "défi de 60 s");
                for (int i = 0; i < SpawnSpots.Lanes; i++)
                {
                    Assert.AreEqual(i, tablets[i].Lane);
                    Assert.IsNotNull(tablets[i].Panel);
                    Assert.AreEqual(i, RangeRules.LaneAt(tablets[i].Body.transform.position.x), "sur l'établi de sa ligne");
                    Assert.AreEqual(i, buttons[i].Lane);
                    Assert.AreEqual(i, RangeRules.LaneAt(buttons[i].transform.position.x));
                }
            }
            finally
            {
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
