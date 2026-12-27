using System.Collections.Generic;

namespace VRFPS.Core
{
    public enum MenuPage : byte { Partie, Munitions, Objets, Joueur, Equipement, Armes, Reglages }

    public enum TabletButtonKind : byte { Tab, Minus, Plus, Close, Recall, Recalibrate, Leave, Keys, KeysBack, KeysReset, Bind }

    /// <summary>Bouton de la tablette. <see cref="Index"/> : page pour un onglet, rang de la ligne pour − et +, commande (<see cref="GameKey"/>) pour Bind.</summary>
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
        public const int PageCount = 7;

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
            new SettingId[0], // Réglages : ceux de cette machine (MachineRules)
        };

        public static readonly string[] PageNames = { "Partie", "Munitions", "Objets", "Joueur", "Équipement", "Armes", "Réglages" };
        /// <summary>Ordre de la liste : « Armes », qui n'existe qu'en créatif, à la fin pour ne pas laisser de trou.</summary>
        public static readonly MenuPage[] Order = { MenuPage.Partie, MenuPage.Munitions, MenuPage.Objets, MenuPage.Joueur, MenuPage.Equipement, MenuPage.Reglages, MenuPage.Armes };

        /// <summary>Hôte : change les réglages de la partie. Les réglages personnels se changent toujours.</summary>
        public bool CanEdit { get; set; }
        public MenuPage Page { get; private set; }
        public bool CloseRequested { get; private set; }

        /// <summary>Partie en créatif : la page « Armes » (rappel) existe.</summary>
        public bool Creative { get; set; }
        /// <summary>Ses armes au sol, dans l'ordre des lignes de la page « Armes ».</summary>
        public IReadOnlyList<RecallRow> Weapons { get; set; } = new RecallRow[0];

        public TabletMenuModel(bool canEdit) => CanEdit = canEdit;

        public bool PageVisible(MenuPage page) => page != MenuPage.Armes || Creative;

        /// <summary>Bouton « Recalibrer la taille » (une action, pas un réglage) : page Joueur, avec les réglages du corps.</summary>
        public bool RecalibrateShown => Page == MenuPage.Joueur && !KeysShown;
        public const string RecalibrateLabel = "Recalibrer la taille";

        /// <summary>La partie met les bots aux places vides : le réglage ne fait que les compter.</summary>
        public bool BotsFixed { get; set; }

        /// <summary>On peut revenir au menu de démarrage : en deux appuis.</summary>
        public bool CanLeave { get; set; }
        public bool LeaveShown => CanLeave && !KeysShown;
        bool _leaveAsked;
        public string LeaveLabel => _leaveAsked ? (CanEdit ? "Fermer la partie ?" : "Quitter ?") : "Retour au menu";

        /// <summary>Vrai au second appui de suite.</summary>
        public bool PressLeave()
        {
            bool sure = _leaveAsked && LeaveShown;
            _leaveAsked = !sure && LeaveShown;
            return sure;
        }

        // ---------- Réglages de cette machine ----------

        public MenuChoices Choices { get; set; } = MenuChoices.Default;
        /// <summary>Téléphone ; casque ; sinon écran et clavier.</summary>
        public bool Touch { get; set; }
        public bool InHeadset { get; set; }

        /// <summary>Bouton « Touches » (« Boutons » au téléphone) de la page Réglages ; rien à y changer au casque.</summary>
        public bool KeysOffered => Page == MenuPage.Reglages && !InHeadset && !KeysShown;
        public string KeysLabel => Touch ? "Déplacer les boutons" : "Changer les touches";
        /// <summary>La page des touches prend toute la place.</summary>
        public bool KeysShown { get; private set; }
        /// <summary>Commande dont on attend la nouvelle touche ; −1 : aucune.</summary>
        public int Listening { get; private set; } = -1;
        public void StopListening() => Listening = -1;
        public void ShowKeys(bool shown) { KeysShown = shown && Page == MenuPage.Reglages && !Touch && !InHeadset; Listening = -1; }

        /// <summary>− ou + de la page Réglages. Vrai : ces choix sont à garder et à appliquer.</summary>
        public bool PressChoice(TabletButton b)
        {
            if (Page != MenuPage.Reglages || KeysShown || b.Kind != TabletButtonKind.Minus && b.Kind != TabletButtonKind.Plus) return false;
            var rows = MachineRules.Rows(Touch, InHeadset);
            if (b.Index < 0 || b.Index >= rows.Count) return false;
            var next = MachineRules.Step(rows[b.Index], Choices, b.Kind == TabletButtonKind.Plus ? 1 : -1);
            if (next.Equals(Choices)) return false;
            Choices = next;
            return true;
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
                    weapons[i] = new MenuRow(default, WeaponCatalog.Get(w.Model).DisplayName, $"{UnityEngine.Mathf.RoundToInt(w.Distance)} m",
                        RecallEnabled(i), RecallHint(w));
                }
                return weapons;
            }
            if (Page == MenuPage.Reglages)
            {
                var own = MachineRules.Rows(Touch, InHeadset);
                var lines = new MenuRow[own.Count];
                for (int i = 0; i < lines.Length; i++) lines[i] = new MenuRow(default, MachineRules.Label(own[i]), MachineRules.Format(own[i], Choices), true, "");
                return lines;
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
                        ShowKeys(false);
                    }
                    return false;
                case TabletButtonKind.Keys:
                    if (KeysOffered) ShowKeys(true);
                    return false;
                case TabletButtonKind.KeysBack:
                    ShowKeys(false);
                    return false;
                case TabletButtonKind.KeysReset:
                    Listening = -1; // les touches d'origine : au jeu de les remettre
                    return false;
                case TabletButtonKind.Bind:
                    if (KeysShown && b.Index >= 0 && b.Index < KeyChoices.Count) Listening = b.Index;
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
        public void ResetClose()
        {
            CloseRequested = _leaveAsked = false;
            ShowKeys(false);
        }
    }
}
