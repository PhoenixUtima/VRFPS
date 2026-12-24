using UnityEngine;
using UnityEngine.InputSystem;

namespace VRFPS.Desktop
{
    /// <summary>F11, partout dans le jeu : plein écran ou fenêtre.</summary>
    public sealed class FullScreenKey : MonoBehaviour
    {
        void Awake() => DontDestroyOnLoad(gameObject);

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame) Preferences.ToggleWindow();
        }
    }
}
