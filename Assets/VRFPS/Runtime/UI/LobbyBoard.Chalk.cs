using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Ce que la dernière manche a donné, gardé pour le tableau de la salle de préparation.</summary>
    public sealed class RoundResult
    {
        public static RoundResult Last;
        public MatchMode Mode;
        public bool Teams;
        public readonly string[] Names = new string[2];
        public readonly int[] Points = new int[2];
        public byte Winner;
        public int Seconds, Wave;
        public readonly List<TallyRow> Rows = new List<TallyRow>();
        public readonly List<byte> Sides = new List<byte>();
    }

    /// <summary>Le grand tableau : une ardoise, tout à la craie. Avant la partie, le code et les joueurs ; au retour d'une manche, son score un moment.</summary>
    public sealed partial class LobbyBoard
    {
        /// <summary>Le score reste écrit tant de secondes, puis le code et les joueurs reviennent.</summary>
        public const float ScoreSeconds = 25f;
        const float Pixels = 360f; // image validée : 2592 points de large pour 7,2 m
        const int Rows = 10;

        Material _chalk, _letters;
        Transform _score;
        RoundResult _shown;
        float _scoreEnds = -1f;
        TextMeshPro _bots, _ready;
        readonly TextMeshPro[] _names = new TextMeshPro[Rows];
        readonly Renderer[] _marks = new Renderer[Rows];
        static Texture s_garde, s_veilleurs;

        Material Chalk
        {
            get
            {
                if (_chalk) return _chalk;
                _owned.Add(_chalk = new Material(Resources.Load<Material>("VRFPS/Chalk")));
                s_garde = _chalk.GetTexture("_Garde");
                s_veilleurs = _chalk.GetTexture("_Veilleurs");
                return _chalk;
            }
        }

        static Texture Mark(int side) => side == 0 ? s_garde : s_veilleurs;
        static Vector2 At(float x, float y) => new Vector2((x - WallSize.x * Pixels * 0.5f) / Pixels, (WallSize.y * Pixels * 0.5f - y) / Pixels);

        Transform Slate(string name)
        {
            var page = new GameObject(name).transform;
            page.SetParent(Wall.transform, false);
            Draw(page, "Ardoise", Vector2.zero, WallSize, 0.004f, 0, null);
            return page;
        }

        Renderer Draw(Transform on, string name, Vector2 at, Vector2 size, float z, int kind, Texture image)
        {
            var r = PanelKit.Quad(name, on, at, size, z, Chalk);
            var m = r.sharedMaterial;
            _owned.Add(m);
            m.SetFloat("_Kind", kind);
            if (image) m.SetTexture("_MainTex", image);
            m.renderQueue = m.shader.renderQueue + (kind == 0 ? -5 : 0);
            return r;
        }

        /// <summary>Emblème : x, y et hauteur en points de l'image validée.</summary>
        Renderer Emblem(Transform on, float x, float y, float high)
        {
            var image = Chalk ? s_garde : null;
            return Draw(on, "Emblème", At(x, y), new Vector2(high * (image ? (float)image.width / image.height : 1f), high) / Pixels, -0.004f, 2, image);
        }

        void Line(Transform on, float x0, float y0, float x1, float y1)
        {
            Vector2 a = At(x0, y0), b = At(x1, y1);
            var r = Draw(on, "Trait", (a + b) * 0.5f, new Vector2((b - a).magnitude, 0.045f), -0.004f, 3, null);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        }

        /// <summary>Texte à la craie : x est son bord gauche, son milieu ou son bord droit ; wide, la place qu'il a.</summary>
        TextMeshPro Write(Transform on, string text, float x, float y, float size, float wide, TextAlignmentOptions align = TextAlignmentOptions.Left, float strong = 1f)
        {
            float shift = align == TextAlignmentOptions.Left ? wide * 0.5f : align == TextAlignmentOptions.Right ? -wide * 0.5f : 0f;
            var t = Words(on, text, At(x + shift, y), new Vector2(wide, size * 1.5f) / Pixels, size / 36f, new Color(1f, 1f, 1f, strong), FontStyles.Normal);
            t.font = TapeLook.Hand;
            if (!_letters)
            {
                _owned.Add(_letters = new Material(t.font.material) { shader = Chalk.shader });
                _letters.SetFloat("_Kind", 1f);
                _letters.renderQueue = _letters.shader.renderQueue + 1;
            }
            t.fontSharedMaterial = _letters;
            t.alignment = align;
            return Fit(t);
        }

        // ---------- Avant la partie ----------

        Transform BuildChalk()
        {
            var w = Slate("Preparation");
            _mode = Write(w, "", 110f, 105f, 118f, 1390f);
            _goal = Write(w, "", 110f, 222f, 66f, 1390f, strong: 0.85f);
            Line(w, 105f, 300f, 1480f, 292f);
            _codeTitle = Write(w, "", 110f, 385f, 74f, 1390f, strong: 0.85f);
            _code = Write(w, "", 110f, 610f, 300f, 1390f);
            _code.fontSizeMin = 1.6f;
            Line(w, 1600f, 70f, 1608f, 840f);
            for (int i = 0; i < Rows; i++)
            {
                _names[i] = Write(w, "", 1830f, 145f, 94f, 660f);
                _marks[i] = Emblem(w, 1738f, 145f, 104f);
            }
            _bots = Write(w, "", 1690f, 690f, 80f, 800f, strong: 0.85f);
            _ready = Write(w, "", 1690f, 800f, 96f, 800f);
            return w;
        }

        void RefreshNames(bool teams)
        {
            int n = 0, ready = 0, all = Mathf.Min(Rows, Director.LobbyPlayers.Count);
            float step = Mathf.Min(135f, 560f / Mathf.Max(1, all)), size = Mathf.Min(1f, step / 118f);
            foreach (var p in Director.LobbyPlayers)
            {
                if (p.Host || p.Ready) ready++;
                if (n >= Rows) { n++; continue; }
                var t = _names[n];
                bool side = teams && p.Side < 2;
                float y = 80f + step * (n + 0.5f);
                Set(t, (p.Id == Net.PlayerAvatar.Local.NetworkObjectId ? "Toi" : "Joueur " + (p.Spot + 1)) + (p.Host ? " (hôte)" : ""));
                t.fontSizeMax = 94f / 36f * size;
                t.alpha = p.Host || p.Ready ? 1f : 0.6f; // pas encore prêt : écrit plus légèrement
                var at = At((side ? 1830f : 1690f) + 330f, y);
                t.transform.localPosition = new Vector3(at.x, at.y, -0.008f);
                _marks[n].enabled = side;
                if (side)
                {
                    _marks[n].sharedMaterial.SetTexture("_MainTex", Mark(p.Side));
                    at = At(1738f, y);
                    _marks[n].transform.localPosition = new Vector3(at.x, at.y, -0.004f);
                    _marks[n].transform.localScale = new Vector3(104f * size / Pixels, 104f * size / Pixels, 1f);
                }
                n++;
            }
            for (int i = n; i < Rows; i++) { Set(_names[i], ""); _marks[i].enabled = false; }
            int bots = Session.SessionSettings.CurrentValues.Get(SettingId.Bots);
            Set(_bots, bots > 0 ? $"+ {bots} bot{(bots > 1 ? "s" : "")}" : "");
            Set(_ready, n > 1 ? $"Prêts : {ready} / {n}" : "");
        }

        // ---------- Au retour ----------

        /// <summary>Vrai tant que le score de la manche finie est écrit.</summary>
        bool ShowScore()
        {
            if (RoundResult.Last != null && RoundResult.Last != _shown)
            {
                _shown = RoundResult.Last;
                if (_score) Destroy(_score.gameObject);
                _score = BuildScore(_shown);
                _scoreEnds = -1f;
            }
            if (_score && _scoreEnds < 0f && !LoadingScreen.Covering) _scoreEnds = Time.time + ScoreSeconds; // le temps ne court qu'une fois la salle en vue
            return _score && (_scoreEnds < 0f || Time.time < _scoreEnds);
        }

        Transform BuildScore(RoundResult r)
        {
            const float wide = 2592f, middle = wide * 0.5f;
            var w = Slate("Score");
            Write(w, MatchModes.Name(r.Mode), middle, 130f, 78f, 560f, TextAlignmentOptions.Center);
            Write(w, $"{r.Seconds / 60}:{r.Seconds % 60:00}", middle, r.Teams ? 330f : 270f, 130f, 560f, TextAlignmentOptions.Center);
            float top = r.Teams ? 580f : 470f, last = 800f;
            if (r.Teams)
            {
                Emblem(w, 175f, 130f, 170f);
                var other = Emblem(w, wide - 175f, 130f, 170f);
                other.sharedMaterial.SetTexture("_MainTex", Mark(1));
                Write(w, r.Names[0], 300f, 130f, 120f, 700f);
                Write(w, r.Names[1], wide - 300f, 130f, 120f, 700f, TextAlignmentOptions.Right);
                for (int s = 0; s < 2; s++)
                {
                    float x = s == 0 ? 640f : wide - 640f;
                    Write(w, r.Points[s].ToString(), x, 330f, 270f, 640f, TextAlignmentOptions.Center);
                    if (r.Winner == s) Line(w, x - 145f, 463f, x + 145f, 459f);
                }
                Line(w, 90f, 505f, wide - 90f, 498f);
            }
            else
            {
                if (r.Mode == MatchMode.Survival) Write(w, "Vague " + r.Wave, 110f, 200f, 170f, 850f);
                Line(w, 90f, 385f, wide - 90f, 378f);
            }
            Line(w, middle, top - 45f, middle + 8f, 860f);
            var rows = new[] { new List<TallyRow>(), new List<TallyRow>() };
            for (int i = 0; i < r.Rows.Count; i++)
                rows[r.Teams ? r.Sides[i] == 0 ? 0 : 1 : i < (r.Rows.Count + 1) / 2 ? 0 : 1].Add(r.Rows[i]);
            int most = Mathf.Max(1, Mathf.Max(rows[0].Count, rows[1].Count));
            float step = Mathf.Min(112f, (last - top + 30f) / Mathf.Max(1, most - 1)), size = Mathf.Min(94f, step * 0.95f);
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < rows[side].Count; i++)
                {
                    float x = side == 0 ? 150f : 1440f, y = top + i * step;
                    Write(w, rows[side][i].Name, x, y, size, 760f);
                    Write(w, rows[side][i].Kills.ToString(), x + 1000f, y, size, 220f, TextAlignmentOptions.Right);
                }
            return w;
        }
    }
}
