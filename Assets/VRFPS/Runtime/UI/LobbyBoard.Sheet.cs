using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// À deux camps, la tablette laisse sa place à une feuille d'affectation posée sur une planche : on touche la colonne de son camp, puis le tampon.
    /// Les places sont celles de l'image validée, une feuille de 1400 × 990 points ; elle est posée un peu de travers.
    /// </summary>
    public sealed partial class LobbyBoard
    {
        const float SheetWide = 1400f, SheetHigh = 990f, SheetPixel = 0.45f * 0.210f / 0.235f / SheetHigh, SheetTurn = 2.5f; // tools/feuille/faire.py
        const float TableLeft = 92f, TableRight = 1308f, TableTop = 258f, HeadHigh = 92f, RowHigh = 62f, TableMost = 700f;
        const int Seats = 10;
        static readonly Color Ink = new Color(0.075f, 0.070f, 0.075f, 0.94f), Rule = new Color(0.20f, 0.19f, 0.17f, 0.90f), Pencil = new Color(0.10f, 0.10f, 0.16f, 0.90f);
        static readonly Color StampRed = new Color(0.36f, 0.055f, 0.030f, 0.90f), StampGhost = new Color(0.30f, 0.27f, 0.24f, 0.24f), Felt = new Color(0.95f, 0.72f, 0.10f, 0.20f);

        [Tooltip("Planche de la feuille ; même origine que la tablette.")]
        public GameObject Plank;
        public Material Paper;

        Transform _paper;
        TextMeshPro _sheetMode, _sheetReady, _sheetArm, _sheetHint, _sheetLoose, _sheetKey, _sheetToi;
        readonly TextMeshPro[,] _seats = new TextMeshPro[2, Seats];
        readonly Renderer[] _rules = new Renderer[Seats];
        readonly Renderer[] _felt = new Renderer[2];
        readonly ScreenButton[] _picks = new ScreenButton[2];
        readonly List<Renderer> _uprights = new List<Renderer>();
        readonly List<string>[] _lists = { new List<string>(), new List<string>() };
        readonly Dictionary<TMP_FontAsset, Material> _inks = new Dictionary<TMP_FontAsset, Material>();
        Renderer _stamp;
        int _rows = -1;

        static Vector2 On(float x, float y) => new Vector2(x - SheetWide * 0.5f, SheetHigh * 0.5f - y) * SheetPixel;

        Renderer Lay(string name, Transform on, Vector2 at, Vector2 size, float z, int kind, Texture image, Color color, int order)
        {
            var r = PanelKit.Quad(name, on, at, size, z, Paper);
            var m = r.sharedMaterial;
            _owned.Add(m);
            m.SetFloat("_Kind", kind);
            m.SetColor("_Color", color);
            if (image) m.SetTexture("_MainTex", image);
            m.renderQueue = m.shader.renderQueue + 6 + order;
            return r;
        }

        Renderer Stroke(float x0, float y0, float x1, float y1)
        {
            var size = new Vector2(Mathf.Max(2.6f, Mathf.Abs(x1 - x0)), Mathf.Max(2.6f, Mathf.Abs(y1 - y0))) * SheetPixel;
            return Lay("Trait", _paper, On((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), size, -0.0015f, 3, null, Rule, 1);
        }

        /// <summary>Texte de la feuille : x est son bord gauche, ou droit ; y son milieu ; size la hauteur des lettres, en points.</summary>
        TextMeshPro Type(string text, float x, float y, float size, float wide, TMP_FontAsset font, Color color, bool right = false)
        {
            var t = Words(_paper, text, On(x + (right ? -0.5f : 0.5f) * wide, y), new Vector2(wide, size * 1.5f) * SheetPixel, size * SheetPixel * 10f, color, FontStyles.Normal);
            t.transform.localPosition = new Vector3(t.transform.localPosition.x, t.transform.localPosition.y, -0.002f);
            if (font) t.font = font;
            if (!_inks.TryGetValue(t.font, out var ink))
            {
                _owned.Add(_inks[t.font] = ink = new Material(t.font.material) { shader = Paper.shader });
                ink.SetFloat("_Kind", 1f);
                ink.SetColor("_Color", Color.white);
                ink.renderQueue = Paper.shader.renderQueue + 8;
            }
            t.fontSharedMaterial = ink;
            if (right) t.alignment = TextAlignmentOptions.Right;
            return Fit(t);
        }

        void BuildSheet()
        {
            var photo = Paper.GetTexture("_Photo");
            Lay("Feuille", _desk, Vector2.zero, DeskSize, 0.002f, 0, photo, Color.white, -5);
            _paper = new GameObject("Texte de la feuille").transform;
            _paper.SetParent(_desk, false);
            _paper.localRotation = Quaternion.Euler(0f, 0f, SheetTurn);

            Type($"FEUILLE {PlayerAvatar.Local.Spot + 1} · À GARDER SUR SOI", TableLeft, 86f, 21f, 620f, null, Rule);
            Type("AFFECTATION", TableLeft, 140f, 54f, 720f, TapeLook.Typed, Ink).characterSpacing = 16f;
            _sheetMode = Type("", TableLeft, 200f, 33f, 750f, TapeLook.TypedLight, Ink);
            foreach (var (x0, y0, x1, y1) in new[] { (868f, 104f, 1098f, 104f), (868f, 190f, 1098f, 190f), (868f, 104f, 868f, 190f), (1098f, 104f, 1098f, 190f) }) Stroke(x0, y0, x1, y1);
            Type("PRÊTS", 882f, 126f, 21f, 200f, null, Rule);
            _sheetReady = Type("", 882f, 163f, 38f, 204f, TapeLook.Typed, Ink);

            float middle = (TableLeft + TableRight) * 0.5f, half = middle - TableLeft;
            Stroke(TableLeft, TableTop, TableRight, TableTop);
            Stroke(TableLeft, TableTop + HeadHigh, TableRight, TableTop + HeadHigh);
            foreach (float x in new[] { TableLeft, middle, TableRight }) _uprights.Add(Stroke(x, TableTop, x, TableTop + HeadHigh));
            for (int i = 0; i < Seats; i++) _rules[i] = Stroke(TableLeft, TableTop, TableRight, TableTop);
            for (int side = 0; side < 2; side++)
            {
                byte s = (byte)side;
                float left = side == 0 ? TableLeft : middle;
                var image = Paper.GetTexture(side == 0 ? "_Garde" : "_Veilleurs");
                Lay("Emblème", _paper, On(left + 52f, TableTop + 46f), new Vector2(image ? 70f * image.width / image.height : 70f, 70f) * SheetPixel, -0.0015f, 2, image, Ink, 2);
                Type((side == 0 ? "La " : "Les ") + Camps.Names[side], left + 100f, TableTop + 46f, 40f, half - 116f, TapeLook.Typed, Ink);
                for (int i = 0; i < Seats; i++) _seats[side, i] = Type("", left + 18f, TableTop, 34f, half - 120f, TapeLook.TypedLight, Ink);

                var b = _picks[side] = new GameObject("Camp " + Camps.Names[side]).AddComponent<ScreenButton>();
                b.transform.SetParent(_paper, false);
                b.Size = new Vector2(half, HeadHigh) * SheetPixel;
                b.Pressed = () => Director.ChooseSide(Mine(s) ? MatchModes.Nobody : s);
                _felt[side] = Lay("Surligneur", b.transform, Vector2.zero, b.Size, -0.001f, 3, null, Felt, 0);
                _items.Add(new Item { Root = b.gameObject, Button = b, Label = () => $"{Camps.Names[s]}  ({Count(s)})" });
            }
            _sheetToi = Type("toi", 0f, 0f, 46f, 100f, TapeLook.Hand, Pencil, right: true);
            _sheetToi.transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            _sheetLoose = Type("", TableLeft, 0f, 38f, half * 2f, TapeLook.Hand, Pencil);

            Type("TU PARS AVEC", TableLeft, 790f, 21f, 500f, null, Rule);
            _sheetArm = Type("", TableLeft, 832f, 42f, 640f, TapeLook.Typed, Ink);
            _sheetHint = Type("", TableLeft, 882f, 34f, 640f, TapeLook.TypedLight, Ink);

            // Le tampon : pâle tant qu'on n'a pas tamponné ; l'hôte, lui, lance la partie.
            bool host = Host;
            var mark = Paper.GetTexture(host ? "_Lancer" : "_Pret");
            float high = host ? 96f : 118f;
            var press = new GameObject("Tampon").AddComponent<ScreenButton>();
            press.transform.SetParent(_paper, false);
            var at = On(host ? 1020f : 1110f, 830f);
            press.transform.localPosition = new Vector3(at.x, at.y, 0f);
            press.transform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            press.Size = new Vector2(mark ? high * mark.width / mark.height : 260f, high) * SheetPixel;
            press.Pressed = Go;
            _stamp = Lay("Encre", press.transform, Vector2.zero, press.Size, -0.0015f, 2, mark, StampRed, 2);
            _items.Add(new Item { Root = press.gameObject, Button = press, Label = () => host ? "Lancer la partie" : Ready ? "Prêt : en attente de l'hôte" : "Je suis prêt" });
            _sheetKey = Type("", TableRight - 40f, 924f, 36f, 420f, TapeLook.Hand, Pencil, right: true);

            Lay("Usure", _desk, Vector2.zero, DeskSize, -0.0035f, 4, photo, Color.white, 4);
        }

        void RefreshSheet(string arm, string hint)
        {
            int n = Director.LobbyPlayers.Count, ready = 0, bots = Session.SessionSettings.CurrentValues.Get(SettingId.Bots), mine = -1, line = 0;
            string loose = "";
            foreach (var l in _lists) l.Clear();
            foreach (var p in Director.LobbyPlayers)
            {
                if (p.Host || p.Ready) ready++;
                bool me = p.Id == PlayerAvatar.Local.NetworkObjectId;
                string name = "Joueur " + (p.Spot + 1);
                if (p.Side >= 2) { loose += (loose.Length > 0 ? ", " : "") + (me ? "toi" : name); continue; }
                if (me) (mine, line) = (p.Side, _lists[p.Side].Count);
                _lists[p.Side].Add(name);
            }
            // Un camp se complète avec des bots ; ceux qui n'ont pas choisi peuvent encore changer le compte.
            for (int i = 0; loose.Length == 0 && i < bots; i++) _lists[_lists[1].Count < _lists[0].Count ? 1 : 0].Add("Bot");

            Set(_sheetMode, MatchModes.LongName(Director.State.Mode) + " · " + MatchRules.Name(City.Current.LobbyMap));
            Set(_sheetReady, $"{ready} / {n}");
            Set(_sheetArm, arm);
            Set(_sheetHint, hint);
            Set(_sheetLoose, loose.Length == 0 ? "" : $"Sans camp : {loose}." + (bots > 0 ? $"  + {bots} bot{(bots > 1 ? "s" : "")}" : "") + (mine < 0 ? "  Touche ton camp." : ""));

            int rows = Mathf.Clamp(Mathf.Max(4, Mathf.Max(_lists[0].Count, _lists[1].Count)), 4, Seats);
            float step = Mathf.Min(RowHigh, (TableMost - TableTop - HeadHigh) / rows), top = TableTop + HeadHigh, end = top + rows * step;
            if (rows != _rows)
            {
                _rows = rows;
                for (int i = 0; i < Seats; i++)
                {
                    _rules[i].enabled = i < rows;
                    _rules[i].transform.localPosition = Down(_rules[i].transform, top + (i + 1) * step);
                    for (int s = 0; s < 2; s++)
                    {
                        _seats[s, i].transform.localPosition = Down(_seats[s, i].transform, top + (i + 0.5f) * step);
                        _seats[s, i].fontSizeMax = Mathf.Min(34f, step * 0.62f) * SheetPixel * 10f;
                    }
                }
                foreach (var u in _uprights)
                {
                    u.transform.localPosition = Down(u.transform, (TableTop + end) * 0.5f);
                    u.transform.localScale = new Vector3(u.transform.localScale.x, (end - TableTop) * SheetPixel, 1f);
                }
                for (int s = 0; s < 2; s++)
                {
                    float middle = (TableLeft + TableRight) * 0.5f, half = middle - TableLeft;
                    var at = On(s == 0 ? TableLeft + half * 0.5f : middle + half * 0.5f, (TableTop + end) * 0.5f);
                    _picks[s].transform.localPosition = at;
                    _picks[s].Size = new Vector2(half, end - TableTop) * SheetPixel;
                    _felt[s].transform.localScale = new Vector3(_picks[s].Size.x, _picks[s].Size.y, 1f);
                }
                _sheetLoose.transform.localPosition = Down(_sheetLoose.transform, end + 36f);
            }
            for (int s = 0; s < 2; s++) for (int i = 0; i < Seats; i++) Set(_seats[s, i], i < _lists[s].Count && i < rows ? _lists[s][i] : "");
            _sheetToi.enabled = mine >= 0 && line < rows;
            if (_sheetToi.enabled)
            {
                var at = On((mine == 0 ? (TableLeft + TableRight) * 0.5f : TableRight) - 18f - 50f, top + (line + 0.5f) * step);
                _sheetToi.transform.localPosition = new Vector3(at.x, at.y, -0.002f);
            }
            bool done = Host || Ready;
            var ink = done ? StampRed : StampGhost;
            if (_stamp.sharedMaterial.GetColor("_Color") != ink) _stamp.sharedMaterial.SetColor("_Color", ink);
            string key = HudEye.Centered && !TouchControls.Wanted ? "Entrée" : "";
            Set(_sheetKey, Host ? key : Ready ? "l'hôte lancera la partie" : key.Length > 0 ? "à tamponner : " + key : "à tamponner ici");
        }

        static Vector3 Down(Transform t, float y) => new Vector3(t.localPosition.x, On(0f, y).y, t.localPosition.z);

        /// <summary>Le surligneur passe sur la colonne visée, et reste sur le camp choisi.</summary>
        void PointSheet()
        {
            for (byte s = 0; s < 2; s++) _felt[s].enabled = _picks[s].Hovered || Mine(s);
        }
    }
}
