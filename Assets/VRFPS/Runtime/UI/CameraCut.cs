using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VRFPS.Audio;

namespace VRFPS.UI
{
    /// <summary>
    /// « Quitter » à l'écran : la caméra se coupe. L'image se brouille, s'arrête en gris sur « FIN DE L'ENREGISTREMENT », puis le tube s'éteint.
    /// Un clic ou une touche écourte. Jamais au casque, où l'image ne doit pas bouger.
    /// </summary>
    public class CameraCut : MonoBehaviour
    {
        const float Jam = 0.12f, Freeze = 0.56f, Shut = 1.35f, End = 1.75f;
        const int Bands = 18, Width = 1600, Height = 900;

        /// <summary>Essais du jeu construit : l'image s'arrête à cet instant (s) ; 0 : jamais.</summary>
        public static float Hold;
        public static bool Running { get; private set; }

        readonly RawImage[] _bands = new RawImage[Bands];
        RectTransform _image;
        RawImage _white, _dot;
        TextMeshProUGUI _state, _end;
        Texture2D _live, _still, _lines;

        public static void Play(Action after)
        {
            if (Running) return;
            Running = true;
            new GameObject("Coupure de la caméra").AddComponent<CameraCut>().StartCoroutine("Run", after);
        }

        void OnDestroy()
        {
            Running = false;
            foreach (var t in new[] { _live, _still, _lines }) if (t) Destroy(t);
        }

        IEnumerator Run(Action after)
        {
            yield return new WaitForEndOfFrame();
            _live = ScreenCapture.CaptureScreenshotAsTexture();
            _still = Grey(_live);
            Build();
            Sfx.Play2D(SoundId.FireSelector, 0.8f);
            int step = 0;
            for (float t = 0f; t < End; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
            {
                if (step == 0 && t >= Jam) { step = 1; Sfx.Play2D(SoundId.MenuTape); }
                if (step == 1 && t >= Freeze) { step = 2; Sfx.Play2D(SoundId.FireSelector, 0.6f); }
                if (step == 2 && t >= Shut) { step = 3; Sfx.Play2D(SoundId.MenuClose, 0.7f); }
                if (Hold > 0f && t > Hold) t = Hold;
                Show(t);
                yield return null;
                if (Hold <= 0f && t > 0.1f && Skipped()) break;
            }
            Show(End);
            yield return null;
            after?.Invoke();
            if (Application.isEditor) Destroy(gameObject); // dans l'éditeur le jeu ne se ferme pas
        }

        static bool Skipped() =>
            UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame
            || UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame;

        /// <summary>La même image en gris sombre, à la taille de la maquette.</summary>
        static Texture2D Grey(Texture2D from)
        {
            var source = from.GetPixels32();
            var px = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                int row = y * from.height / Height * from.width;
                for (int x = 0; x < Width; x++)
                {
                    var c = source[row + x * from.width / Width];
                    float grey = (c.r * 0.213f + c.g * 0.715f + c.b * 0.072f - 128f) * 1.15f + 128f;
                    byte g = (byte)Mathf.Clamp(grey * 0.42f, 0f, 255f);
                    px[y * Width + x] = new Color32(g, g, g, 255);
                }
            }
            var t = new Texture2D(Width, Height, from.format == TextureFormat.RGBA32 ? from.format : TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        RectTransform Area(string name, Transform on, Vector2 min, Vector2 max)
        {
            var r = new GameObject(name).AddComponent<RectTransform>();
            r.SetParent(on, false);
            (r.anchorMin, r.anchorMax, r.offsetMin, r.offsetMax) = (min, max, Vector2.zero, Vector2.zero);
            return r;
        }

        RawImage Picture(string name, Transform on, Vector2 min, Vector2 max, Texture image, Color color)
        {
            var i = Area(name, on, min, max).gameObject.AddComponent<RawImage>();
            (i.texture, i.color, i.raycastTarget) = (image, color, false);
            return i;
        }

        TextMeshProUGUI Words(string name, string text, Vector2 corner, Vector2 at, float size, TextAlignmentOptions align)
        {
            var r = Area(name, _image, corner, corner);
            (r.pivot, r.sizeDelta, r.anchoredPosition) = (corner, new Vector2(1000f, 90f), at);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (TapeLook.Font) t.font = TapeLook.Font;
            (t.text, t.fontSize, t.alignment, t.color, t.characterSpacing, t.raycastTarget) = (text, size, align, new Color32(233, 228, 216, 255), 6f, false);
            return t;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            (scaler.uiScaleMode, scaler.referenceResolution, scaler.matchWidthOrHeight) = (CanvasScaler.ScaleMode.ScaleWithScreenSize, new Vector2(Width, Height), 1f);
            Picture("Noir", transform, Vector2.zero, Vector2.one, null, Color.black);
            _image = Area("Image", transform, Vector2.zero, Vector2.one);
            for (int i = 0; i < Bands; i++)
            {
                float low = i / (float)Bands, high = (i + 1f) / Bands;
                _bands[i] = Picture("Bande", _image, new Vector2(0f, low), new Vector2(1f, high), _live, Color.white);
                _bands[i].uvRect = new Rect(0f, low, 1f, high - low);
            }
            _lines = TapeLook.Lines(Mathf.Min(Screen.height, 1080));
            Picture("Lignes", _image, Vector2.zero, Vector2.one, _lines, new Color(0f, 0f, 0f, 0.30f));
            Words("Date", DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss") + $"\n{VRFPS.Core.CameraTag.Text}   VRFPS", new Vector2(0f, 1f), new Vector2(78f, -50f), 29f, TextAlignmentOptions.TopLeft);
            _state = Words("Direct", "EN DIRECT", Vector2.one, new Vector2(-78f, -50f), 29f, TextAlignmentOptions.TopRight);
            _dot = Picture("Point", _state.transform, Vector2.one, Vector2.one, TapeLook.Disc, TapeLook.Red);
            (_dot.rectTransform.sizeDelta, _dot.rectTransform.anchoredPosition) = (new Vector2(20f, 20f), new Vector2(-172f, -16f));
            _end = Words("Fin", "FIN DE L'ENREGISTREMENT", new Vector2(0.5f, 0f), new Vector2(20f, 72f), 48f, TextAlignmentOptions.Center);
            var square = Picture("Carré", _end.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), null, new Color32(233, 228, 216, 255));
            (square.rectTransform.sizeDelta, square.rectTransform.anchoredPosition) = (new Vector2(26f, 26f), new Vector2(-_end.preferredWidth * 0.5f - 36f, 0f));
            _white = Picture("Éclat", _image, Vector2.zero, Vector2.one, null, Color.clear);
        }

        static float Chance(int a, int b) => Mathf.Repeat(Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.547f, 1f);

        void Show(float t)
        {
            bool frozen = t >= Freeze, jammed = t > Jam && !frozen;
            float power = jammed ? 1f - (t - Jam) / 0.6f : 0f;
            for (int i = 0; i < Bands; i++)
            {
                float a = Chance(i, Mathf.FloorToInt(t / 0.07f)), shift = a > 0.5f ? (a - 0.75f) * 300f * power : 0f;
                _bands[i].rectTransform.anchoredPosition = new Vector2(shift, 0f);
                if (frozen && _bands[i].texture != _still) _bands[i].texture = _still;
            }
            _state.gameObject.SetActive(!frozen);
            _end.gameObject.SetActive(frozen);
            float flat = Mathf.Clamp01((t - Shut) / 0.17f), narrow = Mathf.Clamp01((t - Shut - 0.19f) / 0.14f);
            _image.localScale = new Vector3(1f - narrow, Mathf.Max(0.004f, 1f - flat), 1f);
            _image.gameObject.SetActive(narrow < 1f);
            _white.color = new Color(0.91f, 0.89f, 0.85f, flat * 0.85f);
        }
    }
}
