using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Net;

namespace VRFPS.Desktop
{
    /// <summary>Par-dessus l'image du joueur clavier-souris : arme tenue, messages, aide (H), état de la connexion.</summary>
    public class DesktopOverlay : MonoBehaviour
    {
        const string Help =
            "ZQSD  se déplacer        Maj  courir        C  s'accroupir\n" +
            "Souris  regarder         Clic gauche  tirer, cliquer un écran        Clic droit  viser (sans viser, on tire au hasard)\n" +
            "1  arme du dos (droite)   2  arme du dos (gauche)   3  pistolet        même touche : ranger\n" +
            "R  recharger à la souris    F  armer / pomper / verrou    V  mode de tir    B  arrêtoir\n" +
            "E  prendre, poser, appuyer    A  inventaire    I  changer le viseur    G  lâcher\n" +
            "Tab  menu    Échap  libérer la souris    F11  fenêtre / plein écran    H  cacher cette aide";

        public DesktopPlayer Player;
        static bool _help = true; // gardé d'une reconnexion à l'autre
        GUIStyle _text, _center, _big, _small;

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
            if (Preferences.Film && !Player.Pointing) ShowStamp(w, h, unit);
            // Aucun réticule, sur aucune plateforme : pour viser, il faut mettre en joue, comme au casque.
            if (Player.Toast == null && Player.CanTake) Label(new Rect(0f, h * 0.62f, w, unit * 2f), TouchControls.Wanted ? "PRENDRE" : "E  prendre", _center);
            if (Player.Toast is string toast) Label(new Rect(0f, h * 0.62f, w, unit * 2f), toast, _center);
            if (!Player.Frozen && Player.WeaponLine is string weapon) Label(new Rect(0f, h - unit * 2f, w, unit * 1.6f), weapon, _center);
            if (Player.Bagging) ShowBag(w, h, unit);
            else if (Player.Inspecting) ShowInspect(w, h);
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

        string _stamp;
        int _stampSecond = -1;

        /// <summary>Incrustation de la caméra portée : point rouge qui bat, date et heure. En haut à droite ; au doigt, entre le sac et le milieu.</summary>
        void ShowStamp(float w, float h, float unit)
        {
            var now = System.DateTime.Now;
            if (now.Second != _stampSecond) { _stampSecond = now.Second; _stamp = now.ToString("yyyy-MM-dd  HH:mm:ss") + "\nCAM 07   VRFPS"; }
            _small ??= new GUIStyle(_text) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold };
            _small.fontSize = Mathf.RoundToInt(unit * (TouchControls.Wanted ? 0.55f : 0.72f));
            float wide = _small.fontSize * 12.5f, dot = _small.fontSize * 0.6f;
            var safe = Screen.safeArea;
            float x = TouchControls.Wanted ? safe.xMin + 0.34f * safe.height : w - wide - unit * 2f, y = unit * (TouchControls.Wanted ? 0.5f : 1.5f);
            if (now.Millisecond < 600) Fill(new Rect(x - dot * 1.7f, y + _small.fontSize * 0.42f, dot, dot), new Color(0.9f, 0.08f, 0.05f, 0.95f));
            Label(new Rect(x, y, wide, unit * 2.4f), _stamp, _small);
        }

        static readonly string[] OpticNames = { "", "Point rouge", "Holographique", "Lunette x4", "Lunette x8", "Vision nocturne", "Thermique", "Silencieux" };
        public static string NameOf(Core.Optic o) => (int)o < OpticNames.Length ? OpticNames[(int)o] : o.ToString();

        void ShowInspect(float w, float h)
        {
            var at = Event.current.mousePosition;
            var choices = Player.InspectChoices();
            var mounted = Player.MountedRect();
            var muffler = Player.MufflerRect();
            if (muffler is Rect mr && mr.Contains(at) || !mounted.HasValue) mounted = muffler;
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
                : mounted.HasValue ? "Glisser hors de l'arme" + (choices.Count > 0 ? ", ou un accessoire dessus" : "") : choices.Count > 0 ? "Glisser un accessoire sur l'arme" : "Aucun accessoire dans l'inventaire";
            Label(new Rect(0f, h * 0.755f, w, h * 0.05f), text + (TouchControls.Wanted ? "" : "        I  fermer"), _center);
        }

        void ShowBag(float w, float h, float unit)
        {
            string close = TouchControls.Wanted ? "" : "A  fermer";
            Label(new Rect(0f, h * 0.86f, w, h * 0.05f), (Player.BagEmpty ? "Inventaire vide        " : (TouchControls.Wanted ? "Toucher" : "Clic") + " : équiper        Tenir et glisser : déplacer        ") + close, _center);
            if (Player.BagLabel is string name) Label(new Rect(Player.Pointer.x - w * 0.25f, Player.Pointer.y - unit * 2.2f, w * 0.5f, unit * 1.6f), name, _center);
        }

        static readonly Color Amber = new Color(1f, 0.7f, 0.25f, 0.95f);

        /// <summary>Rechargement : quoi faire, la pièce à attraper, et les chargeurs qu'il reste.</summary>
        void ShowReload(float w, float h, float unit)
        {
            var step = Player.Step;
            var stock = Player.Stock();
            bool shells = Player.LoadsShells;
            var kinds = Player.StockMags();
            float beat = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
            var lit = new Color(Amber.r, Amber.g, Amber.b, beat);
            for (int i = 0; i < stock.Count; i++)
            {
                var r = DesktopPlayer.StockRect(i, stock.Count, w, h);
                Fill(r, new Color(0.08f, 0.09f, 0.1f, 0.8f));
                // Un petit chargeur (ou une cartouche) dessiné, et ses balles.
                float bw = r.width * (shells ? 0.34f : 0.42f), bh = r.height * 0.56f;
                if (!shells && kinds[i].type == Core.AmmoType.RifleDrum) bw = r.width * 0.8f;
                if (!shells && kinds[i].type == Core.AmmoType.RifleShort) bh *= 0.5f;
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
            Label(new Rect(0f, h * 0.76f, w, h * 0.05f), text + (TouchControls.Wanted ? "" : "        R  fermer"), _center);
        }

        static void Frame(Rect m, Color c)
        {
            Fill(new Rect(m.x, m.y, m.width, 2f), c);
            Fill(new Rect(m.x, m.yMax, m.width, 2f), c);
            Fill(new Rect(m.x, m.y, 2f, m.height), c);
            Fill(new Rect(m.xMax, m.y, 2f, m.height), c);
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
