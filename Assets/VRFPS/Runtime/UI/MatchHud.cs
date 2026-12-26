using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.UI
{
    /// <summary>
    /// Textes de la manche : score et temps, sa propre situation, annonces. Au casque, trois lignes en haut de la vue ; au clavier,
    /// <c>DesktopOverlay</c> les dessine.
    /// </summary>
    public sealed class MatchHud : MonoBehaviour
    {
        const float Every = 0.25f, Distance = 1.6f, Up = 19f, BigUp = 9f;

        public static MatchHud Current { get; private set; }
        public MatchDirector Director;
        /// <summary>Lignes dans la vue même sans casque (captures).</summary>
        public static bool Always;
        public string Top { get; private set; } = "";
        public string Own { get; private set; } = "";
        public string Big { get; private set; } = "";
        public bool Shown => MatchDirector.Active;

        float _next;
        Transform _panel;
        TextMeshPro _lines, _big;
        Camera _eye;

        void Awake() => Current = this;

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_panel) Destroy(_panel.gameObject);
        }

        void Update()
        {
            if (!Shown || !Director.NetworkManager) return;
            if (Time.time < _next) return;
            _next = Time.time + Every;
            var s = Director.State;
            bool known = PlayerAvatar.Local && Director.Find(PlayerAvatar.Local.NetworkObjectId, out _);
            Director.Find(PlayerAvatar.Local ? PlayerAvatar.Local.NetworkObjectId : 0, out var me);
            Top = TopLine(s, me);
            Own = known ? OwnLine(s, me) : "";
            Big = BigLine(s, me, known);
        }

        // ---------- Textes ----------

        static string Clock(float seconds)
        {
            int t = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{t / 60}:{t % 60:00}";
        }

        static string Team(MatchStateNet s, byte side) =>
            s.Opposition == Opposition.PlayersVsBots ? (side == 0 ? "Joueurs" : "Bots") : side == 0 ? "Bleus" : "Rouges";

        int Standing(byte side)
        {
            int n = 0;
            for (int i = 0; i < Director.Fighters.Count; i++) if (Director.Fighters[i].Side == side && Director.Fighters[i].Up) n++;
            return n;
        }

        int PointsOf(byte side)
        {
            for (int i = 0; i < Director.Fighters.Count; i++) if (Director.Fighters[i].Side == side) return Director.Fighters[i].Points;
            return 0;
        }

        string TopLine(MatchStateNet s, FighterNet me)
        {
            string name = MatchModes.LongName(s.Mode);
            if (s.Phase == GamePhase.Prepare)
                return s.Lonely ? name + " : en attente d'un adversaire" : $"{name} : début dans {Mathf.CeilToInt(Mathf.Max(0f, s.Prepare - Director.PhaseSeconds))}";
            if (s.Phase == GamePhase.Over) return $"{name} : manche suivante dans {Mathf.CeilToInt(Mathf.Max(0f, MatchGame.OverSeconds - Director.PhaseSeconds))}";
            float limit = MatchModes.TimeLimit(s.Mode);
            string left = limit > 0f ? "  -  " + Clock(limit - Director.PhaseSeconds) : "";
            switch (s.Mode)
            {
                case MatchMode.Survival:
                    return s.NextWaveAt > 0 ? $"Vague {s.Wave + 1} dans {Mathf.CeilToInt(Director.BreakSeconds)}" : $"Vague {s.Wave} sur 10  -  encore {s.WaveLeft} bots";
                case MatchMode.LastStanding: case MatchMode.BattleRoyale: case MatchMode.Teams:
                    int alive = 0;
                    for (int i = 0; i < Director.Fighters.Count; i++) if (Director.Fighters[i].InPlay) alive++;
                    if (s.Mode == MatchMode.BattleRoyale && Director.Circle(out _, out _, out float moves))
                        left = moves > 0f ? "  -  le cercle bouge dans " + Clock(moves) : "  -  le cercle se referme";
                    return s.Mode == MatchMode.LastStanding ? $"{alive} en vie{left}" : $"{Team(s, 0)} : {Standing(0)} debout  -  {Team(s, 1)} : {Standing(1)} debout{left}";
                default:
                    if (me.Side < MatchModes.FirstSolo) return $"{Team(s, 0)} {PointsOf(0)}  -  {PointsOf(1)} {Team(s, 1)}{left}";
                    int best = 0;
                    for (int i = 0; i < Director.Fighters.Count; i++)
                        if (Director.Fighters[i].Side != me.Side) best = Mathf.Max(best, Director.Fighters[i].Points);
                    return $"Toi {me.Points}  -  meilleur adversaire {best}{left}";
            }
        }

        string OwnLine(MatchStateNet s, FighterNet me)
        {
            if (s.Phase == GamePhase.Prepare) return MatchModes.Goal(s.Mode);
            string kills = "Abattus : " + me.Kills;
            if (s.Phase == GamePhase.Over && Shop.MatchEarnings.Last > 0) return $"{kills}   +{Shop.MatchEarnings.Last} points";
            switch (s.Mode)
            {
                case MatchMode.LastStanding: return $"Retours : {me.Lives}   {kills}";
                case MatchMode.Hold:
                    return (s.ZoneSide == MatchModes.Nobody ? "Zone à personne" : s.ZoneSide == me.Side ? "Zone à toi" : "Zone à l'adversaire") + "   " + kills;
                default: return kills;
            }
        }

        string BigLine(MatchStateNet s, FighterNet me, bool known)
        {
            if (s.Phase == GamePhase.Prepare)
                return known && me.Side < MatchModes.FirstSolo && s.Opposition != Opposition.PlayersVsBots ? "Tu es avec les " + Team(s, me.Side) : "";
            if (s.Phase == GamePhase.Over)
            {
                if (s.Mode == MatchMode.Survival) return s.Winner == 0 ? "Les 10 vagues sont repoussées !" : $"Vous êtes tombés à la vague {s.Wave}";
                if (s.Winner == MatchModes.Nobody) return "Égalité";
                if (known && s.Winner == me.Side) return "Victoire !";
                if (s.Winner < MatchModes.FirstSolo) return "Victoire des " + Team(s, s.Winner);
                for (int i = 0; i < Director.Fighters.Count; i++)
                    if (Director.Fighters[i].Side == s.Winner) return $"{(Director.Fighters[i].Bot ? "Bot" : "Joueur")} {Director.Fighters[i].Seat + 1} gagne";
                return "Manche finie";
            }
            if (known && !me.Up)
            {
                if (me.Wait != FighterNet.Never) return "Retour dans " + me.Wait;
                return s.Mode == MatchMode.Survival ? "À terre : retour à la prochaine vague" : "Éliminé";
            }
            if (known && Director.Circle(out var now, out _, out _) && !now.Contains(PlayerAvatar.Local.Head.position)) return "HORS DU CERCLE";
            for (int i = 0; known && i < Director.Flags.Count; i++) if (Director.Flags[i].Carrier == me.Id) return "Rapporte le drapeau à ta base";
            return Time.time < Director.NewsUntil ? Director.News : "";
        }

        // ---------- Casque ----------

        void LateUpdate()
        {
            if (!_eye) _eye = Camera.main;
            bool on = Shown && _eye && (_eye.stereoEnabled || Always);
            if (!on)
            {
                if (_panel) _panel.gameObject.SetActive(false);
                return;
            }
            if (!_panel)
            {
                var hud = PlayerAvatar.Local ? PlayerAvatar.Local.GetComponent<AimHud>() : null;
                if (!hud) return;
                _panel = new GameObject("MatchHud").transform;
                _lines = Line(hud.OverlayMaterial, Up, 0.56f);
                _big = Line(hud.OverlayMaterial, BigUp, 0.75f);
            }
            _panel.gameObject.SetActive(true);
            _panel.SetPositionAndRotation(_eye.transform.position, _eye.transform.rotation);
            var text = Own.Length > 0 ? Top + "\n" + Own : Top;
            if (_lines.text != text) _lines.text = text;
            if (_big.text != Big) _big.text = Big;
        }

        TextMeshPro Line(Material overlay, float up, float size)
        {
            var t = new GameObject("Ligne").AddComponent<TextMeshPro>();
            t.transform.SetParent(_panel, false);
            var turn = Quaternion.Euler(-up, 0f, 0f);
            t.transform.localPosition = turn * Vector3.forward * Distance;
            t.transform.localRotation = turn;
            if (overlay) t.fontSharedMaterial = overlay;
            Outline(t);
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(1.3f, 0.2f);
            t.fontSize = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = Color.white;
            return t;
        }

        /// <summary>Bord noir : lisible sur le ciel comme dans l'ombre.</summary>
        public static void Outline(TMP_Text t)
        {
            t.fontMaterial.EnableKeyword("OUTLINE_ON");
            t.outlineColor = new Color32(0, 0, 0, 230);
            t.outlineWidth = 0.2f;
            t.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.28f); // le bord mord sur la lettre : la grossir d'autant
        }
    }
}
