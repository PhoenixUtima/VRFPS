using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Casque ou clavier : décidé une fois, dans la première scène ouverte (menu ou stand), puis gardé.</summary>
    public static class HeadsetStart
    {
        /// <summary>Attend OpenXR, puis le casque s'il peut encore démarrer ; règle <see cref="DesktopMode.Keyboard"/>.</summary>
        public static IEnumerator Choose(GameObject host)
        {
            if (DesktopMode.Keyboard.HasValue) yield break;
            yield return new WaitForSeconds(HeadsetWait.StartSeconds); // laisse OpenXR démarrer
            bool keyboard = DesktopMode.Launch.Keyboard;
            if (!keyboard)
            {
                var state = HeadsetState.Waiting;
                HeadsetPrompt prompt = null;
                for (float waited = HeadsetWait.StartSeconds; ; waited += Time.unscaledDeltaTime)
                {
                    state = HeadsetWait.Decide(DesktopMode.HeadsetAvailable, XrDisplayRunning(), waited, prompt && prompt.KeyboardAsked);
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

        static bool XrDisplayRunning()
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays) if (d.running) return true;
            return false;
        }
    }
}
