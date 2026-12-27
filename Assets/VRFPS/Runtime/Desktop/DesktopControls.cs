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
            if (FlatMenu.IsOpen)
            {
                // Page à plat : la souris est libre et la clique ; Échap la ferme.
                Cursor.lockState = CursorLockMode.None;
                _flat = true;
                Player.PointerHeld = false;
                Player.Still();
                if (keys.escapeKey.wasPressedThisFrame) FlatMenu.Current.Back();
                return;
            }
            if (_flat)
            {
                Cursor.lockState = CursorLockMode.Locked;
                if (mouse.leftButton.isPressed) return; // le clic qui a fermé la page ne tire pas
                _flat = false;
            }
            if (Player.HandsOn) { Inspect(keys, mouse); return; }
            if (_handsOn) { _handsOn = false; Player.PointerHeld = false; Cursor.lockState = CursorLockMode.Locked; } // vue refermée d'elle-même
            if (keys.escapeKey.wasPressedThisFrame)
            {
                // À terre il n'y a pas de menu : Échap rend la souris.
                Cursor.lockState = Player.Frozen ? CursorLockMode.None : CursorLockMode.Locked;
                if (!Player.Frozen) Player.Menu();
            }
            bool captured = Cursor.lockState == CursorLockMode.Locked && Application.isFocused;
            if (!captured)
            {
                // Souris libre : rien ne bouge ; un clic dans la fenêtre la reprend (sans tirer).
                Player.Arms[0] = Player.Arms[1] = null;
                Player.FireOther = false; Player.Care = null; Player.Raising = Player.Nailing = false; Player.Peek = 0;
                Player.Move = Vector2.zero;
                Player.Fire = Player.Aim = Player.Sprint = false;
                if (Application.isFocused && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
                return;
            }
            Read(keys, mouse);
        }

        bool _handsOn, _flat;
        CareKind _care;

        /// <summary>Arme inclinée (viseur, rechargement) ou inventaire ouvert : on peut marcher, la souris attrape et déplace.</summary>
        void Inspect(Keyboard keys, Mouse mouse)
        {
            Cursor.lockState = CursorLockMode.None;
            _handsOn = true;
            Player.Arms[0] = Player.Arms[1] = null;
            Player.FireOther = false; Player.Care = null; Player.Raising = Player.Nailing = false; Player.Peek = 0;
            Player.Fire = Player.Aim = Player.Sprint = false;
            Player.Move = Walk(keys, mouse);
            var at = mouse.position.ReadValue();
            Player.Pointer = new Vector2(at.x, Screen.height - at.y);
            Player.PointerHeld = mouse.leftButton.isPressed;
            bool close = keys.escapeKey.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame || KeyMap.Pressed(GameKey.Inspect, keys, mouse);
            if (Player.Bagging) { if (close || KeyMap.Pressed(GameKey.Bag, keys, mouse)) Player.ToggleBag(); }
            else if (Player.Filling) { if (close || KeyMap.Pressed(GameKey.Interact, keys, mouse)) Player.StopFilling(); }
            else if (Player.Reloading) { if (close || KeyMap.Pressed(GameKey.Reload, keys, mouse)) Player.StopReload(); }
            else if (close) Player.Inspect();
        }

        /// <summary>Applique l'état des touches et de la souris de cette image au joueur.</summary>
        public void Read(Keyboard keys, Mouse mouse)
        {
            bool Held(GameKey k) => KeyMap.Held(k, keys, mouse);
            bool Pressed(GameKey k) => KeyMap.Pressed(k, keys, mouse);
            var moved = mouse.delta.ReadValue();
            HoldHands(keys, mouse, moved);
            // Un bras déplacé garde la souris pour lui : le regard ne tourne pas.
            if (Player.Pushing || (!Player.Arms[0].HasValue && !Player.Arms[1].HasValue)) Player.Look(moved * (Sensitivity * Mathf.Lerp(1f, AimFactor, Player.Aiming)));
            if (Player.Frozen)
            {
                Player.Move = Vector2.zero;
                Player.Fire = Player.FireOther = Player.Aim = Player.Sprint = false; Player.Care = null; Player.Raising = Player.Nailing = false; Player.Peek = 0;
                return;
            }
            Player.Move = Walk(keys, mouse);
            Player.Sprint = Held(GameKey.Run);
            Player.Fire = Held(GameKey.Fire);
            Player.Aim = Held(GameKey.Aim) && !Player.TwoGuns;
            Player.FireOther = Held(GameKey.Aim) && Player.TwoGuns; // une arme par main : le bouton de visée tire la seconde
            Player.Peek = (Held(GameKey.LeanRight) ? 1 : 0) - (Held(GameKey.LeanLeft) ? 1 : 0);
            Player.CrouchKey(Pressed(GameKey.Crouch), Held(GameKey.Crouch));

            // Une touche pour deux commandes : la situation choisit (KeySharing, paires « sans gêne »).
            bool Same(GameKey a, GameKey b) => KeyMap.Now.Shared(a, b);
            if (Same(GameKey.Bandage, GameKey.Plate))
            {
                if (Pressed(GameKey.Bandage)) _care = Player.CanCare(CareKind.Bandage) ? CareKind.Bandage : CareKind.Plate; // choisi à l'appui : un seul soin par appui
                Player.Care = Held(GameKey.Bandage) ? _care : (CareKind?)null;
            }
            else Player.Care = Held(GameKey.Bandage) ? CareKind.Bandage : Held(GameKey.Plate) ? CareKind.Plate : (CareKind?)null;
            if (Pressed(GameKey.Frag)) Player.Grenade(GrenadeKind.Frag);
            if (Pressed(GameKey.Smoke)) Player.Grenade(GrenadeKind.Smoke);
            if (Pressed(GameKey.Molotov)) Player.Grenade(GrenadeKind.Molotov);
            if (Same(GameKey.Slot1, GameKey.Slot2)) { if (Pressed(GameKey.Slot1)) Draw(Player.OtherBack); }
            else
            {
                if (Pressed(GameKey.Slot1)) Draw(WeaponLocation.BackRight);
                if (Pressed(GameKey.Slot2)) Draw(WeaponLocation.BackLeft);
            }
            if (Pressed(GameKey.Slot3)) Draw(WeaponLocation.Thigh);
            bool release = Pressed(GameKey.BoltCatch) && Player.BoltOpen;
            bool taken = Same(GameKey.BoltCatch, GameKey.Reload) || Same(GameKey.BoltCatch, GameKey.Cycle);
            if (Pressed(GameKey.Reload) && !(Same(GameKey.BoltCatch, GameKey.Reload) && release && Player.RoundsReady)) Player.ReloadByHand();
            if (Pressed(GameKey.Cycle) && !(Same(GameKey.BoltCatch, GameKey.Cycle) && release)) Player.Cycle();
            if (Pressed(GameKey.Mode)) Player.FireMode();
            if (Pressed(GameKey.BoltCatch) && (!taken || release && (Player.RoundsReady || !Same(GameKey.BoltCatch, GameKey.Reload)))) Player.BoltCatch();
            if (Pressed(GameKey.Optic)) Player.RemoveOptic();
            if (Pressed(GameKey.Light)) Player.SwitchSide();
            if (Pressed(GameKey.Inspect) || KeyMap.SpareWheel(mouse)) Player.Inspect();
            if (Pressed(GameKey.Bag)) Player.ToggleBag();
            if (Pressed(GameKey.Drop)) Player.Drop();
            if (Pressed(GameKey.Strike)) Player.Strike();
            if (Pressed(GameKey.Mark)) Player.MarkPlace();
        }

        /// <summary>Temps d'appui sur la touche d'une main au-delà duquel elle déplace ce bras au lieu de prendre (s).</summary>
        public const float ArmAfter = 0.2f;
        readonly float[] _since = { -1f, -1f };
        readonly Vector2[] _slid = new Vector2[2];

        /// <summary>Une touche par main : un appui court prend ou pose ; tenue, la souris déplace ce bras.</summary>
        void HoldHands(Keyboard keys, Mouse mouse, Vector2 moved)
        {
            for (int i = 0; i < 2; i++)
            {
                var key = i == 0 ? GameKey.LeftHand : GameKey.Interact;
                bool held = KeyMap.Held(key, keys, mouse) && !Player.Frozen;
                if (KeyMap.Pressed(key, keys, mouse)) { _since[i] = Time.unscaledTime; _slid[i] = Vector2.zero; }
                if (i == 1)
                {
                    // Un allié à terre : la touche tenue le relève, et ne prend rien d'autre.
                    Player.Raising = held && Player.CanRaise && (_since[1] >= 0f || Player.Raising);
                    if (Player.Raising) { _since[1] = -1f; Player.Arms[1] = null; continue; }
                    // Devant une ouverture, avec des planches : un appui court ouvre ou ferme, un appui tenu cloue.
                    Player.Nailing = held && (Player.Nailing || (_since[1] >= 0f && Time.unscaledTime - _since[1] > ArmAfter)) && Player.CanNail;
                    if (Player.Nailing) { _since[1] = -1f; Player.Arms[1] = null; continue; }
                }
                bool arm = held && _since[i] >= 0f && Time.unscaledTime - _since[i] > ArmAfter;
                if (arm) Player.Arms[i] = _slid[i] = Vector2.ClampMagnitude(_slid[i] + (Player.Pushing ? Vector2.zero : moved) * (Sensitivity / 0.08f / 900f), 0.6f);
                else Player.Arms[i] = null;
                if (held || _since[i] < 0f) continue;
                if (Time.unscaledTime - _since[i] <= ArmAfter && !Player.Frozen) { if (i == 0) Player.TakeWith(HandSide.Left); else Player.Interact(); }
                _since[i] = -1f;
            }
        }

        /// <summary>Touche de la main gauche tenue : c'est elle qui sort l'arme, en plus de celle de l'autre main.</summary>
        void Draw(WeaponLocation from)
        {
            if (_since[0] < 0f) { Player.Slot(from); return; }
            _since[0] = -1f;
            Player.DrawWith(HandSide.Left, from);
        }

        static Vector2 Walk(Keyboard keys, Mouse mouse)
        {
            float Axis(GameKey plus, GameKey minus) => (KeyMap.Held(plus, keys, mouse) ? 1f : 0f) - (KeyMap.Held(minus, keys, mouse) ? 1f : 0f);
            return new Vector2(Axis(GameKey.Right, GameKey.Left), Axis(GameKey.Forward, GameKey.Back));
        }
    }
}
