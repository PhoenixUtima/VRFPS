using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;

namespace VRFPS.UI
{
    /// <summary>Le grand tableau au stand, quand aucune partie ne se prépare : le classement des lignes de tir.</summary>
    public sealed partial class LobbyBoard
    {
        static readonly string[] Titles = { "", "Ligne", "Tireur", "Points", "Précision", "Meilleur" };
        static readonly float[] Lefts = { -3.35f, -2.75f, -1.55f, 0.35f, 1.45f, 2.55f };

        Transform _ranking;
        readonly TextMeshPro[] _columns = new TextMeshPro[Titles.Length];
        TextMeshPro _none;
        readonly StringBuilder[] _cells = new StringBuilder[Titles.Length];
        readonly List<(int lane, LaneScore score)> _order = new List<(int, LaneScore)>();

        void BuildRanking()
        {
            var w = _ranking = Slate("Classement");
            Write(w, "Stand de tir : classement des lignes", 110f, 115f, 112f, 2300f);
            Line(w, 90f, 212f, 2500f, 206f);
            for (int i = 0; i < Titles.Length; i++)
            {
                float from = (Lefts[i] + WallSize.x * 0.5f) * Pixels, wide = ((i + 1 < Lefts.Length ? Lefts[i + 1] : 3.45f) - Lefts[i] - 0.06f) * Pixels;
                if (Titles[i].Length > 0) Write(w, Titles[i], from, 275f, 62f, wide, strong: 0.85f);
                var t = _columns[i] = Write(w, "", from, 590f, 78f, wide);
                t.rectTransform.sizeDelta = new Vector2(wide / Pixels, 1.5f);
                t.alignment = TextAlignmentOptions.TopLeft;
                t.enableAutoSizing = false;
                _cells[i] = new StringBuilder();
            }
            _none = Write(w, "Tire sur les cibles : les points vont à ta ligne.", 200f, 480f, 80f, 2200f, strong: 0.85f);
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
