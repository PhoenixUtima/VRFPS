using System;
using System.Collections.Generic;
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

        public float AimFactor = 0.7f;
        public DesktopPlayer Player;
        public readonly TouchPad Pad = new TouchPad();

        Texture2D _disc;
        GUIStyle _label;
        static readonly string[] Names = { "TIRER", "VISER", "PRENDRE", "RECH.", "ARMER", "ACCROUPI", "DOS D", "DOS G", "PIST.", "MODE", "VISEUR", "LÂCHER", "MENU", "SAC" };

        void Awake() => useGUILayout = false;

        void OnApplicationPause(bool paused) { if (!paused) return; Pad.Release(); if (_grabbing is int id) Up(id); }

        void OnDestroy() { if (_disc) Destroy(_disc); }

        void Update()
        {
            if (!Player) { _following = false; return; }
            Pad.Layout(Screen.safeArea);
            FollowFingers(Touchscreen.current);
            Apply();
        }

        // ---------- Doigts posés sur l'écran ----------

        /// <summary>Dernier doigt vu à chaque place de l'écran ; doigts que l'on suit ; doigts encore posés cette image.</summary>
        readonly List<int> _places = new List<int>();
        readonly HashSet<int> _down = new HashSet<int>(), _live = new HashSet<int>();
        bool _following;

        /// <summary>
        /// Suit les doigts par leur numéro, jamais par l'annonce « levé » : l'écran réutilise aussitôt la place d'un doigt levé, et l'annonce se
        /// perd si un autre se pose dans la même image (manche coincé). Un doigt qu'on ne voit plus est levé ; un numéro nouveau est un doigt posé,
        /// même déjà relevé : il compte alors une image. Ceux déjà là au début ne comptent pas (ils ont touché le menu).
        /// </summary>
        void FollowFingers(Touchscreen screen)
        {
            _live.Clear();
            for (int i = 0; screen != null && i < screen.touches.Count; i++)
            {
                var t = screen.touches[i];
                if (i == _places.Count) _places.Add(0);
                int id = t.touchId.ReadValue();
                var phase = t.phase.ReadValue();
                if (id == 0 || phase == UnityEngine.InputSystem.TouchPhase.None) continue;
                var at = t.position.ReadValue();
                if (id != _places[i])
                {
                    _places[i] = id;
                    if (!_following) continue;
                    _down.Add(id);
                    _live.Add(id);
                    Down(id, at);
                }
                else if (_down.Contains(id) && phase != UnityEngine.InputSystem.TouchPhase.Ended && phase != UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    _live.Add(id);
                    Drag(id, at);
                }
            }
            _following = true;
            if (_down.SetEquals(_live)) return;
            foreach (int id in _down) if (!_live.Contains(id)) Up(id);
            _down.IntersectWith(_live);
        }

        // ---------- Doigt qui attrape (rechargement, viseur, inventaire) ----------

        /// <summary>Bord gauche et bas de l'écran où un doigt marche encore pendant ces gestes (parts de la largeur, de la hauteur).</summary>
        const float WalkWidth = 0.28f, WalkHeight = 0.65f;
        int? _grabbing;

        /// <summary>FERMER : dans le coin du haut, à la place du pistolet, loin de l'arme et des chargeurs.</summary>
        const TouchButton Closer = TouchButton.Thigh;

        void Down(int id, Vector2 at)
        {
            if (Player.HandsOn)
            {
                foreach (var s in Pad.Spots)
                    if (s.Button == Closer && Vector2.Distance(at, s.Center) < s.Radius * 1.15f) { Player.LeaveHands(); return; }
                bool walks = at.x < Screen.width * WalkWidth && at.y < Screen.height * WalkHeight;
                if (!walks)
                {
                    if (_grabbing.HasValue) return;
                    _grabbing = id;
                    PointAt(at);
                    Player.PointerHeld = true;
                    return;
                }
            }
            Pad.Down(id, at);
        }

        void Drag(int id, Vector2 at)
        {
            if (_grabbing == id) PointAt(at); else Pad.Drag(id, at);
        }

        void Up(int id)
        {
            if (_grabbing != id) { Pad.Up(id); return; }
            _grabbing = null;
            Player.PointerHeld = false;
        }

        void PointAt(Vector2 at) => Player.Pointer = new Vector2(at.x, Screen.height - at.y);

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
            if (Player.HandsOn)
            {
                Pad.Aim = false;
                Player.Fire = Player.Aim = Player.Sprint = false;
                return;
            }
            if (_grabbing.HasValue) { _grabbing = null; Player.PointerHeld = false; } // geste fini de lui-même, doigt encore posé
            Player.Sprint = Pad.Run;
            Player.Fire = Pad.Fire;
            Player.Aim = Pad.Aim;
            foreach (var b in pressed)
                switch (b)
                {
                    case TouchButton.Take: Player.Interact(); break;
                    case TouchButton.Reload: Player.ReloadByHand(); break;
                    case TouchButton.Cycle: Player.Cycle(); break;
                    case TouchButton.Crouch: Player.Crouch = !Player.Crouch; break;
                    case TouchButton.BackRight: Player.Slot(WeaponLocation.BackRight); break;
                    case TouchButton.BackLeft: Player.Slot(WeaponLocation.BackLeft); break;
                    case TouchButton.Thigh: Player.Slot(WeaponLocation.Thigh); break;
                    case TouchButton.Mode: Player.FireMode(); break;
                    case TouchButton.Optic: Player.Inspect(); break;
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
            bool hands = Player.HandsOn;
            foreach (var s in Pad.Spots)
            {
                if (hands && s.Button != Closer) continue;
                string name = hands ? "FERMER" : s.Button == TouchButton.Crouch && Player.Crouch ? "DEBOUT" : s.Button == TouchButton.Take && Player.DoorHint is string door ? door == "ouvrir" ? "OUVRIR" : "FERMER" : Names[(int)s.Button];
                bool lit = Pad.Holds(s.Button) || (s.Button == TouchButton.Aim && Pad.Aim) || (s.Button == TouchButton.Crouch && Player.Crouch);
                var tint = s.Button == TouchButton.Fire ? new Color(0.75f, 0.12f, 0.08f) : new Color(0.05f, 0.07f, 0.09f);
                Round(s.Center, s.Radius * 1.05f, new Color(1f, 1f, 1f, 0.22f)); // liseré clair : visible sur un fond sombre
                Round(s.Center, s.Radius, lit ? new Color(0.95f, 0.72f, 0.2f, 0.6f) : new Color(tint.r, tint.g, tint.b, 0.42f));
                _label.fontSize = Mathf.RoundToInt(s.Radius * Mathf.Min(0.46f, 2.3f / name.Length)); // un mot long tient dans son rond
                _label.normal.textColor = new Color(1f, 1f, 1f, 0.92f);
                GUI.Label(Box(s.Center, s.Radius), name, _label);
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
