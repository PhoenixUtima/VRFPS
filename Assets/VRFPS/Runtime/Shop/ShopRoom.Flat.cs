using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    public enum ShopPage : byte { Goods, Paint, Dress }

    /// <summary>
    /// Magasin au clavier et au téléphone : une page qu'on clique, l'arme ou le combattant à côté, qu'on tourne en glissant. Mêmes achats et
    /// mêmes règles que les écrans de la pièce.
    /// </summary>
    public sealed partial class ShopRoom
    {
        /// <summary>Venu du menu : la page s'ouvre toute seule en arrivant.</summary>
        public static bool OpenOnArrival;
        public static ShopPage FirstPage;

        const float Gap = 0.02f, BarHeight = 0.105f, Top = 0.365f, Bottom = -0.485f;
        static readonly string[] PageNames = { "ÉQUIPEMENT", "PEINTURE", "TENUE" };

        ShopPage _page;
        bool _tabs;
        readonly List<ShopScreen> _flat = new List<ShopScreen>();
        WeaponView _shown;
        float _halfLong;
        FighterPuppet _model;
        Transform _turning;
        Vector2 _turn;
        float _zoom = 1f, _stillSince, _room, _middle;

        /// <summary>Page ouverte à plat (essais) : la barre du haut, puis la page.</summary>
        public IReadOnlyList<ShopScreen> FlatScreens => _flat;

        /// <summary>Ouvre cette page seule : pour une autre, on va à son écran. <paramref name="tabs"/> : venu du menu d'accueil, les trois se suivent.</summary>
        public void OpenFlat(ShopPage page, bool tabs = false)
        {
            _tabs = tabs;
            var flat = FlatMenu.Current;
            if (!flat) return;
            if (!CounterScreen) Build();
            flat.Open(Panel, 0.985f, Closed);
            Sfx.Play2D(SoundId.MenuOpen);
            Turn(page);
        }

        void Closed()
        {
            _flat.Clear();
            _model = null;
            _shown = null;
            _turning = null;
            _trial = null;
            _asked = null;
            Coat(Job);
        }

        void Turn(ShopPage page)
        {
            var flat = FlatMenu.Current;
            _page = page;
            _trial = null;
            _asked = null;
            _zoom = 1f;
            foreach (var s in _flat) if (s) Destroy(s.gameObject);
            _flat.Clear();
            if (_turning) Destroy(_turning.gameObject);
            _model = null;
            _shown = null;
            float w = flat.Width - 2f * Gap;
            Bar(w);
            if (page == ShopPage.Goods) FillGoods(w);
            else
            {
                float wide = page == ShopPage.Paint ? 0.86f : 0.70f;
                _room = w - wide - Gap;
                _middle = -w * 0.5f + _room * 0.5f;
                var s = Page("Page", new Vector2(w * 0.5f - wide * 0.5f, (Top + Bottom) * 0.5f), new Vector2(wide, Top - Bottom));
                _turning = new GameObject("Modèle").transform;
                _turning.SetParent(flat.Stage, false);
                if (page == ShopPage.Paint) FillPaint(s, wide); else FillDress(s, wide);
            }
            Refresh();
        }

        ShopScreen Page(string name, Vector2 center, Vector2 size)
        {
            var flat = FlatMenu.Current;
            var s = ShopScreen.On(flat.Frame(name, center), size, Panel);
            flat.Listen(s.GetComponent<PointerScreen>());
            _flat.Add(s);
            return s;
        }

        void Bar(float w)
        {
            var s = Page("Barre", new Vector2(0f, 0.435f), new Vector2(w, BarHeight));
            if (!_tabs) s.Words(new Vector2(-w * 0.5f + 0.32f, 0f), new Vector2(0.6f, 0.07f), 0.40f, () => PageNames[(int)_page], PanelKit.TextOn, TextAlignmentOptions.Left, FontStyles.Bold);
            float each = Mathf.Min(0.30f, (w - 0.62f) / 3f), at = -w * 0.5f + 0.01f + each * 0.5f;
            for (int i = 0; i < PageNames.Length && _tabs; i++)
            {
                var page = (ShopPage)i;
                s.Add(new Vector2(at + i * (each + 0.01f), 0f), new Vector2(each, 0.085f), 0.31f, () => PageNames[(int)page], () => _page == page, () => { if (_page != page) Turn(page); });
            }
            s.Words(new Vector2(w * 0.5f - 0.41f, 0f), new Vector2(0.30f, 0.07f), 0.40f, () => Points(Mine.Points), PanelKit.Accent, TextAlignmentOptions.Right, FontStyles.Bold);
            s.Add(new Vector2(w * 0.5f - 0.125f, 0f), new Vector2(0.23f, 0.085f), 0.36f, () => "FERMER", () => false, () => FlatMenu.Current.Close());
        }

        // ---------- Équipement ----------

        void FillGoods(float w)
        {
            float high = Top - Bottom, column = (w - 4f * Gap) / 3f, step = 0.099f;
            var s = Page("Page", new Vector2(0f, (Top + Bottom) * 0.5f), new Vector2(w, high));
            float X(int c) => -w * 0.5f + Gap + column * 0.5f + c * (column + Gap);
            float y = high * 0.5f - 0.035f;
            void Title(int c, float at, string text) => s.Words(new Vector2(X(c), at), new Vector2(column, 0.05f), 0.30f, () => text, Soft, TextAlignmentOptions.Left);
            void Rows(int c, float at, IEnumerable<Goods> all, bool kits)
            {
                foreach (var g in all)
                {
                    var one = g;
                    Item(s, new Vector2(X(c), at), column, one.Name, one.About, () => State(one, kits && Mine.Kit == one.Id), () => !ShopRules.Has(Mine, one), () => kits && Mine.Kit == one.Id,
                        () => { if (Buy(one) && kits) ProgressFile.Do(p => p.Choose(one.Id)); });
                    at -= step;
                }
            }
            Title(0, y, "Au départ : un au choix, gratuit");
            Item(s, new Vector2(X(0), y - 0.078f), column, "Aucun", "Le départ de tout le monde", () => Mine.Kit == "" ? "choisi" : "", () => false, () => Mine.Kit == "", () => ProgressFile.Do(p => p.Choose("")));
            Rows(0, y - 0.078f - step, ShopRules.Of(GoodsKind.Kit), true);
            Title(1, y, "Teintes, pour la page Peinture");
            Rows(1, y - 0.078f, ShopRules.Of(GoodsKind.Colors), false);
            Title(2, y, "Motifs, pour la page Peinture");
            Rows(2, y - 0.078f, ShopRules.Of(GoodsKind.Pattern), false);
            s.Words(new Vector2((X(1) + X(2)) * 0.5f, -high * 0.5f + 0.08f), new Vector2(column * 2f, 0.10f), 0.34f, () => Said != "" ? Said : "Les points se gagnent en finissant des manches.", PanelKit.TextOn);
        }

        /// <summary>Une ligne haute, pour le doigt : le nom, ce qu'on y gagne dessous, le prix à droite.</summary>
        static void Item(ShopScreen s, Vector2 at, float wide, string name, string about, Func<string> right, Func<bool> gold, Func<bool> on, Action press)
        {
            s.Add(at, new Vector2(wide, 0.092f), 0.36f, () => $"{name}\n<size=68%><color=#A29E97>{about}</color></size>", on, press, align: TextAlignmentOptions.Left);
            s.Words(at + new Vector2(wide * 0.5f - 0.105f, 0.018f), new Vector2(0.18f, 0.045f), 0.32f, () => $"<color=#{(gold() ? "F08A24" : "A29E97")}>{right()}</color>", PanelKit.TextOn, TextAlignmentOptions.Right);
        }

        // ---------- Peinture ----------

        void FillPaint(ShopScreen s, float w)
        {
            float y = (Top - Bottom) * 0.5f, x = w * 0.5f;
            s.Add(new Vector2(-x + 0.065f, y - 0.06f), new Vector2(0.10f, 0.09f), 0.6f, () => "<", () => false, () => Next(-1));
            s.Add(new Vector2(x - 0.065f, y - 0.06f), new Vector2(0.10f, 0.09f), 0.6f, () => ">", () => false, () => Next(1));
            s.Words(new Vector2(0f, y - 0.06f), new Vector2(w - 0.26f, 0.08f), 0.44f, () => WeaponCatalog.Get(_weapon).DisplayName, PanelKit.Accent, style: FontStyles.Bold);
            float part = (w - 0.03f) / PaintJob.Zones;
            for (int z = 0; z < PaintJob.Zones; z++)
            {
                var zone = (PaintZone)z;
                s.Add(new Vector2(-x + 0.015f + (z + 0.5f) * part, y - 0.155f), new Vector2(part - 0.006f, 0.08f), 0.255f, () => ShopRules.ZoneName(zone), () => _zone == zone, () => _zone = zone);
            }
            const int across = 7;
            float cell = (w - 0.03f) / across;
            for (int c = 0; c < ShopRules.ColorCount; c++)
            {
                int color = c;
                s.Add(new Vector2(-x + 0.015f + (c % across + 0.5f) * cell, y - 0.255f - c / across * 0.098f), new Vector2(cell - 0.01f, 0.09f), color == 0 ? 0.22f : 0.34f,
                    () => (Job.Color(_zone) == color ? "●" : color == 0 ? "origine" : "") + (ShopRules.HasColor(Mine, color) ? "" : "+"),
                    () => Job.Color(_zone) == color, () => Try(color, color == 0 ? 0 : Job.Pattern(_zone)), () => color == 0 ? PanelKit.ButtonOn : ShopRules.ColorOf(color));
            }
            float third = (w - 0.03f) / 3f;
            for (int n = 0; n < ShopRules.PatternCount; n++)
            {
                int pattern = n;
                s.Add(new Vector2(-x + 0.015f + (n % 3 + 0.5f) * third, y - 0.555f - n / 3 * 0.085f), new Vector2(third - 0.01f, 0.076f), 0.31f,
                    () => ShopRules.PatternName(pattern) + (ShopRules.HasPattern(Mine, pattern) ? "" : " +"),
                    () => Job.Pattern(_zone) == pattern && Job.Color(_zone) != 0, () => Try(Mathf.Max(Job.Color(_zone), 1), pattern));
            }
            s.Words(new Vector2(0f, y - 0.715f), new Vector2(w - 0.04f, 0.05f), 0.28f, () => Said != "" ? Said : ShopRules.ColorName(Job.Color(_zone)) + "   ·   + : à acheter", PanelKit.TextOn);
            s.Add(new Vector2(0f, y - 0.79f), new Vector2(w * 0.55f, 0.072f), 0.30f, () => "Rendre d'origine", () => false, () => { _trial = null; Keep(default); });
            _turn = new Vector2(-90f, 0f);
            ShowFlatWeapon();
        }

        void ShowFlatWeapon()
        {
            if (!_turning || _page != ShopPage.Paint) return;
            if (_shown) Destroy(_shown.transform.parent.gameObject);
            _shown = null;
            if (!(Prefab(_weapon) is WeaponView prefab)) return;
            var holder = new GameObject("Arme").transform;
            holder.SetParent(_turning, false);
            _shown = WeaponDisplay.BuildCopy(prefab, null, default, holder, false);
            var box = WeaponDisplay.LocalBounds(_shown);
            _shown.transform.localPosition = -box.center;
            holder.localScale = Vector3.one * Mathf.Min(_room * 0.94f / box.size.z, 0.62f / box.size.y);
            _halfLong = holder.localScale.z * box.size.z * 0.5f;
            _turning.localPosition = new Vector3(_middle, (Top + Bottom) * 0.5f, 0f);
            PaintCoat.Set(_shown, Job);
        }

        static WeaponView Prefab(WeaponId id) =>
            PlayerAvatar.Local && PlayerAvatar.Local.TryGetComponent(out WeaponRig rig) && (int)id < rig.Prefabs.Length ? rig.Prefabs[(int)id] : null;

        /// <summary>Montre cette peinture sur l'arme de l'établi et sur celle de la page.</summary>
        void Coat(PaintJob job)
        {
            PaintCoat.Set(_view, job);
            PaintCoat.Set(_shown, job);
        }

        // ---------- Tenue ----------

        void FillDress(ShopScreen s, float w)
        {
            float y = (Top - Bottom) * 0.5f;
            var rows = new[] { SettingId.OutfitColor, SettingId.Helmet, SettingId.Figure };
            for (int i = 0; i < rows.Length; i++)
            {
                var id = rows[i];
                float at = y - 0.14f - i * 0.26f;
                s.Words(new Vector2(0f, at + 0.05f), new Vector2(w - 0.06f, 0.05f), 0.32f, () => SessionRules.Label(id), Soft);
                s.Words(new Vector2(0f, at - 0.05f), new Vector2(w - 0.32f, 0.09f), 0.46f, () => SessionRules.Format(id, Worn(id)), PanelKit.TextOn);
                s.Add(new Vector2(-w * 0.5f + 0.085f, at - 0.05f), new Vector2(0.13f, 0.11f), 0.6f, () => "<", () => false, () => Wear(id, -1));
                s.Add(new Vector2(w * 0.5f - 0.085f, at - 0.05f), new Vector2(0.13f, 0.11f), 0.6f, () => ">", () => false, () => Wear(id, 1));
            }
            _turn = new Vector2(180f, 0f);
            ShowFighter();
        }

        /// <summary>Le combattant du joueur, tel que les autres le voient : même corps que les bots, posé par calcul.</summary>
        void ShowFighter()
        {
            var nm = NetworkManager.Singleton;
            if (!nm || !(Prefab(WeaponId.Rifle) is WeaponView gun)) return;
            Bot bot = null;
            foreach (var p in nm.NetworkConfig.Prefabs.Prefabs) if (p.Prefab && p.Prefab.TryGetComponent(out bot)) break;
            if (!bot || !bot.Visual) return;
            var body = Instantiate(bot.Visual.gameObject, _turning, false).transform;
            body.gameObject.SetActive(true);
            // Plus loin que la page : un mètre soixante-quinze tient dans la hauteur.
            _turning.localPosition = Vector3.zero;
            _model = new FighterPuppet(body);
            _model.Body.Detailed = true;
            _model.Arm(gun);
            PaintCoat.Set(_model.Gun, Mine.Paint(WeaponId.Rifle.ToString()));
        }

        // ---------- Chaque image ----------

        void LateUpdate()
        {
            if (_flat.Count == 0 || !FlatMenu.IsOpen || !_turning) return;
            var flat = FlatMenu.Current;
            float dt = Time.unscaledDeltaTime;
            if (flat.Dragged != Vector2.zero) { _turn += new Vector2(-flat.Dragged.x, flat.Dragged.y) * 220f; _stillSince = Time.unscaledTime; }
            else if (_page == ShopPage.Paint && Time.unscaledTime - _stillSince > 5f) _turn.x += 10f * dt;
            _turn.y = Mathf.Clamp(_turn.y, -55f, 55f);
            _zoom = Mathf.Clamp(_zoom + flat.Wheel * 0.12f, 1f, 2.4f);
            if (_page == ShopPage.Paint)
            {
                _turning.localRotation = Quaternion.Euler(-_turn.y, 0f, 0f) * Quaternion.Euler(0f, _turn.x, 0f);
                _turning.localScale = Vector3.one * _zoom;
                // Reculée d'autant que son bout avance vers l'œil : elle ne déborde pas de sa place en tournant.
                var at = _turning.localPosition;
                at.z = _halfLong * Mathf.Abs((_turning.localRotation * Vector3.forward).z);
                _turning.localPosition = at;
                return;
            }
            if (_model == null) return;
            _model.Body.OutfitColor = OutfitPalette.Color(Worn(SettingId.OutfitColor));
            _model.Body.HelmetOn = Worn(SettingId.Helmet) != 0;
            _model.Body.Figure = Worn(SettingId.Figure);
            const float high = 2.35f; // hauteur vue à cette distance (m)
            float away = FlatMenu.Distance * (high - 1f);
            var feet = flat.Stage.position + new Vector3(_middle * high, (Top + Bottom) * 0.5f * high - 0.90f, away);
            float breath = Mathf.Sin(Time.unscaledTime * 1.5f);
            _model.Pose(feet + Vector3.up * (0.004f * breath), new Vector2(_turn.x, 3f + breath * 0.5f), 0f, dt);
        }
    }
}
