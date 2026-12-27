using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;

namespace VRFPS.UI
{
    /// <summary>Le grand écran au stand, quand aucune partie ne se prépare : le classement des lignes de tir.</summary>
    public sealed partial class LobbyBoard
    {
        static readonly string[] Titles = { "", "LIGNE", "TIREUR", "POINTS", "PRÉCISION", "MEILLEUR" };
        static readonly float[] Lefts = { -3.35f, -2.75f, -1.55f, 0.35f, 1.45f, 2.55f };

        Transform _ranking;
        readonly TextMeshPro[] _columns = new TextMeshPro[Titles.Length];
        TextMeshPro _none;
        readonly StringBuilder[] _cells = new StringBuilder[Titles.Length];
        readonly List<(int lane, LaneScore score)> _order = new List<(int, LaneScore)>();

        Transform Page(string name)
        {
            var page = new GameObject(name).transform;
            page.SetParent(Wall.transform, false);
            Back(page, WallSize);
            return page;
        }

        void BuildRanking()
        {
            var w = _ranking = Page("Classement");
            float top = WallSize.y * 0.5f;
            Words(w, "STAND DE TIR", new Vector2(-1.35f, top - 0.24f), new Vector2(4f, 0.26f), 1.7f, PanelKit.Accent, FontStyles.Bold);
            Words(w, "CLASSEMENT DES LIGNES", new Vector2(-0.35f, top - 0.54f), new Vector2(6f, 0.40f), 3.0f, PanelKit.TextOn, FontStyles.Bold);
            Paint(PanelKit.Quad("Filet", w, new Vector2(0f, top - 0.80f), new Vector2(WallSize.x - 0.5f, 0.022f), -0.004f, Panel), PanelKit.Accent);
            for (int i = 0; i < Titles.Length; i++)
            {
                float wide = (i + 1 < Lefts.Length ? Lefts[i + 1] : 3.45f) - Lefts[i] - 0.06f, at = Lefts[i] + wide * 0.5f;
                Words(w, Titles[i], new Vector2(at, top - 0.95f), new Vector2(wide, 0.2f), 1.4f, PanelKit.TextOff, FontStyles.Bold);
                var t = _columns[i] = Words(w, "", new Vector2(at, top - 1.75f), new Vector2(wide, 1.36f), 2.15f, i == 0 ? PanelKit.Accent : PanelKit.TextOn, FontStyles.Bold);
                t.alignment = TextAlignmentOptions.TopLeft;
                t.richText = true;
                t.lineSpacing = 0f;
                _cells[i] = new StringBuilder();
            }
            _none = Words(w, "Tire sur les cibles : les points vont à ta ligne.", new Vector2(-0.35f, top - 1.35f), new Vector2(6f, 0.4f), 1.9f, PanelKit.TextOff, FontStyles.Normal);
        }

        void RefreshRanking()
        {
            _order.Clear();
            for (int i = 0; i < SpawnSpots.Lanes; i++)
            {
                var s = Scoreboard.Instance[i];
                if (s.Used || s.Best > 0) _order.Add((i, s));
            }
            _order.Sort((a, b) => a.score.Points != b.score.Points ? b.score.Points - a.score.Points
                : (b.score.Accuracy ?? 0) != (a.score.Accuracy ?? 0) ? (b.score.Accuracy ?? 0) - (a.score.Accuracy ?? 0) : a.lane - b.lane);
            foreach (var c in _cells) c.Clear();
            for (int i = 0; i < _order.Count; i++)
            {
                var (lane, s) = _order[i];
                _cells[0].Append(i + 1).Append('\n');
                _cells[1].Append(lane + 1).Append('\n');
                _cells[2].Append(Shooter(s.Shooter)).Append('\n');
                _cells[3].Append(s.Points).Append('\n');
                _cells[4].Append(s.Accuracy is int a ? a + " %" : "—").Append('\n');
                _cells[5].Append(s.Best).Append('\n');
            }
            for (int i = 0; i < _columns.Length; i++) Set(_columns[i], _cells[i].ToString());
            if (_none.enabled != (_order.Count == 0)) _none.enabled = _order.Count == 0;
        }

        static string Shooter(ulong client)
        {
            if (PlayerAvatar.Local.OwnerClientId == client) return "Toi";
            foreach (var a in PlayerAvatar.All) if (a && a.OwnerClientId == client) return "Joueur " + (a.Spot + 1);
            return "Parti";
        }
    }
}
