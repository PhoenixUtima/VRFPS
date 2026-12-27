using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Range;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// Tablette d'une ligne de tir, sur son établi : points, précision, meilleur score, remise à zéro. Même modèle que celle de la salle de
    /// préparation, qui prend sa place avant une partie. Elle se vise au canon, ou s'ouvre à plat au clavier et au téléphone.
    /// </summary>
    public sealed class LaneTablet : MonoBehaviour
    {
        /// <summary>Taille à côté de la tablette de préparation.</summary>
        public const float Part = 0.8f;
        public static readonly Vector2 Size = LobbyBoard.DeskSize * Part;

        public int Lane;
        public Material Panel;
        [Tooltip("Boîtier et écran ; son origine est le centre de l'écran.")]
        public GameObject Body;

        public PointerScreen Screen { get; private set; }
        /// <summary>Remise à zéro (essais).</summary>
        public ScreenButton Reset { get; private set; }

        TextMeshPro _points, _accuracy, _best, _hits;
        readonly List<Material> _owned = new List<Material>();
        LaneScore _shown;
        float _next;

        void Update()
        {
            bool on = Scoreboard.Instance && !City.InLobby;
            if (Body.activeSelf != on) Body.SetActive(on);
            if (!on || Time.time < _next) return;
            _next = Time.time + 0.1f;
            var s = Scoreboard.Instance[Lane];
            if (!Screen) Build();
            else if (s.Equals(_shown)) return;
            _shown = s;
            _points.text = s.Points.ToString();
            _accuracy.text = s.Accuracy is int a ? a + " %" : "—";
            _best.text = s.Best.ToString();
            _hits.text = s.Hits + " / " + s.Shots;
        }

        void OnDestroy()
        {
            foreach (var m in _owned) if (m) Destroy(m);
        }

        void Build()
        {
            var on = new GameObject("Ecran").transform;
            on.SetParent(Body.transform, false);
            Screen = on.gameObject.AddComponent<PointerScreen>();
            Screen.Size = Size;
            var page = new GameObject("Page").transform; // s'efface quand le menu s'affiche à sa place (casque)
            page.SetParent(on, false);
            Screen.HideWhenMenu = new[] { page.gameObject };
            Screen.Flat = () => FlatMenu.Current.Show(Screen, Panel);

            var back = PanelKit.Quad("Fond", on, Vector2.zero, Size, 0.004f, Panel);
            Paint(back, new Color(PanelKit.Back.r, PanelKit.Back.g, PanelKit.Back.b, 1f));
            back.sharedMaterial.renderQueue = back.sharedMaterial.shader.renderQueue - 5; // toujours sous les boutons

            const float edge = 0.268f, split = 0.035f;
            float left = split + edge - 0.02f, leftAt = -edge + left * 0.5f, right = edge - split - 0.02f, rightAt = edge - right * 0.5f;
            LobbyBoard.Words(page, "LIGNE " + (Lane + 1), new Vector2(leftAt, 0.152f), new Vector2(left, 0.03f), 0.22f, PanelKit.Accent, FontStyles.Bold);
            _points = LobbyBoard.Words(page, "0", new Vector2(leftAt, 0.052f), new Vector2(left, 0.15f), 1.35f, PanelKit.TextOn, FontStyles.Bold);
            _points.enableAutoSizing = true;
            _points.fontSizeMax = 1.35f;
            _points.fontSizeMin = 0.6f;
            LobbyBoard.Words(page, "POINTS", new Vector2(leftAt, -0.048f), new Vector2(left, 0.03f), 0.18f, PanelKit.TextOff, FontStyles.Bold);
            Paint(PanelKit.Quad("Filet", page, new Vector2(split, 0.05f), new Vector2(0.0025f, 0.225f), -0.002f, Panel), PanelKit.Accent);
            TextMeshPro Line(string name, float y)
            {
                LobbyBoard.Words(page, name, new Vector2(rightAt, y + 0.020f), new Vector2(right, 0.024f), 0.15f, PanelKit.TextOff, FontStyles.Bold);
                return LobbyBoard.Words(page, "", new Vector2(rightAt, y - 0.013f), new Vector2(right, 0.040f), 0.32f, PanelKit.TextOn, FontStyles.Bold);
            }
            _accuracy = Line("PRÉCISION", 0.132f);
            _hits = Line("TOUCHES / TIRS", 0.052f);
            _best = Line("MEILLEUR SCORE", -0.028f);

            bool headset = !HudEye.Centered; // à l'écran, le menu a déjà sa touche
            float wide = headset ? 0.365f : edge * 2f;
            Reset = Button(page, "REMETTRE À ZÉRO", new Vector2(-edge + wide * 0.5f, -0.128f), new Vector2(wide, 0.062f), PanelKit.Accent);
            Reset.Pressed = () => { if (Scoreboard.Instance) Scoreboard.Instance.ResetLaneRpc(Lane); };
            if (!headset) return;
            var menu = Button(page, "MENU", new Vector2(edge - 0.0775f, -0.128f), new Vector2(0.155f, 0.062f), PanelKit.TextOn);
            menu.Action = ScreenAction.OpenMenu;
        }

        ScreenButton Button(Transform page, string label, Vector2 at, Vector2 size, Color ink)
        {
            var root = new GameObject(label).transform;
            root.SetParent(page, false);
            root.localPosition = new Vector3(at.x, at.y, -0.002f);
            var b = root.gameObject.AddComponent<ScreenButton>();
            b.Size = size;
            b.Face = PanelKit.Quad("Face", root, Vector2.zero, size, 0f, Panel);
            var m = b.Face.sharedMaterial;
            _owned.Add(m);
            m.SetFloat(PanelKit.AspectId, size.x / size.y);
            m.SetColor(PanelKit.ColorId, Color.Lerp(PanelKit.Back, ink, 0.13f));
            var t = PanelKit.Text("Texte", root, Vector2.zero, size, 0.24f, TextAlignmentOptions.Center);
            t.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            t.color = ink;
            t.fontStyle = FontStyles.Bold;
            t.text = label;
            return b;
        }

        void Paint(Renderer r, Color c)
        {
            var m = r.sharedMaterial;
            _owned.Add(m);
            m.SetColor(PanelKit.ColorId, c);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
        }
    }
}
