using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Touches et souris du joueur clavier-souris. Touches par position : ZQSD sur un clavier français.</summary>
    [DefaultExecutionOrder(-60)] // avant DesktopPlayer
    public class DesktopControls : MonoBehaviour
    {
        /// <summary>Degrés par point de souris ; réduit d'autant en visant.</summary>
        public float Sensitivity = 0.08f;
        public float AimFactor = 0.45f;

        public DesktopPlayer Player;

        void Awake() => Sensitivity = Preferences.Sensitivity;

        void OnDisable() => Cursor.lockState = CursorLockMode.None;

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null || !Player) return;
            if (Player.Inspecting || Player.Reloading || Player.Bagging) { Inspect(keys, mouse); return; }
            if (_handsOn) { _handsOn = false; Player.PointerHeld = false; Cursor.lockState = CursorLockMode.Locked; } // vue refermée d'elle-même
            if (keys.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            bool captured = Cursor.lockState == CursorLockMode.Locked && Application.isFocused;
            if (!captured)
            {
                // Souris libre : rien ne bouge ; un clic dans la fenêtre la reprend (sans tirer).
                Player.Move = Vector2.zero;
                Player.Fire = Player.Aim = Player.Sprint = false;
                if (Application.isFocused && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
                return;
            }
            Read(keys, mouse);
        }

        bool _handsOn;

        /// <summary>Arme inclinée (viseur, rechargement) ou inventaire ouvert : on peut marcher, la souris attrape et déplace.</summary>
        void Inspect(Keyboard keys, Mouse mouse)
        {
            Cursor.lockState = CursorLockMode.None;
            _handsOn = true;
            Player.Fire = Player.Aim = Player.Sprint = false;
            Player.Move = new Vector2(Axis(keys.dKey, keys.aKey), Axis(keys.wKey, keys.sKey));
            var at = mouse.position.ReadValue();
            Player.Pointer = new Vector2(at.x, Screen.height - at.y);
            Player.PointerHeld = mouse.leftButton.isPressed;
            bool close = keys.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame || keys.iKey.wasPressedThisFrame;
            if (Player.Bagging) { if (close || keys.qKey.wasPressedThisFrame) Player.ToggleBag(); }
            else if (Player.Reloading) { if (close || keys.rKey.wasPressedThisFrame) Player.StopReload(); }
            else if (close) Player.Inspect();
        }

        /// <summary>Applique l'état des touches et de la souris de cette image au joueur.</summary>
        public void Read(Keyboard keys, Mouse mouse)
        {
            Player.Look(mouse.delta.ReadValue() * (Sensitivity * Mathf.Lerp(1f, AimFactor, Player.Aiming)));
            if (Player.Frozen)
            {
                Player.Move = Vector2.zero;
                Player.Fire = Player.Aim = Player.Sprint = false;
                return;
            }
            Player.Move = new Vector2(Axis(keys.dKey, keys.aKey), Axis(keys.wKey, keys.sKey));
            Player.Sprint = keys.leftShiftKey.isPressed;
            Player.Fire = mouse.leftButton.isPressed;
            Player.Aim = mouse.rightButton.isPressed;
            if (keys.cKey.wasPressedThisFrame) Player.Crouch = !Player.Crouch;

            if (keys.digit1Key.wasPressedThisFrame) Player.Slot(WeaponLocation.BackRight);
            if (keys.digit2Key.wasPressedThisFrame) Player.Slot(WeaponLocation.BackLeft);
            if (keys.digit3Key.wasPressedThisFrame) Player.Slot(WeaponLocation.Thigh);
            if (keys.rKey.wasPressedThisFrame) Player.ReloadByHand();
            if (keys.fKey.wasPressedThisFrame) Player.Cycle();
            if (keys.vKey.wasPressedThisFrame) Player.FireMode();
            if (keys.bKey.wasPressedThisFrame) Player.BoltCatch();
            if (keys.eKey.wasPressedThisFrame) Player.Interact();
            if (keys.tKey.wasPressedThisFrame) Player.RemoveOptic();
            if (keys.iKey.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame) Player.Inspect();
            if (keys.qKey.wasPressedThisFrame) Player.ToggleBag(); // A sur un clavier français
            if (keys.gKey.wasPressedThisFrame) Player.Drop();
            if (keys.tabKey.wasPressedThisFrame) Player.Menu();
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus) =>
            (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);
    }
}
