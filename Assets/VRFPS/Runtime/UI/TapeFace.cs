using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>
    /// Écran de la télévision de l'accueil : fond bleu de magnétoscope, liste des parties filmées par les caméras de surveillance, et leurs images.
    /// Un peu de neige et une bande qui remonte, jamais de clignotement. Quand on n'est pas devant, il dit seulement ce qu'on peut y voir.
    /// </summary>
    public class TapeFace : MonoBehaviour
    {
        const float Glass = 0.004f, TextAt = 0.001f, BandHigh = 34f, SnowRate = 12f, CutSeconds = 0.5f;
        static readonly Color Blue = new Color32(10, 18, 54, 255);
        public static readonly Color32 Ink = new Color32(233, 237, 255, 255), Dim = new Color32(233, 237, 255, 150);
        public const float TextDepth = TextAt;

        public Material Panel;

        readonly List<Object> _owned = new List<Object>();
        readonly List<Renderer> _marks = new List<Renderer>();
        readonly Texture2D[] _snows = new Texture2D[4];
        Material _back, _view, _snow, _band;
        Transform _viewAt, _bandAt;
        Renderer _frame;
        Texture2D _picture;
        TextMeshPro _state, _camera, _when, _count, _idle;
        StartMenuModel _model;
        bool _here, _pointed;
        int _hover = -1, _used, _tick = -1;
        object _held;

        void OnDestroy() { foreach (var o in _owned) if (o) Destroy(o); }

        T Own<T>(T o) where T : Object { _owned.Add(o); return o; }

        Renderer Sheet(string name, float x, float y, float w, float h, float z, int queue, Color color, Texture image = null)
        {
            var q = PanelKit.Quad(name, transform, TapePage.Point(x + w * 0.5f, y + h * 0.5f), new Vector2(w, h) * TapePage.Pixel, z, Panel);
            var m = Own(q.sharedMaterial);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            m.SetColor(PanelKit.ColorId, color);
            if (image) m.SetTexture("_MainTex", image);
            m.renderQueue = queue;
            return q;
        }

        Texture2D Draw(int w, int h, System.Func<int, int, Color32> dot, bool mips)
        {
            var t = Own(new Texture2D(w, h, TextureFormat.RGBA32, mips) { wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = mips ? 4 : 1, hideFlags = HideFlags.DontSave });
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = dot(i % w, i / w);
            t.SetPixels32(px);
            t.Apply(mips, true);
            return t;
        }

        TextMeshPro Words(string name, float left, float top, float wide, TextAlignmentOptions align, float pixels = TapePage.Letters)
        {
            var t = PanelKit.Text(name, transform, TapePage.Point(left + wide * 0.5f, top + 21f), new Vector2(wide, 42f) * TapePage.Pixel, pixels * TapePage.Pixel * 10f, align);
            if (TapeLook.Screen) t.font = TapeLook.Screen;
            t.overflowMode = TextOverflowModes.Overflow;
            t.color = Ink;
            t.transform.localPosition += Vector3.forward * (TextAt + 0.001f);
            return t;
        }

        void Awake() => Build();

        void Build()
        {
            if (_back) return;
            const float w = TapePage.Wide, h = TapePage.High;
            _back = Sheet("Fond", 0f, 0f, w, h, Glass, 2940, Blue).sharedMaterial;
            _frame = Sheet("Cadre de l'image", 0f, 0f, w, h, Glass - 0.0004f, 2942, Ink);
            _picture = Own(new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave });
            var view = Sheet("Image", 0f, 0f, w, h, Glass - 0.0008f, 2944, new Color(0.88f, 0.93f, 0.88f), _picture);
            (_view, _viewAt) = (view.sharedMaterial, view.transform);
            var random = new System.Random(5);
            for (int s = 0; s < _snows.Length; s++) _snows[s] = Draw(262, 142, (x, y) => { byte g = (byte)random.Next(256); return new Color32(g, g, g, 255); }, false);
            _snow = Sheet("Neige", 0f, 0f, w, h, 0.0002f, 3090, Color.white, _snows[0]).sharedMaterial;
            var band = Sheet("Bande", 0f, 0f, w, BandHigh, 0f, 3095, new Color(1f, 1f, 1f, 0.45f), Draw(523, 1, (x, y) =>
            {
                int at = x * 2 % 160;
                return new Color32(255, 255, 255, (byte)(at < 40 ? 150 : at < 90 ? 34 : at < 97 ? 120 : 0));
            }, true));
            (_band, _bandAt) = (band.sharedMaterial, band.transform);
            // Lignes de balayage et bords plus sombres, d'un seul tenant.
            Sheet("Lignes", 0f, 0f, w, h, -0.0002f, 3100, Color.white, Draw(128, 568, (x, y) =>
            {
                float u = Mathf.Abs(x / 63.5f - 1f), v = Mathf.Abs(y / 283.5f - 1f);
                float edge = 1f - (1f - Mathf.Pow(u, 7f)) * (1f - Mathf.Pow(v, 5f));
                return new Color32(0, 0, 0, (byte)(255f * Mathf.Clamp01((y % 4 < 2 ? 0.20f : 0f) + edge * 0.38f)));
            }, true));
            _state = Words("Lecture", 88f, 28f, 300f, TextAlignmentOptions.Left);
            _camera = Words("Caméra", w - 344f, 28f, 300f, TextAlignmentOptions.Right);
            _when = Words("Date", TapePage.Left, 442f, 500f, TextAlignmentOptions.Left);
            _count = Words("Compteur", w - 344f, 500f, 300f, TextAlignmentOptions.Right);
            _idle = Words("Veille", 0f, 263f, w, TextAlignmentOptions.Center, 64f);
            Paint();
        }

        ScreenGlow _glow;

        /// <param name="here">Le joueur est devant.</param>
        public void Show(StartMenuModel model, bool here)
        {
            Build();
            (_model, _here, _hover) = (model, here, -1);
            if (!_glow) _glow = ScreenGlow.Before(transform, Vector3.zero);
            _glow.On = here;
            if (here) _pointed = false;
            Paint();
        }

        public void Point(int item) { if (_hover == item) return; _hover = item; Paint(); }

        /// <summary>Un bouton éclairé : fond blanc, écriture sombre.</summary>
        public bool Lit(int i) => _here && i >= 0 && (i == _hover || _model.Items[i].Selected && _hover < 0 || (_model.Items[i].Action == StartAction.Tape || _model.Items[i].Action == StartAction.Reel || _model.Items[i].Action == StartAction.TapeShelf) && _model.Items[i].Selected);

        /// <summary>De l'accueil, ce regard, cette souris ou cette main montre la télévision.</summary>
        public bool Pointed(Vector3 from, Vector3 way)
        {
            float s = Mathf.Max(1e-3f, transform.lossyScale.x);
            return ScreenRay.Hit(from, way, new Pose(transform.position, transform.rotation), new Vector2(TapePage.Wide, TapePage.High) * TapePage.Pixel * s, out _, out _);
        }

        public void Hint(bool on) { if (_pointed == on) return; _pointed = on; Paint(); }

        void Update()
        {
            int tick = Mathf.FloorToInt(Time.unscaledTime * SnowRate);
            if (_model != null && _here && _model.Playing) Film();
            if (tick == _tick) return;
            _tick = tick;
            _snow.SetTexture("_MainTex", _snows[tick % _snows.Length]);
            if (_here && _model != null && _model.Shelf && _model.Step >= StartMenuModel.ReelStep.Fetching) Paint();
            // La bande met un peu plus d'une seconde à remonter, toutes les sept secondes.
            float t = Mathf.Repeat(Time.unscaledTime, 7f) / 1.4f;
            _bandAt.gameObject.SetActive(t < 1f);
            var p = TapePage.Point(TapePage.Wide * 0.5f, Mathf.Lerp(TapePage.High - BandHigh * 0.5f, BandHigh * 0.5f, t));
            _bandAt.localPosition = new Vector3(p.x, p.y, _bandAt.localPosition.z);
        }

        void Mark(float x, float y, float w, float h, Color color, int queue, Texture image = null, bool turned = false)
        {
            if (_used == _marks.Count) _marks.Add(Sheet("Dessin" + _used, 0f, 0f, 1f, 1f, 0f, queue, color));
            var q = _marks[_used++];
            var p = TapePage.Point(x + w * 0.5f, y + h * 0.5f);
            q.transform.localPosition = new Vector3(p.x, p.y, queue == 2950 ? Glass - 0.0012f : Glass - 0.0016f);
            q.transform.localScale = new Vector3(turned ? -w : w, h, 1f) * TapePage.Pixel;
            var m = q.sharedMaterial;
            m.SetColor(PanelKit.ColorId, color);
            m.SetTexture("_MainTex", image ? image : Texture2D.whiteTexture);
            m.renderQueue = queue;
            q.gameObject.SetActive(true);
        }

        void Arrow(float x, float middle, Color color, bool left = false) => Mark(x, middle - 14f, 26f, 28f, color, 2955, TapeLook.Arrow, left);

        void Paint()
        {
            if (!_back) return;
            _used = 0;
            bool playing = _here && _model.Playing, list = _here && !playing && !_model.Shelf && _model.Tape != null, shelf = _here && _model.Shelf;
            if (_glow) _glow.Playing = playing;
            _back.SetColor(PanelKit.ColorId, playing ? Color.black : Blue);
            foreach (var t in new[] { _state, _camera, _when, _count }) t.gameObject.SetActive(playing);
            _idle.gameObject.SetActive(!_here);
            _view.SetColor(PanelKit.ColorId, playing ? new Color(0.84f, 0.92f, 0.84f) : new Color(0.92f, 0.92f, 0.92f));
            _snow.SetColor(PanelKit.ColorId, new Color(1f, 1f, 1f, playing ? 0.09f : 0.075f));
            _viewAt.gameObject.SetActive(playing || list);
            _frame.gameObject.SetActive(list);
            if (!_here)
            {
                _idle.text = "PARTIES FILMÉES";
                _idle.color = _pointed ? (Color)(Color32)Blue : (Color)Ink;
                float half = 15f * 64f * 0.4f * 0.5f, middle = TapePage.Wide * 0.5f;
                if (_pointed) Mark(middle - half - 74f, 236f, half * 2f + 100f, 96f, Ink, 2950);
                Mark(middle - half - 54f, 261f, 40f, 44f, _pointed ? Blue : (Color)Ink, 2955, TapeLook.Arrow);
            }
            else
            {
                if (list)
                {
                    var v = TapePage.View;
                    Set(_frame.transform, new Rect(v.x - 3f, v.y - 3f, v.width + 6f, v.height + 6f));
                    Set(_viewAt, v);
                    var shot = _model.Tape.Shots[0];
                    Load(shot.Frames[shot.Frames.Count / 2]);
                }
                if (shelf) Reels();
                if (playing)
                {
                    Set(_viewAt, new Rect(0f, 0f, TapePage.Wide, TapePage.High));
                    Film();
                    // Bandeaux sombres : l'écriture se lit sur une image claire.
                    Mark(0f, 0f, TapePage.Wide, 84f, new Color(0f, 0f, 0f, 0.42f), 2950);
                    Mark(0f, 430f, TapePage.Wide, 138f, new Color(0f, 0f, 0f, 0.55f), 2950);
                    if (_model.Paused) { Mark(50f, 37f, 8f, 26f, Ink, 2955); Mark(64f, 37f, 8f, 26f, Ink, 2955); }
                    else Arrow(48f, 50f, Ink);
                }
                for (int i = 0; i < _model.Items.Count; i++) if (_model.Items[i].Button) Icon(_model.Items[i], Lit(i));
            }
            for (int i = _used; i < _marks.Count; i++) _marks[i].gameObject.SetActive(false);
        }

        void Icon(StartItem it, bool lit)
        {
            float w = it.Size.x / TapePage.Pixel, h = it.Size.y / TapePage.Pixel, x = it.Center.x / TapePage.Pixel + TapePage.Wide * 0.5f - w * 0.5f,
                middle = TapePage.High * 0.5f - it.Center.y / TapePage.Pixel;
            Color ink = lit ? Blue : (Color)Ink;
            if (lit) Mark(x, middle - h * 0.5f, w, h, Ink, 2950);
            x += 12f;
            switch (it.Action)
            {
                case StartAction.Tape: case StartAction.Reel: if (it.Selected) Arrow(x + 2f, middle, ink); break;
                case StartAction.TapeShelf: if (it.Selected) Arrow(x + 2f, middle, ink); break;
                case StartAction.ReelPage: Arrow(x + 10f, middle, ink, it.Index < 0); break;
                case StartAction.Analyse: case StartAction.Accept: Arrow(x, middle, ink); break;
                case StartAction.Refuse: Arrow(x, middle, ink, true); break;
                case StartAction.StopReel: Mark(x + 2f, middle - 9f, 18f, 18f, ink, 2955); break;
                case StartAction.PlayTape: Arrow(x, middle, ink); break;
                case StartAction.Back: Arrow(x, middle, ink, true); break;
                case StartAction.StopTape: Mark(x + 2f, middle - 9f, 18f, 18f, ink, 2955); break;
                case StartAction.SkipTape: foreach (float s in new[] { 8f, 40f }) Arrow(x + s, middle, ink, it.Index < 0); break;
                case StartAction.PauseTape:
                    if (_model.Paused) Arrow(x, middle, ink);
                    else { Mark(x + 2f, middle - 13f, 8f, 26f, ink, 2955); Mark(x + 16f, middle - 13f, 8f, 26f, ink, 2955); }
                    break;
            }
        }

        readonly float[] _levels = new float[40];
        int _levelAt = -1;

        /// <summary>Cassette dessinée près de la liste ; barre de réception ; trace du son pendant l'écoute.</summary>
        void Reels()
        {
            Color ink = Ink, dim = Dim;
            switch (_model.Step)
            {
                case StartMenuModel.ReelStep.List when _model.Reel is StartMenuModel.ReelRow r:
                {
                    var v = TapePage.View;
                    float x = v.x + 34f, y = v.y + 6f, w = 320f, h = 206f;
                    Mark(x, y, w, h, ink, 2950);
                    Mark(x + 4f, y + 4f, w - 8f, h - 8f, Blue, 2955);
                    Mark(x + 26f, y + 22f, w - 52f, 118f, ink, 2956);
                    Mark(x + 70f, y + 54f, w - 140f, 58f, Blue, 2957);
                    foreach (float s in new[] { 100f, 220f }) { Mark(x + s - 22f, y + 61f, 44f, 44f, ink, 2958, TapeLook.Disc); Mark(x + s - 9f, y + 74f, 18f, 18f, Blue, 2959, TapeLook.Disc); }
                    Mark(x + 62f, y + 158f, w - 124f, 4f, ink, 2956);
                    if (r.Heard) Mark(x + 26f, y + 118f, w - 52f, 6f, Blue, 2957); // étiquette rayée : déjà lue
                    break;
                }
                case StartMenuModel.ReelStep.Fetching:
                    Mark(223f, 290f, 600f, 34f, ink, 2950);
                    Mark(227f, 294f, 592f, 26f, Blue, 2955);
                    Mark(231f, 298f, Mathf.Max(2f, 584f * Mathf.Clamp01(_model.ReelPart)), 18f, ink, 2956);
                    break;
                case StartMenuModel.ReelStep.Listening:
                {
                    if (_levelAt < 0) { System.Array.Clear(_levels, 0, _levels.Length); _levelAt = 0; }
                    _levels[_levelAt = (_levelAt + 1) % _levels.Length] = _model.ReelLevel;
                    for (int i = 0; i < _levels.Length; i++)
                    {
                        float high = 6f + 150f * Mathf.Clamp01(_levels[(_levelAt + 1 + i) % _levels.Length]);
                        Mark(203f + i * 16f, 310f - high * 0.5f, 9f, high, i > _levels.Length - 4 ? ink : dim, 2950);
                    }
                    float done = _model.ReelSeconds > 0f ? Mathf.Clamp01(_model.ReelClock / _model.ReelSeconds) : 0f;
                    Mark(203f, 420f, 633f, 4f, dim, 2950);
                    Mark(203f, 417f, 633f * done, 10f, ink, 2955);
                    return;
                }
            }
            _levelAt = -1;
        }

        static void Set(Transform t, Rect r)
        {
            var p = TapePage.Point(r.center.x, r.center.y);
            t.localPosition = new Vector3(p.x, p.y, t.localPosition.z);
            t.localScale = new Vector3(r.width * TapePage.Pixel, r.height * TapePage.Pixel, 1f);
        }

        void Load(byte[] frame)
        {
            if (ReferenceEquals(_held, frame)) return;
            _held = frame;
            _picture.LoadImage(frame);
        }

        void Film()
        {
            var tape = _model.Tape;
            if (tape == null || !tape.At(_model.Clock, out var shot, out int frame)) return;
            Load(shot.Frames[frame]);
            float into = _model.Clock;
            foreach (var s in tape.Shots) { if (s == shot) break; into -= s.Seconds; }
            // Caméra cassée : le passage finit dans la neige.
            float lost = shot.Cut ? Mathf.Clamp01((into - shot.Seconds + CutSeconds) / CutSeconds) : 0f;
            _snow.SetColor(PanelKit.ColorId, new Color(1f, 1f, 1f, Mathf.Lerp(0.09f, 0.8f, lost)));
            Say(_state, _model.Paused ? "PAUSE" : "LECTURE");
            Say(_camera, $"CAM {shot.Camera:00}");
            Say(_when, shot.At.AddSeconds(into).ToString("dd-MM   HH:mm:ss"));
            Say(_count, TapePage.Clock(_model.Clock) + " / " + TapePage.Clock(tape.Seconds));
        }

        static void Say(TextMeshPro t, string s) { if (t.text != s) t.text = s; }
    }
}
