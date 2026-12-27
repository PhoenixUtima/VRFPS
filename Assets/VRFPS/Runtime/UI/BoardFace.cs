using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>
    /// Tableau électrique des réglages : étiquettes vissées, touches avec leur voyant, leviers et curseurs (tools/blender/tableau.py), posés sur la façade
    /// à la place que dit <see cref="BoardPanel"/>. Dessiné en mètres, x à droite et −z vers le joueur.
    /// </summary>
    public class BoardFace : MonoBehaviour
    {
        /// <summary>Façade du tableau (m) ; profondeur des chiffres, sur la vitre des afficheurs.</summary>
        public const float Plate = 0.0125f, TextDepth = Plate - 0.0024f;
        const float Px = BoardPanel.Pixel, Unit = 100f * Px, Flat = 0.62f, Down = 0.008f, PressSeconds = 0.14f, LeverAngle = 43f;

        public Mesh Label, Choice, Duo, Big, Led, Base, Lever, Knob, Slot, Screen;
        public Material Look, Letters, Light;

        sealed class Row
        {
            public BoardRow Kind;
            public int Lever = -1, Knob = -1;
            public float Y, Angle, Part;
            public Vector2[] Lamps = new Vector2[0];
            public float[] Lit = new float[0];
        }

        sealed class Key { public int Part, Word; public Vector3 At, WordAt; public Vector2 Size; public float Pressed = -9f; }

        PartMesh _parts, _words;
        GlowMesh _glow;
        readonly List<Row> _rows = new List<Row>();
        readonly Dictionary<(StartAction, int), Key> _keys = new Dictionary<(StartAction, int), Key>();
        StartMenuModel _model;
        (bool, bool, bool)? _built;
        Key _hover;
        float _near;
        bool _dirty;

        /// <summary>Angle du levier et place du curseur d'une ligne, pour les essais.</summary>
        public float AngleOf(BoardRow row) => _rows.Find(r => r.Kind == row)?.Angle ?? 0f;
        public float PartOf(BoardRow row) => _rows.Find(r => r.Kind == row)?.Part ?? -1f;

        void OnDestroy()
        {
            if (_narrow) Destroy(_narrow);
            _parts?.Destroy();
            _words?.Destroy();
            _glow?.Destroy();
        }

        static Vector3 At(float x, float y, float lift = 0f)
        {
            Vector3 p = BoardPanel.Point(x, y);
            p.z = Plate - lift;
            return p;
        }

        /// <param name="live">Faux dans l'éditeur : tout est tout de suite à sa place.</param>
        public void Show(StartMenuModel model, bool live)
        {
            _model = model;
            if (_built != (model.InHeadset, model.Touch, model.CanMakeIcon)) { Build(model.InHeadset, model.Touch, model.CanMakeIcon); live = false; }
            if (!live) Step(99f);
        }

        // ---------- Construction ----------

        void Build(bool headset, bool touch, bool icon)
        {
            _built = (headset, touch, icon);
            _parts ??= new PartMesh("Pièces du tableau", transform, Look, true);
            _words ??= new PartMesh("Mots du tableau", transform, Letters, false);
            _glow ??= new GlowMesh(transform, Light);
            _parts.Clear();
            _words.Clear();
            _rows.Clear();
            _keys.Clear();
            _hover = null;
            Word("RÉGLAGES", 800f, 158f, 0.0006f, 900f);
            var rows = BoardPanel.Rows(headset, touch);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = BoardPanel.RowY(i, rows.Length);
                var row = new Row { Kind = rows[i], Y = y };
                _rows.Add(row);
                _parts.Add(Label, At(436f, y), Quaternion.identity);
                Word(BoardPanel.NameOf(rows[i]), 436f, y, 0.10f * Unit * Flat + 0.0004f, 262f);
                if (BoardPanel.IsSlider(rows[i])) { Slider(row); continue; }
                var names = BoardPanel.ChoicesOf(rows[i]);
                row.Lamps = new Vector2[names.Length];
                row.Lit = new float[names.Length];
                for (int k = 0; k < names.Length; k++)
                {
                    float x = BoardPanel.ChoiceX(k, names.Length), lamp = BoardPanel.LampX(k, names.Length);
                    var id = names.Length == 3 ? (rows[i] == BoardRow.Image ? StartAction.Quality : StartAction.Immersion, k) : StartMenuModel.SideOf(rows[i], k);
                    Press(id, names.Length == 3 ? Choice : Duo, names[k].ToUpperInvariant(), x, y, new Vector2(names.Length == 3 ? 172f : 190f, 50f));
                    _parts.Add(Led, At(lamp, y), Quaternion.identity);
                    row.Lamps[k] = BoardPanel.Point(lamp, y);
                }
                if (names.Length == 3) continue;
                _parts.Add(Base, At(BoardPanel.Lever, y), Quaternion.identity);
                row.Lever = _parts.Add(Lever, At(BoardPanel.Lever, y, 0.10f * Unit), Quaternion.identity);
            }
            var feet = BoardPanel.Feet(headset, touch, icon);
            float wide = BoardPanel.FootWide(feet.Count);
            foreach (var (action, word, x) in feet) Press((action, 0), wide < 382f ? _narrow ??= Narrower(Big, (382f - wide) * 0.5f * Px) : Big, word, x, 741f, new Vector2(wide, 74f));
        }

        Mesh _narrow;


        /// <summary>Même pièce, raccourcie de tant de chaque côté ; ses bords gardent leur forme.</summary>
        static Mesh Narrower(Mesh of, float by)
        {
            var m = Instantiate(of);
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i].x = Mathf.Sign(v[i].x) * Mathf.Max(0f, Mathf.Abs(v[i].x) - by);
            m.vertices = v;
            m.RecalculateBounds();
            return m;
        }

        void Slider(Row row)
        {
            float middle = BoardPanel.TrackLeft + BoardPanel.TrackWide * 0.5f;
            _parts.Add(Slot, At(middle, row.Y), Quaternion.identity);
            _parts.Add(Screen, At(BoardPanel.Readout, row.Y), Quaternion.identity);
            row.Knob = _parts.Add(Knob, At(middle, row.Y, 0.002f), Quaternion.identity);
            int steps = row.Kind == BoardRow.Mouse ? MenuChoices.MaxMouse : MenuChoices.MaxVolume;
            var full = new Rect(2f / 3f + 0.1f, 0.02f, 0.01f, 0.01f); // case pleine de la planche des mots
            for (int i = 0; i <= steps; i++)
            {
                float high = i % 5 == 0 ? 10f : 6f;
                _words.Add(new Vector2(2f, high) * Px, full, At(BoardPanel.TrackLeft + BoardPanel.TrackWide * i / steps, row.Y + 19f + high * 0.5f, 0.0006f));
            }
        }

        void Press((StartAction, int) id, Mesh shape, string word, float x, float y, Vector2 size)
        {
            var key = new Key { At = At(x, y), Size = size * Px };
            key.Part = _parts.Add(shape, key.At, Quaternion.identity);
            key.WordAt = At(x, y, 0.17f * Unit * Flat + 0.0002f);
            key.Word = Word(word, x, y, 0.17f * Unit * Flat + 0.0002f, size.x - 14f);
            _keys[id] = key;
        }

        /// <summary>Mot gravé : sa case dans la planche de tools/menu_reglages.py, coupée à cette largeur (pixels).</summary>
        int Word(string word, float x, float y, float lift, float widest)
        {
            int i = System.Array.IndexOf(BoardPanel.Words, word), j = i - BoardPanel.Large;
            const float scale = 2.2f, cell = 2048f / 3f / scale;
            int col = (j < 0 ? i : j) % 3, line = j < 0 ? i / 3 : 10 + j / 3 * 2, high = j < 0 ? 1 : 2;
            float wide = Mathf.Min(cell, widest), part = wide / cell / 3f;
            return _words.Add(new Vector2(wide, 64f * high / scale) * Px, new Rect((col + 0.5f) / 3f - part * 0.5f, 1f - (line + high) / 16f, part, high / 16f), At(x, y, lift));
        }

        // ---------- Appuis ----------

        public void Press(StartItem it)
        {
            if (_keys.TryGetValue((it.Action, it.Index), out var key) && it.Label.Length > 0) key.Pressed = Time.unscaledTime;
            bool lever = it.Label.Length == 0;
            Sfx.Play2D(SoundId.FireSelector, lever ? 0.8f : 0.5f);
            _dirty = true;
        }

        public void Point(StartItem? it)
        {
            _hover = it is { } i && i.Enabled && i.Label.Length > 0 && _keys.TryGetValue((i.Action, i.Index), out var key) ? key : null;
            _dirty = true;
        }

        // ---------- À chaque image ----------

        void Update()
        {
            if (_model != null) Step(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        void Step(float dt)
        {
            bool moved = false, lit = _dirty;
            foreach (var row in _rows)
            {
                if (row.Knob >= 0)
                {
                    float want = BoardPanel.SliderPart(row.Kind, _model.Choices);
                    if (!Ease(ref row.Part, want, dt * 9f)) continue;
                    _parts.Put(row.Knob, At(BoardPanel.TrackLeft + BoardPanel.TrackWide * row.Part, row.Y, 0.002f), Quaternion.identity);
                    moved = true;
                    continue;
                }
                int now = _model.Chosen(row.Kind);
                for (int k = 0; k < row.Lit.Length; k++) lit |= Ease(ref row.Lit[k], k == now ? 1f : 0f, dt * 9f);
                if (row.Lever < 0 || !Ease(ref row.Angle, now == 0 ? LeverAngle : -LeverAngle, dt * 900f)) continue;
                _parts.Put(row.Lever, At(BoardPanel.Lever, row.Y, 0.10f * Unit), Quaternion.Euler(0f, row.Angle, 0f));
                moved = true;
            }
            foreach (var key in _keys.Values)
            {
                if (key.Pressed < 0f) continue;
                float t = (Time.unscaledTime - key.Pressed) / PressSeconds;
                if (t >= 1f) key.Pressed = -9f;
                var push = Vector3.forward * (t >= 1f ? 0f : Down * (t < 0.25f ? t * 4f : t < 0.5f ? 1f : (1f - t) * 2f));
                _parts.Put(key.Part, key.At + push, Quaternion.identity);
                _words.Put(key.Word, key.WordAt + push, Quaternion.identity);
                moved = true;
            }
            lit |= Ease(ref _near, _hover != null ? 1f : 0f, dt * 12f);
            _parts.Show();
            _words.Show();
            _dirty = false;
            if (lit || moved && _hover != null) Paint();
        }

        static bool Ease(ref float v, float to, float step)
        {
            if (v == to) return false;
            v = Mathf.MoveTowards(v, to, step);
            return true;
        }

        void Paint()
        {
            _glow.Clear();
            foreach (var row in _rows)
                for (int k = 0; k < row.Lamps.Length; k++)
                {
                    float power = row.Lit[k];
                    if (power < 0.004f) continue;
                    var p = row.Lamps[k];
                    _glow.Oval(p.x, p.y, Plate - 0.0008f, 0.55f * Unit, 0.55f * Unit, new Color(0.20f, 0.075f, 0.008f) * power); // sur la façade, autour du voyant
                    _glow.Disc(p.x, p.y, Plate - 0.119f * Unit, 0.112f * Unit, new Color(2.1f, 0.66f, 0.07f) * power, new Color(1.3f, 0.32f, 0.02f) * power);
                    _glow.Oval(p.x, p.y, Plate - 0.13f * Unit, 0.30f * Unit, 0.30f * Unit, new Color(0.30f, 0.11f, 0.012f) * power);
                }
            if (_hover != null && _near > 0.004f)
            {
                var c = new Color(1f, 0.80f, 0.55f) * (0.020f * _near);
                _glow.Sheet(_hover.At.x, _hover.At.y, Plate - 0.17f * Unit * Flat - 0.0004f, _hover.Size.x * 0.5f - 5f * Px, _hover.Size.y * 0.5f - 5f * Px, 1, 1, (u, v) => c);
            }
            _glow.Show(new Bounds(Vector3.zero, new Vector3(1.8f, 1.1f, 0.3f)));
        }
    }
}
