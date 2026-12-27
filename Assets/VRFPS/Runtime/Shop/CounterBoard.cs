using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Shop
{
    /// <summary>
    /// Plateau du comptoir : équipements de départ, teintes, motifs, chacun sur la table au-dessus de son afficheur vert, et le ticket à droite. Un
    /// article touché s'imprime sur le ticket ; « Acheter » le paie d'un coup de tampon. Le même plateau sert dans la pièce et à plat, à l'écran.
    /// Il ne dépend que de la progression du joueur. Cotes : un pixel de la maquette vaut un millimètre (tools/blender/comptoir.py).
    /// </summary>
    public sealed class CounterBoard : MonoBehaviour
    {
        public const float Across = 1600f, Down = 900f;
        /// <summary>Plan des vitres, vers le joueur (m) ; plan du papier.</summary>
        const float Glass = -0.0228f, Paper = -0.0075f;
        const int Columns = 22;
        const string Owned = "en usine";
        static readonly Color Ink = new Color32(0x2A, 0x26, 0x22, 255);

        public Material Panel, Segments;
        public Texture2D PaidInk;
        [Tooltip("Planches en plus, à plat, pour les écrans larges ; béquille, dans la pièce.")]
        public GameObject Sides, Foot;
        public Transform Stamp;

        /// <summary>Ce qui se touche.</summary>
        public ShopScreen Screen { get; private set; }

        /// <summary>Couleur ou lot choisi, en attente sur le ticket (essais).</summary>
        public Goods Chosen { get; private set; }

        // Achats de cette séance : le ticket est le même partout.
        static readonly List<(string name, int price)> s_bought = new List<(string, int)>();

        SegmentPanel _lights;
        TextMeshPro _ticket;
        ScreenButton _buy, _leave;
        Renderer _paid;
        Texture2D _dashes;
        string _seen;
        float _printed = -9f, _struck = -9f, _tilt;
        bool _hit, _flat;
        Action _back;
        Vector3 _rest;

        static Progress Mine => ProgressFile.Now;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewGame() => s_bought.Clear();

        // ---------- Places ----------

        static readonly GoodsKind[] Sold = { GoodsKind.Kit, GoodsKind.Colors, GoodsKind.Pattern, GoodsKind.Color };
        static readonly float[] PackLeft = { 36f, 424f, 812f };

        /// <summary>Vitre de l'afficheur : gauche, haut, largeur, hauteur.</summary>
        static Rect KitGlass(int i) => new Rect(38f + i * 196f, 204f, 168f, 68f);
        static Rect PackGlass(int i) => new Rect(PackLeft[i] + 44f, 412f, 294f, 68f);
        static Rect PatternGlass(int i) => new Rect(44f + i * 234f, 676f, 198f, 66f);
        static Vector2 PotAt(int pack, int k, int of) => new Vector2(PackLeft[pack] + 186f + (k - (of - 1) * 0.5f) * (of < 5 ? 66f : 60f), 364f);

        static Vector3 At(float x, float y, float z) => new Vector3((x - Across * 0.5f) * 0.001f, (Down * 0.5f - y) * 0.001f, z);

        // ---------- Monter ----------

        /// <param name="back">Ce que fait « Retour » ; null, dans la pièce : le nom du magasin à la place.</param>
        public ShopScreen Fill(bool flat, Action back)
        {
            _flat = flat;
            _back = back;
            _rest = transform.localPosition;
            if (Sides) Sides.SetActive(flat);
            if (Foot) Foot.SetActive(!flat);
            Stamp.gameObject.SetActive(false);
            if (flat)
            {
                // À l'écran, une table sous une petite lampe : les afficheurs et le ticket ressortent.
                var dim = new MaterialPropertyBlock();
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.GetPropertyBlock(dim);
                    dim.SetColor("_BaseColor", r.sharedMaterial.GetColor("_BaseColor") * new Color(0.42f, 0.41f, 0.40f, 1f));
                    r.SetPropertyBlock(dim);
                }
            }
            Screen = ShopScreen.Bare(gameObject, new Vector2(Across, Down) * 0.001f);
            Screen.Refreshed = Draw;
            _lights = new SegmentPanel(transform, Segments, Glass);

            // Les pots d'abord : leur place empiète un peu sur celle du lot.
            foreach (var g in ShopRules.Of(GoodsKind.Colors))
            {
                int pack = g.What - 1, k = 0;
                var row = Row(pack);
                foreach (var one in row)
                {
                    var at = PotAt(pack, k++, row.Count);
                    Zone(new Rect(at.x - 30f, at.y - 36f, 60f, 72f), one.Name, () => Pick(one));
                }
                var r = PackGlass(pack);
                Zone(new Rect(r.x - 12f, 402f, r.width + 24f, r.yMax + 12f - 402f), g.Name, () => Pick(g));
            }
            int i = 0;
            foreach (var g in ShopRules.Of(GoodsKind.Kit))
            {
                var r = KitGlass(i++);
                Zone(new Rect(r.x - 12f, 40f, r.width + 24f, r.yMax + 12f - 40f), g.Name, () => ProgressFile.Do(p => p.Choose(p.Kit == g.Id ? "" : g.Id)));
            }
            i = 0;
            foreach (var g in ShopRules.Of(GoodsKind.Pattern))
            {
                var r = PatternGlass(i++);
                Zone(new Rect(r.x - 12f, 528f, r.width + 24f, r.yMax + 12f - 528f), g.Name, () => Pick(g));
            }
            if (_back != null) Zone(new Rect(30f, 778f, 356f, 98f), "RETOUR", () => _back());

            _ticket = PanelKit.Text("Ticket", transform, Vector2.zero, new Vector2(0.300f, 0.80f), 0.2f, TextAlignmentOptions.TopLeft);
            _ticket.transform.localPosition = At(1240f + 150f, 34f + 400f, Paper);
            _ticket.font = TapeLook.Typed;
            _ticket.color = Ink;
            _ticket.richText = true;
            _ticket.overflowMode = TextOverflowModes.Overflow;
            _dashes = Dashes(290, 66);
            _buy = PaperButton("ACHETER", 0.27f, new Vector2(290f, 66f), Buy);
            _leave = PaperButton("laisser", 0.20f, new Vector2(290f, 48f), Leave);

            _paid = PanelKit.Quad("Encre", transform, Vector2.zero, new Vector2(0.270f, 0.151f), Paper - 0.0006f, Panel);
            var m = _paid.sharedMaterial;
            m.SetTexture("_MainTex", PaidInk);
            m.SetColor(PanelKit.ColorId, new Color(1f, 1f, 1f, 0.9f));
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            m.renderQueue = 3050; // après l'écriture du ticket
            _paid.transform.localPosition = At(1385f, 480f, Paper - 0.0006f);
            _paid.enabled = false;
            Screen.Refresh();
            return Screen;
        }

        static List<Goods> Row(int pack)
        {
            var row = new List<Goods>();
            foreach (var g in ShopRules.Of(GoodsKind.Color)) if (ShopRules.PackOf(g.What) == pack + 1) row.Add(g);
            return row;
        }

        ScreenButton Zone(Rect r, string label, Action press) =>
            Screen.Zone(At(r.center.x, r.center.y, Glass), r.size * 0.001f, label, press);

        ScreenButton PaperButton(string label, float font, Vector2 size, Action press)
        {
            var b = Zone(new Rect(1240f, 0f, size.x, size.y), label, press);
            var edge = PanelKit.Quad("Pointillés", b.transform, Vector2.zero, size * 0.001f, 0f, Panel);
            var m = edge.sharedMaterial;
            Screen.Own(m);
            m.SetTexture("_MainTex", _dashes);
            m.SetColor(PanelKit.ColorId, Ink);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            var t = PanelKit.Text("Texte", b.transform, Vector2.zero, size * 0.001f, font, TextAlignmentOptions.Center);
            t.font = TapeLook.Typed;
            t.color = Ink;
            t.text = label;
            return b;
        }

        /// <summary>Cadre en pointillés, à découper.</summary>
        static Texture2D Dashes(int w, int h)
        {
            var t = new Texture2D(w * 2, h * 2, TextureFormat.RGBA32, true) { name = "Pointillés", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h * 4];
            for (int y = 0; y < h * 2; y++)
                for (int x = 0; x < w * 2; x++)
                {
                    bool side = x < 6 || x >= w * 2 - 6, end = y < 6 || y >= h * 2 - 6;
                    bool on = end && x % 18 < 11 || side && y % 18 < 11;
                    px[y * w * 2 + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        void OnDestroy()
        {
            _lights?.Destroy();
            if (_dashes) Destroy(_dashes);
            if (_paid) Destroy(_paid.sharedMaterial);
        }

        // ---------- Acheter ----------

        void Pick(Goods g)
        {
            if (Time.unscaledTime - _struck < 0.9f || ShopRules.Has(Mine, g)) return;
            _paid.enabled = false;
            Chosen = Chosen == g ? null : g;
            Print();
        }

        void Leave() { Chosen = null; Print(); }

        void Print()
        {
            _printed = Time.unscaledTime;
            Sfx.Play2D(SoundId.TicketPrint);
        }

        void Buy()
        {
            var g = Chosen;
            if (g == null || Time.unscaledTime - _struck < 0.9f) return;
            int price = ShopRules.PriceOf(Mine, g);
            if (!ProgressFile.Do(p => p.Buy(g.Id, price))) return;
            s_bought.Add((g.Name, price));
            if (s_bought.Count > 7) s_bought.RemoveAt(0);
            Chosen = null;
            _struck = Time.unscaledTime;
            _hit = false;
            _tilt = UnityEngine.Random.Range(1.5f, 5.5f);
            _paid.enabled = false;
            Sfx.Play2D(SoundId.Stamp);
        }

        // ---------- Dessiner ----------

        void Draw()
        {
            // Pendant le coup de tampon, les afficheurs attendent que l'outil ait touché.
            if (!_hit && Time.unscaledTime - _struck < Strike) { DrawTicket(); return; }
            var state = Mine.Kit + "|" + (Chosen?.Id ?? "") + "|" + string.Join(",", Mine.Owned);
            if (state != _seen)
            {
                _seen = state;
                DrawLights();
            }
            DrawTicket();
        }

        void DrawLights()
        {
            var l = _lights;
            l.Clear();
            l.Write("Au départ - 1 au choix", 48f, 16f, 29, 10.4f);
            l.Write("Teintes de peinture", 48f, 301f, 29, 10.4f);
            l.Write("Motifs de peinture", 48f, 507f, 29, 10.4f);
            l.Write(_back != null ? "Retour" : "Magasin", _back != null ? 76f : 60f, 800f, _back != null ? 6 : 7, _back != null ? 32f : 30f);
            l.Write("Les points se gagnent en finissant des manches", 430f, 815f, 46, 11.7f);
            int i = 0;
            foreach (var g in ShopRules.Of(GoodsKind.Kit)) Two(KitGlass(i++), 12, g.Name, Gift(ShopRules.KitOf(g.Id)), Mine.Kit == g.Id);
            foreach (var g in ShopRules.Of(GoodsKind.Colors))
            {
                int pack = g.What - 1, k = 0;
                var row = Row(pack);
                foreach (var one in row)
                {
                    var at = PotAt(pack, k++, row.Count);
                    if (ShopRules.HasColor(Mine, one.What)) l.Lamp(at.x, 395.5f, 4.5f);
                    if (Chosen == one) l.Lamp(at.x, at.y, 34f, 31f, 0.052f);
                }
                if (ShopRules.Has(Mine, g)) { Whole(PackGlass(pack)); continue; }
                Two(PackGlass(pack), 18, g.Name, $"Lot de {ShopRules.Missing(Mine, g.What)} -{ShopRules.PackDiscount}%", Chosen == g, ShopRules.PriceOf(Mine, g).ToString());
            }
            i = 0;
            foreach (var g in ShopRules.Of(GoodsKind.Pattern))
            {
                var r = PatternGlass(i++);
                if (ShopRules.Has(Mine, g)) Whole(r); else Two(r, 12, g.Name, "", Chosen == g, g.Price.ToString());
            }
            l.Show();
        }

        /// <summary>Ce que donne cet équipement, en deux mots.</summary>
        static string Gift(StartKit k)
        {
            string Some(int n, string one) => n + " " + one + (n > 1 ? "s" : "");
            return k.Magazines > 0 ? Some(k.Magazines, "chargeur") : k.Bandages > 0 ? Some(k.Bandages, "bandage") : k.Smokes > 0 ? Some(k.Smokes, "fumigene")
                : k.Planks > 0 ? Some(k.Planks, "planche") : k.Plates > 0 ? Some(k.Plates, "plaque") : k.Grenades > 0 ? Some(k.Grenades, "grenade") : "";
        }

        /// <summary>Deux lignes ; le prix finit la seconde.</summary>
        void Two(Rect r, int cells, string name, string under, bool on, string price = "")
        {
            float wide = (r.width - 14f) / cells / SegmentPanel.Pitch;
            if (on) _lights.Backlight(r.x, r.y, r.width, r.height);
            _lights.Write(name, r.x + 8f, r.y + 9f, cells, wide, on);
            _lights.Write(under + price.PadLeft(cells - under.Length), r.x + 8f, r.yMax - wide * 1.72f - 9f, cells, wide, on);
        }

        void Whole(Rect r)
        {
            int n = Owned.Length;
            float wide = Mathf.Min((r.width - 26f) / n / SegmentPanel.Pitch, (r.height - 22f) / SegmentPanel.Tall);
            _lights.Write(Owned, r.x + (r.width - n * SegmentPanel.Pitch * wide) * 0.5f, r.y + (r.height - SegmentPanel.Tall * wide) * 0.5f, n, wide);
        }

        static string Number(int n) => n.ToString("#,0", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = " " });
        static string Line(string left, string right) => left + new string(' ', Mathf.Max(1, Columns - left.Length - right.Length)) + right + "\n";

        void DrawTicket()
        {
            var g = Chosen;
            if (g != null && ShopRules.Has(Mine, g)) g = Chosen = null; // acheté ailleurs
            var rule = new string('-', Columns) + "\n";
            var t = new System.Text.StringBuilder("<line-height=0.27><size=0.31>MAGASIN</size>\n");
            int lines = 1;
            void Add(string s) { t.Append(s); lines++; }
            Add(Line("Vous avez", Number(Mine.Points)));
            Add(rule);
            foreach (var (name, price) in s_bought) Add(Line(name, price.ToString()));
            bool enough = false;
            if (g != null)
            {
                int price = ShopRules.PriceOf(Mine, g);
                enough = Mine.Points >= price;
                if (g.Kind == GoodsKind.Colors)
                {
                    int n = ShopRules.Missing(Mine, g.What), full = n * ShopRules.ColorPrice;
                    Add(Line($"{n} couleur{(n > 1 ? "s" : "")} x {ShopRules.ColorPrice}", full.ToString()));
                    Add(Line($"Lot, remise {ShopRules.PackDiscount} %", (price - full).ToString()));
                }
                Add(Line(g.Name, price.ToString()));
                Add(rule);
                Add(enough ? Line("Il restera", Number(Mine.Points - price)) : Line("IL MANQUE", Number(price - Mine.Points)));
            }
            else if (s_bought.Count > 0) { Add(rule); Add("Merci. Au suivant.\n"); }
            else { Add("Choisissez un article.\n"); Add("On ne vend que de\n"); Add("l'apparence : rien\n"); Add("n'aide au combat.\n"); }
            var s = t.ToString();
            if (_ticket.text != s) _ticket.text = s;
            float under = 34f + 36f + 27f * (lines - 1) + 16f;
            Put(_buy, g != null && enough, under, 66f);
            Put(_leave, g != null, under + (enough ? 78f : 0f), 48f);
        }

        static void Put(ScreenButton b, bool shown, float top, float high)
        {
            if (b.gameObject.activeSelf != shown) b.gameObject.SetActive(shown);
            b.transform.localPosition = At(1240f + 145f, top + high * 0.5f, Paper);
        }

        // ---------- Coup de tampon ----------

        /// <summary>L'outil touche, se décolle, est reparti (s).</summary>
        const float Strike = 0.25f, Peel = 0.43f, Gone = 0.83f;

        void Update()
        {
            if (!Screen) return;
            // Le ticket sort ligne à ligne.
            int shown = Mathf.FloorToInt((Time.unscaledTime - _printed) / 0.03f);
            _ticket.maxVisibleLines = shown > 40 ? 99 : Mathf.Max(3, shown);
            float t = Time.unscaledTime - _struck;
            if (t > 1.2f) return;
            var paper = At(1385f, 480f, Paper);
            bool tool = t < Gone;
            if (Stamp.gameObject.activeSelf != tool) Stamp.gameObject.SetActive(tool);
            var flat = Quaternion.Euler(0f, 0f, _tilt);
            if (t < Strike)
            {
                // Se lève un peu, puis claque.
                float k = t / Strike, high = 0.16f * (1f - k * k * k) + 0.05f * Mathf.Sin(k * Mathf.PI) * (1f - k);
                Stamp.localPosition = paper + new Vector3(0.10f * (1f - k), -0.14f * (1f - k), -high);
                Stamp.localRotation = Quaternion.Slerp(Quaternion.Euler(22f, -14f, 12f), flat, k);
            }
            else if (t < Peel) { Stamp.localPosition = paper; Stamp.localRotation = flat; }
            else if (tool)
            {
                // Se décolle par le bord gauche, puis s'en va vers la main.
                float k = (t - Peel) / (Gone - Peel), up = Mathf.Min(1f, k / 0.3f), off = Mathf.Max(0f, (k - 0.22f) / 0.78f);
                var turn = flat * Quaternion.Euler(0f, -13f * up, 0f);
                var pivot = new Vector3(0.137f, 0f, 0f);
                Stamp.localPosition = paper + flat * pivot - turn * pivot + new Vector3(0.24f, -0.30f, -0.30f) * (off * off);
                Stamp.localRotation = turn;
            }
            if (t >= Strike && !_hit)
            {
                _hit = true;
                _paid.enabled = true;
                _paid.transform.localRotation = flat;
                Screen.Refresh();
            }
            // Le plateau encaisse ; la vue, elle, ne bouge jamais.
            float u = (t - Strike) * 1000f, a = u < 0f ? 0f : Mathf.Exp(-u / 75f) * (_flat ? 1f : 0.4f);
            if (t > 1.1f) a = 0f;
            transform.localPosition = _rest + transform.localRotation * (new Vector3(-0.005f * Mathf.Cos(u / 13f), -0.007f * Mathf.Cos(u / 15.5f), -0.006f) * (a * transform.localScale.x));
        }
    }
}
