using System;
using UnityEngine;
using UnityEngine.UI;
using VRFPS.Audio;

namespace VRFPS.UI
{
    /// <summary>
    /// Du chargement au jeu, à l'écran : une vieille caméra qu'on allume. Noir, un trait de lumière qui s'ouvre, de la neige, une bande qui passe, puis
    /// l'incrustation (<see cref="Desktop.DesktopOverlay"/>). Une seconde, et la partie tourne déjà dessous : on peut bouger et tirer. Un seul éclat,
    /// jamais de clignotement. Pas au casque, ni quand le rendu caméra est coupé : un simple fondu.
    /// </summary>
    public class CameraStart : MonoBehaviour
    {
        /// <summary>Instants, comptés depuis le noir complet (s) : le trait s'étire, l'image s'ouvre, la neige s'en va, l'incrustation revient.</summary>
        const float Dark = 0.18f, Line = 0.05f, Open = 0.20f, Opened = 0.42f, Clear = 0.95f, Stamp = 0.72f, End = 1.0f;

        static CameraStart s_current;
        /// <summary>La caméra n'incruste encore rien.</summary>
        public static bool Blank => s_current && s_current._t < Stamp;
        /// <summary>Essais du jeu construit : s'arrête à cet instant (s) ; 0 : jamais.</summary>
        public static float Hold;

        Action _black;
        float _t = -Dark;
        RectTransform _top, _low, _line;
        RawImage _topInk, _lowInk, _glow, _snow, _band;
        Texture2D _noise, _soft;

        /// <param name="black">Appelé quand tout est noir : le chargement peut disparaître.</param>
        public static void Play(Action black)
        {
            if (s_current) Destroy(s_current.gameObject);
            s_current = new GameObject("Allumage de la caméra").AddComponent<CameraStart>();
            var args = Environment.GetCommandLineArgs(); // « -allumage 0.3 » : l'image, arrêtée à cet instant
            int hold = Array.IndexOf(args, "-allumage");
            if (hold >= 0 && hold + 1 < args.Length && float.TryParse(args[hold + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at)) Hold = at;
            DontDestroyOnLoad(s_current.gameObject);
            s_current._black = black;
            s_current.Build();
        }

        void OnDestroy()
        {
            if (s_current == this) s_current = null;
            foreach (var t in new[] { _noise, _soft }) if (t) Destroy(t);
        }

        RawImage Sheet(string name, Vector2 min, Vector2 max, Color color, Texture image = null)
        {
            var i = new GameObject(name).AddComponent<RawImage>();
            var r = i.rectTransform;
            r.SetParent(transform, false);
            (r.anchorMin, r.anchorMax, r.offsetMin, r.offsetMax) = (min, max, Vector2.zero, Vector2.zero);
            (i.texture, i.color, i.raycastTarget) = (image, color, false);
            return i;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var random = new System.Random(3);
            _noise = new Texture2D(256, 144, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[256 * 144];
            for (int i = 0; i < px.Length; i++) { byte g = (byte)random.Next(20, 210); px[i] = new Color32(g, g, g, 255); }
            _noise.SetPixels32(px);
            _noise.Apply(false, true);
            _soft = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) _soft.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Pow(1f - Mathf.Abs((y + 0.5f) / 16f - 1f), 2f)));
            _soft.Apply(false, true);
            _snow = Sheet("Neige", Vector2.zero, Vector2.one, Color.clear, _noise);
            _band = Sheet("Bande", Vector2.zero, Vector2.right, Color.clear, _soft);
            _topInk = Sheet("Haut", new Vector2(0f, 0.5f), Vector2.one, Color.clear);
            _lowInk = Sheet("Bas", Vector2.zero, new Vector2(1f, 0.5f), Color.clear);
            _glow = Sheet("Trait", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.clear, _soft);
            (_top, _low, _line) = (_topInk.rectTransform, _lowInk.rectTransform, _glow.rectTransform);
            Show();
        }

        void Update()
        {
            float before = _t;
            _t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (Hold > 0f && _t > Hold) _t = Hold;
            if (before < Line && _t >= Line) Sfx.Play2D(SoundId.FireSelector, 0.5f);
            if (before < Open && _t >= Open) Sfx.Play2D(SoundId.MenuTape, 0.6f);
            Show();
            if (_t >= 0f && _black != null) { var done = _black; _black = null; done(); }
            if (_t >= End) Destroy(gameObject);
        }

        static float Smooth(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        void Show()
        {
            var black = new Color(0f, 0f, 0f, Mathf.Clamp01(1f + _t / Dark));
            _topInk.color = _lowInk.color = black;
            float open = Smooth(Open, Opened, _t) * 0.5f;
            _top.anchorMin = new Vector2(0f, 0.5f + open);
            _low.anchorMax = new Vector2(1f, 0.5f - open);
            // Le trait s'étire d'un bord à l'autre, puis pâlit en s'ouvrant.
            float wide = Smooth(Line, Open, _t) * 0.5f, tall = 0.007f + open * 0.05f;
            (_line.anchorMin, _line.anchorMax) = (new Vector2(0.5f - wide, 0.5f - tall), new Vector2(0.5f + wide, 0.5f + tall));
            _glow.color = new Color(0.88f, 0.94f, 1f, Mathf.Clamp01(1f - Mathf.InverseLerp(Open, Opened, _t)) * 0.9f * (wide > 0f ? 1f : 0f));
            float fade = 1f - Smooth(Open + 0.05f, Clear, _t);
            _snow.color = new Color(0.86f, 0.90f, 0.94f, _t < Open ? 0f : fade * 0.72f);
            int tick = Mathf.FloorToInt(_t * 24f);
            _snow.uvRect = new Rect(tick * 0.371f, tick * 0.619f, 1.2f, 1.2f);
            float at = 1f - Mathf.InverseLerp(Opened - 0.05f, Clear, _t) * 1.2f;
            (_band.rectTransform.anchorMin, _band.rectTransform.anchorMax) = (new Vector2(0f, at), new Vector2(1f, at + 0.16f));
            _band.color = new Color(0.86f, 0.90f, 0.94f, _t > Opened - 0.05f ? 0.30f * fade : 0f);
        }
    }
}
