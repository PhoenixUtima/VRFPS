using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Page « Boutons » du téléphone : les boutons du jeu à leur vraie place, on les fait glisser où l'on veut, − et + changent la taille de celui
    /// qu'on a touché, ou l'opacité de tous si aucun n'est choisi. Gardé tout de suite sur ce téléphone.
    /// </summary>
    public class TouchEditor : MonoBehaviour
    {
        static TouchEditor s_open;
        /// <summary>Ouvert, ou fermé il y a un instant : le doigt qui l'a fermé ne touche rien d'autre.</summary>
        public static bool Open => s_open || Time.unscaledTime < s_until;
        static float s_until;

        readonly TouchPad _pad = new TouchPad();
        TouchButton? _chosen;
        Vector2 _hold;
        bool _held, _refused;
        static GUIStyle s_text;

        public static void Begin()
        {
            if (!s_open) s_open = new GameObject("Boutons").AddComponent<TouchEditor>();
        }

        void Awake() { useGUILayout = false; _held = true; } // le doigt du menu est peut-être encore posé
        void OnDestroy() { if (s_open == this) s_open = null; }

        // ---------- Barre du milieu ----------

        /// <summary>Écran presque carré (tablette) : les boutons se touchent au milieu, la barre passe en bas, plus petite.</summary>
        static bool Squarish(float width, float height) => width < height * 1.9f;
        static float UnitOf(float width, float height) => height * (Squarish(width, height) ? 0.072f : 0.1f);
        static float Unit => UnitOf(Screen.width, Screen.height);
        static Rect Bar(int i) => Bar(i, Screen.width, Screen.height);

        /// <summary>Case de la barre, depuis le haut de l'écran.</summary>
        public static Rect Bar(int i, float width, float height)
        {
            float u = UnitOf(width, height);
            return new Rect(width * 0.5f - (Squarish(width, height) ? height * 0.12f : 0f) + (i - 2) * u * 2.1f, height * (Squarish(width, height) ? 0.93f : 0.4f) - u * 0.5f, u * 2f, u); // entre deux rangées de boutons
        }
        static readonly string[] BarNames = { "−", "+", "D'origine", "Terminé" };

        void Update()
        {
            _pad.Layout(Screen.safeArea, TouchControls.Choice, true);
            var p = Pointer.current;
            if (p == null) return;
            bool down = p.press.isPressed;
            var at = p.position.ReadValue();
            if (down && !_held) Down(at);
            else if (down && _chosen is TouchButton b && !float.IsNaN(_hold.x)) Move(b, at - _hold, TouchControls.Choice[b].z);
            else if (!down && _held) { _hold.x = float.NaN; TouchControls.Keep(); }
            _held = down;
        }

        /// <summary>Un doigt se pose : sur la barre, ou sur un bouton qu'il emmène.</summary>
        public void Down(Vector2 at)
        {
            _hold.x = float.NaN;
            _refused = false;
            var gui = new Vector2(at.x, Screen.height - at.y);
            for (int i = 0; i < BarNames.Length; i++)
                if (Bar(i).Contains(gui)) { Press(i); return; }
            _chosen = null;
            foreach (var s in _pad.Spots)
                if (Vector2.Distance(at, s.Center) < s.Radius * 1.1f) { _chosen = s.Button; _hold = at - s.Center; }
        }

        void Press(int i)
        {
            if (i == 3)
            {
                TouchControls.Keep();
                s_until = Time.unscaledTime + 0.25f;
                Destroy(gameObject);
                s_open = null;
            }
            else if (i == 2) { TouchControls.Choice.Clear(); _chosen = null; }
            else if (!_chosen.HasValue) TouchControls.Choice.Opacity += (i == 0 ? -1 : 1) * TouchLayout.FaintStep;
            else if (_chosen is TouchButton b) Move(b, _pad.Find(b).Center, TouchControls.Choice[b].z + (i == 0 ? -1 : 1) * TouchLayout.SizeStep);
        }

        /// <summary>La barre du milieu reste libre, comme les autres boutons.</summary>
        public void Move(TouchButton b, Vector2 center, float size)
        {
            float r = _pad.Find(b).Radius / TouchControls.Choice[b].z * size;
            var gui = new Vector2(center.x, Screen.height - center.y);
            var bar = Rect.MinMaxRect(Bar(0).xMin - r, Bar(0).yMin - r, Bar(3).xMax + r, Bar(0).yMax + r);
            _refused = bar.Contains(gui) || !TouchPad.TryMove(TouchControls.Choice, Screen.safeArea, b, center, size);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = -100;
            var was = GUI.color;
            GUI.color = new Color(0.10f, 0.13f, 0.14f, _chosen.HasValue ? 0.88f : 0.55f); // sans bouton choisi, on règle l'opacité : voir le jeu derrière
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = was;
            foreach (var s in _pad.Spots) TouchControls.Draw(s, TouchControls.NameOf(s.Button), _chosen == s.Button, outlined: true);
            for (int i = 0; i < BarNames.Length; i++) Plate(Bar(i), BarNames[i], false);
            string line = _refused ? "Pas de place ici" : _chosen is TouchButton c ? TouchControls.NameOf(c) + "  " + Mathf.RoundToInt(TouchControls.Choice[c].z * 100f) + " %" : "Opacité des boutons  " + Mathf.RoundToInt(TouchControls.Choice.Opacity * 100f) + " %   -   touche un bouton pour le déplacer";
            Text(new Rect(0f, Bar(0).y + (Squarish(Screen.width, Screen.height) ? -Unit * 0.85f : Unit * 1.05f), Screen.width, Unit * 0.8f), line, Unit * 0.42f, Color.white);
        }

        /// <summary>Plaque à toucher, avec son nom.</summary>
        internal static void Plate(Rect r, string name, bool dim)
        {
            var was = GUI.color;
            GUI.color = new Color(0.95f, 0.72f, 0.2f, dim ? 0.12f : 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(0.05f, 0.07f, 0.09f, 0.92f);
            GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), Texture2D.whiteTexture);
            GUI.color = was;
            Text(r, name, r.height * 0.4f, new Color(1f, 1f, 1f, dim ? 0.35f : 0.95f));
        }

        static void Text(Rect r, string text, float size, Color color)
        {
            s_text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            s_text.fontSize = Mathf.RoundToInt(size);
            s_text.normal.textColor = color;
            GUI.Label(r, text, s_text);
        }
    }
}
