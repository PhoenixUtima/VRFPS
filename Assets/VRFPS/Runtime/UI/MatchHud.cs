using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.UI
{
    /// <summary>
    /// Textes de la manche : score et temps, sa propre situation, annonces. Vivant, pendant la manche : ni score, ni compte, ni temps (sa demande) ; tout
    /// revient à terre, où l'on a le temps de lire. Au casque, trois lignes en haut de la vue ; à l'écran, la règle
    /// de boussole (<c>CompassBar</c>) prend les textes de côté et les objectifs.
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
        /// <summary>De chaque côté de la boussole : l'essentiel, et une précision en petit dessous.</summary>
        public string Left { get; private set; } = "";
        public string LeftSmall { get; private set; } = "";
        public string Right { get; private set; } = "";
        public string RightSmall { get; private set; } = "";
        /// <summary>Sous la boussole : la règle du jeu avant le début, le résultat à la fin ; son bilan à terre ; vide quand il se bat.</summary>
        public string Under { get; private set; } = "";
        /// <summary>Lieux montrés sur la boussole : drapeau, base, zone, prochain cercle. Jamais un ennemi sans drapeau.</summary>
        public readonly List<Vector3> Goals = new List<Vector3>();
        public bool Shown => MatchDirector.Active;
        /// <summary>Il se bat : l'écran ne garde que la boussole, l'heure, la caméra et le cœur.</summary>
        public bool Fighting { get; private set; }
        /// <summary>À terre pendant la manche.</summary>
        public bool Down { get; private set; }

        /// <summary>Fin de manche : une ligne par combattant, et le meilleur moment dessous.</summary>
        public readonly List<TallyRow> Board = new List<TallyRow>();
        public string Best { get; private set; } = "";
        public static readonly string[] Columns = { "", "ABATTUS", "MORTS", "PRÉCISION", "PLUS LOIN" };
        /// <summary>Bord droit de chaque colonne, en part de la largeur (la première part de la gauche).</summary>
        public static readonly float[] Edges = { 0.30f, 0.46f, 0.61f, 0.80f, 1f };
        public static string Cell(in TallyRow r, int column) =>
            column == 0 ? r.Name : column == 1 ? r.Kills.ToString() : column == 2 ? r.Deaths.ToString() : column == 3 ? r.Accuracy : r.Far;

        float _next;
        Transform _panel;
        TextMeshPro _lines, _big, _table;
        Renderer _back;
        Material _backLook;
        Camera _eye;

        void Awake() => Current = this;

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_panel) Destroy(_panel.gameObject);
            if (_backLook) Destroy(_backLook);
        }

        void Update()
        {
            if (!Shown || !Director.NetworkManager) return;
            if (Time.time < _next) return;
            _next = Time.time + Every;
            var s = Director.State;
            bool known = PlayerAvatar.Local && Director.Find(PlayerAvatar.Local.NetworkObjectId, out _);
            Director.Find(PlayerAvatar.Local ? PlayerAvatar.Local.NetworkObjectId : 0, out var me);
            Fighting = known && me.Up && s.Phase == GamePhase.Play;
            Down = known && !me.Up && s.Phase == GamePhase.Play;
            Top = Fighting ? "" : TopLine(s, me);
            Own = known && !Fighting ? OwnLine(s, me) : "";
            if (Down && PlayerAvatar.Local.GetComponent<PlayerHealth>() is PlayerHealth h && h.View && h.View.Watching && h.View.Watched != null && Director.Find(h.View.Watched.Id, out var seen))
                Own += $"     Avec {(seen.Bot ? "Bot" : "Joueur")} {seen.Seat + 1}" + (h.View.Riding && Standing(me.Side) > 1 ? Desktop.TouchControls.Wanted ? "  (touche : un autre)" : "  (clic : un autre)" : "");
            Big = BigLine(s, me, known);
            if (Fighting) Left = LeftSmall = Right = RightSmall = ""; else Sides(s, me);
            Under = s.Phase == GamePhase.Prepare ? MatchModes.Goal(s.Mode) : s.Phase == GamePhase.Over || Down ? Own : "";
            FindGoals(s, me, known);
            Director.Board(Board);
            Best = RoundBoard.Best(Board);
            if (s.Phase == GamePhase.Play) { _played = Director.PhaseSeconds; _kept = false; }
            else if (s.Phase == GamePhase.Over && !_kept && Board.Count > 0) { _kept = true; Keep(s, me); }
        }

        float _played;
        bool _kept;

        /// <summary>Pour le tableau de la salle de préparation, au retour (LobbyBoard).</summary>
        void Keep(MatchStateNet s, FighterNet me)
        {
            bool points = MatchModes.HasFlags(s.Mode) || s.Mode == MatchMode.Hold;
            var r = new RoundResult { Mode = s.Mode, Teams = MatchModes.TwoTeams(s.Mode), Winner = s.Winner, Seconds = Mathf.RoundToInt(_played), Wave = s.Wave };
            for (byte i = 0; i < 2; i++) { r.Names[i] = Team(s, i); r.Points[i] = points ? PointsOf(i) : 0; }
            foreach (var row in Board)
            {
                byte side = Director.Find(row.Id, out var f) ? f.Side : MatchModes.Nobody;
                r.Rows.Add(row);
                r.Sides.Add(side);
                if (!points && side < 2) r.Points[side] += row.Kills;
            }
            RoundResult.Last = r;
        }

        // ---------- Textes ----------

        static string Clock(float seconds)
        {
            int t = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{t / 60}:{t % 60:00}";
        }

        static string Team(MatchStateNet s, byte side) =>
            s.Opposition == Opposition.PlayersVsBots ? (side == 0 ? "Joueurs" : "Bots") : Camps.Names[side == 0 ? 0 : 1];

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

        static string Fallen(int n) => n > 1 ? n + " abattus" : n + " abattu";

        void Sides(MatchStateNet s, FighterNet me)
        {
            string mode = MatchModes.Name(s.Mode), kills = Fallen(me.Kills);
            if (s.Phase == GamePhase.Prepare)
            {
                (Left, LeftSmall) = (mode, "");
                (Right, RightSmall) = s.Lonely ? ("En attente", "d'un adversaire") : (Clock(s.Prepare - Director.PhaseSeconds), "avant le début");
                return;
            }
            if (s.Phase == GamePhase.Over)
            {
                (Left, LeftSmall) = (mode, "");
                (Right, RightSmall) = (Clock(MatchGame.OverSeconds - Director.PhaseSeconds), "avant la suite");
                return;
            }
            float limit = MatchModes.TimeLimit(s.Mode);
            (Right, RightSmall) = (limit > 0f ? Clock(limit - Director.PhaseSeconds) : "", kills);
            bool team = me.Side < MatchModes.FirstSolo;
            string sides = Team(s, 0) + " - " + Team(s, 1);
            switch (s.Mode)
            {
                case MatchMode.Survival:
                    bool pause = s.NextWaveAt > 0;
                    (Left, LeftSmall) = ($"Vague {(pause ? s.Wave + 1 : s.Wave)}/10", kills);
                    (Right, RightSmall) = pause ? (Clock(Director.BreakSeconds), "avant la vague") : (s.WaveLeft > 1 ? s.WaveLeft + " bots" : s.WaveLeft + " bot", "à abattre");
                    return;
                case MatchMode.LastStanding:
                    int alive = 0;
                    for (int i = 0; i < Director.Fighters.Count; i++) if (Director.Fighters[i].InPlay) alive++;
                    (Left, LeftSmall) = (alive + " en vie", me.Lives > 1 ? me.Lives + " retours" : me.Lives + " retour");
                    return;
                case MatchMode.Teams:
                    (Left, LeftSmall) = ($"{Standing(0)} - {Standing(1)}", sides);
                    return;
                case MatchMode.BattleRoyale:
                    (Left, LeftSmall) = ($"{Standing(0)} - {Standing(1)}", sides);
                    if (Director.Circle(out _, out _, out float moves)) (Right, RightSmall) = moves > 0f ? (Clock(moves), "avant le cercle") : ("Cercle", "se referme");
                    return;
            }
            if (team) (Left, LeftSmall) = ($"{PointsOf(0)} - {PointsOf(1)}", sides);
            else
            {
                int best = 0;
                for (int i = 0; i < Director.Fighters.Count; i++) if (Director.Fighters[i].Side != me.Side) best = Mathf.Max(best, Director.Fighters[i].Points);
                (Left, LeftSmall) = ($"{me.Points} - {best}", "Toi - meilleur");
            }
            if (s.Mode == MatchMode.Hold) RightSmall = s.ZoneSide == MatchModes.Nobody ? "zone à personne" : s.ZoneSide == me.Side ? "zone à toi" : "zone adverse";
        }

        void FindGoals(MatchStateNet s, FighterNet me, bool known)
        {
            Goals.Clear();
            if (!known || s.Phase != GamePhase.Play) return;
            if (s.Mode == MatchMode.Hold) Goals.Add(s.Zone);
            // Cercle : seulement s'il faut bouger.
            if (Director.Circle(out _, out var next, out _) && next.Radius >= 1f && !next.Contains(PlayerAvatar.Local.Head.position)) Goals.Add(new Vector3(next.Center.x, 0f, next.Center.y));
            if (!MatchModes.HasFlags(s.Mode)) return;
            for (int i = 0; i < Director.Flags.Count; i++)
                if (Director.Flags[i].Carrier == me.Id) { Goals.Add(Director.BaseSeen(me)); return; } // il l'a : plus qu'à rentrer
            for (int i = 0; i < Director.Flags.Count; i++)
            {
                var f = Director.Flags[i];
                if (f.Side == me.Side && f.Carrier == 0 && f.At == f.Home) continue; // le sien, à sa place
                var carrier = f.Carrier != 0 ? Director.Body(f.Carrier) : null;
                Goals.Add(carrier != null ? carrier.Eyes.position : f.At);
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
                return known && me.Side < MatchModes.FirstSolo && s.Opposition != Opposition.PlayersVsBots ? "Tu es avec " + (me.Side == 0 ? "la " : "les ") + Team(s, me.Side) : Time.time < Director.NewsUntil ? Director.News : "";
            if (s.Phase == GamePhase.Over)
            {
                if (s.Mode == MatchMode.Survival) return s.Winner == 0 ? "Les 10 vagues sont repoussées !" : $"Vous êtes tombés à la vague {s.Wave}";
                if (s.Winner == MatchModes.Nobody) return "Égalité";
                if (known && s.Winner == me.Side) return "Victoire !";
                if (s.Winner < MatchModes.FirstSolo) return "Victoire " + (s.Winner == 0 && s.Opposition != Opposition.PlayersVsBots ? "de la " : "des ") + Team(s, s.Winner);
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
                _table = Line(hud.OverlayMaterial, -7f, 0.46f);
                _table.alignment = TextAlignmentOptions.TopLeft;
                _table.rectTransform.sizeDelta = new Vector2(TableWide, 0.5f);
                _back = PanelKit.Quad("Fond", _table.transform, Vector2.zero, Vector2.one, 0f, null);
                _backLook = new Material(Shader.Find("VRFPS/Panel")) { renderQueue = 3990 };
                _backLook.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                _backLook.SetFloat(PanelKit.EdgeId, 0f);
                _backLook.SetFloat(PanelKit.GlowId, 0f);
                _backLook.SetColor(PanelKit.ColorId, new Color(0.02f, 0.025f, 0.02f, 0.72f));
                _back.sharedMaterial = _backLook;
            }
            _panel.gameObject.SetActive(true);
            _panel.SetPositionAndRotation(_eye.transform.position, _eye.transform.rotation);
            var text = Own.Length > 0 ? Top + "\n" + Own : Top;
            if (_lines.text != text) _lines.text = text;
            if (_big.text != Big) _big.text = Big;
            var table = Table();
            _back.enabled = table.Length > 0;
            if (_table.text == table) return;
            _table.text = table;
            if (table.Length == 0) return;
            _table.ForceMeshUpdate();
            var b = _table.textBounds;
            _back.transform.localPosition = new Vector3(b.center.x, b.center.y, 0.002f);
            _back.transform.localScale = new Vector3(b.size.x + 0.08f, b.size.y + 0.06f, 1f);
        }

        const float TableWide = 1.24f;

        /// <summary>Au casque : le même tableau, sous le résultat.</summary>
        string Table()
        {
            if (Board.Count == 0) return "";
            var b = new System.Text.StringBuilder();
            void Row(System.Func<int, string> cell, string color)
            {
                b.Append("<color=").Append(color).Append('>');
                for (int c = 0; c < Columns.Length; c++) b.Append("<pos=").Append(c == 0 ? 0 : Mathf.RoundToInt((Edges[c] - 0.12f) * 100f)).Append("%>").Append(cell(c));
                b.Append("</color>\n");
            }
            b.Append("<size=70%>");
            Row(c => Columns[c], "#B8C4BC");
            b.Append("</size>");
            foreach (var r in Board) Row(c => Cell(r, c), r.Mine ? "#FFB440" : "#FFFFFF");
            if (Best.Length > 0) b.Append("\n<color=#B8C4BC>MEILLEUR MOMENT</color>   ").Append(Best);
            return b.ToString();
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
