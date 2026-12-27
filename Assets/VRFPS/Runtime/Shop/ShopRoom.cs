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
        public static readonly Vector2 CounterSize = new Vector2(CounterBoard.Across, CounterBoard.Down) * 0.001f, DressSize = new Vector2(0.72f, 0.95f);
        /// <summary>Plus loin (m) : écrans figés, plateaux pas encore montés.</summary>
        const float Near = 13f;

        public Material Panel;
        [Tooltip("Gardé ici pour que le shader de la peinture parte avec le jeu.")]
        public Material Paint;
        public GameObject Dress;
        [Tooltip("Plateau du comptoir et établi de peinture : modèles, et leur place dans la pièce.")]
        public CounterBoard TableModel;
        public BenchBoard BenchModel;
        public Transform TablePlace, BenchPlace;
        [Tooltip("Place du joueur venu du menu, tourné vers le comptoir.")]
        public Transform Entry;

        public static ShopRoom Current { get; private set; }

        /// <summary>Écrans, une fois construits (essais).</summary>
        public ShopScreen CounterScreen { get; private set; }
        public ShopScreen BenchScreen { get; private set; }
        public ShopScreen DressScreen { get; private set; }

        /// <summary>L'établi de la pièce, une fois monté.</summary>
        public BenchBoard Bench { get; private set; }
        float _next;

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
            if (Time.time < _next) return;
            _next = Time.time + 0.25f;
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

        static string Points(int n) => n + (n > 1 ? " points" : " point");

        // ---------- Écrans ----------

        void Build()
        {
            CounterScreen = Instantiate(TableModel, TablePlace, false).Fill(false, null);
            Bench = Instantiate(BenchModel, BenchPlace, false);
            BenchScreen = Bench.Fill(false, null);
            BuildDress();
            CounterScreen.GetComponent<PointerScreen>().Flat = () => OpenFlat(ShopPage.Goods);
            BenchScreen.GetComponent<PointerScreen>().Flat = () => OpenFlat(ShopPage.Paint);
            DressScreen.GetComponent<PointerScreen>().Flat = () => OpenFlat(ShopPage.Dress);
            Refresh();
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
    }
}
