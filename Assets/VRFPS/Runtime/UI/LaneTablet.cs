using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Range;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// Tablette d'une ligne de tir, sur son établi : points, précision, meilleur score, remise à zéro, défi de 60 secondes. Même modèle que celle de la salle de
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
        /// <summary>Lance ou arrête le défi ; absent si la scène n'en a pas.</summary>
        public ScreenButton Challenge { get; private set; }
        /// <summary>Choix du niveau, à la place des autres boutons pendant quelques secondes.</summary>
        public readonly ScreenButton[] Levels = new ScreenButton[ChallengeRules.Levels];
        const float ChoiceSeconds = 10f;
        float _choice = float.NegativeInfinity;
        ScreenButton _menu;
        /// <summary>Ce qu'elle affiche (essais).</summary>
        public string Title => _title.text;
        public string Points => _points.text;

        TextMeshPro _title, _points, _accuracy, _best, _bestName, _hits, _challenge, _unit;
        readonly List<Material> _owned = new List<Material>();
        (LaneScore, ChallengeView, ChallengePhase, int, bool, bool, bool) _shown;
        float _next;

        void OnEnable() => RangeChallenge.AnyCue += OnCue;
        void OnDisable() => RangeChallenge.AnyCue -= OnCue;

        void OnCue(int lane, ChallengeCue cue)
        {
            if (lane != Lane || !Body.activeInHierarchy) return;
            Sfx.Play(cue == ChallengeCue.Go ? SoundId.RangeGo : cue == ChallengeCue.End ? SoundId.RangeEnd : SoundId.RangeBeep, Body.transform.position);
        }

        void Update()
        {
            bool on = Scoreboard.Instance && !City.InLobby;
            if (Body.activeSelf != on) Body.SetActive(on);
            if (!on || Time.time < _next) return;
            _next = Time.time + 0.1f;
            var s = Scoreboard.Instance[Lane];
            var challenge = RangeChallenge.Instance;
            var c = challenge ? challenge[Lane] : default;
            double now = challenge ? challenge.Now : 0;
            var phase = ChallengeRules.Phase(c.Start, now);
            int left = ChallengeRules.Left(c.Start, now);
            bool mine = challenge && c.Owner == challenge.NetworkManager.LocalClientId;
            bool running = phase == ChallengePhase.Ready || phase == ChallengePhase.Run, choosing = challenge && !running && Time.time < _choice;
            bool beaten = mine && phase == ChallengePhase.Done && challenge.Beaten == Lane;
            var show = (s, c, phase, left, mine, choosing, beaten);
            if (!Screen) Build();
            else if (show.Equals(_shown)) return;
            _shown = show;
            bool on60 = phase != ChallengePhase.Idle, record = choosing || (on60 && mine && c.Level == ChallengeRules.Kept);
            int hits = on60 ? c.Hits : s.Hits, shots = on60 ? c.Shots : s.Shots;
            _title.text = choosing ? "QUEL NIVEAU ?" : beaten ? "NOUVEAU RECORD" : phase == ChallengePhase.Ready ? "PRÊT ?" : phase == ChallengePhase.Run ? $"DÉFI  {left} S" : phase == ChallengePhase.Done ? "TERMINÉ" : "LIGNE " + (Lane + 1);
            _points.text = (phase == ChallengePhase.Ready ? left : on60 ? c.Points : s.Points).ToString();
            _accuracy.text = RangeRules.Accuracy(hits, shots) is int a ? a + " %" : "—";
            _hits.text = hits + " / " + shots;
            _unit.text = on60 ? ChallengeRules.Name(c.Level) : "POINTS";
            _bestName.text = record ? "RECORD DIFFICILE" : on60 ? "MEILLEUR DÉFI" : "MEILLEUR SCORE";
            _best.text = (record ? RangeChallenge.Record : on60 ? c.Best : s.Best).ToString();
            if (!Challenge) return;
            _challenge.text = !running ? "DÉFI 60 S" : mine ? "ARRÊTER" : "EN COURS";
            Challenge.gameObject.SetActive(!choosing);
            Reset.gameObject.SetActive(!choosing);
            if (_menu) _menu.gameObject.SetActive(!choosing);
            foreach (var b in Levels) b.gameObject.SetActive(choosing);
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
            _title = LobbyBoard.Words(page, "LIGNE " + (Lane + 1), new Vector2(leftAt, 0.152f), new Vector2(left, 0.03f), 0.22f, PanelKit.Accent, FontStyles.Bold);
            _points = LobbyBoard.Words(page, "0", new Vector2(leftAt, 0.052f), new Vector2(left, 0.15f), 1.35f, PanelKit.TextOn, FontStyles.Bold);
            _points.enableAutoSizing = true;
            _points.fontSizeMax = 1.35f;
            _points.fontSizeMin = 0.6f;
            _unit = LobbyBoard.Words(page, "POINTS", new Vector2(leftAt, -0.048f), new Vector2(left, 0.03f), 0.18f, PanelKit.TextOff, FontStyles.Bold);
            Paint(PanelKit.Quad("Filet", page, new Vector2(split, 0.05f), new Vector2(0.0025f, 0.225f), -0.002f, Panel), PanelKit.Accent);
            TextMeshPro name60 = null;
            TextMeshPro Line(string name, float y)
            {
                name60 = LobbyBoard.Words(page, name, new Vector2(rightAt, y + 0.020f), new Vector2(right, 0.024f), 0.15f, PanelKit.TextOff, FontStyles.Bold);
                return LobbyBoard.Words(page, "", new Vector2(rightAt, y - 0.013f), new Vector2(right, 0.040f), 0.32f, PanelKit.TextOn, FontStyles.Bold);
            }
            _accuracy = Line("PRÉCISION", 0.132f);
            _hits = Line("TOUCHES / TIRS", 0.052f);
            _best = Line("MEILLEUR SCORE", -0.028f);
            _bestName = name60;

            bool headset = !HudEye.Centered; // à l'écran, le menu a déjà sa touche
            const float gap = 0.012f;
            float wide = headset ? 0.369f : edge * 2f, first = -edge;
            if (RangeChallenge.Instance)
            {
                float part = (wide - gap) * 0.5f;
                Challenge = Button(page, "DÉFI 60 S", new Vector2(first + part * 0.5f, -0.128f), new Vector2(part, 0.062f), PanelKit.TextOn);
                Challenge.Pressed = () =>
                {
                    var c = RangeChallenge.Instance;
                    if (!c) return;
                    var phase = ChallengeRules.Phase(c[Lane].Start, c.Now);
                    if (phase == ChallengePhase.Ready || phase == ChallengePhase.Run) c.PressRpc(Lane, c[Lane].Level); // le sien s'arrête, celui d'un autre continue
                    else (_choice, _next) = (Time.time + ChoiceSeconds, 0f);
                };
                float third = (edge * 2f - gap * 2f) / 3f;
                for (int i = 0; i < Levels.Length; i++)
                {
                    var level = (ChallengeLevel)i;
                    var b = Levels[i] = Button(page, ChallengeRules.Name(level), new Vector2(-edge + third * 0.5f + i * (third + gap), -0.128f), new Vector2(third, 0.062f), level == ChallengeRules.Kept ? PanelKit.Accent : PanelKit.TextOn);
                    b.GetComponentInChildren<TextMeshPro>().transform.localPosition += Vector3.up * 0.009f;
                    var rule = PanelKit.Text("Regle", b.transform, Vector2.zero, new Vector2(third, 0.02f), 0.125f, TextAlignmentOptions.Center);
                    rule.transform.localPosition = new Vector3(0f, -0.017f, -0.004f);
                    rule.color = PanelKit.TextOff;
                    rule.text = ChallengeRules.Rule(level);
                    b.Pressed = () =>
                    {
                        (_choice, _next) = (float.NegativeInfinity, 0f);
                        if (RangeChallenge.Instance) RangeChallenge.Instance.PressRpc(Lane, level);
                    };
                    b.gameObject.SetActive(false);
                }
                _challenge = Challenge.GetComponentInChildren<TextMeshPro>();
                first += part + gap;
                wide = part;
            }
            Reset = Button(page, wide > 0.3f ? "REMETTRE À ZÉRO" : "À ZÉRO", new Vector2(first + wide * 0.5f, -0.128f), new Vector2(wide, 0.062f), PanelKit.Accent);
            Reset.Pressed = () => { if (Scoreboard.Instance) Scoreboard.Instance.ResetLaneRpc(Lane); };
            if (!headset) return;
            _menu = Button(page, "MENU", new Vector2(edge - 0.0775f, -0.128f), new Vector2(0.155f, 0.062f), PanelKit.TextOn);
            _menu.Action = ScreenAction.OpenMenu;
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
