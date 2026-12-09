using System.Collections.Generic;

namespace VRFPS.Core
{
    public enum MenuPage : byte { Partie, Munitions, Objets, Joueur, Equipement }

    public enum TabletButtonKind : byte { Tab, Minus, Plus, Close }

    /// <summary>Bouton de la tablette. <see cref="Index"/> : page pour un onglet, rang de la ligne pour − et +.</summary>
    public readonly struct TabletButton
    {
        public TabletButtonKind Kind { get; }
        public int Index { get; }

        public TabletButton(TabletButtonKind kind, int index)
        {
            Kind = kind;
            Index = index;
        }
    }

    /// <summary>Une ligne affichée : libellé, valeur lisible, boutons actifs ou non, et la raison s'ils sont grisés.</summary>
    public readonly struct MenuRow
    {
        public SettingId Id { get; }
        public string Label { get; }
        public string Value { get; }
        public bool Editable { get; }
        public string Hint { get; }

        public MenuRow(SettingId id, string label, string value, bool editable, string hint)
        {
            Id = id;
            Label = label;
            Value = value;
            Editable = editable;
            Hint = hint;
        }
    }

    /// <summary>Pages, lignes et effet des boutons du menu ≡, sans rien d'Unity : la tablette ne fait qu'afficher et toucher.</summary>
    public sealed class TabletMenuModel
    {
        public const int PageCount = 5;

        static readonly SettingId[][] PageRows =
        {
            new[] { SettingId.Mode, SettingId.Time, SettingId.Bots, SettingId.Map },
            new[] { SettingId.PistolMags, SettingId.RifleMags, SettingId.SniperMags, SettingId.Shells, SettingId.DroppedMags, SettingId.DroppedDelay },
            new[] { SettingId.Casings, SettingId.CopiesPerModel, SettingId.DetachedOptics },
            new[] { SettingId.LeftHanded, SettingId.ChestHeight, SettingId.ChestDistance, SettingId.ChestReach },
            new[] { SettingId.ThighHeight, SettingId.ThighSide, SettingId.ThighReach,
                SettingId.BeltHeight, SettingId.BeltSide, SettingId.BeltReach },
        };

        public static readonly string[] PageNames = { "Partie", "Munitions", "Objets", "Joueur", "Équipement" };

        /// <summary>Hôte : change les réglages de la partie. Les réglages personnels se changent toujours.</summary>
        public bool CanEdit { get; set; }
        public MenuPage Page { get; private set; }
        public bool CloseRequested { get; private set; }

        public TabletMenuModel(bool canEdit) => CanEdit = canEdit;

        public static IReadOnlyList<SettingId> RowsOf(MenuPage page) => PageRows[(int)page];

        bool Editable(SettingId id) => SessionRules.IsActive(id) && (CanEdit || SessionRules.IsPersonal(id));

        string Hint(SettingId id) =>
            !SessionRules.IsActive(id) ? "bientôt" : !CanEdit && !SessionRules.IsPersonal(id) ? "hôte seulement" : "";

        public IReadOnlyList<MenuRow> Rows(SessionValues v)
        {
            var ids = RowsOf(Page);
            var rows = new MenuRow[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                var id = ids[i];
                rows[i] = new MenuRow(id, SessionRules.Label(id), SessionRules.Format(id, v.Get(id)), Editable(id), Hint(id));
            }
            return rows;
        }

        /// <summary>Applique un bouton. Vrai seulement pour une demande de changement (<paramref name="id"/> ← <paramref name="value"/>).</summary>
        public bool Press(TabletButton b, SessionValues v, out SettingId id, out int value)
        {
            id = default;
            value = 0;
            switch (b.Kind)
            {
                case TabletButtonKind.Tab:
                    if (b.Index >= 0 && b.Index < PageCount) Page = (MenuPage)b.Index;
                    return false;
                case TabletButtonKind.Close:
                    CloseRequested = true;
                    return false;
            }
            var ids = RowsOf(Page);
            if (b.Index < 0 || b.Index >= ids.Count || !Editable(ids[b.Index])) return false;
            id = ids[b.Index];
            value = SessionRules.Step(id, v.Get(id), b.Kind == TabletButtonKind.Plus ? +1 : -1);
            return true;
        }

        /// <summary>Le menu est rouvert : la demande de fermeture est oubliée.</summary>
        public void ResetClose() => CloseRequested = false;
    }
}
