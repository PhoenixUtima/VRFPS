using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Net;

namespace VRFPS.Desktop
{
    /// <summary>Par-dessus l'image du joueur clavier-souris : réticule, arme tenue, messages, aide (H), état de la connexion.</summary>
    public class DesktopOverlay : MonoBehaviour
    {
        const string Help =
            "ZQSD  se déplacer        Maj  courir        C  s'accroupir\n" +
            "Souris  regarder         Clic gauche  tirer, cliquer un écran        Clic droit  viser (en joue, plus précis)\n" +
            "1  arme du dos (droite)   2  arme du dos (gauche)   3  pistolet        même touche : ranger\n" +
            "R  recharger à la souris    F  armer / pomper / verrou    V  mode de tir    B  arrêtoir\n" +
            "E  prendre, poser, appuyer    I  voir l'arme de près, changer le viseur    G  lâcher\n" +
            "Tab  menu    Échap  libérer la souris    F11  fenêtre / plein écran    H  cacher cette aide";

        public DesktopPlayer Player;
        static bool _help = true; // gardé d'une reconnexion à l'autre
        GUIStyle _text, _center, _big;

        void Awake() => useGUILayout = false; // tout est placé à la main : pas de passe de mise en page

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) _help = !_help;
        }

        void OnGUI()
        {
            if (!Player || UI.LoadingScreen.Covering) return;
            float unit = Mathf.Max(12f, Screen.height / (TouchControls.Wanted ? 30f : 48f)); // un téléphone se lit de plus loin que sa taille
            _text ??= new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
            _center ??= new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };
            _big ??= new GUIStyle(_center) { fontStyle = FontStyle.Bold };
            _text.fontSize = _center.fontSize = Mathf.RoundToInt(unit * 0.8f);

            float w = Screen.width, h = Screen.height;
            var nm = NetworkManager.Singleton;
            if (!Player.Ready)
            {
                bool host = nm && nm.IsServer;
                Label(new Rect(0f, h * 0.5f - unit, w, unit * 2f), host ? "Démarrage…" : "Connexion à la partie…", _center);
                return;
            }
            if (Player.Aiming < 0.5f && !Player.Frozen && !Player.Inspecting && !Player.Reloading)
            {
                // Pas de point au centre : quatre traits, écartés de ce dont la balle peut s'écarter.
                var eye = Camera.main;
                float gap = Mathf.Max(h / 110f, eye ? Mathf.Tan(Player.Dispersion * Mathf.Deg2Rad) / Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * h * 0.5f : 0f);
                float len = h / 90f, thick = Mathf.Max(2f, h / 480f), cx = w * 0.5f, cy = h * 0.5f;
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = cx + s * (gap + len * 0.5f), y = cy + s * (gap + len * 0.5f);
                    Tick(new Rect(x - len * 0.5f, cy - thick * 0.5f, len, thick));
                    Tick(new Rect(cx - thick * 0.5f, y - len * 0.5f, thick, len));
                }
            }
            if (Player.Toast is string toast) Label(new Rect(0f, h * 0.62f, w, unit * 2f), toast, _center);
            if (!Player.Frozen && Player.WeaponLine is string weapon) Label(new Rect(0f, h - unit * 2f, w, unit * 1.6f), weapon, _center);
            if (Player.Inspecting) ShowInspect(w, h);
            else if (Player.Reloading) ShowReload(w, h, unit);
            else if (!TouchControls.Wanted && Cursor.lockState != CursorLockMode.Locked) Label(new Rect(0f, h * 0.55f, w, unit * 2f), "Cliquer pour jouer", _center);
            if (MatchStatus.Line.Length > 0) Label(new Rect(0f, unit * 8f, w, unit * 1.6f), MatchStatus.Line, _center);
            var hud = VRFPS.UI.MatchHud.Current;
            if (hud && hud.Shown)
            {
                Label(new Rect(0f, unit * 0.4f, w, unit * 1.6f), hud.Top, _center);
                Label(new Rect(0f, unit * 1.7f, w, unit * 1.6f), hud.Own, _center);
                _big.fontSize = Mathf.RoundToInt(unit * 1.5f);
                Label(new Rect(0f, h * 0.22f, w, unit * 3f), hud.Big, _big);
            }
            if (_help && !TouchControls.Wanted) Label(new Rect(unit, unit, w - 2f * unit, unit * 7f), Help, _text);
        }

        static readonly string[] OpticNames = { "", "Point rouge", "Holographique", "Lunette x4", "Lunette x8", "Vision nocturne", "Thermique" };
        static string NameOf(Core.Optic o) => (int)o < OpticNames.Length ? OpticNames[(int)o] : o.ToString();

        void ShowInspect(float w, float h)
        {
            var at = Event.current.mousePosition;
            var choices = Player.InspectChoices();
            var mounted = Player.MountedRect();
            bool on = mounted.HasValue && mounted.Value.Contains(at);
            for (int i = 0; i < choices.Count; i++)
            {
                var r = DesktopPlayer.ChoiceRect(i, choices.Count, w, h);
                bool over = r.Contains(at) && Player.Dragged == null;
                Fill(r, over ? new Color(0.85f, 0.55f, 0.15f, 0.9f) : new Color(0.08f, 0.09f, 0.1f, 0.8f));
                Label(r, NameOf(choices[i].optic) + (choices[i].count > 1 ? $"  x{choices[i].count}" : ""), _center);
            }
            if (Player.Dragged != null) { if (Player.OverWeapon && Player.WeaponRect() is Rect gun) Frame(gun, Amber); }
            else if (on) Frame(mounted.Value, Amber);
            string text = Player.Dragged != null ? Player.OverWeapon ? "Lâcher : le monter sur l'arme" : "Glisser sur l'arme pour le monter, lâcher ailleurs pour le ranger"
                : mounted.HasValue ? "Glisser le viseur hors de l'arme" + (choices.Count > 0 ? ", ou un autre dessus" : "") : choices.Count > 0 ? "Glisser un viseur sur l'arme" : "Aucun viseur dans l'inventaire";
            Label(new Rect(0f, h * 0.755f, w, h * 0.05f), text + "        I  fermer", _center);
        }

        static readonly Color Amber = new Color(1f, 0.7f, 0.25f, 0.95f);

        /// <summary>Rechargement : quoi faire, la pièce à attraper, et les chargeurs qu'il reste.</summary>
        void ShowReload(float w, float h, float unit)
        {
            var step = Player.Step;
            var stock = Player.Stock();
            bool shells = Player.LoadsShells;
            float beat = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
            var lit = new Color(Amber.r, Amber.g, Amber.b, beat);
            for (int i = 0; i < stock.Count; i++)
            {
                var r = DesktopPlayer.StockRect(i, stock.Count, w, h);
                Fill(r, new Color(0.08f, 0.09f, 0.1f, 0.8f));
                // Un petit chargeur (ou une cartouche) dessiné, et ses balles.
                float bw = r.width * (shells ? 0.34f : 0.42f), bh = r.height * 0.56f;
                var body = new Rect(r.center.x - bw * 0.5f, r.y + r.height * 0.08f, bw, bh);
                Fill(body, shells ? new Color(0.62f, 0.16f, 0.10f) : new Color(0.36f, 0.38f, 0.40f));
                Fill(shells ? new Rect(body.x, body.yMax - bh * 0.24f, bw, bh * 0.24f) : new Rect(body.x + bw * 0.12f, body.y - 3f, bw * 0.76f, 5f), new Color(0.85f, 0.66f, 0.32f));
                if (!shells) Label(new Rect(r.x, r.yMax - r.height * 0.32f, r.width, r.height * 0.3f), stock[i].ToString(), _center);
                if (i == 0 && step == ReloadStep.Insert && !Player.PointerHeld) Frame(r, lit);
            }
            if (Player.StepRect() is Rect target && (step != ReloadStep.Insert || Player.PointerHeld)) Frame(target, lit);
            string text = step switch
            {
                ReloadStep.TakeOut => "Tire le chargeur hors de l'arme",
                ReloadStep.Insert => shells ? "Glisse une cartouche dans l'arme (ou tire la pompe)" : "Glisse un chargeur dans l'arme",
                ReloadStep.Action => shells ? "Tire la pompe en arrière" : "Tire la culasse en arrière",
                _ => "",
            };
            Label(new Rect(0f, h * 0.76f, w, h * 0.05f), text + "        R  fermer", _center);
        }

        static void Frame(Rect m, Color c)
        {
            Fill(new Rect(m.x, m.y, m.width, 2f), c);
            Fill(new Rect(m.x, m.yMax, m.width, 2f), c);
            Fill(new Rect(m.x, m.y, 2f, m.height), c);
            Fill(new Rect(m.xMax, m.y, 2f, m.height), c);
        }

        static void Tick(Rect r)
        {
            Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0f, 0f, 0f, 0.6f));
            Fill(r, new Color(1f, 1f, 1f, 0.9f));
        }

        static void Fill(Rect r, Color c)
        {
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = was;
        }

        /// <summary>Texte blanc ombré, lisible sur le ciel comme dans le noir.</summary>
        static void Label(Rect r, string s, GUIStyle style)
        {
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, style);
            style.normal.textColor = Color.white;
            GUI.Label(r, s, style);
        }
    }
}
