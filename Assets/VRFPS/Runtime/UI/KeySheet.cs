using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>
    /// Feuille des touches : cases tracées, commandes surlignées au stabilo quand elles partagent une touche, touche rayée au stylo pendant qu'on en
    /// attend une autre, puis un coup de correcteur et la nouvelle écrite à la main. Dans le repère de la page (<see cref="StartMenu"/>).
    /// </summary>
    public sealed class KeySheet : MonoBehaviour
    {
        /// <summary>Profondeurs, du papier vers le joueur.</summary>
        const float Marks = 0.0150f, Words = 0.0135f, Pen = 0.0120f;
        const float StrikeSeconds = 0.24f, UnstrikeSeconds = 0.22f, WhiteSeconds = 0.34f, WrittenAt = 0.42f, FadeAt = 0.95f, FadeSeconds = 0.55f;
        static readonly Color Black = new Color(0.050f, 0.036f, 0.024f, 0.94f), Red = new Color(0.36f, 0.055f, 0.030f, 1f), Blue = new Color(0.045f, 0.080f, 0.26f, 0.95f);
        static readonly Color Yellow = new Color(0.86f, 0.68f, 0.05f, 0.80f), Rose = new Color(0.80f, 0.17f, 0.10f, 0.72f), White = new Color(0.80f, 0.74f, 0.63f, 1f);

        public Material Panel;
        /// <summary>Dans l'éditeur, l'animation est arrêtée à cet instant (captures) ; par défaut, finie.</summary>
        public float Frozen { get; set; } = 9f;

        enum Move { None, Strike, Unstrike, Correct }

        readonly List<Renderer> _felt = new List<Renderer>();
        readonly List<Material> _owned = new List<Material>();
        readonly List<Ink.Stroke> _strokes = new List<Ink.Stroke>();
        Ink.Stroke _boxes, _aim, _strike, _white;
        Texture2D _wax, _feltImage;
        TextMeshPro _fresh;
        StartMenuModel _model;
        IReadOnlyList<TextMeshPro> _texts;
        Move _move;
        float _since;
        int _key = -1, _listened = -1, _codeBefore;
        string _nameBefore;
        bool _movedBefore, _written;

        /// <summary>Le stylo ou le correcteur travaille encore (essais).</summary>
        public bool Working => _move != Move.None && !(_move == Move.Strike && _since >= StrikeSeconds);

        void OnDestroy()
        {
            foreach (var m in _owned) if (m) Destroy(m);
            foreach (var s in _strokes) if (s.Mesh) Destroy(s.Mesh);
            if (_wax) Destroy(_wax);
            if (_feltImage) Destroy(_feltImage);
        }

        // ---------- Écriture ----------

        /// <summary>Met ce texte de la page à sa place, dans son écriture : machine, ou main pour une touche changée.</summary>
        public static void Write(TextMeshPro t, StartItem it, StartMenuModel model)
        {
            t.fontStyle = FontStyles.Normal;
            var at = it.Center;
            bool heavy = it.Button || it.Index != (int)SheetText.Left || it.FontSize > SheetPage.Font(20f);
            t.font = (heavy ? TapeLook.Typed : TapeLook.TypedLight) ?? t.font;
            t.color = !it.Button && it.Index == (int)SheetText.Warn ? Red : Black;
            t.alignment = !it.Button && (it.Index == (int)SheetText.Left || it.Index == (int)SheetText.Sign) ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            if (it.Action == StartAction.Bind)
            {
                at = SheetPage.Box(it.Index);
                t.rectTransform.sizeDelta = new Vector2(SheetPage.BoxWide, SheetPage.BoxHigh) * SheetPage.Pixel;
                if (model.KeyMoved(it.Index)) Hand(t);
            }
            if (it.Label == "TOUCHES") t.characterSpacing = 8f;
            t.transform.localPosition = new Vector3(at.x, at.y, Words);
        }

        static void Hand(TextMeshPro t)
        {
            if (TapeLook.Hand && t.font != TapeLook.Hand) t.font = TapeLook.Hand;
            t.fontSize = SheetPage.Font(24f);
            t.color = Blue;
        }

        // ---------- Traits ----------

        Material Paint(Color c, Texture2D image, int queue)
        {
            var m = Ink.Paint(Panel, c, image);
            m.renderQueue = queue;
            _owned.Add(m);
            return m;
        }

        Ink.Stroke Stroke(string name, Material look)
        {
            var s = Ink.New(name, transform, look);
            _strokes.Add(s);
            return s;
        }

        static void Frame(List<Vector2> path, Vector2 center, float wide, float high)
        {
            Vector2 half = new Vector2(wide, high) * (0.5f * SheetPage.Pixel);
            var c = new[] { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
            for (int i = 0; i < 4; i++)
            {
                path.Add(center + Vector2.Scale(c[i], half));
                path.Add(center + Vector2.Scale(c[(i + 1) % 4], half));
                path.Add(new Vector2(float.NaN, 0f));
            }
        }

        /// <summary>Feutre large : traînées dans le sens du trait, bouts effilochés.</summary>
        static Texture2D Felt()
        {
            const int w = 256, h = 32;
            var dice = new System.Random(8);
            var streak = new float[h];
            var ends = new float[h, 2];
            for (int y = 0; y < h; y++) { streak[y] = (float)dice.NextDouble(); ends[y, 0] = (float)dice.NextDouble(); ends[y, 1] = (float)dice.NextDouble(); }
            float Soft(System.Func<int, float> f, int y) => (f(Mathf.Max(0, y - 1)) + 2f * f(y) + f(Mathf.Min(h - 1, y + 1))) / 4f;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Stabilo", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float left = 2f + 9f * Soft(i => ends[i, 0], y), right = 2f + 9f * Soft(i => ends[i, 1], y);
                    float a = Mathf.Clamp01((x - left) / 2f) * Mathf.Clamp01((w - right - x) / 2f) * Mathf.Clamp01((y + 0.5f) / 2f) * Mathf.Clamp01((h - y - 0.5f) / 2f);
                    a *= 0.80f + 0.20f * Soft(i => streak[i], y) + 0.10f * Mathf.Pow(Mathf.Abs(x * 2f / w - 1f), 8f); // l'encre s'amasse aux bouts
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                }
            t.Apply(true, false);
            return t;
        }

        void Make()
        {
            if (_boxes != null) return;
            _wax = Ink.Wax();
            _feltImage = Felt();
            _boxes = Stroke("Cases", Paint(new Color(0.10f, 0.075f, 0.055f, 0.62f), Texture2D.whiteTexture, 2985));
            var path = new List<Vector2>();
            for (int i = 0; i < KeyChoices.Count; i++) Frame(path, SheetPage.Box(i), SheetPage.BoxWide, SheetPage.BoxHigh);
            foreach (float left in new[] { 764f, 1034f }) { Frame(path, SheetPage.Point(left + 125f, 768f), 250f, 40f); Frame(path, SheetPage.Point(left + 125f, 768f), 248.6f, 38.6f); }
            Ink.Lay(_boxes, path, 1.4f * SheetPage.Pixel, Marks);
            _aim = Stroke("Case visée", Paint(new Color(0.06f, 0.045f, 0.03f, 0.95f), Texture2D.whiteTexture, 2986));
            _strike = Stroke("Rature", Paint(Blue, _wax, 3003));
            _white = Stroke("Correcteur", Paint(White, _wax, 3002));
            for (int i = 0; i < 2; i++) Mark(i, SheetPage.Legend(i).x, SheetPage.Legend(i).y, 38f, 19f, i == 1);
        }

        void Mark(int n, float x, float y, float wide, float high, bool bad)
        {
            while (_felt.Count <= n)
            {
                var q = PanelKit.Quad("Stabilo" + _felt.Count, transform, Vector2.zero, Vector2.one, Marks + 0.0003f, Panel);
                _owned.Add(q.sharedMaterial);
                q.sharedMaterial.SetTexture("_MainTex", _feltImage);
                q.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
                q.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
                q.sharedMaterial.renderQueue = 2980;
                _felt.Add(q);
            }
            var p = SheetPage.Point(x, y);
            var t = _felt[n].transform;
            t.localPosition = new Vector3(p.x, p.y, Marks + 0.0003f);
            t.localScale = new Vector3(wide * SheetPage.Pixel, high * SheetPage.Pixel, 1f);
            _felt[n].sharedMaterial.SetColor(PanelKit.ColorId, bad ? Rose : Yellow);
            _felt[n].gameObject.SetActive(true);
        }

        /// <summary>Courbe de la maquette (coin haut gauche de la case, en pixels).</summary>
        static void Curve(List<Vector2> path, Vector2 corner, params float[] p)
        {
            Vector2 At(int i) => new Vector2(p[i * 2], p[i * 2 + 1]);
            var from = At(0);
            for (int c = 1; c + 2 < p.Length / 2 + 0; c += 3)
            {
                for (int i = c == 1 ? 0 : 1; i <= 10; i++)
                {
                    float k = i / 10f, u = 1f - k;
                    var q = u * u * u * from + 3f * u * u * k * At(c) + 3f * u * k * k * At(c + 1) + k * k * k * At(c + 2);
                    path.Add(SheetPage.Point(corner.x + q.x, corner.y + q.y));
                }
                from = At(c + 2);
            }
        }

        void Aim(int key)
        {
            var l = SheetPage.Line(key);
            var corner = new Vector2(l.x + SheetPage.LineWide - SheetPage.BoxWide, l.y - 15f);
            var path = new List<Vector2>();
            Curve(path, corner + new Vector2(44f, -1f), 27f, 24f, 42f, 18f, 58f, 10f, 80f, 5f, 63f, 9f, 46f, 12.5f, 30f, 16f, 50f, 17f, 62f, 15f, 78f, 12f, 64f, 16.5f, 50f, 21f, 36f, 25f, 52f, 22f, 62f, 21f, 77f, 20f);
            Ink.Lay(_strike, path, 3.0f * SheetPage.Pixel, Pen);
            path.Clear();
            var zig = new[] { new Vector2(8f, 9f), new Vector2(150f, 7f), new Vector2(10f, 16f), new Vector2(149f, 17f), new Vector2(9f, 25f), new Vector2(150f, 24f) };
            for (int i = 0; i + 1 < zig.Length; i++)
                for (int j = i == 0 ? 0 : 1; j <= 8; j++)
                {
                    var q = Vector2.Lerp(zig[i], zig[i + 1], j / 8f);
                    path.Add(SheetPage.Point(corner.x + 35f + q.x * 0.797f, corner.y + q.y * 0.94f));
                }
            Ink.Lay(_white, path, 13f * SheetPage.Pixel, Pen + 0.0006f);
        }

        // ---------- Page ----------

        /// <param name="texts">Les écritures de la page ; null : la feuille n'est pas ouverte.</param>
        public void Show(StartMenuModel model, IReadOnlyList<TextMeshPro> texts, bool live)
        {
            if (texts == null)
            {
                if (_texts != null || _boxes == null) { _texts = null; _listened = -1; Stop(); gameObject.SetActive(false); }
                return;
            }
            gameObject.SetActive(true);
            Make();
            (_model, _texts) = (model, texts);
            _aim.Look.gameObject.SetActive(false);
            int n = 2;
            for (int i = 0; i < KeyChoices.Count; i++)
            {
                var clash = model.ClashOf(i).clash;
                if (clash == KeyClash.None) continue;
                var l = SheetPage.Line(i);
                Mark(n++, l.x + 130f, l.y, 278f, 26f, clash == KeyClash.Bad);
            }
            for (int i = n; i < _felt.Count; i++) _felt[i].gameObject.SetActive(false);

            int listening = model.Listening;
            if (listening >= 0 && listening != _listened)
            {
                Stop();
                (_key, _codeBefore, _nameBefore, _movedBefore) = (listening, model.KeyCode(listening), model.KeyName(listening), model.KeyMoved(listening));
                Begin(Move.Strike);
                if (live) Sfx.Play2D(SoundId.PenStroke);
            }
            else if (listening < 0 && _listened >= 0)
            {
                bool changed = model.KeyCode(_key) != _codeBefore;
                Begin(changed ? Move.Correct : Move.Unstrike);
                if (live) Sfx.Play2D(changed ? SoundId.Corrector : SoundId.PenStroke, changed ? 1f : 0.5f);
            }
            _listened = listening;
            if (!live) _since = Frozen;
            Step();
        }

        void Begin(Move move)
        {
            (_move, _since, _written) = (move, 0f, false);
            Aim(_key);
        }

        void Stop()
        {
            _move = Move.None;
            if (_strike != null) { _strike.Look.gameObject.SetActive(false); _white.Look.gameObject.SetActive(false); }
            if (_fresh) _fresh.gameObject.SetActive(false);
            if (Text() is TextMeshPro t && t) t.enabled = true;
        }

        readonly Dictionary<TMP_FontAsset, Material> _onTop = new Dictionary<TMP_FontAsset, Material>();

        Material OnTop(TMP_FontAsset font)
        {
            if (_onTop.TryGetValue(font, out var m) && m) return m;
            _onTop[font] = m = new Material(font.material) { renderQueue = 3005 };
            _owned.Add(m);
            return m;
        }

        /// <summary>L'écriture de la case en cours.</summary>
        TextMeshPro Text()
        {
            if (_texts == null || _model == null || _key < 0) return null;
            for (int i = 0; i < _model.Items.Count && i < _texts.Count; i++)
                if (_model.Items[i].Action == StartAction.Bind && _model.Items[i].Index == _key) return _texts[i];
            return null;
        }

        void Update()
        {
            if (_move == Move.None || _texts == null) return;
            _since += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Step();
        }

        void Step()
        {
            if (_move == Move.None) return;
            float t = _since;
            if (_move == Move.Unstrike && t >= UnstrikeSeconds || _move == Move.Correct && t >= FadeAt + FadeSeconds) { Stop(); return; }
            var word = Text();
            if (!word) return;
            bool correct = _move == Move.Correct;
            float part = _move == Move.Strike ? t / StrikeSeconds : _move == Move.Unstrike ? 1f - t / UnstrikeSeconds : 1f;
            _strike.Look.gameObject.SetActive(!correct || t < WhiteSeconds);
            Ink.Reveal(_strike, Mathf.Clamp01(part));
            _white.Look.gameObject.SetActive(correct);
            word.enabled = !correct;
            if (!correct) { if (_fresh) _fresh.gameObject.SetActive(false); return; }
            Ink.Reveal(_white, Mathf.Clamp01(t / WhiteSeconds));
            var paint = White;
            paint.a = 1f - Mathf.Clamp01((t - FadeAt) / FadeSeconds);
            _white.Look.sharedMaterial.SetColor(PanelKit.ColorId, paint);
            // Dessous, l'ancienne touche jusqu'à ce que le blanc la couvre ; puis la nouvelle, par-dessus.
            bool now = t >= WrittenAt;
            if (!_fresh)
            {
                _fresh = PanelKit.Text("Nouvelle touche", transform, Vector2.zero, new Vector2(SheetPage.BoxWide, SheetPage.BoxHigh) * SheetPage.Pixel, 1f, TextAlignmentOptions.Center);
                _fresh.overflowMode = TextOverflowModes.Overflow; // l'écriture à la main est plus haute que la case
            }
            _fresh.gameObject.SetActive(now || t < WhiteSeconds);
            _fresh.text = now ? _model.KeyName(_key) : _nameBefore;
            bool hand = now ? _model.KeyMoved(_key) : _movedBefore;
            var font = (hand ? TapeLook.Hand : TapeLook.Typed) ?? _fresh.font;
            if (_fresh.font != font) _fresh.font = font;
            _fresh.fontSize = SheetPage.Font(20.5f);
            _fresh.color = Black;
            if (hand) Hand(_fresh);
            // Par-dessus le blanc, qui se dessine après les autres écritures.
            var ink = now ? OnTop(font) : font.material;
            if (_fresh.fontSharedMaterial != ink) _fresh.fontSharedMaterial = ink;
            if (now) { var c = _fresh.color; c.a *= Mathf.Clamp01((t - WrittenAt) / 0.2f); _fresh.color = c; }
            var at = SheetPage.Box(_key);
            _fresh.transform.localPosition = new Vector3(at.x, at.y, now ? Pen - 0.0004f : Words);
            if (now && !_written) { _written = true; if (hand) Sfx.Play2D(SoundId.PenStroke, 0.7f); }
        }

        /// <summary>Ligne visée : sa case se marque.</summary>
        public void Point(StartItem? over)
        {
            if (_aim == null) return;
            bool on = over is StartItem o && o.Enabled;
            _aim.Look.gameObject.SetActive(on);
            if (!on) return;
            var it = over.Value;
            var path = new List<Vector2>();
            if (it.Action == StartAction.Bind) Frame(path, SheetPage.Box(it.Index), SheetPage.BoxWide, SheetPage.BoxHigh);
            else Frame(path, it.Center, 250f, 40f);
            Ink.Lay(_aim, path, 2.8f * SheetPage.Pixel, Marks - 0.0002f);
        }
    }
}
