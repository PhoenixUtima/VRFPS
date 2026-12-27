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

        static Texture2D s_disc, s_ring, s_arcs;
        static GUIStyle s_label;
        static readonly string[] Names = { "TIRER", "VISER", "PRENDRE", "RECH.", "ARMER", "ACCROUPI", "DOS D", "DOS G", "PIST.", "MODE", "VISEUR", "LÂCHER", "MENU", "SAC", "CULASSE", "ÔTER", "MAIN G", "TIRER G", "GREN.", "FUMI.", "SOIN", "PLAQUE", "PARLER", "LAMPE", "PENCHER G", "PENCHER D", "COUP", "SIGNALER", "MOLOTOV" };
        internal static string NameOf(TouchButton b) => Names[(int)b];
        const string PrefKey = "VRFPS.Boutons4", StraightKey = "VRFPS.Boutons3", SwappedKey = "VRFPS.Boutons2", OldPrefKey = "VRFPS.Boutons";
        static TouchLayout s_layout;
        /// <summary>Places choisies sur ce téléphone.</summary>
        public static TouchLayout Choice => s_layout ??= Kept();

        static TouchLayout Kept()
        {
            if (PlayerPrefs.HasKey(PrefKey)) return TouchLayout.Parse(PlayerPrefs.GetString(PrefKey, ""));
            bool straight = PlayerPrefs.HasKey(StraightKey), swapped = PlayerPrefs.HasKey(SwappedKey);
            var old = TouchLayout.Parse(PlayerPrefs.GetString(straight ? StraightKey : swapped ? SwappedKey : OldPrefKey, ""));
            if (!straight && !swapped) TouchPad.FromBefore(old, Screen.safeArea);
            if (!straight) TouchPad.FromSwapped(old);
            TouchPad.FromStraight(old);
            return old;
        }
        static int s_version;
        int _version;

        /// <summary>Garde les places choisies et les montre tout de suite.</summary>
        public static void Keep()
        {
            PlayerPrefs.SetString(PrefKey, Choice.ToString());
            PlayerPrefs.Save();
            s_version++;
        }

        void Awake() => useGUILayout = false;

        void OnApplicationPause(bool paused) { if (!paused) return; Pad.Release(); if (_grabbing is int id) Up(id); }

        void Update()
        {
            if (!Player) { _following = false; return; }
            Pad.Layout(Screen.safeArea, Choice, _version != s_version);
            _version = s_version;
            if (TouchEditor.Open || FlatMenu.IsOpen)
            {
                Pad.Release();
                _following = false;
                _tap = 0;
                Player.Still();
                Voice.PlayerVoice.Held = false;
                return;
            }
            HideUseless();
            FollowFingers(Touchscreen.current);
            Apply();
        }

        /// <summary>Il en reste, ou elle est en main et peut encore se ranger.</summary>
        bool Offered(GrenadeKind key) => !Player.PinOut && (Player.NextGrenade(key).HasValue || Player.InThrow is GrenadeKind held && KeyOf(held) == key);

        static GrenadeKind KeyOf(GrenadeKind kind) => kind == GrenadeKind.Impact ? GrenadeKind.Frag : kind == GrenadeKind.Flash ? GrenadeKind.Smoke : kind;

        /// <summary>Un bouton de grenade dit ce qu'il va sortir.</summary>
        string GrenadeLabel(TouchButton b)
        {
            if (b != TouchButton.Frag && b != TouchButton.Smoke && b != TouchButton.Molotov) return null;
            var next = Player.NextGrenade(b == TouchButton.Frag ? GrenadeKind.Frag : b == TouchButton.Smoke ? GrenadeKind.Smoke : GrenadeKind.Molotov);
            return next == null ? "RANGER" : next == GrenadeKind.Impact ? "IMPACT" : next == GrenadeKind.Flash ? "AVEUGL." : Names[(int)b];
        }

        /// <summary>Ne laisse à l'écran que les boutons qui servent maintenant.</summary>
        void HideUseless()
        {
            if (!Player.Ready) return;
            // Micro toujours ouvert : rien à toucher. Éteint : le même bouton l'allume.
            Pad.Hide(TouchButton.Talk, Player.MicAlways);
            Voice.PlayerVoice.Held = Pad.Holds(TouchButton.Talk);
            if (Voice.PlayerVoice.Held && !Voice.PlayerVoice.ByPressing) Player.MicByPressing();
            bool gun = Player.Armed;
            foreach (var b in new[] { TouchButton.Mode, TouchButton.Optic, TouchButton.Drop, TouchButton.Reload, TouchButton.Cycle, TouchButton.Fire }) Pad.Hide(b, !gun && !(b == TouchButton.Fire && Player.InThrow.HasValue));
            Pad.Hide(TouchButton.Aim, !gun || Player.TwoGuns || Player.InThrow.HasValue);
            Pad.Hide(TouchButton.LeftFire, !Player.TwoGuns);
            Pad.Hide(TouchButton.Frag, !Offered(GrenadeKind.Frag));
            Pad.Hide(TouchButton.Smoke, !Offered(GrenadeKind.Smoke));
            Pad.Hide(TouchButton.Molotov, !Offered(GrenadeKind.Molotov));
            Pad.Hide(TouchButton.Bandage, !Player.CanCare(CareKind.Bandage));
            Pad.Hide(TouchButton.Plate, !Player.CanCare(CareKind.Plate));
            Pad.Hide(TouchButton.Catch, !Player.HasBoltCatch);
            Pad.Hide(TouchButton.Unmount, !Player.HasOptic);
            Pad.Hide(TouchButton.Light, !Player.HasSide);
            Pad.Hide(TouchButton.BackRight, !gun && !Player.InHolster(WeaponLocation.BackRight));
            Pad.Hide(TouchButton.BackLeft, !gun && !Player.InHolster(WeaponLocation.BackLeft));
            Pad.Hide(TouchButton.Thigh, !gun && !Player.InHolster(WeaponLocation.Thigh));
        }

        /// <summary>Bouton de la main gauche tenu : c'est elle qui sort l'arme, en plus de celle de l'autre main.</summary>
        void Draw(WeaponLocation from)
        {
            if (!Pad.Holds(TouchButton.LeftHand)) { Player.Slot(from); return; }
            Pad.Spend(TouchButton.LeftHand);
            Player.DrawWith(HandSide.Left, from);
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

        /// <summary>Menu ouvert : de quoi changer la place des boutons, en bas à gauche.</summary>
        static Rect EditRect => new Rect(Screen.safeArea.xMin + Screen.height * 0.03f, Screen.height * 0.87f, Screen.height * 0.34f, Screen.height * 0.1f);

        void Down(int id, Vector2 at)
        {
            if (Player.Frozen && EditRect.Contains(new Vector2(at.x, Screen.height - at.y))) { TouchEditor.Begin(); return; }
            if (Player.HandsOn)
            {
                // FERMER : dans le coin du haut, loin de l'arme et des chargeurs, où que soient les autres boutons.
                if (Vector2.Distance(at, Pad.Corner.Center) < Pad.Corner.Radius * 1.15f) { Player.LeaveHands(); return; }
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
            if (!Player.Frozen && !Player.HandsOn && !Pad.OnButton(at)) (_tap, _tapAt, _tapFrom) = (id, Time.unscaledTime, at);
            Pad.Down(id, at);
        }

        /// <summary>Doigt posé hors des boutons : levé vite et sans glisser, il ouvre l'écran du décor qu'il a touché.</summary>
        int _tap;
        float _tapAt;
        Vector2 _tapFrom;
        const float TapSeconds = 0.3f, TapSlide = 0.025f;

        void Drag(int id, Vector2 at)
        {
            if (_tap == id && Vector2.Distance(at, _tapFrom) > TapSlide * Screen.height) _tap = 0;
            if (_grabbing == id) PointAt(at); else Pad.Drag(id, at);
        }

        void Up(int id)
        {
            if (_grabbing != id)
            {
                Pad.Up(id);
                if (_tap != id) return;
                _tap = 0;
                if (Time.unscaledTime - _tapAt < TapSeconds) Player.TouchScreen(_tapFrom);
                return;
            }
            _grabbing = null;
            Player.PointerHeld = false;
        }

        void PointAt(Vector2 at) => Player.Pointer = new Vector2(at.x, Screen.height - at.y);

        /// <summary>L'appui sur PRENDRE a servi à relever quelqu'un : le lever ne prend rien.</summary>
        bool _raised;
        float _takeAt;

        /// <summary>Donne au joueur l'état des doigts de cette image.</summary>
        public void Apply()
        {
            Player.Look(Pad.TakeLook() * Mathf.Lerp(1f, AimFactor, Player.Aiming));
            var pressed = Pad.TakePressed();
            bool free = !Player.Frozen && !Player.HandsOn;
            Player.Arms[0] = free ? Pad.Arm(TouchButton.LeftHand) : null;
            Player.Raising = free && Player.CanRaise && Pad.Holds(TouchButton.Take);
            if (!Pad.Holds(TouchButton.Take)) _takeAt = Time.unscaledTime;
            Player.Nailing = free && Pad.Holds(TouchButton.Take) && (Player.Nailing || (!_raised && Time.unscaledTime - _takeAt > DesktopControls.ArmAfter)) && Player.CanNail;
            bool spent = _raised;
            _raised = Player.Raising || Player.Nailing || (_raised && Pad.Holds(TouchButton.Take));
            Player.Arms[1] = free && !_raised ? Pad.Arm(TouchButton.Take) : null;
            Player.FireOther = free && Pad.Holds(TouchButton.LeftFire);
            Player.OneButton = true;
            Player.Care = !free ? (CareKind?)null : Pad.Holds(TouchButton.Bandage) ? CareKind.Bandage : Pad.Holds(TouchButton.Plate) ? CareKind.Plate : (CareKind?)null;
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
            if (Pad.Run) Player.Peek = 0;
            Player.Fire = Pad.Fire;
            if (Player.TwoGuns) Pad.Aim = false;
            Player.Aim = Pad.Aim;
            Player.CrouchKey(System.Linq.Enumerable.Contains(pressed, TouchButton.Crouch), Pad.Holds(TouchButton.Crouch));
            foreach (var b in pressed)
                switch (b)
                {
                    case TouchButton.Take: if (!spent) Player.Interact(); break;
                    case TouchButton.LeftHand: Player.TakeWith(HandSide.Left); break;
                    case TouchButton.Frag: Player.Grenade(GrenadeKind.Frag); break;
                    case TouchButton.Smoke: Player.Grenade(GrenadeKind.Smoke); break;
                    case TouchButton.Molotov: Player.Grenade(GrenadeKind.Molotov); break;
                    case TouchButton.Reload: Player.ReloadByHand(); break;
                    case TouchButton.Cycle: Player.Cycle(); break;
                    case TouchButton.BackRight: Draw(WeaponLocation.BackRight); break;
                    case TouchButton.BackLeft: Draw(WeaponLocation.BackLeft); break;
                    case TouchButton.Thigh: Draw(WeaponLocation.Thigh); break;
                    case TouchButton.Mode: Player.FireMode(); break;
                    case TouchButton.Optic: Player.Inspect(); break;
                    case TouchButton.Drop: Player.Drop(); break;
                    case TouchButton.Bag: Player.ToggleBag(); break;
                    case TouchButton.Catch: Player.BoltCatch(); break;
                    case TouchButton.Unmount: Player.RemoveOptic(); break;
                    case TouchButton.Light: Player.SwitchSide(); break;
                    case TouchButton.LeanLeft: Player.Peek = Player.Peek < 0 ? 0 : -1; break;
                    case TouchButton.LeanRight: Player.Peek = Player.Peek > 0 ? 0 : 1; break;
                    case TouchButton.Strike: Player.Strike(); break;
                    case TouchButton.Mark: Player.MarkPlace(); break;
                    case TouchButton.Menu: Player.Menu(); break;
                }
        }

        // ---------- Dessin ----------

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Player || !Player.Ready || UI.LoadingScreen.Covering || TouchEditor.Open || FlatMenu.IsOpen) return;
            if (Player.Frozen)
            {
                TouchEditor.Plate(EditRect, "Boutons", false);
                return;
            }
            if (Player.HandsOn) Draw(Pad.Corner, "FERMER", false, outlined: true);
            else ShowArcs();
            if (!Player.HandsOn) foreach (var s in Pad.Spots)
            {
                if (Pad.Hidden(s.Button)) continue;
                string name = Player.InThrow is GrenadeKind held && s.Button == TouchButton.Fire ? Player.PinOut ? "LANCER" : held == GrenadeKind.Molotov ? "ALLUMER" : "GOUPILLE" : GrenadeLabel(s.Button) is string which ? which : s.Button == TouchButton.Crouch && Player.Crouch ? "DEBOUT" : s.Button == TouchButton.Take && Player.CanRaise ? "RELEVER" : s.Button == TouchButton.Take && Player.AimedScreen ? "OUVRIR" : s.Button == TouchButton.Talk && !Voice.PlayerVoice.ByPressing ? "MICRO" : s.Button == TouchButton.Take && Player.DoorHint is string door ? door == "ouvrir" ? "OUVRIR" : "FERMER" : s.Button == TouchButton.Take && !Player.CanTake && Player.CanNail ? "CLOUER" : Names[(int)s.Button];
                bool lit = Pad.Holds(s.Button) || (s.Button == TouchButton.Aim && Pad.Aim) || (s.Button == TouchButton.Crouch && Player.Crouch) || (s.Button == TouchButton.LeanLeft && Player.Peek < 0) || (s.Button == TouchButton.LeanRight && Player.Peek > 0);
                Draw(s, name, lit, HolsterOf(s.Button) is WeaponLocation l ? Player.WeaponIn(l) is WeaponId w ? Short[(int)w] : "ranger" : null);
            }
            if (Pad.Stick is (Vector2 center, Vector2 thumb))
            {
                float r = TouchPad.StickReach * Screen.safeArea.height;
                Ring(center, r, new Color(1f, 1f, 1f, 0.4f));
                Ring(thumb, r * 0.4f, Pad.Run ? new Color(0.94f, 0.54f, 0.14f, 0.95f) : new Color(1f, 1f, 1f, 0.8f));
            }
        }

        static readonly string[] Short = { "1911", "PHX-15", "PHX-12", "PHX-762", "PHX-9 K", "PHX-14 T", "PHX-5 K" };

        static WeaponLocation? HolsterOf(TouchButton b) => b switch
        {
            TouchButton.BackLeft => WeaponLocation.BackLeft,
            TouchButton.BackRight => WeaponLocation.BackRight,
            TouchButton.Thigh => WeaponLocation.Thigh,
            _ => null,
        };

        /// <summary>Deux traits fins autour de TIRER, de part et d'autre des boutons les plus utiles ; rien si le joueur a rangé les boutons autrement.</summary>
        void ShowArcs()
        {
            if (Choice.Moved || Pad.Hidden(TouchButton.Fire)) return;
            if (!s_arcs) s_arcs = Arcs();
            var fire = Pad.Find(TouchButton.Fire);
            var was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.15f, 0.8f, Choice.Opacity));
            GUI.DrawTexture(Box(fire.Center, ArcOut * fire.Radius / 0.105f), s_arcs);
            GUI.color = was;
        }

        const float ArcIn = 0.163f, ArcOut = 0.303f;

        static Texture2D Arcs()
        {
            const int n = 512;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = n * 0.5f - x - 0.5f, dy = y + 0.5f - n * 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float turn = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, ends = Mathf.Clamp01((turn + 28f) / 12f) * Mathf.Clamp01((112f - turn) / 12f);
                    float line = Mathf.Max(Mathf.Clamp01(1.6f - Mathf.Abs(d - (n * 0.5f - 3f))), 0.6f * Mathf.Clamp01(1.6f - Mathf.Abs(d - n * 0.5f * ArcIn / ArcOut)));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(line * ends * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>
        /// Un bouton : son nom seul, et un trait fin autour de TIRER ; dessous, en petit, l'arme rangée là. <paramref name="outlined"/> : avec son rond, pour
        /// voir sa taille (page « Boutons »).
        /// </summary>
        internal static void Draw(in TouchPad.Spot s, string name, bool lit, string under = null, bool outlined = false)
        {
            s_label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            // L'écrit s'efface moins vite que le reste.
            float o = Choice.Opacity, ink = Mathf.Lerp(0.35f, 1.15f, o);
            bool fire = s.Button == TouchButton.Fire;
            if (lit || outlined) Round(s.Center, s.Radius, lit ? new Color(0.94f, 0.54f, 0.14f, 0.45f * Mathf.Max(o, 0.4f)) : new Color(0.03f, 0.04f, 0.05f, 0.45f * o));
            if (lit || fire || outlined) Ring(s.Center, s.Radius, lit || fire ? new Color(0.94f, 0.54f, 0.14f, Mathf.Max(0.35f, o)) : new Color(0.93f, 0.92f, 0.89f, 0.7f * o));
            s_label.fontSize = Mathf.RoundToInt(fire ? s.Radius * Mathf.Min(0.34f, 2.3f / name.Length) : Mathf.Min(Screen.safeArea.height * 0.024f * Choice[s.Button].z, s.Radius * 2.9f / name.Length)); // tous pareils, un mot long tient dans son rond
            Text(Box(s.Center + Vector2.up * (under == null ? 0f : s.Radius * 0.2f), s.Radius), name, new Color(0.97f, 0.96f, 0.93f, ink));
            if (under == null) return;
            s_label.fontSize = Mathf.RoundToInt(s.Radius * Mathf.Min(0.33f, 2.7f / under.Length));
            Text(Box(s.Center - Vector2.up * (s.Radius * 0.3f), s.Radius), under, new Color(1f, 0.80f, 0.52f, ink));
        }

        /// <summary>Écrit sans fond : une ombre le détache d'un mur clair.</summary>
        static void Text(Rect r, string text, Color c)
        {
            float d = Mathf.Max(1f, s_label.fontSize * 0.07f);
            s_label.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.85f);
            GUI.Label(new Rect(r.x + d, r.y + d, r.width, r.height), text, s_label);
            GUI.Label(new Rect(r.x - d * 0.5f, r.y, r.width, r.height), text, s_label);
            s_label.normal.textColor = c;
            GUI.Label(r, text, s_label);
        }

        static Rect Box(Vector2 center, float r) => new Rect(center.x - r, Screen.height - center.y - r, 2f * r, 2f * r);

        static void Round(Vector2 center, float r, Color c)
        {
            if (!s_disc) s_disc = Disc();
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Box(center, r), s_disc);
            GUI.color = was;
        }

        static void Ring(Vector2 center, float r, Color c)
        {
            if (!s_ring) s_ring = Disc(true);
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Box(center, r), s_ring);
            GUI.color = was;
        }

        /// <summary>Disque blanc au bord adouci, ou seulement son tour.</summary>
        static Texture2D Disc(bool ring = false)
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude / (n * 0.5f);
                    float a = Mathf.Clamp01((1f - d) * n * 0.25f) * (ring ? Mathf.Clamp01((d - 0.955f) * n * 0.25f) : 1f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
