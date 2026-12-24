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
            "Souris  regarder         Clic gauche  tirer, cliquer un écran        Clic droit  viser\n" +
            "1  arme du dos (droite)   2  arme du dos (gauche)   3  pistolet        même touche : ranger\n" +
            "R  recharger    F  armer / pomper / verrou    V  mode de tir    B  arrêtoir\n" +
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
            if (Player.Aiming < 0.5f && !Player.Frozen && !Player.Inspecting)
            {
                float d = Mathf.Max(3f, h / 240f);
                Fill(new Rect(w * 0.5f - d * 0.5f - 1f, h * 0.5f - d * 0.5f - 1f, d + 2f, d + 2f), Color.black);
                Fill(new Rect(w * 0.5f - d * 0.5f, h * 0.5f - d * 0.5f, d, d), Color.white);
            }
            if (Player.Toast is string toast) Label(new Rect(0f, h * 0.62f, w, unit * 2f), toast, _center);
            if (!Player.Frozen && Player.WeaponLine is string weapon) Label(new Rect(0f, h - unit * 2f, w, unit * 1.6f), weapon, _center);
            if (Player.Inspecting) ShowInspect(w, h);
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
                bool over = r.Contains(at);
                Fill(r, over ? new Color(0.85f, 0.55f, 0.15f, 0.9f) : new Color(0.08f, 0.09f, 0.1f, 0.8f));
                Label(r, NameOf(choices[i].optic) + (choices[i].count > 1 ? $"  x{choices[i].count}" : ""), _center);
            }
            if (on)
            {
                var m = mounted.Value;
                var c = new Color(1f, 0.7f, 0.25f, 0.95f);
                Fill(new Rect(m.x, m.y, m.width, 2f), c);
                Fill(new Rect(m.x, m.yMax, m.width, 2f), c);
                Fill(new Rect(m.x, m.y, 2f, m.height), c);
                Fill(new Rect(m.xMax, m.y, 2f, m.height), c);
            }
            string text = on ? "Cliquer : enlever le viseur" : choices.Count > 0 ? "Cliquer un viseur pour le monter" : mounted.HasValue ? "Cliquer sur le viseur pour l'enlever" : "Aucun viseur dans l'inventaire";
            Label(new Rect(0f, h * 0.755f, w, h * 0.05f), text + "        I  fermer", _center);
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
