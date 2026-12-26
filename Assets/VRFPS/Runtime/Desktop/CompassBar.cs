using UnityEngine;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Haut de l'écran, clavier et téléphone : la boussole défile sous un curseur fixe, la manche en petit de chaque côté, l'objectif en ambre
    /// (docs/superpowers/specs/2026-12-26-boussole-design.md). Au casque, <see cref="MatchHud"/> garde ses lignes.
    /// </summary>
    public sealed class CompassBar
    {
        static readonly Color Ink = new Color(0.925f, 0.918f, 0.886f), Dim = new Color(0.80f, 0.80f, 0.78f), Amber = new Color(0.941f, 0.541f, 0.141f), Marked = new Color(1f, 0.93f, 0.7f);
        /// <summary>Demi-longueur de la règle et largeur d'un texte de côté, en unités de l'affichage.</summary>
        const float Half = 13f, HalfTouch = 9f, HalfLeast = 5f, Side = 7.5f;
        /// <summary>Place prise par les boutons du haut, de chaque côté d'un téléphone.</summary>
        const float Buttons = 13.2f;

        GUIStyle _left, _right, _middle;
        Texture2D _band, _caret, _goal;

        /// <summary>Bas de la règle (pixels) : ce qui s'écrit dessous commence là.</summary>
        public float Bottom { get; private set; }
        /// <summary>La règle est passée sous les boutons : le haut est libre.</summary>
        public bool Lowered { get; private set; }

        /// <param name="hud">Manche en cours, ou null : la boussole seule.</param>
        /// <param name="marks">Lieux signalés par son camp.</param>
        public void Draw(Rect safe, float unit, bool touch, Pose eye, MatchHud hud, System.Collections.Generic.IReadOnlyList<Vector3> marks)
        {
            bool words = hud && hud.Left.Length + hud.Right.Length > 0;
            float cx = safe.center.x, half = touch ? HalfTouch : Half, y = safe.yMin + unit * 0.75f, side = words ? Side : 1.5f;
            Lowered = false;
            if (touch)
            {
                float room = safe.width * 0.5f / unit - Buttons;
                if (room < HalfLeast + Side) { y += unit * 4.6f; Lowered = true; }
                else half = Mathf.Min(half, room - Side);
            }
            half *= unit;
            Bottom = y + unit * 1.8f;
            if (Event.current.type != EventType.Repaint) return;
            Prepare();
            float all = half + side * unit;
            Image(new Rect(cx - all, y - unit * 0.45f, all * 2f, unit * 2.2f), _band, Color.white);

            float cap = CompassRules.Heading(eye.rotation * Vector3.forward);
            int from = Mathf.CeilToInt((cap - CompassRules.Span * 0.5f) / CompassRules.Tick) * CompassRules.Tick;
            float thick = Mathf.Max(1f, Mathf.Round(unit * 0.08f));
            for (int d = from; d < cap + CompassRules.Span * 0.5f; d += CompassRules.Tick)
            {
                float place = CompassRules.Place(d, cap), strong = CompassRules.Strength(place), x = cx + place * half;
                string text = CompassRules.Text(d);
                Image(new Rect(x - thick * 0.5f, y, thick, unit * (text != null ? 0.5f : 0.26f)), Texture2D.whiteTexture, Fade(Ink, strong));
                if (text == null) continue;
                bool point = CompassRules.IsPoint(d);
                // Un chiffre à cheval sur le bord toucherait le texte de côté.
                if (!point && half - Mathf.Abs(x - cx) < unit * 1.6f) continue;
                Write(new Rect(x - unit * 2f, y + unit * (point ? 0.55f : 0.62f), unit * 4f, unit * 1.1f), text, _middle, unit * (point ? 0.82f : 0.58f), Fade(point ? Ink : Dim, strong));
            }
            if (hud)
                for (int i = 0; i < hud.Goals.Count; i++) Point(hud.Goals[i], Amber);
            for (int i = 0; i < marks.Count; i++) Point(marks[i], Marked);
            void Point(Vector3 at, Color c)
            {
                float place = CompassRules.Held(CompassRules.Place(CompassRules.Heading(at - eye.position), cap));
                Image(new Rect(cx + place * half - unit * 0.32f, y - unit * 0.34f, unit * 0.64f, unit * 0.64f), _goal, c);
            }
            Image(new Rect(cx - unit * 0.34f, y - unit * 0.45f, unit * 0.68f, unit * 0.48f), _caret, Amber);
            if (!words) return;
            float gap = half + unit * 0.35f;
            Sides(new Rect(cx - gap - Side * unit, y, Side * unit, unit), hud.Left, hud.LeftSmall, _right, unit);
            Sides(new Rect(cx + gap, y, Side * unit, unit), hud.Right, hud.RightSmall, _left, unit);
        }

        /// <summary>Texte en gras sur un fond sombre léger, pour ce qui se lit d'un coup d'œil : au milieu, ou depuis le bord gauche.</summary>
        public void Strong(Rect r, string s, float unit, bool middle, float wide)
        {
            if (string.IsNullOrEmpty(s) || Event.current.type != EventType.Repaint) return;
            Prepare();
            float w = wide * unit;
            // Depuis la gauche, on ne montre que la moitié droite du fond : plein sous les premières lettres.
            var back = middle ? new Rect(r.center.x - w * 0.5f, r.y, w, r.height) : new Rect(r.x - unit * 0.5f, r.y, w, r.height);
            var was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTextureWithTexCoords(back, _band, middle ? new Rect(0f, 0f, 1f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f));
            GUI.color = was;
            Write(new Rect(r.x, r.y + (r.height - unit) * 0.5f, r.width, unit), s, middle ? _middle : _left, unit * 0.92f, Ink);
        }

        void Sides(Rect r, string text, string small, GUIStyle style, float unit)
        {
            Write(new Rect(r.x, r.y - unit * 0.2f, r.width, unit * 1.1f), text, style, unit * 0.85f, Ink);
            Write(new Rect(r.x, r.y + unit * 0.8f, r.width, unit * 0.9f), small, style, unit * 0.62f, Dim);
        }

        static Color Fade(Color c, float strong) => new Color(c.r, c.g, c.b, strong);

        static void Image(Rect r, Texture t, Color c)
        {
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = was;
        }

        static void Write(Rect r, string s, GUIStyle style, float size, Color c)
        {
            if (string.IsNullOrEmpty(s) || c.a <= 0.01f) return;
            style.fontSize = Mathf.RoundToInt(size);
            style.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.85f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, style);
            style.normal.textColor = c;
            GUI.Label(r, s, style);
        }

        void Prepare()
        {
            if (_band) return;
            GUIStyle Style(TextAnchor to) => new GUIStyle(GUI.skin.label)
                { alignment = to, richText = false, wordWrap = false, clipping = TextClipping.Overflow, fontStyle = FontStyle.Bold, padding = new RectOffset() };
            _left = Style(TextAnchor.UpperLeft);
            _right = Style(TextAnchor.UpperRight);
            _middle = Style(TextAnchor.UpperCenter);
            // Fond sombre qui s'efface aux deux bouts : lisible sur un ciel clair, sans cadre.
            _band = Make(128, 1, (x, y) => new Color(0.04f, 0.045f, 0.05f, 0.55f * Mathf.Clamp01((1f - Mathf.Abs(x)) / 0.3f)));
            _caret = Make(48, 48, (x, y) => new Color(1f, 1f, 1f, Mathf.Clamp01(((y + 1f) * 0.5f - Mathf.Abs(x)) * 12f)));
            _goal = Make(48, 48, (x, y) => new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Abs(x) - Mathf.Abs(y)) * 12f)));
        }

        /// <summary>Petite image calculée ; x et y de −1 à 1, y vers le haut.</summary>
        static Texture2D Make(int w, int h, System.Func<float, float, Color> at)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) t.SetPixel(x, y, at((x + 0.5f) / w * 2f - 1f, h == 1 ? 0f : (y + 0.5f) / h * 2f - 1f));
            t.Apply(false, true);
            return t;
        }

        public void Dispose()
        {
            foreach (var t in new[] { _band, _caret, _goal }) if (t) Object.Destroy(t);
            _band = null;
        }
    }
}
