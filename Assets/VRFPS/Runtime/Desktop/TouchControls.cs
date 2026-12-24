using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Commandes au doigt du téléphone, et leur dessin. Elles donnent au <see cref="DesktopPlayer"/> les mêmes ordres que le clavier et la souris :
    /// le reste du jeu ne fait pas la différence.
    /// </summary>
    [DefaultExecutionOrder(-60)] // avant DesktopPlayer, comme DesktopControls
    public class TouchControls : MonoBehaviour
    {
        static bool? s_forced;
        /// <summary>On joue au doigt : téléphone, ou « -tactile » sur PC (essais, écran tactile).</summary>
        public static bool Wanted
        {
            get => s_forced ?? (Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs() ?? Array.Empty<string>(), "-tactile") >= 0);
            set => s_forced = value; // tests
        }
        public static void Forget() => s_forced = null;

        public float AimFactor = 0.45f;
        public DesktopPlayer Player;
        public readonly TouchPad Pad = new TouchPad();

        Texture2D _disc;
        GUIStyle _label;
        static readonly string[] Names = { "TIRER", "VISER", "PRENDRE", "RECH.", "ARMER", "BAS", "DOS D", "DOS G", "PIST.", "MODE", "VISEUR", "LÂCHER", "MENU", "SAC" };

        void Awake() => useGUILayout = false;

        void OnApplicationPause(bool paused) { if (paused) Pad.Release(); }

        void OnDestroy() { if (_disc) Destroy(_disc); }

        void Update()
        {
            if (!Player) return;
            Pad.Layout(Screen.safeArea);
            var screen = Touchscreen.current;
            if (Player.Bagging) { if (screen != null) PointAt(screen.primaryTouch); return; }
            if (_pointing) { _pointing = false; Player.PointerHeld = false; }
            if (screen != null)
                foreach (var t in screen.touches)
                {
                    int id = t.touchId.ReadValue();
                    var at = t.position.ReadValue();
                    switch (t.phase.ReadValue())
                    {
                        case UnityEngine.InputSystem.TouchPhase.Began: if (t.press.wasPressedThisFrame) Pad.Down(id, at); break;
                        case UnityEngine.InputSystem.TouchPhase.Moved: case UnityEngine.InputSystem.TouchPhase.Stationary: Pad.Drag(id, at); break;
                        case UnityEngine.InputSystem.TouchPhase.Ended: case UnityEngine.InputSystem.TouchPhase.Canceled: Pad.Up(id); break;
                    }
                }
            Apply();
        }

        bool _pointing;

        /// <summary>Inventaire ouvert : le doigt prend et glisse ; seul le bouton SAC répond encore.</summary>
        void PointAt(UnityEngine.InputSystem.Controls.TouchControl touch)
        {
            if (!_pointing) { _pointing = true; Pad.Release(); }
            Player.Move = Vector2.zero;
            Player.Fire = Player.Aim = Player.Sprint = false;
            var at = touch.position.ReadValue();
            if (touch.press.wasPressedThisFrame)
                foreach (var s in Pad.Spots)
                    if (s.Button == TouchButton.Bag && Vector2.Distance(at, s.Center) < s.Radius * 1.15f) { Player.ToggleBag(); return; }
            Player.Pointer = new Vector2(at.x, Screen.height - at.y);
            Player.PointerHeld = touch.press.isPressed;
        }

        /// <summary>Donne au joueur l'état des doigts de cette image.</summary>
        public void Apply()
        {
            Player.Look(Pad.TakeLook() * Mathf.Lerp(1f, AimFactor, Player.Aiming));
            var pressed = Pad.TakePressed();
            if (Player.Frozen)
            {
                Player.Move = Vector2.zero;
                Player.Fire = Player.Aim = Player.Sprint = false;
                return;
            }
            Player.Move = Pad.Move;
            Player.Sprint = Pad.Run;
            Player.Fire = Pad.Fire;
            Player.Aim = Pad.Aim;
            foreach (var b in pressed)
                switch (b)
                {
                    case TouchButton.Take: Player.Interact(); break;
                    case TouchButton.Reload: Player.Reload(); break;
                    case TouchButton.Cycle: Player.Cycle(); break;
                    case TouchButton.Crouch: Player.Crouch = !Player.Crouch; break;
                    case TouchButton.BackRight: Player.Slot(WeaponLocation.BackRight); break;
                    case TouchButton.BackLeft: Player.Slot(WeaponLocation.BackLeft); break;
                    case TouchButton.Thigh: Player.Slot(WeaponLocation.Thigh); break;
                    case TouchButton.Mode: Player.FireMode(); break;
                    case TouchButton.Optic: Player.RemoveOptic(); break;
                    case TouchButton.Drop: Player.Drop(); break;
                    case TouchButton.Bag: Player.ToggleBag(); break;
                    case TouchButton.Menu: Player.Menu(); break;
                }
        }

        // ---------- Dessin ----------

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Player || !Player.Ready || Player.Frozen || UI.LoadingScreen.Covering) return;
            if (!_disc) _disc = Disc();
            _label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            foreach (var s in Pad.Spots)
            {
                if (Player.Bagging && s.Button != TouchButton.Bag) continue;
                bool lit = Pad.Holds(s.Button) || (s.Button == TouchButton.Aim && Pad.Aim) || (s.Button == TouchButton.Crouch && Player.Crouch);
                var tint = s.Button == TouchButton.Fire ? new Color(0.75f, 0.12f, 0.08f) : new Color(0.05f, 0.07f, 0.09f);
                Round(s.Center, s.Radius * 1.05f, new Color(1f, 1f, 1f, 0.22f)); // liseré clair : visible sur un fond sombre
                Round(s.Center, s.Radius, lit ? new Color(0.95f, 0.72f, 0.2f, 0.6f) : new Color(tint.r, tint.g, tint.b, 0.42f));
                _label.fontSize = Mathf.RoundToInt(s.Radius * Mathf.Min(0.46f, 2.3f / Names[(int)s.Button].Length)); // un mot long tient dans son rond
                _label.normal.textColor = new Color(1f, 1f, 1f, 0.92f);
                GUI.Label(Box(s.Center, s.Radius), Names[(int)s.Button], _label);
            }
            if (Pad.Stick is (Vector2 center, Vector2 thumb))
            {
                float r = TouchPad.StickReach * Screen.safeArea.height;
                Round(center, r, new Color(1f, 1f, 1f, 0.14f));
                Round(thumb, r * 0.45f, Pad.Run ? new Color(0.95f, 0.72f, 0.2f, 0.65f) : new Color(1f, 1f, 1f, 0.45f));
            }
        }

        static Rect Box(Vector2 center, float r) => new Rect(center.x - r, Screen.height - center.y - r, 2f * r, 2f * r);

        void Round(Vector2 center, float r, Color c)
        {
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Box(center, r), _disc);
            GUI.color = was;
        }

        /// <summary>Disque blanc au bord adouci, un peu plus marqué sur son tour.</summary>
        static Texture2D Disc()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude / (n * 0.5f);
                    float a = Mathf.Clamp01((1f - d) * n * 0.25f) * (d > 0.92f ? 1f : 0.8f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
