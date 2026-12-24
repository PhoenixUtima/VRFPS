using System.Collections;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Casque ou clavier : décidé une fois, quand la partie s'ouvre sans passer par le menu, puis gardé.</summary>
    public static class HeadsetStart
    {
        /// <summary>Attend OpenXR, puis le casque s'il peut encore démarrer ; règle <see cref="DesktopMode.Keyboard"/>.</summary>
        public static IEnumerator Choose(GameObject host)
        {
            if (DesktopMode.Keyboard.HasValue) yield break;
            bool keyboard = DesktopMode.Launch.Keyboard;
            if (!keyboard) yield return XrStart.Open();
            if (!keyboard)
            {
                var state = HeadsetState.Waiting;
                HeadsetPrompt prompt = null;
                for (float waited = HeadsetWait.StartSeconds; ; waited += Time.unscaledDeltaTime)
                {
                    state = HeadsetWait.Decide(DesktopMode.HeadsetAvailable, XrStart.Showing, waited, prompt && prompt.KeyboardAsked);
                    if (state != HeadsetState.Waiting) break;
                    if (!prompt) prompt = host.AddComponent<HeadsetPrompt>();
                    yield return null;
                }
                if (prompt) Object.Destroy(prompt);
                keyboard = state == HeadsetState.Keyboard;
            }
            if (keyboard) DesktopMode.StopXr(); // un casque mis plus tard ne reprend pas la vue
            DesktopMode.Keyboard = keyboard;
        }
    }
}
