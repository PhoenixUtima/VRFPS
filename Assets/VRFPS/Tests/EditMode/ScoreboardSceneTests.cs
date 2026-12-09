using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>Écran des scores de la scène générée : bouton « Menu » qu'on vise au canon.</summary>
    public class ScoreboardSceneTests
    {
        [Test]
        public void Scoreboard_HasMenuButton_InsideTheScreen()
        {
            var scene = EditorSceneManager.OpenScene("Assets/VRFPS/Scenes/Range.unity", OpenSceneMode.Additive);
            try
            {
                var board = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .First(t => t.name == "Scoreboard");
                var screen = board.GetComponent<PointerScreen>();
                Assert.IsNotNull(screen, "écran visable : relancer SceneBuilder.BuildAll");
                var buttons = board.GetComponentsInChildren<ScreenButton>(true);
                Assert.AreEqual(1, buttons.Length);
                var b = buttons[0];
                Assert.AreEqual(ScreenAction.OpenMenu, b.Action);
                Assert.IsNotNull(b.Face, "face du bouton");
                var c = board.InverseTransformPoint(b.transform.position);
                Assert.IsTrue(ScreenRay.InRect(new Vector2(c.x, c.y), Vector2.zero, screen.Size - b.Size), "bouton dans l'écran");
                Assert.Less(c.z, 0f, "devant le panneau");
                Assert.IsTrue(b.GetComponentsInChildren<TextMeshPro>(true).Any(t => t.text == "MENU"));
                var hidden = screen.HideWhenMenu.Select(g => g ? g.name : "").ToArray();
                CollectionAssert.AreEquivalent(new[] { "Label", "MenuButton" }, hidden, "le menu prend la place du score et du bouton");
            }
            finally
            {
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
