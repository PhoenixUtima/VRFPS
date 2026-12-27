using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum StartPage : byte { Home, Create, Join, Busy, Message, Gate, Settings, Controls, Update, Quit, Mirror, Bench, Counter, Tapes, Icon }

    /// <summary>Ce que fait un élément touché ; None : simple texte.</summary>
    public enum StartAction : byte { None, Range, OpenCreate, OpenJoin, Quit, Back, Map, Opposition, Places, Access, Launch, Key, Erase, Paste, Join, Cancel, Mode, Returns, Headset, Keyboard, OpenSettings, Volume, Mouse, Quality, Screen, Steady, Update, Film, OpenControls, Bind, ResetKeys, OpenUpdate, OpenQuit, Immersion, Shop, BotLevel, Training, Dress, Camp, Tape, PlayTape, StopTape, SkipTape, PauseTape, TapeShelf, Reel, ReelPage, Analyse, Accept, Refuse, StopReel, MakeIcon }

    /// <summary>Ce que le menu demande au jeu après un appui.</summary>
    public enum StartOrder : byte { None, Host, Join, Quit, Cancel, Paste, Headset, Keyboard, Settings, Update, ResetKeys, TouchKeys, Training, Analyse, StopReel, MakeIcon }

    /// <summary>Un texte ou un bouton du panneau (m, panneau centré sur zéro).</summary>
    public readonly struct StartItem
    {
        public StartAction Action { get; }
        public int Index { get; }
        public string Label { get; }
        public Vector2 Center { get; }
        public Vector2 Size { get; }
        public bool Selected { get; }
        public bool Enabled { get; }
        public float FontSize { get; }
        public bool Button => Action != StartAction.None;

        public StartItem(StartAction action, int index, string label, Vector2 center, Vector2 size, bool selected, bool enabled, float fontSize)
        {
            Action = action;
            Index = index;
            Label = label;
            Center = center;
            Size = size;
            Selected = selected;
            Enabled = enabled;
            FontSize = fontSize;
        }

        public bool Contains(Vector2 p) => Mathf.Abs(p.x - Center.x) <= Size.x * 0.5f && Mathf.Abs(p.y - Center.y) <= Size.y * 0.5f;
    }

    /// <summary>Menu de démarrage : pages, boutons et effet des appuis, sans rien de la scène.</summary>
    public sealed class StartMenuModel
    {
        public static readonly Vector2 PanelSize = new Vector2(1.7f, 1.06f);
        const float LabelX = -0.65f;

        readonly List<StartItem> _items = new List<StartItem>();

        public StartPage Page { get; private set; }
        public MatchSetup Setup { get; private set; } = new MatchSetup(Opposition.PlayersAndBots, MatchRules.MaxPlaces, MatchAccess.Solo, MatchMap.AnyCity);
        public string Code { get; private set; } = "";
        public string Text { get; private set; } = "";
        /// <summary>Où en est la radio (page Rejoindre).</summary>
        public RadioState Radio { get; private set; }
        /// <summary>Change à chaque fois que l'affichage est à refaire.</summary>
        public int Version { get; private set; }
        public IReadOnlyList<StartItem> Items => _items;

        public StartMenuModel() => Go(StartPage.Home);

        /// <summary>Logiciel de casque de ce PC ; null : aucun, on joue au clavier (ou au doigt).</summary>
        public string Headset { get; set; }
        /// <summary>On joue au casque : la page Réglages propose le clavier, sinon l'inverse.</summary>
        public bool InHeadset { get; set; }
        /// <summary>L'entraînement n'a jamais été ouvert ici : il est mis en avant.</summary>
        public bool Newcomer { get; set; }
        /// <summary>Téléphone : ni souris, ni casque, ni qualité d'image à régler.</summary>
        public bool Touch { get; set; }
        public MenuChoices Choices { get; private set; } = MenuChoices.Default;
        /// <summary>Rendu caméra au casque (<see cref="SettingId.Immersion"/>), le même que dans le menu de la partie.</summary>
        public int Immersion { get; set; }
        /// <summary>Le casque démarre tout seul dans tant de secondes ; 0 : on attend un choix.</summary>
        public int Countdown { get; private set; }

        /// <summary>Nom de la touche d'une commande (<see cref="GameKey"/>), donné par le jeu.</summary>
        public System.Func<int, string> KeyName = _ => "";
        /// <summary>Numéro de la touche d'une commande ; changée par le joueur : écrite à la main. Micro en appuyant : la touche Parler compte.</summary>
        public System.Func<int, int> KeyCode = i => i + 1;
        public System.Func<int, bool> KeyMoved = _ => false;
        public bool PushToTalk { get; set; }
        bool _warned; // il quitte la feuille avec des touches qui se gênent : prévenu une fois
        /// <summary>Commande dont on attend la nouvelle touche ; −1 : aucune.</summary>
        public int Listening { get; private set; } = -1;
        /// <summary>Touche reçue, ou renoncé.</summary>
        public void StopListening() { Listening = -1; Layout(); }

        /// <summary>Tenue et silhouette du joueur (<see cref="SettingId.OutfitColor"/>, <see cref="SettingId.Figure"/>), les mêmes que dans la partie.</summary>
        public int Outfit { get; private set; } = Wardrobe.Default;
        public int Figure { get; private set; }
        public void Wear(int outfit, int figure) { Outfit = SessionRules.Clamp(SettingId.OutfitColor, outfit); Figure = SessionRules.Clamp(SettingId.Figure, figure); Layout(); }

        /// <summary>Camp du joueur (<see cref="Camps.Names"/>) : l'emblème du tampon qui lance ses parties. Ne change ni les équipes, ni les règles.</summary>
        public int Camp { get => Wardrobe.Camp(Outfit); set => Outfit = Wardrobe.WithCamp(Outfit, value); }

        /// <summary>Endroits du magasin, dans l'ordre où ils se suivent dans la pièce.</summary>
        public static readonly StartPage[] ShopPages = { StartPage.Mirror, StartPage.Bench, StartPage.Counter };
        static readonly string[] ShopNames = { "Glace", "Établi", "Comptoir" };
        public static bool InShop(StartPage page) => System.Array.IndexOf(ShopPages, page) >= 0;
        public void OpenShop(int place) => Go(ShopPages[Mathf.Clamp(place, 0, ShopPages.Length - 1)]);

        /// <summary>Version plus récente trouvée, à installer ; null : aucune connue.</summary>
        public string Update { get; private set; }
        /// <summary>Version de ce jeu, écrite sur la page Mise à jour.</summary>
        public string Installed { get; set; } = "";
        public void OfferUpdate(string version) { Update = version; Layout(); }

        // Au poste de liaison (page Mise à jour, sur un écran) : attente et réponses s'y écrivent aussi, avec un titre.
        bool _terminal, _again;
        public string Heading { get; private set; } = "";
        /// <summary>Réception ou préparation en cours : part faite (0 à 1), poids à recevoir (0 : inconnu).</summary>
        public bool Receiving { get; private set; }
        public float Part { get; private set; }
        public long Bytes { get; private set; }

        /// <summary>Avancée d'une étape de la mise à jour ; ne refait la page que si le pourcentage change.</summary>
        public void ShowProgress(string step, string heading, float part, long bytes)
        {
            string text = $"{step} : {Mathf.FloorToInt(Mathf.Clamp01(part) * 100f)} %";
            (Part, Bytes) = (Mathf.Clamp01(part), bytes);
            if (Page == StartPage.Busy && Receiving && Text == text) return;
            (Text, Heading, Receiving) = (text, heading, true);
            Go(StartPage.Busy);
        }

        /// <summary>Première page : au casque ou au clavier ?</summary>
        public void AskHow(int countdown = 0) { Countdown = countdown; Go(StartPage.Gate); }
        public void Count(int left) { if (Countdown == left) return; Countdown = left; Layout(); }
        public void ShowHome() => Go(StartPage.Home);
        /// <summary>Droit à cette page (essais du jeu construit).</summary>
        public void Open(StartPage page) => Go(page);
        public void Remember(MenuChoices c) { Choices = c; Layout(); }

        // ---------- Télévision ----------

        /// <summary>Parties filmées par les caméras de surveillance, la plus récente d'abord.</summary>
        public IReadOnlyList<VideoTape> Tapes { get; private set; } = new VideoTape[0];
        public int ChosenTape { get; private set; }
        public VideoTape Tape => ChosenTape < Tapes.Count ? Tapes[ChosenTape] : null;
        public bool Playing { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>Où en est la lecture (s).</summary>
        public float Clock { get; private set; }

        public void SetTapes(IReadOnlyList<VideoTape> tapes) { Tapes = tapes; ChosenTape = 0; Playing = false; Layout(); }
        public void OpenTapes() { (Shelf, Step, ReelNote) = (false, ReelStep.List, ""); Go(StartPage.Tapes); }

        // ---------- Cassettes trouvées ----------

        /// <summary>Une cassette du joueur ; son titre ne se lit qu'une fois écoutée en entier.</summary>
        public readonly struct ReelRow
        {
            public readonly int Number; public readonly string Title; public readonly bool Heard; public readonly long Bytes;
            public ReelRow(int number, string title, bool heard, long bytes) { Number = number; Title = title; Heard = heard; Bytes = bytes; }
        }

        public enum ReelStep : byte { List, Ask, Fetching, Listening }
        public const int ReelRows = 5;

        /// <summary>L'onglet des cassettes est ouvert.</summary>
        public bool Shelf { get; private set; }
        public ReelStep Step { get; private set; }
        public IReadOnlyList<ReelRow> Reels { get; private set; } = new ReelRow[0];
        public int ChosenReel { get; private set; }
        public ReelRow? Reel => ChosenReel < Reels.Count ? Reels[ChosenReel] : (ReelRow?)null;
        /// <summary>Pourquoi la dernière analyse n'a pas marché.</summary>
        public string ReelNote { get; private set; } = "";
        /// <summary>Part reçue ; instant, durée (s) et force du son pendant l'écoute. Écrits par le jeu, lus par l'écran.</summary>
        public float ReelPart, ReelClock, ReelSeconds, ReelLevel;

        /// <summary>Cassettes du joueur ; la même reste choisie.</summary>
        public void SetReels(IReadOnlyList<ReelRow> reels)
        {
            int was = Reel?.Number ?? 0;
            Reels = reels;
            ChosenReel = 0;
            for (int i = 0; i < reels.Count; i++) if (reels[i].Number == was) ChosenReel = i;
            Layout();
        }

        /// <summary>Le fichier est là : l'écoute commence.</summary>
        public void ReelStarts(float seconds) { if (Step != ReelStep.Fetching) return; (Step, ReelClock, ReelSeconds, ReelLevel) = (ReelStep.Listening, 0f, seconds, 0f); Layout(); }
        /// <summary>Fini, arrêté ou raté ; <paramref name="why"/> : à dire dans la liste.</summary>
        public void ReelEnds(string why = "") { (Step, ReelNote) = (ReelStep.List, why); Layout(); }

        void ChooseReel(int i)
        {
            i = Mathf.Clamp(i, 0, Mathf.Max(0, Reels.Count - 1));
            if (i == ChosenReel && ReelNote == "") return;
            (ChosenReel, ReelNote) = (i, "");
            Layout();
        }

        void TurnShelf(bool shelf) { if (Shelf == shelf) return; (Shelf, ReelNote) = (shelf, ""); Layout(); }

        StartOrder AskReel()
        {
            if (Reel == null) return StartOrder.None;
            (Step, ReelNote) = (ReelStep.Ask, "");
            Layout();
            return StartOrder.None;
        }

        StartOrder AcceptReel()
        {
            if (Reel == null || Step != ReelStep.Ask) return StartOrder.None;
            (Step, ReelPart) = (ReelStep.Fetching, 0f);
            Layout();
            return StartOrder.Analyse;
        }

        void PlayTape()
        {
            if (Tape == null) return;
            (Playing, Paused, Clock) = (true, false, 0f);
            Layout();
        }

        /// <summary>La bande avance ; à la fin, retour à la liste.</summary>
        public void Roll(float dt)
        {
            if (!Playing || Paused) return;
            Clock += dt;
            if (Clock < Tape.Seconds) return;
            Playing = false;
            Layout();
        }

        /// <summary>Passage suivant, ou début de celui-ci (tout juste commencé : le précédent).</summary>
        void SkipShot(int way)
        {
            float start = 0f;
            for (int i = 0; i < Tape.Shots.Count; i++)
            {
                float end = start + Tape.Shots[i].Seconds;
                if (Clock < end || i == Tape.Shots.Count - 1)
                {
                    if (way > 0) Clock = end;
                    else Clock = Clock - start > 1f || i == 0 ? start : start - Tape.Shots[i - 1].Seconds;
                    break;
                }
                start = end;
            }
            if (Clock >= Tape.Seconds - 1e-3f) Playing = false;
            Layout();
        }

        /// <summary>Flèches et Entrée devant la télévision.</summary>
        public bool TapeKey(int across, int down, bool enter)
        {
            if (Page != StartPage.Tapes) return false;
            if (!Playing && Step == ReelStep.List && across != 0) { TurnShelf(across > 0); return true; }
            if (Shelf)
            {
                if (Step != ReelStep.List || down == 0 || Reels.Count == 0) return false; // l'accord se donne d'un appui sur son bouton
                ChooseReel(ChosenReel + down);
                return true;
            }
            if (Tape == null) return false;
            if (Playing)
            {
                if (enter) { Paused = !Paused; Layout(); return true; }
                if (across != 0) SkipShot(across);
                return across != 0;
            }
            if (enter) { PlayTape(); return true; }
            int next = Mathf.Clamp(ChosenTape + down, 0, Tapes.Count - 1);
            if (next == ChosenTape) return false;
            ChosenTape = next;
            Layout();
            return true;
        }

        void LayoutTapes()
        {
            void Say(string s, float left, float top, float wide, bool bright = true, bool middle = false, float pixels = TapePage.Letters)
            {
                var p = TapePage.Point(left + wide * 0.5f, top + 21f);
                _items.Add(new StartItem(StartAction.None, middle ? 1 : 0, s, p, new Vector2(wide, 42f) * TapePage.Pixel, false, bright, pixels * TapePage.Pixel * 10f));
            }
            void Touch(StartAction a, string s, float left, float top, float wide, float high = 54f, int index = 0, bool selected = false)
            {
                var p = TapePage.Point(left + wide * 0.5f, top + high * 0.5f);
                Button(a, s, p.x, p.y, wide * TapePage.Pixel, high * TapePage.Pixel, TapePage.Letters * TapePage.Pixel * 10f, index, selected);
            }
            const float low = 494f;
            if (Playing) // l'heure, la caméra et le compteur changent sans cesse : TapeFace les écrit
            {
                Touch(StartAction.StopTape, "ARRÊT", 26f, low, 150f);
                Touch(StartAction.SkipTape, "", 226f, low, 100f, index: -1);
                Touch(StartAction.PauseTape, Paused ? "SUITE" : "PAUSE", 336f, low, 156f);
                Touch(StartAction.SkipTape, "", 520f, low, 100f, index: 1);
                return;
            }
            if (Shelf && Step != ReelStep.List) { LayoutReel(Say, low); return; }
            Touch(StartAction.TapeShelf, "PARTIES", TapePage.Left, 20f, 214f, index: 0, selected: !Shelf);
            Touch(StartAction.TapeShelf, "CASSETTES", TapePage.Left + 230f, 20f, 244f, index: 1, selected: Shelf);
            if (Shelf)
            {
                Touch(StartAction.Back, "ÉTEINDRE", 26f, low, 206f);
                if (Reel is not ReelRow r)
                {
                    Say("AUCUNE CASSETTE TROUVÉE", 0f, 222f, TapePage.Wide, middle: true, pixels: 54f);
                    Say("Il y en a dans les maisons.", 0f, 282f, TapePage.Wide, middle: true);
                    return;
                }
                int page = ChosenReel / ReelRows, pages = (Reels.Count + ReelRows - 1) / ReelRows;
                for (int i = page * ReelRows; i < Mathf.Min(Reels.Count, (page + 1) * ReelRows); i++)
                    Touch(StartAction.Reel, Cassettes.IdOf(Reels[i].Number) + "  " + (Reels[i].Heard ? Reels[i].Title.ToUpperInvariant() : "À ANALYSER"), TapePage.Left, TapePage.RowTop + (i % ReelRows) * TapePage.RowStep, TapePage.RowWide, TapePage.RowHigh, i, i == ChosenReel);
                if (pages > 1)
                {
                    Touch(StartAction.ReelPage, "", 236f, 408f, 70f, index: -1);
                    Say($"{page + 1} / {pages}", 322f, 414f, 120f);
                    Touch(StartAction.ReelPage, "", 420f, 408f, 70f, index: 1);
                }
                Say($"{Reels.Count} TROUVÉE{(Reels.Count > 1 ? "S" : "")}", TapePage.View.x, 24f, 400f);
                Say(Cassettes.IdOf(r.Number), TapePage.View.x, 346f, 400f);
                Say(r.Heard ? "DÉJÀ ÉCOUTÉE" : "JAMAIS ÉCOUTÉE", TapePage.View.x, 388f, 400f);
                if (ReelNote.Length > 0) Say(ReelNote, 256f, low + 6f, 360f, false);
                Touch(StartAction.Analyse, r.Heard ? "RÉÉCOUTER" : "ANALYSER", 760f, low, 250f);
                return;
            }
            if (Tape == null)
            {
                Say("AUCUNE PARTIE JOUÉE", 0f, 222f, TapePage.Wide, middle: true, pixels: 54f);
                Say("Les caméras attendent.", 0f, 282f, TapePage.Wide, middle: true);
            }
            else
            {
                for (int i = 0; i < Tapes.Count; i++)
                    Touch(StartAction.Tape, TapePage.Row(Tapes[i]), TapePage.Left, TapePage.RowTop + i * TapePage.RowStep, TapePage.RowWide, TapePage.RowHigh, i, i == ChosenTape);
                Say(MatchModes.Name(Tape.Mode).ToUpperInvariant(), TapePage.View.x, 346f, 400f);
                Say($"CAMÉRA {Tape.Shots[0].Camera:00}   {TapePage.Clock(Tape.Seconds)}", TapePage.View.x, 388f, 400f);
                Say("Les plus anciennes s'effacent seules.", 56f, 416f, 560f, false);
                Touch(StartAction.PlayTape, "REVOIR", 616f, low, 176f);
            }
            Touch(StartAction.Back, "ÉTEINDRE", 26f, low, 206f);
        }

        /// <summary>Accord, réception, écoute : tout l'écran.</summary>
        void LayoutReel(ReelWriter say, float low)
        {
            void Touch(StartAction a, string s, float left, float wide)
            {
                var p = TapePage.Point(left + wide * 0.5f, low + 27f);
                Button(a, s, p.x, p.y, wide * TapePage.Pixel, 54f * TapePage.Pixel, TapePage.Letters * TapePage.Pixel * 10f);
            }
            var r = Reel.Value;
            string id = Cassettes.IdOf(r.Number);
            switch (Step)
            {
                case ReelStep.Ask:
                    say("ANALYSER " + id + " ?", 0f, 120f, TapePage.Wide, middle: true, pixels: 64f);
                    say($"L'enregistrement n'est pas dans le jeu : {Cassettes.Weight(r.Bytes)} à télécharger", 0f, 220f, TapePage.Wide, middle: true);
                    say("depuis le dépôt du jeu, sur GitHub.", 0f, 262f, TapePage.Wide, middle: true);
                    say("Le fichier est détruit après l'écoute.", 0f, 330f, TapePage.Wide, middle: true);
                    Touch(StartAction.Accept, "TÉLÉCHARGER", 230f, 290f);
                    Touch(StartAction.Refuse, "PAS MAINTENANT", 560f, 330f);
                    break;
                case ReelStep.Fetching:
                    say("ANALYSE DE " + id, 0f, 170f, TapePage.Wide, middle: true, pixels: 64f);
                    Touch(StartAction.StopReel, "ARRÊT", 448f, 150f);
                    break;
                default:
                    say(id, 0f, 90f, TapePage.Wide, middle: true, pixels: 64f);
                    if (r.Heard) say(r.Title.ToUpperInvariant(), 0f, 160f, TapePage.Wide, middle: true);
                    Touch(StartAction.StopReel, "ARRÊT", 448f, 150f);
                    break;
            }
        }

        delegate void ReelWriter(string s, float left, float top, float wide, bool bright = true, bool middle = false, float pixels = TapePage.Letters);

        float _middle = -0.28f;

        void Go(StartPage page)
        {
            // Attente et message s'affichent là où l'on est : au milieu d'une plaque, ou à gauche à l'accueil.
            // Au casque, quitter et mettre à jour restent à l'accueil : leurs places sont dans le dos.
            bool behind = page == StartPage.Update || page == StartPage.Quit;
            if (page == StartPage.Home || page == StartPage.Icon || page == StartPage.Gate || behind && InHeadset) _middle = -0.28f;
            else if (page != StartPage.Busy && page != StartPage.Message) _middle = 0f;
            bool stays = page == StartPage.Busy || page == StartPage.Message;
            if (!stays) (_terminal, Receiving, Heading) = (page == StartPage.Update && !InHeadset, false, "");
            if (stays && Page == StartPage.Settings) _middle = -0.28f; // le tableau n'a pas de place pour écrire : à l'accueil
            if (page == StartPage.Join) Radio = Code.Length > 0 ? RadioState.Typing : RadioState.Waiting;
            Page = page;
            Playing = Paused = false;
            Step = ReelStep.List;
            _warned = false;
            Listening = -1;
            Layout();
        }

        /// <summary>PC : pas encore d'icône de ce jeu sur le bureau, on peut en faire une (bouton des réglages).</summary>
        public bool CanMakeIcon;
        /// <summary>La question du premier lancement.</summary>
        public void AskIcon() => Go(StartPage.Icon);

        public void ShowBusy(string text, string heading = "Un instant") { (Text, Heading, Receiving) = (text, heading, false); Go(StartPage.Busy); }
        /// <summary>La radio appelle ce code ; elle est reliée ; elle dit pourquoi elle n'a pas pu.</summary>
        public void Call(string code)
        {
            if (Page != StartPage.Join) Go(StartPage.Join);
            Code = JoinCode.Clean(code);
            Tune(RadioState.Calling);
        }

        public void Linked() => Tune(RadioState.Linked);
        public void NoAnswer(string why) { Text = why; Tune(RadioState.Failed); }

        void Tune(RadioState state) { Radio = state; Layout(); }
        bool Deaf => Page != StartPage.Join || Radio == RadioState.Calling || Radio == RadioState.Linked;

        /// <param name="again">Au poste de liaison : propose de réessayer.</param>
        public void ShowMessage(string text, string heading = "Mise à jour arrêtée", bool again = true) { (Text, Heading, Receiving, _again) = (text, heading, false, again); Go(StartPage.Message); }

        /// <summary>Lettre du clavier, ou texte collé : complète le code (page Rejoindre seulement).</summary>
        public void Type(string text)
        {
            if (Deaf) return;
            string before = Code;
            var whole = JoinCode.Clean(text);
            Code = whole.Length == JoinCode.Length ? whole : JoinCode.Clean(Code + text);
            if (Code != before) Tune(RadioState.Typing);
        }

        public void Erase()
        {
            if (Deaf || Code.Length == 0) return;
            Code = Code.Substring(0, Code.Length - 1);
            Tune(Code.Length > 0 ? RadioState.Typing : RadioState.Waiting);
        }

        /// <summary>Touche Entrée : rejoint si le code est entier.</summary>
        public StartOrder Enter() => Page == StartPage.Gate ? (Headset != null && Countdown > 0 ? StartOrder.Headset : StartOrder.Keyboard) : !Deaf && JoinCode.IsComplete(Code) ? StartOrder.Join : StartOrder.None;

        /// <summary>Bouton sous ce point du panneau, ou −1.</summary>
        public int IndexAt(Vector2 point)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Button && _items[i].Contains(point)) return i;
            return -1;
        }

        /// <summary>Échap, ou le retour d'Android : comme le bouton « Retour » de la page ; ailleurs, rien.</summary>
        public bool Escape() => Escape(out _);

        public bool Escape(out StartOrder order)
        {
            order = StartOrder.None;
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Button && _items[i].Enabled && (_items[i].Action == StartAction.Back || _items[i].Action == StartAction.StopTape || _items[i].Action == StartAction.StopReel || _items[i].Action == StartAction.Refuse || (Page == StartPage.Join || _terminal) && _items[i].Action == StartAction.Cancel)) { order = Press(i); return true; }
            return false;
        }

        public StartOrder Press(int item)
        {
            if (item < 0 || item >= _items.Count || !_items[item].Enabled) return StartOrder.None;
            var it = _items[item];
            switch (it.Action)
            {
                case StartAction.Range:
                    Setup = MatchSetup.Range;
                    return StartOrder.Host;
                case StartAction.OpenCreate: Go(StartPage.Create); break;
                case StartAction.OpenJoin: Go(StartPage.Join); break;
                case StartAction.Back when Page == StartPage.Controls && !_warned && Clashing():
                    _warned = true;
                    Listening = -1;
                    Layout();
                    break;
                case StartAction.Back: Go(Page == StartPage.Controls ? StartPage.Settings : StartPage.Home); break;
                case StartAction.Quit: return StartOrder.Quit;
                case StartAction.Shop: OpenShop(it.Index); break;
                case StartAction.Dress:
                    if (it.Index < Wardrobe.Pieces) Wear(Wardrobe.Turn(Outfit, (OutfitPiece)it.Index), Figure);
                    else if (it.Index == DressCamp) Wear(Wardrobe.WithCamp(Outfit, 1 - Camp), Figure);
                    else Wear(Outfit, Turn(SettingId.Figure, Figure, 1));
                    return StartOrder.Settings;
                case StartAction.Camp:
                    Camp = 1 - Camp;
                    Layout();
                    return StartOrder.Settings;
                case StartAction.Tape: // déjà choisie : on la regarde
                    if (ChosenTape == it.Index) PlayTape();
                    else { ChosenTape = it.Index; Layout(); }
                    break;
                case StartAction.TapeShelf: TurnShelf(it.Index == 1); break;
                case StartAction.Reel:
                    if (it.Index == ChosenReel) return AskReel();
                    ChooseReel(it.Index);
                    break;
                case StartAction.ReelPage:
                {
                    int pages = (Reels.Count + ReelRows - 1) / ReelRows;
                    ChooseReel((ChosenReel / ReelRows + it.Index + pages) % pages * ReelRows);
                    break;
                }
                case StartAction.Analyse: return AskReel();
                case StartAction.Accept: return AcceptReel();
                case StartAction.Refuse: ReelEnds(); break;
                case StartAction.StopReel: ReelEnds(); return StartOrder.StopReel;
                case StartAction.PlayTape: PlayTape(); break;
                case StartAction.StopTape: Playing = false; Layout(); break;
                case StartAction.PauseTape: Paused = !Paused; Layout(); break;
                case StartAction.SkipTape: SkipShot(it.Index); break;
                case StartAction.Training: return StartOrder.Training;
                case StartAction.Headset: return StartOrder.Headset;
                case StartAction.Keyboard: return StartOrder.Keyboard;
                case StartAction.Update: return StartOrder.Update;
                case StartAction.OpenSettings: Go(StartPage.Settings); break;
                case StartAction.OpenUpdate: Go(StartPage.Update); break;
                case StartAction.OpenQuit: Go(StartPage.Quit); break;
                case StartAction.MakeIcon: return StartOrder.MakeIcon;
                case StartAction.OpenControls:
                    if (Touch) return StartOrder.TouchKeys; // au doigt : les boutons se déplacent, sur l'image elle-même
                    Go(StartPage.Controls);
                    break;
                case StartAction.Bind:
                    Listening = it.Index;
                    _warned = false;
                    Layout();
                    break;
                case StartAction.ResetKeys:
                    _warned = false;
                    Listening = -1;
                    return StartOrder.ResetKeys;
                case StartAction.Quality: return Adjust(new MenuChoices(Choices.Volume, Choices.Mouse, it.Index, Choices.Window, Choices.Steady, Choices.Film, Choices.Ears, Choices.Words));
                case StartAction.Screen: return Adjust(new MenuChoices(Choices.Volume, Choices.Mouse, Choices.Quality, it.Index == 1, Choices.Steady, Choices.Film, Choices.Ears, Choices.Words));
                case StartAction.Steady: return Adjust(new MenuChoices(Choices.Volume, Choices.Mouse, Choices.Quality, Choices.Window, it.Index == 1, Choices.Film, Choices.Ears, Choices.Words));
                case StartAction.Film: return Adjust(new MenuChoices(Choices.Volume, Choices.Mouse, Choices.Quality, Choices.Window, Choices.Steady, it.Index == 1, Choices.Ears, Choices.Words));
                case StartAction.Immersion:
                    Immersion = SessionRules.Clamp(SettingId.Immersion, it.Index);
                    Layout();
                    return StartOrder.Settings;
                case StartAction.Opposition: // « Aucun » : pas de manche possible
                    var who = (Opposition)it.Index;
                    bool keeps = who != Opposition.Range && MatchModes.Fit(Setup.Mode, who) == who;
                    Change(Setup.With(who, mode: keeps ? Setup.Mode : MatchMode.Free));
                    break;
                case StartAction.Places: Change(Setup.With(places: Setup.Places + it.Index)); break;
                case StartAction.Access: Change(Setup.With(access: (MatchAccess)it.Index)); break;
                case StartAction.Map: // au stand : pas de manche
                    Change(Setup.With(map: (MatchMap)it.Index, mode: it.Index == (int)MatchMap.Range ? MatchMode.Free : Setup.Mode));
                    break;
                case StartAction.Mode: Change(Setup.With(mode: (MatchMode)it.Index)); break;
                case StartAction.BotLevel: Change(Setup.With(level: (BotLevel)it.Index)); break;
                case StartAction.Returns: Change(Setup.With(returns: Setup.Returns + it.Index)); break;
                case StartAction.Launch: return StartOrder.Host;
                case StartAction.Key: Type(RadioKeys.Signs[it.Index].ToString()); break; // celles qui ne sont dans aucun code n'écrivent rien
                case StartAction.Erase: Erase(); break;
                case StartAction.Paste: return StartOrder.Paste;
                case StartAction.Join: return StartOrder.Join;
                case StartAction.Cancel when Page == StartPage.Join: // l'appel s'arrête, le code reste
                    Tune(RadioState.Typing);
                    return StartOrder.Cancel;
                case StartAction.Cancel:
                    Go(_terminal ? StartPage.Update : StartPage.Home);
                    return StartOrder.Cancel;
            }
            return StartOrder.None;
        }

        /// <summary>Choix suivant ; après le dernier, le premier.</summary>
        static int Turn(SettingId id, int now, int step)
        {
            int next = SessionRules.Clamp(id, now + step);
            return next != now ? next : SessionRules.Clamp(id, step > 0 ? 0 : 99);
        }

        StartOrder Adjust(MenuChoices c)
        {
            Remember(c);
            return StartOrder.Settings;
        }

        void Change(MatchSetup setup)
        {
            Setup = setup;
            Layout();
        }

        // ---------- Mise en page ----------

        void Words(string s, float x, float y, float w, float font) =>
            _items.Add(new StartItem(StartAction.None, 0, s, new Vector2(x, y), new Vector2(w, 0.1f), false, true, font));

        void Button(StartAction a, string s, float x, float y, float w, float h = 0.11f, float font = 0.55f, int index = 0,
            bool selected = false, bool enabled = true) =>
            _items.Add(new StartItem(a, index, s, new Vector2(x, y), new Vector2(w, h), selected, enabled, font));

        void Layout()
        {
            Version++;
            _items.Clear();
            switch (Page)
            {
                case StartPage.Gate:
                    Line(StartAction.Headset, "Jouer au casque", 0.12f, enabled: Headset != null);
                    Note(Headset == null ? "aucun logiciel de casque sur ce PC"
                        : Countdown > 0 ? $"{Headset} : démarrage dans {Countdown}…" : $"{Headset} trouvé : allume et mets ton casque", 0.02f);
                    Line(StartAction.Keyboard, "Clavier et souris", -0.12f);
                    Line(StartAction.Quit, "Quitter", -0.40f, 0.10f, 0.5f);
                    break;
                case StartPage.Home:
                    // Une ligne chacun : cinq grandes, quatre petites (maquette de l'accueil).
                    float y = 0.165f;
                    void Row(StartAction action, string label, bool selected = false)
                    {
                        Button(action, label, _middle, y, 1.1f, 0.087f, 0.70f, selected: selected);
                        y -= 0.0895f;
                    }
                    Row(StartAction.OpenCreate, "Créer une partie");
                    Row(StartAction.OpenJoin, "Rejoindre");
                    Row(StartAction.Range, "Stand de tir");
                    if (!InHeadset) Row(StartAction.Training, "Entraînement", Newcomer);
                    Button(StartAction.Shop, "Magasin", _middle, y, 1.1f, 0.087f, 0.70f, ShopPages.Length - 1);
                    y -= 0.0835f;
                    Button(StartAction.Camp, "Camp : " + Camps.Names[Camp], _middle, y, 1.1f, 0.070f, 0.46f);
                    Button(StartAction.OpenSettings, "Réglages", _middle, y - 0.071f, 1.1f, 0.070f, 0.46f);
                    Button(StartAction.OpenUpdate, Update == null ? "Mise à jour" : "Mise à jour prête : " + Update, _middle, y - 0.142f, 1.1f, 0.070f, 0.46f, selected: Update != null);
                    Button(StartAction.OpenQuit, "Quitter", _middle, y - 0.213f, 1.1f, 0.070f, 0.46f);
                    break;
                case StartPage.Busy when _terminal: case StartPage.Message when _terminal: case StartPage.Update when _terminal: LayoutTerminal(); break;
                case StartPage.Update:
                    Note(Update == null ? "Mise à jour" : "La version " + Update + " est prête", 0.14f, 0.7f);
                    Note("Version installée : " + Installed, 0.03f, 0.45f);
                    Line(StartAction.Update, Update == null ? "Chercher" : "Installer", -0.13f);
                    Line(StartAction.Back, "Retour", -0.30f, 0.10f, 0.5f);
                    break;
                case StartPage.Quit when !InHeadset: // peint au pochoir sur la porte
                    void Painted(StartAction a, string s, float at)
                    {
                        var p = TerminalPage.Point(788f, at);
                        Button(a, s, p.x, p.y, 776f * TerminalPage.Pixel, 150f * TerminalPage.Pixel);
                    }
                    Painted(StartAction.Quit, "Quitter", 425f);
                    Painted(StartAction.Back, "Rester", 600f);
                    break;
                case StartPage.Quit:
                    Note("Quitter le jeu ?", 0.14f, 0.7f);
                    Line(StartAction.Quit, "Quitter", -0.06f);
                    Line(StartAction.Back, "Rester", -0.23f);
                    break;
                case StartPage.Icon:
                    Note("Ajouter une icône VRFPS\nsur le bureau ?", 0.14f, 0.55f);
                    Line(StartAction.MakeIcon, "Oui", -0.06f);
                    Line(StartAction.Back, "Non", -0.23f);
                    break;
                case StartPage.Create: LayoutCreate(); break;
                case StartPage.Mirror: case StartPage.Bench: case StartPage.Counter: LayoutShop(); break;
                case StartPage.Join: LayoutJoin(); break;
                case StartPage.Settings: LayoutSettings(); break;
                case StartPage.Controls: LayoutControls(); break;
                case StartPage.Tapes: LayoutTapes(); break;
                case StartPage.Busy:
                    Note(Text, 0.10f, 0.6f);
                    Line(StartAction.Cancel, "Annuler", -0.30f, 0.10f, 0.5f);
                    break;
                default:
                    Note(Text, 0.06f, 0.55f);
                    Line(StartAction.Back, "Retour", -0.30f, 0.10f, 0.5f);
                    break;
            }
        }

        /// <summary>Écran du poste de liaison : en-tête, titre, texte ou barres, puis les choix l'un sous l'autre.</summary>
        void LayoutTerminal()
        {
            void Say(string s, float left, float y, float pixels, bool awake = true)
            {
                var p = TerminalPage.Point(left, y);
                float wide = (TerminalPage.Left + TerminalPage.Wide - left) * TerminalPage.Pixel;
                _items.Add(new StartItem(StartAction.None, 0, s, new Vector2(p.x + wide * 0.5f, p.y), new Vector2(wide, pixels * TerminalPage.Pixel), false, awake, TerminalPage.Font(pixels)));
            }
            float y = 178f;
            string installed = "VERSION INSTALLÉE : " + Installed;
            Say("POSTE DE LIAISON", TerminalPage.Left, y, TerminalPage.Small);
            Say(installed, TerminalPage.Left + TerminalPage.Wide - installed.Length * TerminalPage.Small * 0.4f, y, TerminalPage.Small);
            string heading = Heading, body = Text;
            if (Page == StartPage.Update)
                (heading, body) = Update == null ? ("Mise à jour", "Le poste écoute. Rien n'est reçu sans ton accord.") : ("La version " + Update + " est prête", "Seul ce qui a changé depuis ta version est reçu.");
            if (Receiving) heading += $"   {Mathf.FloorToInt(Part * 100f)} %";
            Say(heading.ToUpperInvariant(), TerminalPage.Left, Receiving ? 278f : 300f, TerminalPage.Big);
            y = 744f;
            if (Receiving)
                for (int b = 0; b < TerminalPage.Blocks; b++)
                {
                    int full = TerminalPage.Filled(b, Part);
                    Say("BLOC " + (b + 1), TerminalPage.Left, TerminalPage.BarY(b), TerminalPage.Small, Part * TerminalPage.Blocks >= b);
                    if (full == TerminalPage.Cells) Say(Bytes > 0 ? "reçu" : "fait", 1016f, TerminalPage.BarY(b), TerminalPage.Small);
                    else if (full > 0 && Bytes > 0) Say(UpdateRules.Megabytes((long)(Bytes * (double)Part)), 1016f, TerminalPage.BarY(b), TerminalPage.Small);
                }
            else
            {
                y = 391f;
                foreach (var line in TerminalPage.Wrap(body)) { Say(line, TerminalPage.Left, y, TerminalPage.Small); y += TerminalPage.Step; }
                y = Mathf.Min(y + 62f, 672f); // les deux choix restent sur l'écran
            }
            void Choice(StartAction a, string s)
            {
                var p = TerminalPage.Point(281f + TerminalPage.KeyWide * 0.5f, y);
                Button(a, s, p.x, p.y, TerminalPage.KeyWide * TerminalPage.Pixel, TerminalPage.KeyHigh * TerminalPage.Pixel, TerminalPage.Font(TerminalPage.Key));
                y += TerminalPage.KeyHigh;
            }
            if (Page == StartPage.Busy) { Choice(StartAction.Cancel, "Annuler"); return; }
            if (Page == StartPage.Update || _again) Choice(StartAction.Update, Update != null ? "Installer" : Page == StartPage.Update ? "Chercher" : "Réessayer");
            Choice(StartAction.Back, "Retour");
        }

        /// <summary>Ligne du menu d'accueil, sur la gauche du panneau.</summary>
        void Line(StartAction a, string s, float y, float h = 0.13f, float font = 0.85f, bool enabled = true) =>
            Button(a, s, _middle, y, 1.1f, h, font, enabled: enabled);

        void Note(string s, float y, float font = 0.36f) => Words(s, _middle, y, 1.04f, font);

        /// <summary>Taille d'une photo de carte, légende comprise.</summary>
        public static readonly Vector2 PhotoSize = new Vector2(0.266f, 0.237f);
        /// <summary>Milieu de la photo de cette carte (m, sans sa légende), et sa taille ; la vraie photo est punaisée là (HideoutBuilder).</summary>
        public static Vector2 PhotoAt(int map) => new Vector2(-0.683f + map * 0.2727f, 0.4018f);
        public static readonly Vector2 PrintSize = new Vector2(0.262f, 0.176f);

        /// <summary>Tenue : les trois pièces d'abord (<see cref="OutfitPiece"/>), puis le camp et la silhouette.</summary>
        public const int DressCamp = 3, DressFigure = 4;

        /// <summary>Magasin : tout en bas, les trois endroits et le retour ; devant la glace, la tenue sur le côté.</summary>
        void LayoutShop()
        {
            const float low = -0.475f, h = 0.078f;
            for (int i = 0; i < ShopPages.Length; i++)
                Button(StartAction.Shop, ShopNames[i], -0.555f + i * 0.37f, low, 0.35f, h, 0.46f, i, Page == ShopPages[i], Page != ShopPages[i]);
            Button(StartAction.Back, "Retour", 0.555f, low, 0.35f, h, 0.46f);
            if (Page != StartPage.Mirror) return;
            const float x = 0.17f; // sur le mur, entre la glace et la trappe
            void Row(string words, int index, float y) => Button(StartAction.Dress, words, x, y, 0.55f, 0.095f, 0.40f, index);
            Row("Camp : " + Camps.Names[Camp], DressCamp, 0.26f);
            for (int i = 0; i < Wardrobe.Pieces; i++) Row(Wardrobe.PieceNames[i] + " : " + Wardrobe.Name(Outfit, (OutfitPiece)i), i, 0.13f - i * 0.115f);
            Row(SessionRules.Label(SettingId.Figure) + " : " + SessionRules.Format(SettingId.Figure, Figure), DressFigure, -0.23f);
        }

        /// <summary>Mots tapés à la file sur la carte, chacun à la largeur de son texte ; celui qui est choisi est entouré.</summary>
        void InLine(StartAction action, float x, float y, int chosen, float font, float air, params (string name, int index)[] all)
        {
            foreach (var (name, index) in all)
            {
                float w = name.Length * 0.06f * font + air;
                Button(action, name, x + w / 2f, y, w, 0.082f, font, index, index == chosen);
                x += w;
            }
        }

        /// <summary>Sur la carte de la table (docs/preparation/maquettes/creer-partie.html) : mots tapés, sans cadre, et la place du tampon.</summary>
        void LayoutCreate()
        {
            const float font = 0.38f, h = 0.082f, titles = -0.6565f, column = -0.332f, step = 0.3338f, left = -0.50f;
            for (int i = 0; i < 6; i++)
                Button(StartAction.Map, MatchRules.Name((MatchMap)i), PhotoAt(i).x, 0.373f, PhotoSize.x, PhotoSize.y, 0.348f, i, (int)Setup.Map == i);
            Words("Adversaires", titles, 0.193f, 0.34f, font);
            if (Setup.Mode == MatchMode.Free)
                InLine(StartAction.Opposition, left, 0.193f, (int)Setup.Opposition, 0.355f, 0.052f, (MatchRules.Name((Opposition)0), 0), (MatchRules.Name((Opposition)1), 1), (MatchRules.Name((Opposition)2), 2), (MatchRules.Name((Opposition)3), 3));
            else if (Setup.Mode == MatchMode.Survival) Words("les bots, par vagues", -0.24f, 0.193f, 0.6f, 0.36f);
            else // Qui se bat contre qui vient du mode ; reste à dire si des bots complètent.
                InLine(StartAction.Opposition, left, 0.193f, (int)Setup.Opposition, font, 0.057f, ("Joueurs et bots", (int)Opposition.PlayersAndBots), ("Joueurs seuls", (int)Opposition.PlayersOnly));
            Words("Mode", titles, 0.0965f, 0.34f, font);
            for (int i = 0; i < MatchModes.Count; i++)
            {
                string name = MatchModes.Name((MatchMode)i);
                Button(StartAction.Mode, name, column + i % 4 * step, 0.0965f - i / 4 * 0.0885f, name.Length * 0.06f * font + 0.057f, h, font, i, (int)Setup.Mode == i);
            }
            Words(MatchModes.Goal(Setup.Mode), 0f, -0.075f, 1.7f, 0.316f);
            const float places = -0.172f, sign = 0.54f;
            Words("Places", titles, places, 0.34f, font);
            Button(StartAction.Places, "–", -0.441f, places, 0.089f, h, sign, -1, enabled: Setup.Places > MatchRules.MinPlaces);
            Words(Setup.Places.ToString(), -0.3465f, places, 0.12f, 0.60f);
            Button(StartAction.Places, "+", -0.252f, places, 0.089f, h, sign, 1, enabled: Setup.Places < MatchRules.MaxPlaces);
            if (Setup.Mode == MatchMode.LastStanding)
            {
                Words("Retours", -0.085f, places, 0.24f, font);
                Button(StartAction.Returns, "–", 0.075f, places, 0.089f, h, sign, -1, enabled: Setup.Returns > 0);
                Words(Setup.Returns.ToString(), 0.155f, places, 0.08f, 0.60f);
                Button(StartAction.Returns, "+", 0.235f, places, 0.089f, h, sign, 1, enabled: Setup.Returns < MatchModes.MaxReturns);
            }
            if (MatchRules.FillsWithBots(Setup.Opposition))
            {
                Words("Bots", titles, -0.2665f, 0.34f, font);
                for (int i = 0; i < SessionRules.LevelNames.Length; i++)
                {
                    string name = SessionRules.LevelNames[i];
                    Button(StartAction.BotLevel, name, -0.386f + i * 0.253f, -0.2665f, name.Length * 0.06f * font + 0.057f, h, font, i, (int)Setup.Level == i);
                }
            }
            Words("Ouverte à", titles, -0.361f, 0.34f, font);
            InLine(StartAction.Access, left, -0.361f, (int)Setup.Access, font, 0.057f, (MatchRules.Name((MatchAccess)0), 0), (MatchRules.Name((MatchAccess)1), 1), (MatchRules.Name((MatchAccess)2), 2));
            if (Setup.Access != MatchAccess.Solo)
                Words("Le code à donner s'affiche dans la partie (menu, page Partie)", -0.10f, -0.470f, 0.72f, 0.27f);
            Button(StartAction.Back, "‹ Retour", -0.668f, -0.481f, 0.30f, 0.090f, 0.427f);
            Button(StartAction.Launch, "Lancer la partie", LaunchAt.x, LaunchAt.y, 0.4746f, 0.3820f, 0.427f);
        }

        /// <summary>Milieu de la place du tampon.</summary>
        public static readonly Vector2 LaunchAt = new Vector2(0.571f, -0.3386f);

        /// <summary>Réglages du tableau (<see cref="BoardPanel"/>) : curseurs, voyants et leviers modelés à ces places ; seules les valeurs des curseurs sont des textes.</summary>
        void LayoutSettings()
        {
            void At(StartAction a, string label, float x, float y, float w, float h, int index, bool selected = false, bool enabled = true)
            {
                var p = BoardPanel.Point(x, y);
                Button(a, label, p.x, p.y, w * BoardPanel.Pixel, h * BoardPanel.Pixel, 0.42f, index, selected, enabled);
            }
            var rows = BoardPanel.Rows(InHeadset, Touch);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                float y = BoardPanel.RowY(i, rows.Length), high = rows.Length < 5 ? 92f : 62f;
                if (BoardPanel.IsSlider(row))
                {
                    bool volume = row == BoardRow.Volume;
                    At(volume ? StartAction.Volume : StartAction.Mouse, "", 923f, y, 566f, high, 0);
                    var p = BoardPanel.Point(BoardPanel.Readout, y + 1f);
                    Words(volume ? Choices.Volume * 10 + " %" : Choices.Mouse.ToString(), p.x, p.y, 0.15f, 0.617f);
                    continue;
                }
                var names = BoardPanel.ChoicesOf(row);
                int now = Chosen(row);
                if (names.Length == 3)
                {
                    for (int k = 0; k < 3; k++) At(row == BoardRow.Image ? StartAction.Quality : StartAction.Immersion, names[k], 751f + k * 218f, y, 210f, high, k, now == k);
                    continue;
                }
                for (int k = 0; k < 2; k++)
                {
                    var (action, index) = SideOf(row, k);
                    bool can = action != StartAction.Headset || Headset != null || InHeadset;
                    At(action, names[k], k == 0 ? 771f : 1167f, y, 250f, high, index, now == k, can);
                    if (now == k) continue;
                    At(action, "", BoardPanel.Lever, y, 138f, high, index, false, can); // le levier : vers l'autre côté
                }
            }
            var feet = BoardPanel.Feet(InHeadset, Touch, CanMakeIcon);
            foreach (var (action, word, x) in feet) At(action, char.ToUpper(word[0]) + word.Substring(1).ToLower(), x, 741f, BoardPanel.FootWide(feet.Count), 74f, 0);
        }

        /// <summary>Choix en place sur cette ligne, compté de gauche à droite.</summary>
        public int Chosen(BoardRow row) => row switch
        {
            BoardRow.Image => Choices.Quality, BoardRow.Immersion => Immersion, BoardRow.Screen => Choices.Window ? 1 : 0,
            BoardRow.Steady => Choices.Steady ? 1 : 0, BoardRow.Film => Choices.Film ? 0 : 1, _ => InHeadset ? 0 : 1,
        };

        /// <summary>Bouton d'un côté d'une ligne à levier.</summary>
        public static (StartAction, int) SideOf(BoardRow row, int side) => row switch
        {
            BoardRow.Screen => (StartAction.Screen, side), BoardRow.Steady => (StartAction.Steady, side), BoardRow.Film => (StartAction.Film, 1 - side),
            _ => (side == 0 ? StartAction.Headset : StartAction.Keyboard, 0),
        };

        /// <summary>Le curseur touché suit le doigt, la souris ou le rayon : x en unités de page. None si rien ne change.</summary>
        public StartOrder Slide(StartAction slider, float x)
        {
            float part = (x / BoardPanel.Pixel + BoardPanel.MiddleX - BoardPanel.TrackLeft) / BoardPanel.TrackWide;
            return slider == StartAction.Mouse ? SetSlider(slider, Mathf.RoundToInt(part * MenuChoices.MaxMouse)) : SetSlider(slider, Mathf.RoundToInt(part * MenuChoices.MaxVolume));
        }

        /// <summary>Un cran de plus ou de moins : molette et flèches.</summary>
        public StartOrder Nudge(StartAction slider, int step) => SetSlider(slider, (slider == StartAction.Mouse ? Choices.Mouse : Choices.Volume) + step);

        StartOrder SetSlider(StartAction slider, int value)
        {
            if (Page != StartPage.Settings || slider != StartAction.Volume && slider != StartAction.Mouse) return StartOrder.None;
            bool mouse = slider == StartAction.Mouse;
            var c = new MenuChoices(mouse ? Choices.Volume : value, mouse ? value : Choices.Mouse, Choices.Quality, Choices.Window, Choices.Steady, Choices.Film, Choices.Ears, Choices.Words);
            return c.Equals(Choices) ? StartOrder.None : Adjust(c);
        }

        /// <summary>Feuille tapée à la machine : une ligne par commande, sur deux colonnes ; toute la ligne se touche pour changer sa touche.</summary>
        void LayoutControls()
        {
            void Write(string s, float x, float y, float wide, float pixels, SheetText style)
            {
                var p = SheetPage.Point(style == SheetText.Left || style == SheetText.Sign ? x + wide * 0.5f : x, y);
                _items.Add(new StartItem(StartAction.None, (int)style, s, p, new Vector2(wide, pixels) * SheetPage.Pixel, false, true, SheetPage.Font(pixels)));
            }
            Write("TOUCHES", 792f, 147f, 600f, 40f, SheetText.Center);
            if (Listening >= 0) Write("Appuie sur une touche ou un bouton de souris (Échap : garder)", 792f, 180f, 1000f, 18f, SheetText.Center);
            string trouble = null;
            for (int i = 0; i < KeyChoices.Count; i++)
            {
                var line = SheetPage.Line(i);
                Write(KeyChoices.Names[i], line.x, line.y, SheetPage.NameWide, 21.5f, SheetText.Left);
                var (clash, with) = ClashOf(i);
                if (clash != KeyClash.None) Write(clash == KeyClash.Bad ? "!" : "=", line.x + 486f, line.y, 30f, 23f, SheetText.Sign);
                if (clash == KeyClash.Bad) trouble ??= KeyChoices.Names[i] + " + " + KeyChoices.Names[(int)with].ToLowerInvariant() + " : " + KeySharing.Why((GameKey)i, with);
                var at = SheetPage.Point(line.x + SheetPage.LineWide * 0.5f, line.y);
                Button(StartAction.Bind, KeyName(i), at.x, at.y, SheetPage.LineWide * SheetPage.Pixel, SheetPage.LineHigh * SheetPage.Pixel, SheetPage.Font(20.5f), i, Listening == i);
            }
            if (_warned) trouble = "Des commandes se gênent encore. « Retour » encore une fois : garder ainsi.";
            if (trouble != null) Write(trouble, 792f, 732f, 1040f, 16.5f, SheetText.Warn);
            for (int i = 0; i < 2; i++)
            {
                var at = SheetPage.Legend(i);
                Write(i == 0 ? "=" : "!", at.x - 6f, at.y, 20f, 18f, SheetText.Left);
                Write(i == 0 ? "même touche, sans gêne" : "même touche, elles se gênent", 324f, at.y, 420f, 16f, SheetText.Left);
            }
            void Low(StartAction a, string s, float left)
            {
                var p = SheetPage.Point(left + 125f, 768f);
                Button(a, s, p.x, p.y, 250f * SheetPage.Pixel, 40f * SheetPage.Pixel, SheetPage.Font(20f));
            }
            Low(StartAction.Back, "RETOUR", 764f);
            Low(StartAction.ResetKeys, "Remettre d'origine", 1034f);
        }

        /// <summary>Cette commande partage-t-elle sa touche, avec laquelle, et se gênent-elles ?</summary>
        public (KeyClash clash, GameKey with) ClashOf(int key) => KeySharing.Of((GameKey)key, KeyCode, PushToTalk);

        bool Clashing()
        {
            for (int i = 0; i < KeyChoices.Count; i++) if (ClashOf(i).clash == KeyClash.Bad) return true;
            return false;
        }

        /// <summary>Tout tient dans l'appareil : touches modelées à ces places, code en segments (<see cref="RadioKeys"/>) ; seule la ligne sous le code est un texte.</summary>
        void LayoutJoin()
        {
            bool free = Radio != RadioState.Calling && Radio != RadioState.Linked;
            var line = Radio switch { RadioState.Calling => "APPEL", RadioState.Linked => "RELIÉ", RadioState.Failed => Text.ToUpperInvariant(), _ => "CODE DE LA PARTIE" };
            var at = RadioKeys.Point(788f, 279f);
            Words(line, at.x, at.y, 0.82f, Radio == RadioState.Failed ? 0.31f : 0.237f); // la raison d'un échec se lit aussi au téléphone
            void Key(int key, StartAction action, string label, bool enabled)
            {
                Vector2 p = RadioKeys.CenterOf(key), size = RadioKeys.SizeOf(key);
                Button(action, label, p.x, p.y, size.x, size.y, 0.5f, action == StartAction.Key ? key : 0, enabled: enabled);
            }
            for (int i = 0; i < RadioKeys.Signs.Length; i++) Key(i, StartAction.Key, RadioKeys.Signs[i].ToString(), free);
            Key(RadioKeys.Erase, StartAction.Erase, "Effacer", free);
            Key(RadioKeys.Back, free ? StartAction.Back : StartAction.Cancel, "Retour", Radio != RadioState.Linked);
            Key(RadioKeys.Paste, StartAction.Paste, "Coller", free);
            Key(RadioKeys.Join, StartAction.Join, "Rejoindre", free && JoinCode.IsComplete(Code));
        }
    }
}
