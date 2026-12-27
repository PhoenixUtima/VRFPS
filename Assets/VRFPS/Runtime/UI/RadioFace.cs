using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Shop;

namespace VRFPS.UI
{
    /// <summary>
    /// Ce qui bouge et ce qui s'allume sur la radio de la planque : touches qui s'enfoncent, code en segments ambre, six lampes, touche « Rejoindre » éclairée
    /// quand le code est entier. Dessiné en mètres, x à droite et −z vers le joueur. Les lampes sont un décor : leur clignotement ne dit rien du code.
    /// </summary>
    public class RadioFace : MonoBehaviour
    {
        /// <summary>Échelle de la page posée sur la radio ; profondeur du texte, sur la vitre de l'afficheur (en unités de page).</summary>
        public const float Scale = 0.45f, TextDepth = 0.0325f / Scale;
        /// <summary>Un pixel de la maquette sur la radio (m) ; façade, dessus des touches (m).</summary>
        public const float Pixel = RadioKeys.Pixel * Scale, Plate = 0.014f, Top = 0.0019f;
        /// <summary>Unité des lampes (tools/blender/poste.py) ; leur axe, derrière la façade.</summary>
        public const float Unit = 100f * Pixel, LampAxis = Plate + 0.36f * Unit;
        public const int Lamps = 6;
        const float Down = 0.0045f, PressSeconds = 0.13f, LampSeconds = 0.5f, Between = 0.43f;

        [Tooltip("Toutes les touches, puis toutes les lettres, chacune en un seul maillage, dans l'ordre de RadioKeys.")]
        public MeshFilter Keys, Legends;
        [Tooltip("Premier sommet de chaque touche, puis la fin.")]
        public int[] First = new int[0];
        public Material Light;

        /// <summary>Pied d'une lampe : trois à gauche de l'afficheur, trois à droite.</summary>
        public static Vector3 LampAt(int i)
        {
            float x = ((i < 3 ? 264f : 1088f) + 43f + i % 3 * 69f - RadioKeys.MiddleX) * 1.032f; // vues un peu de loin : elles s'écartent pour rester au milieu de leur creux
            return new Vector3(x * Pixel, (RadioKeys.MiddleY - 297f) * Pixel, LampAxis);
        }

        readonly float[] _now = new float[Lamps], _want = new float[Lamps];
        float[] _pressed;
        Vector3[] _keys, _keysMoved, _legends, _legendsMoved;
        Mesh _keyMesh, _legendMesh, _glow;
        MeshRenderer _glowLook;
        SegmentPanel _code;
        readonly List<Vector3> _at = new List<Vector3>();
        readonly List<Color> _color = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _tris = new List<int>();
        RadioState _state;
        float _next, _join, _joinWant, _near;
        int _hover = -1;
        bool _moving;

        /// <summary>Force de chaque lampe, pour les essais.</summary>
        public IReadOnlyList<float> Lit => _want;
        public bool Moving => _moving;

        static Mesh Own(MeshFilter f)
        {
            var m = Instantiate(f.sharedMesh);
            m.hideFlags = HideFlags.DontSave;
            m.MarkDynamic();
            f.sharedMesh = m;
            return m;
        }

        void Ready()
        {
            if (_code != null) return;
            _keyMesh = Own(Keys);
            _legendMesh = Own(Legends);
            _keys = _keyMesh.vertices;
            _legends = _legendMesh.vertices;
            _keysMoved = (Vector3[])_keys.Clone();
            _legendsMoved = (Vector3[])_legends.Clone();
            _pressed = new float[RadioKeys.Count];
            for (int i = 0; i < _pressed.Length; i++) _pressed[i] = -9f;
            _code = new SegmentPanel(transform, Light, 0.0330f) { Ink = SegmentPanel.Radio, Face = SegmentPanel.Codes };
            _glow = new Mesh { name = "Lueurs", hideFlags = HideFlags.DontSave };
            _glow.MarkDynamic();
            var go = new GameObject("Lueurs");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _glow;
            _glowLook = go.AddComponent<MeshRenderer>();
            _glowLook.sharedMaterial = Light;
            _glowLook.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _glowLook.receiveShadows = false;
            for (int i = 0; i < Lamps; i++) _now[i] = _want[i] = 0.16f;
            Write("");
            Paint();
        }

        void OnDestroy()
        {
            _code?.Destroy();
            foreach (var m in new[] { _keyMesh, _legendMesh, _glow }) if (m) Destroy(m);
        }

        void Start() => Ready();

        // ---------- Ce que dit la page ----------

        /// <param name="live">Faux dans l'éditeur : tout est tout de suite à sa place.</param>
        public void Show(StartMenuModel model, bool live)
        {
            Ready();
            bool here = model.Page == StartPage.Join;
            Write(here ? model.Code : "");
            var state = here ? model.Radio : RadioState.Waiting;
            bool start = here && JoinCode.IsComplete(model.Code) && (state == RadioState.Typing || state == RadioState.Failed);
            _joinWant = start ? 1f : 0f;
            if (state != _state) Turn(state);
            if (live) return;
            float[] still = { 0.9f, 0.3f, 0.65f, 0.45f, 1f, 0.2f };
            for (int i = 0; i < Lamps; i++) _now[i] = state == RadioState.Typing || state == RadioState.Calling ? still[i] : _want[i];
            _join = _joinWant;
            Paint();
        }

        void Turn(RadioState state)
        {
            _state = state;
            for (int i = 0; i < Lamps; i++) if (state != RadioState.Typing && state != RadioState.Calling) _want[i] = state == RadioState.Failed ? 0f : state == RadioState.Linked ? 0.72f : 0.16f;
        }

        void Write(string code)
        {
            const float mm = Pixel * 1000f;
            _code.Clear();
            for (int i = 0; i < JoinCode.Length; i++)
            {
                float x = 516f + 45f + i * 80f + (i > 2 ? 14f : 0f) - 4f, y = 168f; // de la maquette
                _code.Write(i < code.Length ? code[i].ToString() : "", (x - RadioKeys.MiddleX) * mm + CounterBoard.Across * 0.5f - 56f * mm * 0.12f,
                    CounterBoard.Down * 0.5f - (RadioKeys.MiddleY - y) * mm, 1, 56f * mm);
            }
            _code.Show();
        }

        /// <summary>La touche s'enfonce et claque, qu'elle écrive ou non.</summary>
        public void Press(int key)
        {
            Ready();
            if (key < 0 || key >= RadioKeys.Count) return;
            _pressed[key] = Time.unscaledTime;
            _moving = true;
            Sfx.Play2D(SoundId.FireSelector, 0.45f);
        }

        /// <summary>Touche visée, ou −1.</summary>
        public void Point(int key) { _hover = key; }

        // ---------- À chaque image ----------

        void Update()
        {
            if (_code == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Move();
            if (Time.unscaledTime >= _next)
            {
                // Une lampe à la fois, en fondu : jamais d'éclair.
                _next = Time.unscaledTime + Between;
                int i = Random.Range(0, Lamps);
                if (_state == RadioState.Typing || _state == RadioState.Calling) _want[i] = Random.Range(0.25f, 1f);
                else if (_state == RadioState.Waiting) _want[i] = Random.Range(0.10f, 0.22f);
            }
            bool changed = false;
            void Ease(ref float v, float to, float seconds) { if (v != to) { v = Mathf.MoveTowards(v, to, dt / seconds); changed = true; } }
            for (int i = 0; i < Lamps; i++) Ease(ref _now[i], _want[i], LampSeconds);
            Ease(ref _join, _joinWant, 0.25f);
            Ease(ref _near, _hover >= 0 ? 1f : 0f, 0.08f);
            if ((changed || _hover >= 0) && _glowLook.isVisible) Paint();
        }

        void Move()
        {
            if (!_moving) return;
            _moving = false;
            for (int key = 0; key < RadioKeys.Count; key++)
            {
                float t = (Time.unscaledTime - _pressed[key]) / PressSeconds;
                if (_pressed[key] < 0f) continue;
                float d = t >= 1f ? 0f : Down * (t < 0.25f ? t * 4f : t < 0.5f ? 1f : (1f - t) * 2f);
                if (t >= 1f) _pressed[key] = -9f; else _moving = true;
                for (int i = First[key]; i < First[key + 1]; i++) _keysMoved[i].z = _keys[i].z + d;
                for (int i = key * 4; i < key * 4 + 4; i++) _legendsMoved[i].z = _legends[i].z + d;
            }
            _keyMesh.SetVertices(_keysMoved);
            _legendMesh.SetVertices(_legendsMoved);
        }

        // ---------- Lumière ----------

        int Dot(float x, float y, float z, Color c, Vector2 uv = default)
        {
            _at.Add(new Vector3(x, y, z));
            _color.Add(c);
            _uv.Add(uv);
            return _at.Count - 1;
        }

        void Quad(int a, int b, int c, int d) { _tris.Add(a); _tris.Add(b); _tris.Add(c); _tris.Add(a); _tris.Add(c); _tris.Add(d); }

        void Oval(float x, float y, float z, float halfWide, float halfHigh, Color c)
        {
            int a = Dot(x - halfWide, y - halfHigh, z, c, new Vector2(-1f, -1f));
            Dot(x - halfWide, y + halfHigh, z, c, new Vector2(-1f, 1f));
            Dot(x + halfWide, y + halfHigh, z, c, new Vector2(1f, 1f));
            Dot(x + halfWide, y - halfHigh, z, c, new Vector2(1f, -1f));
            Quad(a, a + 1, a + 2, a + 3);
        }

        /// <summary>Surface lumineuse dont la couleur suit une formule, de (−1, −1) à (1, 1).</summary>
        void Sheet(float x, float y, float z, float halfWide, float halfHigh, int cols, int rows, System.Func<float, float, Color> shade)
        {
            int first = _at.Count;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++)
                {
                    float u = i * 2f / cols - 1f, v = j * 2f / rows - 1f;
                    Dot(x + u * halfWide, y + v * halfHigh, z, shade(u, v));
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++) { int a = first + j * (cols + 1) + i; Quad(a, a + cols + 1, a + cols + 2, a + 1); }
        }

        void Paint()
        {
            _at.Clear(); _color.Clear(); _uv.Clear(); _tris.Clear();
            for (int i = 0; i < Lamps; i++) if (_now[i] > 0.004f) Lamp(LampAt(i), _now[i]);
            if (_join > 0.004f) Join(_join);
            if (_near > 0.004f && _hover >= 0)
            {
                var p = RadioKeys.CenterOf(_hover) * Scale;
                var half = RadioKeys.SizeOf(_hover) * Scale * 0.5f - Vector2.one * 5f * Pixel;
                var c = new Color(1f, 0.80f, 0.55f) * (0.020f * _near);
                Sheet(p.x, p.y, Top - 0.0003f, half.x, half.y, 1, 1, (u, v) => c);
            }
            _glow.Clear();
            _glow.SetVertices(_at);
            _glow.SetColors(_color);
            _glow.SetUVs(0, _uv);
            _glow.SetTriangles(_tris, 0);
            _glow.bounds = new Bounds(Vector3.zero, new Vector3(0.8f, 0.5f, 0.2f));
        }

        void Lamp(Vector3 foot, float force)
        {
            float power = Mathf.Pow(force, 1.5f), middle = foot.y + 0.87f * Unit; // faible, elle rougeoie à peine
            Color hot = new Color(4.5f, 1.9f, 0.34f) * power, warm = new Color(2.6f, 0.82f, 0.075f) * power;
            // La cathode, puis l'intérieur de l'anode qu'elle éclaire, plus fort près d'elle.
            Sheet(foot.x, middle, foot.z - 0.036f * Unit, 0.032f * Unit, 0.35f * Unit, 2, 6, (u, v) => hot * (1f - 0.35f * v * v) * (1f - 0.3f * Mathf.Abs(u)));
            Sheet(foot.x, middle, foot.z + 0.05f * Unit, 0.140f * Unit, 0.33f * Unit, 8, 6, (u, v) => warm * (0.22f + 0.5f * (1f - Mathf.Abs(u))) * (1f - 0.45f * v * v));
            foreach (int s in new[] { -1, 1 }) Oval(foot.x + s * 0.05f * Unit, foot.y + 1.285f * Unit, foot.z - 0.02f * Unit, 0.045f * Unit, 0.05f * Unit, hot);
            // Lueur dans le verre, puis sur le fond du creux et sur le culot.
            Oval(foot.x, middle, foot.z - 0.22f * Unit, 0.36f * Unit, 0.62f * Unit, new Color(0.85f, 0.27f, 0.026f) * power);
            Oval(foot.x, middle, foot.z + 0.42f * Unit, 0.75f * Unit, 1.05f * Unit, new Color(0.30f, 0.095f, 0.009f) * power);
        }

        void Join(float force)
        {
            var p = RadioKeys.CenterOf(RadioKeys.Join) * Scale;
            var half = RadioKeys.SizeOf(RadioKeys.Join) * Scale * 0.5f;
            var light = new Color(0.62f, 0.27f, 0.026f) * force;
            // La lampe est sous le milieu de la touche.
            Sheet(p.x, p.y, Top - 0.0003f, half.x - 4.5f * Pixel, half.y - 4.5f * Pixel, 14, 6, (u, v) =>
                light * (0.35f + 0.65f * Mathf.Exp(-(u * u * 2f + v * v * 0.9f))) * Mathf.Min(1f, (1.06f - Mathf.Abs(u)) * 14f) * Mathf.Min(1f, (1.12f - Mathf.Abs(v)) * 4f));
            Oval(p.x, p.y, Plate - 0.0006f, half.x * 1.35f, half.y * 2.1f, new Color(0.17f, 0.065f, 0.007f) * force);
        }
    }
}
