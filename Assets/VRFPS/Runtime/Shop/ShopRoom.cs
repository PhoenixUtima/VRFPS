using System;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    /// <summary>
    /// Magasin, derrière le pas de tir : un comptoir (équipements de départ, peintures), un établi où l'arme choisie se peint, une glace où l'on
    /// change de tenue. On s'y déplace comme partout ailleurs. Tout s'achète avec les points des parties ; rien ne s'achète avec de l'argent.
    /// </summary>
    public sealed partial class ShopRoom : MonoBehaviour
    {
        public static readonly Vector2 CounterSize = new Vector2(2.6f, 1.62f), BenchSize = new Vector2(1.8f, 1.2f), DressSize = new Vector2(0.72f, 0.95f);
        /// <summary>Plus loin (m) : écrans figés, arme immobile.</summary>
        const float Near = 9f;
        public const float ShownScale = 1.5f;

        public Material Panel;
        [Tooltip("Gardé ici pour que le shader de la peinture parte avec le jeu.")]
        public Material Paint;
        public GameObject Counter, Bench, Dress;
        [Tooltip("Où tourne l'arme à peindre.")]
        public Transform Stand;
        [Tooltip("Place du joueur venu du menu, tourné vers le comptoir.")]
        public Transform Entry;

        public static ShopRoom Current { get; private set; }

        /// <summary>Écrans, une fois construits (essais).</summary>
        public ShopScreen CounterScreen { get; private set; }
        public ShopScreen BenchScreen { get; private set; }
        public ShopScreen DressScreen { get; private set; }

        WeaponId _weapon = WeaponId.Rifle;
        PaintZone _zone = PaintZone.Body;
        /// <summary>Peinture essayée, pas encore à lui.</summary>
        PaintJob? _trial;
        string _asked, _said = "";
        float _askedAt, _saidAt, _next;
        WeaponView _view;

        static Progress Mine => ProgressFile.Now;
        static readonly Color Soft = new Color(0.62f, 0.61f, 0.58f);

        void OnEnable() { Current = this; ProgressFile.Changed += Refresh; }

        void OnDisable()
        {
            if (Current == this) Current = null;
            ProgressFile.Changed -= Refresh;
        }

        void Update()
        {
            var me = PlayerAvatar.Local;
            if (!me || !me.Head || (me.Head.position - transform.position).sqrMagnitude > Near * Near) return;
            if (!CounterScreen) Build();
            if (OpenOnArrival && !LoadingScreen.Covering && FlatMenu.Current) { OpenOnArrival = false; OpenFlat(FirstPage, true); }
            if (_view) _view.transform.parent.Rotate(0f, 22f * Time.deltaTime, 0f, Space.Self);
            if (Time.time < _next) return;
            _next = Time.time + 0.25f;
            if (_asked != null && Time.time - _askedAt > 6f) _asked = null;
            Refresh();
        }

        void Refresh()
        {
            if (!CounterScreen) return;
            CounterScreen.Refresh();
            BenchScreen.Refresh();
            DressScreen.Refresh();
            foreach (var s in _flat) if (s) s.Refresh();
        }

        // ---------- Achats ----------

        void Say(string s) { _said = s; _saidAt = Time.time; }
        string Said => Time.time - _saidAt < 6f ? _said : "";
        static string Points(int n) => n + (n > 1 ? " points" : " point");

        /// <summary>Deux appuis : le premier demande, le second achète. Vrai : c'est à lui.</summary>
        bool Buy(Goods g)
        {
            if (ShopRules.Has(Mine, g)) return true;
            int price = ShopRules.PriceOf(Mine, g);
            if (Mine.Points < price)
            {
                Say($"{g.Name} : il te manque {Points(price - Mine.Points)}");
                return false;
            }
            if (_asked != g.Id)
            {
                (_asked, _askedAt) = (g.Id, Time.time);
                Say($"{g.Name} : appuie encore pour l'acheter");
                return false;
            }
            _asked = null;
            if (!ProgressFile.Do(p => p.Buy(g.Id, price))) return false;
            Say(g.Name + " : en usine");
            Sfx.Play2D(SoundId.MenuSelect);
            return true;
        }

        /// <summary>Nom à gauche, état à droite, sur la même ligne.</summary>
        static string Row(string name, string about, string right, bool gold) =>
            $"{name}  <size=78%><color=#A29E97>{about}</color></size><line-height=0>\n<align=right><color=#{(gold ? "F08A24" : "A29E97")}>{right}</color>";

        string State(Goods g, bool chosen) => g.Price == 0 ? chosen ? "choisi" : "" : ShopRules.Has(Mine, g) ? "en usine" : _asked == g.Id ? $"acheter {ShopRules.PriceOf(Mine, g)} ?" : ShopRules.PriceOf(Mine, g).ToString();

        // ---------- Écrans ----------

        void Build()
        {
            BuildCounter();
            BuildBench();
            BuildDress();
            CounterScreen.GetComponent<PointerScreen>().Flat = () => OpenFlat(ShopPage.Goods);
            BenchScreen.GetComponent<PointerScreen>().Flat = () => OpenFlat(ShopPage.Paint);
            DressScreen.GetComponent<PointerScreen>().Flat = () => OpenFlat(ShopPage.Dress);
            ShowWeapon();
            Refresh();
        }

        void BuildCounter()
        {
            var s = CounterScreen = ShopScreen.On(Counter, CounterSize, Panel);
            float x = CounterSize.x * 0.5f, y = CounterSize.y * 0.5f;
            s.Words(new Vector2(-0.62f, y - 0.11f), new Vector2(1.1f, 0.13f), 0.95f, () => "MAGASIN", PanelKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            s.Words(new Vector2(0.62f, y - 0.11f), new Vector2(1.1f, 0.13f), 0.95f, () => Points(Mine.Points), PanelKit.TextOn, TextAlignmentOptions.Right, FontStyles.Bold);
            var kits = new System.Collections.Generic.List<Goods>(ShopRules.Of(GoodsKind.Kit));
            var paints = new System.Collections.Generic.List<Goods>(ShopRules.Of(GoodsKind.Colors));
            paints.AddRange(ShopRules.Of(GoodsKind.Pattern));
            const float w = 1.21f, h = 0.100f, step = 0.111f;
            float left = -x + 0.04f + w * 0.5f, right = x - 0.04f - w * 0.5f, top = y - 0.38f;
            float kitsAt = top;
            s.Words(new Vector2(left, y - 0.27f), new Vector2(w, 0.08f), 0.5f, () => "Au départ de chaque manche : un au choix, gratuit", Soft, TextAlignmentOptions.Left);
            s.Words(new Vector2(right, y - 0.27f), new Vector2(w, 0.08f), 0.5f, () => "Peintures, pour l'établi", Soft, TextAlignmentOptions.Left);
            s.Add(new Vector2(left, kitsAt), new Vector2(w, h), 0.52f, () => Row("Aucun", "Le départ de tout le monde", Mine.Kit == "" ? "choisi" : "", false), () => Mine.Kit == "", () => ProgressFile.Do(p => p.Choose("")), align: TextAlignmentOptions.Left);
            for (int i = 0; i < kits.Count; i++)
            {
                var g = kits[i];
                s.Add(new Vector2(left, kitsAt - (i + 1) * step), new Vector2(w, h), 0.52f, () => Row(g.Name, g.About, State(g, Mine.Kit == g.Id), !ShopRules.Has(Mine, g)), () => Mine.Kit == g.Id,
                    () => { if (Buy(g)) ProgressFile.Do(p => p.Choose(g.Id)); }, align: TextAlignmentOptions.Left);
            }
            for (int i = 0; i < paints.Count; i++)
            {
                var g = paints[i];
                s.Add(new Vector2(right, top - i * step), new Vector2(w, h), 0.52f, () => Row(g.Name, g.About, State(g, false), !ShopRules.Has(Mine, g)), () => false, () => Buy(g), align: TextAlignmentOptions.Left);
            }
            s.Words(new Vector2(0f, -y + 0.06f), new Vector2(CounterSize.x - 0.1f, 0.08f), 0.5f, () => Said != "" ? Said : "Les points se gagnent en finissant des manches.", PanelKit.TextOn);
        }

        void BuildBench()
        {
            var s = BenchScreen = ShopScreen.On(Bench, BenchSize, Panel);
            float x = BenchSize.x * 0.5f, y = BenchSize.y * 0.5f;
            s.Add(new Vector2(-x + 0.13f, y - 0.11f), new Vector2(0.18f, 0.13f), 0.8f, () => "<", () => false, () => Next(-1));
            s.Add(new Vector2(x - 0.13f, y - 0.11f), new Vector2(0.18f, 0.13f), 0.8f, () => ">", () => false, () => Next(1));
            s.Words(new Vector2(0f, y - 0.11f), new Vector2(1.25f, 0.13f), 0.85f, () => WeaponCatalog.Get(_weapon).DisplayName, PanelKit.Accent, style: FontStyles.Bold);
            float wide = (BenchSize.x - 0.06f) / PaintJob.Zones;
            for (int z = 0; z < PaintJob.Zones; z++)
            {
                var zone = (PaintZone)z;
                s.Add(new Vector2(-x + 0.03f + (z + 0.5f) * wide, y - 0.29f), new Vector2(wide - 0.015f, 0.12f), 0.5f, () => ShopRules.ZoneName(zone), () => _zone == zone, () => _zone = zone);
            }
            // Teintes : une case de sa couleur, la choisie marquée ; pas encore à lui : son prix se demande en appuyant.
            const int across = 10;
            for (int c = 0; c < ShopRules.ColorCount; c++)
            {
                int color = c;
                s.Add(new Vector2(-x + 0.115f + c % across * 0.1745f, y - 0.455f - c / across * 0.15f), new Vector2(0.165f, 0.135f), 0.36f,
                    () => (Job.Color(_zone) == color ? "●" : color == 0 ? "origine" : "") + (ShopRules.HasColor(Mine, color) ? "" : "+"),
                    () => Job.Color(_zone) == color, () => Try(color, color == 0 ? 0 : Job.Pattern(_zone)), () => color == 0 ? PanelKit.ButtonOn : ShopRules.ColorOf(color));
            }
            for (int n = 0; n < ShopRules.PatternCount; n++)
            {
                int pattern = n;
                s.Add(new Vector2(-x + 0.1725f + n * 0.291f, y - 0.785f), new Vector2(0.28f, 0.12f), 0.48f, () => ShopRules.PatternName(pattern) + (ShopRules.HasPattern(Mine, pattern) ? "" : " +"),
                    () => Job.Pattern(_zone) == pattern && Job.Color(_zone) != 0, () => Try(Mathf.Max(Job.Color(_zone), 1), pattern));
            }
            s.Words(new Vector2(0f, y - 0.925f), new Vector2(BenchSize.x - 0.1f, 0.08f), 0.5f, () => Said != "" ? Said : ShopRules.ColorName(Job.Color(_zone)) + "   ·   tu as " + Points(Mine.Points), PanelKit.TextOn);
            s.Add(new Vector2(0f, -y + 0.1f), new Vector2(0.8f, 0.12f), 0.5f, () => "Rendre d'origine", () => false, () => { _trial = null; Keep(default); });
        }

        void BuildDress()
        {
            var s = DressScreen = ShopScreen.On(Dress, DressSize, Panel);
            float y = DressSize.y * 0.5f;
            s.Words(new Vector2(0f, y - 0.09f), new Vector2(0.64f, 0.11f), 0.75f, () => "TENUE", PanelKit.Accent, style: FontStyles.Bold);
            var rows = new[] { SettingId.OutfitColor, SettingId.Figure };
            for (int i = 0; i < rows.Length; i++)
            {
                var id = rows[i];
                float at = y - 0.26f - i * 0.235f;
                s.Words(new Vector2(0f, at), new Vector2(0.6f, 0.07f), 0.42f, () => SessionRules.Label(id), Soft);
                s.Words(new Vector2(0f, at - 0.1f), new Vector2(0.34f, 0.1f), 0.6f, () => SessionRules.Format(id, Worn(id)), PanelKit.TextOn);
                s.Add(new Vector2(-0.26f, at - 0.1f), new Vector2(0.13f, 0.11f), 0.7f, () => "<", () => false, () => Wear(id, -1));
                s.Add(new Vector2(0.26f, at - 0.1f), new Vector2(0.13f, 0.11f), 0.7f, () => ">", () => false, () => Wear(id, 1));
            }
        }

        static int Worn(SettingId id) => PlayerAvatar.Local && PlayerAvatar.Local.TryGetComponent(out HolsterRig rig) ? rig.Personal(id) : 0;

        static void Wear(SettingId id, int step)
        {
            if (!PlayerAvatar.Local || !PlayerAvatar.Local.TryGetComponent(out HolsterRig rig)) return;
            int now = rig.Personal(id), next = SessionRules.Clamp(id, now + step);
            if (next == now) next = SessionRules.Clamp(id, step > 0 ? 0 : 99); // fait le tour
            rig.SetPersonal(id, next);
        }

        // ---------- Établi ----------

        public WeaponId Weapon => _weapon;
        PaintJob Job => _trial ?? Mine.Paint(_weapon.ToString());

        void Next(int step)
        {
            int n = Enum.GetValues(typeof(WeaponId)).Length;
            _weapon = (WeaponId)(((int)_weapon + step + n) % n);
            _trial = null;
            _asked = null;
            ShowWeapon();
        }

        /// <summary>Montre tout de suite ; gardé seulement si la teinte et le motif sont à lui.</summary>
        void Try(int color, int pattern)
        {
            var job = Job.With(_zone, color, pattern);
            _trial = job;
            Coat(job);
            foreach (var g in ShopRules.All)
            {
                bool wanted = g.Kind == GoodsKind.Color && !ShopRules.HasColor(Mine, color) && color == g.What
                    || g.Kind == GoodsKind.Pattern && !ShopRules.HasPattern(Mine, pattern) && pattern == g.What;
                if (wanted && !Buy(g))
                {
                    if (_asked == g.Id) Say($"{g.Name}, {Points(ShopRules.PriceOf(Mine, g))} : appuie encore pour acheter");
                    return;
                }
            }
            for (int z = 0; z < PaintJob.Zones; z++) // une autre zone essayée sans l'acheter n'est pas gardée
                if (!ShopRules.HasColor(Mine, job.Color((PaintZone)z)) || !ShopRules.HasPattern(Mine, job.Pattern((PaintZone)z)))
                {
                    var kept = Mine.Paint(_weapon.ToString());
                    job = job.With((PaintZone)z, kept.Color((PaintZone)z), kept.Pattern((PaintZone)z));
                }
            Keep(job);
        }

        void Keep(PaintJob job)
        {
            _trial = null;
            ProgressFile.Do(p => { p.SetPaint(_weapon.ToString(), job); return true; });
            Coat(job);
        }

        void ShowWeapon()
        {
            if (_view) Destroy(_view.transform.parent.gameObject);
            _view = null;
            ShowFlatWeapon();
            if (!PlayerAvatar.Local || !PlayerAvatar.Local.TryGetComponent(out WeaponRig rig) || (int)_weapon >= rig.Prefabs.Length || !rig.Prefabs[(int)_weapon]) return;
            var turn = new GameObject("Arme à peindre").transform;
            turn.SetParent(Stand, false);
            turn.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _view = WeaponDisplay.BuildCopy(rig.Prefabs[(int)_weapon], null, default, turn, false);
            var box = WeaponDisplay.LocalBounds(_view);
            _view.transform.localPosition = -box.center;
            turn.localScale = Vector3.one * Mathf.Min(ShownScale, 1.15f / box.size.z); // les longues tiennent sur l'établi
            PaintCoat.Set(_view, Job);
        }
    }
}
