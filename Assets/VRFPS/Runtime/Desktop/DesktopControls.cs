using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Touches et souris du joueur clavier-souris. Touches : <see cref="KeyMap"/>. Échap : le menu.</summary>
    [DefaultExecutionOrder(-60)] // avant DesktopPlayer
    public class DesktopControls : MonoBehaviour
    {
        /// <summary>Degrés par point de souris ; réduit d'autant en visant.</summary>
        public float Sensitivity = 0.08f;
        public float AimFactor = 0.7f;

        public DesktopPlayer Player;

        void Awake() => Sensitivity = Preferences.Sensitivity;

        void OnDisable() => Cursor.lockState = CursorLockMode.None;

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null || !Player) return;
            if (Player.HandsOn) { Inspect(keys, mouse); return; }
            if (_handsOn) { _handsOn = false; Player.PointerHeld = false; Cursor.lockState = CursorLockMode.Locked; } // vue refermée d'elle-même
            if (keys.escapeKey.wasPressedThisFrame)
            {
                // Le menu se vise du regard : la souris reste prise. À terre il n'y en a pas : Échap la rend.
                Cursor.lockState = Player.Frozen ? CursorLockMode.None : CursorLockMode.Locked;
                if (!Player.Frozen) Player.Menu();
            }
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
            Player.Move = Walk(keys, mouse);
            var at = mouse.position.ReadValue();
            Player.Pointer = new Vector2(at.x, Screen.height - at.y);
            Player.PointerHeld = mouse.leftButton.isPressed;
            bool close = keys.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame || KeyMap.Pressed(GameKey.Inspect, keys, mouse);
            if (Player.Bagging) { if (close || KeyMap.Pressed(GameKey.Bag, keys, mouse)) Player.ToggleBag(); }
            else if (Player.Reloading) { if (close || KeyMap.Pressed(GameKey.Reload, keys, mouse)) Player.StopReload(); }
            else if (close) Player.Inspect();
        }

        /// <summary>Applique l'état des touches et de la souris de cette image au joueur.</summary>
        public void Read(Keyboard keys, Mouse mouse)
        {
            bool Held(GameKey k) => KeyMap.Held(k, keys, mouse);
            bool Pressed(GameKey k) => KeyMap.Pressed(k, keys, mouse);
            Player.Look(mouse.delta.ReadValue() * (Sensitivity * Mathf.Lerp(1f, AimFactor, Player.Aiming)));
            if (Player.Frozen)
            {
                Player.Move = Vector2.zero;
                Player.Fire = Player.Aim = Player.Sprint = false;
                return;
            }
            Player.Move = Walk(keys, mouse);
            Player.Sprint = Held(GameKey.Run);
            Player.Fire = Held(GameKey.Fire);
            Player.Aim = Held(GameKey.Aim);
            if (Pressed(GameKey.Crouch)) Player.Crouch = !Player.Crouch;

            if (Pressed(GameKey.Slot1)) Player.Slot(WeaponLocation.BackRight);
            if (Pressed(GameKey.Slot2)) Player.Slot(WeaponLocation.BackLeft);
            if (Pressed(GameKey.Slot3)) Player.Slot(WeaponLocation.Thigh);
            if (Pressed(GameKey.Reload)) Player.ReloadByHand();
            if (Pressed(GameKey.Cycle)) Player.Cycle();
            if (Pressed(GameKey.Mode)) Player.FireMode();
            if (Pressed(GameKey.BoltCatch)) Player.BoltCatch();
            if (Pressed(GameKey.Interact)) Player.Interact();
            if (Pressed(GameKey.Optic)) Player.RemoveOptic();
            if (Pressed(GameKey.Inspect) || KeyMap.SpareWheel(mouse)) Player.Inspect();
            if (Pressed(GameKey.Bag)) Player.ToggleBag();
            if (Pressed(GameKey.Drop)) Player.Drop();
        }

        static Vector2 Walk(Keyboard keys, Mouse mouse)
        {
            float Axis(GameKey plus, GameKey minus) => (KeyMap.Held(plus, keys, mouse) ? 1f : 0f) - (KeyMap.Held(minus, keys, mouse) ? 1f : 0f);
            return new Vector2(Axis(GameKey.Right, GameKey.Left), Axis(GameKey.Forward, GameKey.Back));
        }
    }
}
