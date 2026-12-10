using UnityEditor;
using VRFPS.Desktop;

namespace VRFPS.EditorTools
{
    /// <summary>Ce que lance le bouton Play de l'éditeur principal : le casque ou le clavier-souris.</summary>
    public static class PlayModeMenu
    {
        const string Headset = "VRFPS/Play avec le casque", Keyboard = "VRFPS/Play au clavier-souris";

        [MenuItem(Headset, false, 0)]
        static void UseHeadset() => DesktopMode.EditorKeyboard = false;

        [MenuItem(Keyboard, false, 1)]
        static void UseKeyboard() => DesktopMode.EditorKeyboard = true;

        [MenuItem(Headset, true)]
        static bool HeadsetChecked() => Check();

        [MenuItem(Keyboard, true)]
        static bool KeyboardChecked() => Check();

        static bool Check()
        {
            Menu.SetChecked(Headset, !DesktopMode.EditorKeyboard);
            Menu.SetChecked(Keyboard, DesktopMode.EditorKeyboard);
            return !EditorApplication.isPlaying;
        }
    }
}
