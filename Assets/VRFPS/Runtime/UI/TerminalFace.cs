using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Écran vert du poste de liaison : fond allumé, filet, barres de réception, ligne choisie en clair, lignes de balayage et voyant.</summary>
    public class TerminalFace : MonoBehaviour
    {
        /// <summary>Profondeurs, de la vitre vers le joueur (unités de page).</summary>
        const float Glass = 0.017f, Words = 0.012f, Lines = 0.008f, Lamp = 0.036f, RevealSeconds = 0.38f;
        const float ShinePower = 0.55f;
        const float Wide = 1092f, High = 694f;
        static readonly Color Green = new Color(0.36f, 0.92f, 0.44f);

        public static readonly Color32 Ink = new Color32(165, 247, 176, 255), Dark = new Color32(5, 24, 10, 255), Asleep = new Color32(165, 247, 176, 70);
        public const float TextDepth = Words;

        public Material Light, Panel;

        GlowMesh _glow;
        Material _light, _lines, _dark;
        Texture2D _stripes;
        StartMenuModel _model;
        IReadOnlyList<TextMeshPro> _texts;
        string _said;
        float _since;
        int _cursor = -1;
        bool _here;
        Light _shine;
        float _lit;

        void OnDestroy()
        {
            _glow?.Destroy();
            foreach (var o in new Object[] { _light, _lines, _dark, _stripes }) if (o) Destroy(o);
        }

        void Awake() => Build();

        void Build()
        {
            if (_glow != null) return;
            _light = new Material(Light) { renderQueue = 2950, hideFlags = HideFlags.DontSave };
            _glow = new GlowMesh(transform, _light);
            const int stripe = 4;
            _stripes = new Texture2D(4, 708, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            var px = new Color32[4 * 708];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, (byte)(i / 4 % stripe < 2 ? 0 : 100));
            _stripes.SetPixels32(px);
            _stripes.Apply(true, true);
            // Vitre fumée : le soleil de la pièce n'y laisse qu'une trace.
            _dark = PanelKit.Quad("Vitre", transform, Vector2.zero, new Vector2(1106f, 706f) * TerminalPage.Pixel, Glass + 0.0008f, Panel).sharedMaterial;
            _dark.SetColor(PanelKit.ColorId, new Color(0.010f, 0.030f, 0.016f, 0.66f));
            _dark.SetFloat(PanelKit.EdgeId, 0f);
            _dark.SetFloat(PanelKit.GlowId, 0f);
            _dark.renderQueue = 2940;
            var q = PanelKit.Quad("Lignes de l'écran", transform, Vector2.zero, new Vector2(Wide, High) * TerminalPage.Pixel, Lines, Panel);
            _lines = q.sharedMaterial;
            _lines.SetTexture("_MainTex", _stripes);
            _lines.SetColor(PanelKit.ColorId, Color.white);
            _lines.SetFloat(PanelKit.EdgeId, 0f);
            _lines.SetFloat(PanelKit.GlowId, 0f);
            _lines.renderQueue = 3100; // par-dessus l'écriture
            // C'est l'écran qui éclaire le poste, le mur et la visière (choix 27A du joueur).
            _shine = new GameObject("Lueur de l'écran").AddComponent<Light>();
            _shine.transform.SetParent(transform, false);
            _shine.transform.localPosition = new Vector3(0f, -0.15f, -0.85f);
            _shine.type = LightType.Point;
            _shine.color = new Color(0.36f, 1f, 0.48f);
            _shine.range = 3.2f;
            _shine.shadows = LightShadows.None;
            _shine.renderMode = LightRenderMode.ForcePixel;
            _shine.enabled = false;
            Paint();
        }

        /// <summary>L'écran s'allume quand on vient devant, avec le léger battement d'un vieux tube.</summary>
        void Shine(float dt)
        {
            _lit = Mathf.MoveTowards(_lit, _here ? 1f : 0f, dt * 2.5f);
            _shine.enabled = _lit > 0f;
            _shine.intensity = ShinePower * _lit * (0.96f + 0.04f * Mathf.PerlinNoise(Time.unscaledTime * 9f, 0.4f));
        }

        /// <param name="texts">Les écritures de la page ; null : on n'est pas devant.</param>
        public void Show(StartMenuModel model, IReadOnlyList<TextMeshPro> texts, bool live)
        {
            Build();
            _model = model;
            _texts = texts;
            _here = texts != null;
            string said = _here ? model.Page + model.Heading : null;
            if (said != _said) { _said = said; _since = live ? 0f : 9f; }
            if (!live) _since = 9f;
            Reveal();
            Paint();
            Shine(live ? 0f : 9f);
        }

        public void Point(int cursor) { _cursor = cursor; Paint(); }

        void Update()
        {
            if (_here || _lit > 0f) Shine(Time.unscaledDeltaTime);
            if (!_here || _model == null) return;
            if (_since < RevealSeconds) { _since += Time.unscaledDeltaTime; Reveal(); Paint(); }
            else if (_model.Page == StartPage.Busy) Paint(); // le voyant clignote, les barres avancent
        }

        /// <summary>Hauteur jusqu'où l'écran est écrit : il se remplit de haut en bas, par seize pas.</summary>
        float Written => _since >= RevealSeconds ? -9f : TerminalPage.Point(0f, 105f + High * Mathf.Floor(_since / RevealSeconds * 16f) / 16f).y;

        void Reveal()
        {
            if (!_here) return;
            float low = Written;
            for (int i = 0; i < _texts.Count && i < _model.Items.Count; i++) _texts[i].enabled = _model.Items[i].Center.y > low;
        }

        void Box(float left, float middleY, float wide, float high, Color c)
        {
            var p = TerminalPage.Point(left + wide * 0.5f, middleY);
            if (p.y < Written) return;
            _glow.Sheet(p.x, p.y, Glass - 0.001f, wide * 0.5f * TerminalPage.Pixel, high * 0.5f * TerminalPage.Pixel, 1, 1, (u, v) => c);
        }

        void Halo(float left, float middleY, float wide, float high, float power)
        {
            var p = TerminalPage.Point(left + wide * 0.5f, middleY);
            if (p.y < Written) return;
            _glow.Oval(p.x, p.y, Glass - 0.0005f, wide * 0.62f * TerminalPage.Pixel, high * TerminalPage.Pixel, new Color(0.05f, 0.42f, 0.14f) * power);
        }

        void Paint()
        {
            _glow.Clear();
            _glow.Sheet(0f, 0f, Glass, Wide * 0.5f * TerminalPage.Pixel, High * 0.5f * TerminalPage.Pixel, 16, 12, (u, v) =>
            {
                float edge = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(u), 6f)) * Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(v), 6f));
                return Color.Lerp(new Color(0.0100f, 0.050f, 0.0180f), new Color(0.0230f, 0.150f, 0.0500f), Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 0.9f)) * edge;
            });
            if (_here && _model != null)
            {
                Box(TerminalPage.Left, 220f, 970f, 2.5f, Green * 0.55f);
                if (_model.Receiving) Bars();
                if (_cursor >= 0 && _cursor < _model.Items.Count && _model.Items[_cursor].Button)
                {
                    var it = _model.Items[_cursor];
                    float left = it.Center.x / TerminalPage.Pixel + TerminalPage.MiddleX - TerminalPage.KeyWide * 0.5f, y = TerminalPage.MiddleY - it.Center.y / TerminalPage.Pixel;
                    Halo(left, y, TerminalPage.KeyWide, TerminalPage.KeyHigh, 0.7f);
                    Box(left, y, TerminalPage.KeyWide, TerminalPage.KeyHigh, Green * 0.95f);
                }
            }
            bool busy = _here && _model != null && _model.Page == StartPage.Busy;
            float lamp = busy ? 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f)) : 0.25f;
            _glow.Oval(0.9f, -0.69f, Lamp, 0.032f, 0.032f, new Color(0.35f, 2.2f, 0.45f) * lamp);
            _glow.Show(new Bounds(Vector3.zero, new Vector3(2.2f, 1.6f, 0.2f)));
        }

        void Bars()
        {
            for (int b = 0; b < TerminalPage.Blocks; b++)
            {
                int full = TerminalPage.Filled(b, _model.Part);
                bool begun = _model.Part * TerminalPage.Blocks >= b;
                float y = TerminalPage.BarY(b);
                if (full > 0) Halo(TerminalPage.BarLeft, y, full * TerminalPage.Cell, 28f, 0.6f);
                for (int c = 0; c < TerminalPage.Cells; c++)
                    Box(TerminalPage.BarLeft + c * TerminalPage.Cell, y, 11f, 28f, Green * (c < full ? 0.85f : begun ? 0.10f : 0.035f));
            }
        }
    }
}
