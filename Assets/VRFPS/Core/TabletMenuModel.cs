using System.Collections.Generic;

namespace VRFPS.Core
{
    public enum MenuPage : byte { Partie, Munitions, Objets, Joueur, Equipement, Armes }

    public enum TabletButtonKind : byte { Tab, Minus, Plus, Close, Recall, Recalibrate, Leave, Home }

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

    /// <summary>Une de ses armes au sol, vue de la page « Armes » : modèle, distance à la tête, étui libre pour elle.</summary>
    public readonly struct RecallRow
    {
        public WeaponId Model { get; }
        public float Distance { get; }
        public bool CanStore { get; }

        public RecallRow(WeaponId model, float distance, bool canStore)
        {
            Model = model;
            Distance = distance;
            CanStore = canStore;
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
        public const int PageCount = 6;

        static readonly SettingId[][] PageRows =
        {
            new[] { SettingId.Mode, SettingId.Time, SettingId.Weather, SettingId.Bots, SettingId.BotLevel, SettingId.Immersion, SettingId.Voice },
            new[] { SettingId.PistolMags, SettingId.RifleMags, SettingId.SniperMags, SettingId.Shells, SettingId.DroppedMags, SettingId.DroppedDelay },
            new[] { SettingId.Casings, SettingId.CopiesPerModel, SettingId.DetachedOptics },
            new[] { SettingId.LeftHanded, SettingId.ChestHeight, SettingId.ChestDistance, SettingId.ChestReach,
                SettingId.OutfitColor, SettingId.Helmet, SettingId.BodyShown },
            new[] { SettingId.ThighHeight, SettingId.ThighSide, SettingId.ThighReach,
                SettingId.BeltHeight, SettingId.BeltSide, SettingId.BeltReach, SettingId.Figure },
            new SettingId[0], // Armes : une ligne par arme au sol (Weapons)
        };

        public static readonly string[] PageNames = { "Partie", "Munitions", "Objets", "Joueur", "Équipement", "Armes" };
        static readonly string[] WeaponNames = { "Pistolet", "Fusil", "Pompe", "Précision", "Mitraillette", "Semi-auto", "Carabine" };

        /// <summary>Hôte : change les réglages de la partie. Les réglages personnels se changent toujours.</summary>
        public bool CanEdit { get; set; }
        public MenuPage Page { get; private set; }
        /// <summary>Écran de départ : un gros bouton par page. <see cref="Page"/> garde alors la dernière page vue.</summary>
        public bool AtHome { get; private set; }
        public void ShowHome() => AtHome = true;
        public bool CloseRequested { get; private set; }

        /// <summary>Partie en créatif : la page « Armes » (rappel) existe.</summary>
        public bool Creative { get; set; }
        /// <summary>Ses armes au sol, dans l'ordre des lignes de la page « Armes ».</summary>
        public IReadOnlyList<RecallRow> Weapons { get; set; } = new RecallRow[0];

        public TabletMenuModel(bool canEdit) => CanEdit = canEdit;

        public bool PageVisible(MenuPage page) => page != MenuPage.Armes || Creative;

        /// <summary>Bouton « Recalibrer la taille » (une action, pas un réglage) : page Joueur, avec les réglages du corps.</summary>
        public bool RecalibrateShown => !AtHome && Page == MenuPage.Joueur;
        public const string RecalibrateLabel = "Recalibrer la taille";

        /// <summary>La partie met les bots aux places vides : le réglage ne fait que les compter.</summary>
        public bool BotsFixed { get; set; }

        /// <summary>On peut revenir au menu de démarrage : bouton de l'écran de départ et de la page Partie, en deux appuis.</summary>
        public bool CanLeave { get; set; }
        public bool LeaveShown => (AtHome || Page == MenuPage.Partie) && CanLeave;
        bool _leaveAsked;
        public string LeaveLabel => _leaveAsked ? (CanEdit ? "Fermer la partie ?" : "Quitter ?") : "Retour au menu";

        /// <summary>Vrai au second appui de suite.</summary>
        public bool PressLeave()
        {
            bool sure = _leaveAsked && LeaveShown;
            _leaveAsked = !sure && LeaveShown;
            return sure;
        }

        /// <summary>Page devenue invisible (repassé en réel) : retour à la première.</summary>
        void KeepVisible()
        {
            if (!PageVisible(Page)) Page = MenuPage.Partie;
        }

        /// <summary>Bouton « Rappel » de cette ligne utilisable : créatif, plus de 10 m, un étui libre.</summary>
        public bool RecallEnabled(int row) =>
            Page == MenuPage.Armes && Creative && row >= 0 && row < Weapons.Count
            && RecallRules.CanRecall(GameMode.Creative, 0, 0, Weapons[row].Distance, Weapons[row].CanStore);

        static string RecallHint(RecallRow w) =>
            w.Distance < RecallRules.MinDistance ? "trop près" : !w.CanStore ? "pas d'étui libre" : "";

        public static IReadOnlyList<SettingId> RowsOf(MenuPage page) => PageRows[(int)page];

        bool Editable(SettingId id) => SessionRules.IsActive(id) && (CanEdit || SessionRules.IsPersonal(id))
            && !(BotsFixed && id == SettingId.Bots);

        string Hint(SettingId id) =>
            !SessionRules.IsActive(id) ? "bientôt" : !CanEdit && !SessionRules.IsPersonal(id) ? "hôte seulement"
            : BotsFixed && id == SettingId.Bots ? "places vides" : "";

        public IReadOnlyList<MenuRow> Rows(SessionValues v)
        {
            KeepVisible();
            if (Page == MenuPage.Armes)
            {
                var weapons = new MenuRow[Weapons.Count];
                for (int i = 0; i < weapons.Length; i++)
                {
                    var w = Weapons[i];
                    weapons[i] = new MenuRow(default, WeaponNames[(int)w.Model], $"{UnityEngine.Mathf.RoundToInt(w.Distance)} m",
                        RecallEnabled(i), RecallHint(w));
                }
                return weapons;
            }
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
            KeepVisible();
            if (b.Kind != TabletButtonKind.Leave) _leaveAsked = false;
            switch (b.Kind)
            {
                case TabletButtonKind.Tab:
                    if (b.Index >= 0 && b.Index < PageCount && PageVisible((MenuPage)b.Index))
                    {
                        Page = (MenuPage)b.Index;
                        AtHome = false;
                    }
                    return false;
                case TabletButtonKind.Home:
                    AtHome = true;
                    return false;
                case TabletButtonKind.Close:
                    CloseRequested = true;
                    return false;
                case TabletButtonKind.Recall:
                    return false; // pas un réglage : voir RecallEnabled
                case TabletButtonKind.Recalibrate:
                    return false; // pas un réglage : action de la tablette (RecalibrateShown)
                case TabletButtonKind.Leave:
                    return false; // pas un réglage : voir PressLeave
            }
            var ids = RowsOf(Page);
            if (b.Index < 0 || b.Index >= ids.Count || !Editable(ids[b.Index])) return false;
            id = ids[b.Index];
            value = SessionRules.Step(id, v.Get(id), b.Kind == TabletButtonKind.Plus ? +1 : -1);
            return true;
        }

        /// <summary>Le menu est rouvert : la demande de fermeture est oubliée.</summary>
        public void ResetClose() => CloseRequested = _leaveAsked = false;
    }
}
