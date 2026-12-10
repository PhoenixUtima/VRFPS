using UnityEngine;
using UnityEngine.InputSystem;

namespace VRFPS.Desktop
{
    /// <summary>Sur l'écran du PC tant que le casque n'est pas prêt : que faire, et Entrée pour jouer au clavier.</summary>
    public class HeadsetPrompt : MonoBehaviour
    {
        const string Text = "En attente du casque… Mets-le, ou appuie sur Entrée pour jouer au clavier-souris";

        public bool KeyboardAsked { get; private set; }
        GUIStyle _style;

        void Awake() => useGUILayout = false;

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) KeyboardAsked = true;
        }

        void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _style.fontSize = Mathf.Max(14, Screen.height / 30);
            var r = new Rect(0f, Screen.height * 0.4f, Screen.width, Screen.height * 0.2f);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(r, Text, _style);
        }
    }
}
