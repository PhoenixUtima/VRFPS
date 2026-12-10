using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using VRFPS.Desktop;

namespace VRFPS.Tests
{
    public class HeadsetPromptTests
    {
        [UnityTest]
        public IEnumerator Enter_AsksForTheKeyboard()
        {
            // Sans fenêtre, l'éditeur ne donne pas le clavier au jeu : réglé autrement le temps du test.
            var background = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var go = new GameObject("attente");
            try
            {
                keyboard.MakeCurrent();
                var prompt = go.AddComponent<HeadsetPrompt>();
                yield return null;
                Assert.IsFalse(prompt.KeyboardAsked);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                for (int i = 0; i < 5 && !prompt.KeyboardAsked; i++) yield return null;
                Assert.IsTrue(prompt.KeyboardAsked);
            }
            finally
            {
                Object.Destroy(go);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }
    }
}
