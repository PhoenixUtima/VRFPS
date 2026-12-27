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
    /// Magasin au clavier et au téléphone : une page qu'on clique, le comptoir ou l'établi sur tout l'écran, le combattant à côté, qu'on tourne en glissant. Mêmes achats et
    /// mêmes règles que les écrans de la pièce.
    /// </summary>
    public sealed partial class ShopRoom
    {
        const float Gap = 0.02f, BarHeight = 0.105f, Top = 0.365f, Bottom = -0.485f;
        static readonly string[] PageNames = { "ÉQUIPEMENT", "PEINTURE", "TENUE" };

        ShopPage _page;
        readonly List<ShopScreen> _flat = new List<ShopScreen>();
        FighterPuppet _model;
        Transform _turning;
        Vector2 _turn;
        float _middle;

        /// <summary>Établi de la page ouverte (essais).</summary>
        public BenchBoard FlatBench { get; private set; }
        /// <summary>Page ouverte à plat (essais) : la barre du haut, puis la page.</summary>
        public IReadOnlyList<ShopScreen> FlatScreens => _flat;

        /// <summary>Ouvre cette page seule : pour une autre, on va à son écran.</summary>
        public void OpenFlat(ShopPage page)
        {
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
            _turning = null;
        }

        void Turn(ShopPage page)
        {
            var flat = FlatMenu.Current;
            flat.Dim(page == ShopPage.Goods ? 0.55f : page == ShopPage.Paint ? 0.26f : 1f, page != ShopPage.Dress);
            _page = page;
            foreach (var s in _flat) if (s) Destroy(s.gameObject);
            _flat.Clear();
            if (_turning) Destroy(_turning.gameObject);
            _model = null;
            float w = flat.Width - 2f * Gap;
            if (page == ShopPage.Dress) Bar(w);
            void Close() => FlatMenu.Current.Close();
            if (page == ShopPage.Goods) Board(TableModel, 0.023f, b => b.Fill(true, Close));
            else if (page == ShopPage.Paint) Board(BenchModel, 0.050f, b => (FlatBench = b).Fill(true, Close));
            else
            {
                const float wide = 0.70f;
                _middle = -w * 0.5f + (w - wide - Gap) * 0.5f;
                var s = Page("Page", new Vector2(w * 0.5f - wide * 0.5f, (Top + Bottom) * 0.5f), new Vector2(wide, Top - Bottom));
                _turning = new GameObject("Modèle").transform;
                _turning.SetParent(flat.Stage, false);
                FillDress(s, wide);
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
            s.Words(new Vector2(-w * 0.5f + 0.32f, 0f), new Vector2(0.6f, 0.07f), 0.40f, () => PageNames[(int)_page], PanelKit.TextOn, TextAlignmentOptions.Left, FontStyles.Bold);
            s.Words(new Vector2(w * 0.5f - 0.41f, 0f), new Vector2(0.30f, 0.07f), 0.40f, () => Points(Mine.Points), PanelKit.Accent, TextAlignmentOptions.Right, FontStyles.Bold);
            s.Add(new Vector2(w * 0.5f - 0.125f, 0f), new Vector2(0.23f, 0.085f), 0.36f, () => "FERMER", () => false, () => FlatMenu.Current.Close());
        }

        // ---------- Comptoir, établi ----------

        /// <summary>Le même plateau que dans la pièce, sur tout l'écran.</summary>
        void Board<T>(T model, float glass, Func<T, ShopScreen> fill) where T : MonoBehaviour
        {
            var flat = FlatMenu.Current;
            float scale = Mathf.Min(1000f / CounterBoard.Down, flat.Width * 1000f / CounterBoard.Across);
            var board = Instantiate(model, flat.Stage, false);
            board.transform.localPosition = new Vector3(0f, 0f, glass * scale);
            board.transform.localScale = Vector3.one * scale;
            var s = fill(board);
            flat.Listen(s.GetComponent<PointerScreen>());
            _flat.Add(s);
        }

        static WeaponView Prefab(WeaponId id) =>
            PlayerAvatar.Local && PlayerAvatar.Local.TryGetComponent(out WeaponRig rig) && (int)id < rig.Prefabs.Length ? rig.Prefabs[(int)id] : null;

        // ---------- Tenue ----------

        void FillDress(ShopScreen s, float w)
        {
            float y = (Top - Bottom) * 0.5f;
            var rows = new[] { SettingId.OutfitColor, SettingId.Figure };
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
            _turn.x -= flat.Dragged.x * 220f;
            if (_model == null) return;
            _model.Body.OutfitColor = OutfitPalette.Color(Worn(SettingId.OutfitColor));
            _model.Body.Figure = Worn(SettingId.Figure);
            const float high = 2.35f; // hauteur vue à cette distance (m)
            float away = FlatMenu.Distance * (high - 1f);
            var feet = flat.Stage.position + new Vector3(_middle * high, (Top + Bottom) * 0.5f * high - 0.90f, away);
            float breath = Mathf.Sin(Time.unscaledTime * 1.5f);
            _model.Pose(feet + Vector3.up * (0.004f * breath), new Vector2(_turn.x, 3f + breath * 0.5f), 0f, dt);
        }
    }
}
