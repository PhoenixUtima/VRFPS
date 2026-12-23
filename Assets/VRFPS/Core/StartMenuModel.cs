using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum StartPage : byte { Home, Create, Join, Busy, Message }

    /// <summary>Ce que fait un élément touché ; None : simple texte.</summary>
    public enum StartAction : byte { None, Range, OpenCreate, OpenJoin, Quit, Back, Map, Opposition, Places, Access, Launch, Key, Erase, Paste, Join, Cancel, Mode, Returns }

    /// <summary>Ce que le menu demande au jeu après un appui.</summary>
    public enum StartOrder : byte { None, Host, Join, Quit, Cancel, Paste }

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
        const int KeysPerRow = 8;
        const float LabelX = -0.65f, KeyX = -0.63f, KeyY = 0.16f, KeyStepX = 0.18f, KeyStepY = 0.125f;

        readonly List<StartItem> _items = new List<StartItem>();

        public StartPage Page { get; private set; }
        public MatchSetup Setup { get; private set; } = new MatchSetup(Opposition.PlayersAndBots, MatchRules.MaxPlaces, MatchAccess.Solo, MatchMap.AnyCity);
        public string Code { get; private set; } = "";
        public string Text { get; private set; } = "";
        /// <summary>Change à chaque fois que l'affichage est à refaire.</summary>
        public int Version { get; private set; }
        public IReadOnlyList<StartItem> Items => _items;

        public StartMenuModel() => Go(StartPage.Home);

        void Go(StartPage page)
        {
            Page = page;
            Layout();
        }

        public void ShowBusy(string text) { Text = text; Go(StartPage.Busy); }
        public void ShowMessage(string text) { Text = text; Go(StartPage.Message); }

        /// <summary>Lettre du clavier, ou texte collé : complète le code (page Rejoindre seulement).</summary>
        public void Type(string text)
        {
            if (Page != StartPage.Join) return;
            var whole = JoinCode.Clean(text);
            Code = whole.Length == JoinCode.Length ? whole : JoinCode.Clean(Code + text);
            Layout();
        }

        public void Erase()
        {
            if (Page != StartPage.Join || Code.Length == 0) return;
            Code = Code.Substring(0, Code.Length - 1);
            Layout();
        }

        /// <summary>Touche Entrée : rejoint si le code est entier.</summary>
        public StartOrder Enter() => Page == StartPage.Join && JoinCode.IsComplete(Code) ? StartOrder.Join : StartOrder.None;

        /// <summary>Bouton sous ce point du panneau, ou −1.</summary>
        public int IndexAt(Vector2 point)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Button && _items[i].Contains(point)) return i;
            return -1;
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
                case StartAction.Back: Go(StartPage.Home); break;
                case StartAction.Quit: return StartOrder.Quit;
                case StartAction.Opposition: // « Aucun » : pas de manche possible ; la survie n'a que des bots en face
                    var who = (Opposition)it.Index;
                    bool keeps = who != Opposition.Range && (Setup.Mode != MatchMode.Survival || who == Opposition.PlayersVsBots);
                    Change(Setup.With(who, mode: keeps ? Setup.Mode : MatchMode.Free));
                    break;
                case StartAction.Places: Change(Setup.With(places: Setup.Places + it.Index)); break;
                case StartAction.Access: Change(Setup.With(access: (MatchAccess)it.Index)); break;
                case StartAction.Map: // au stand : pas de manche
                    Change(Setup.With(map: (MatchMap)it.Index, mode: it.Index == (int)MatchMap.Range ? MatchMode.Free : Setup.Mode));
                    break;
                case StartAction.Mode: Change(Setup.With(mode: (MatchMode)it.Index)); break;
                case StartAction.Returns: Change(Setup.With(returns: Setup.Returns + it.Index)); break;
                case StartAction.Launch: return StartOrder.Host;
                case StartAction.Key: Type(JoinCode.Alphabet[it.Index].ToString()); break;
                case StartAction.Erase: Erase(); break;
                case StartAction.Paste: return StartOrder.Paste;
                case StartAction.Join: return StartOrder.Join;
                case StartAction.Cancel:
                    Go(StartPage.Home);
                    return StartOrder.Cancel;
            }
            return StartOrder.None;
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
                case StartPage.Home:
                    Words("VRFPS", 0f, 0.40f, 1.6f, 1.3f);
                    Button(StartAction.Range, "Stand de tir", 0f, 0.20f, 0.9f, 0.14f, 0.75f);
                    Button(StartAction.OpenCreate, "Créer une partie", 0f, 0.03f, 0.9f, 0.14f, 0.75f);
                    Button(StartAction.OpenJoin, "Rejoindre", 0f, -0.14f, 0.9f, 0.14f, 0.75f);
                    Button(StartAction.Quit, "Quitter", 0f, -0.36f, 0.5f);
                    break;
                case StartPage.Create: LayoutCreate(); break;
                case StartPage.Join: LayoutJoin(); break;
                case StartPage.Busy:
                    Words(Text, 0f, 0.1f, 1.5f, 0.6f);
                    Button(StartAction.Cancel, "Annuler", 0f, -0.36f, 0.5f);
                    break;
                default:
                    Words(Text, 0f, 0.1f, 1.5f, 0.6f);
                    Button(StartAction.Back, "Retour", 0f, -0.36f, 0.5f);
                    break;
            }
        }

        void LayoutCreate()
        {
            const float h = 0.095f;
            Words("Créer une partie", 0f, 0.465f, 1.6f, 0.65f);
            Words("Carte", LabelX, 0.36f, 0.3f, 0.45f);
            for (int i = 0; i < 6; i++)
                Button(StartAction.Map, MatchRules.Name((MatchMap)i), -0.385f + i * 0.222f, 0.36f, 0.21f, h, 0.4f, i, (int)Setup.Map == i);
            Words("Adversaires", LabelX, 0.255f, 0.3f, 0.45f);
            for (int i = 0; i < 4; i++)
                Button(StartAction.Opposition, MatchRules.Name((Opposition)i), -0.33f + i * 0.33f, 0.255f, 0.31f, h, 0.42f, i, (int)Setup.Opposition == i);
            Words("Mode", LabelX, 0.15f, 0.3f, 0.45f);
            for (int i = 0; i < MatchModes.Count; i++)
                Button(StartAction.Mode, MatchModes.Name((MatchMode)i), -0.33f + i % 4 * 0.33f, 0.15f - i / 4 * 0.105f, 0.31f, h, 0.42f, i, (int)Setup.Mode == i);
            Words(MatchModes.Goal(Setup.Mode), 0f, -0.04f, 1.6f, 0.38f);
            Words("Places", LabelX, -0.125f, 0.3f, 0.45f);
            Button(StartAction.Places, "-", -0.43f, -0.125f, 0.11f, h, 0.7f, -1, enabled: Setup.Places > MatchRules.MinPlaces);
            Words(Setup.Places.ToString(), -0.30f, -0.125f, 0.14f, 0.65f);
            Button(StartAction.Places, "+", -0.17f, -0.125f, 0.11f, h, 0.7f, 1, enabled: Setup.Places < MatchRules.MaxPlaces);
            if (Setup.Mode == MatchMode.LastStanding)
            {
                Words("Retours", 0.17f, -0.125f, 0.3f, 0.45f);
                Button(StartAction.Returns, "-", 0.38f, -0.125f, 0.11f, h, 0.7f, -1, enabled: Setup.Returns > 0);
                Words(Setup.Returns.ToString(), 0.51f, -0.125f, 0.14f, 0.65f);
                Button(StartAction.Returns, "+", 0.64f, -0.125f, 0.11f, h, 0.7f, 1, enabled: Setup.Returns < MatchModes.MaxReturns);
            }
            else Words(MatchRules.FillsWithBots(Setup.Opposition) ? "les places vides sont des bots" : "sans bots", 0.35f, -0.125f, 0.9f, 0.4f);
            Words("Ouverte à", LabelX, -0.23f, 0.3f, 0.45f);
            for (int i = 0; i < 3; i++)
                Button(StartAction.Access, MatchRules.Name((MatchAccess)i), -0.28f + i * 0.43f, -0.23f, 0.41f, h, 0.45f, i, (int)Setup.Access == i);
            if (Setup.Access != MatchAccess.Solo)
                Words("Le code à donner s'affiche dans la partie (menu, page Partie)", 0f, -0.32f, 1.6f, 0.38f);
            Button(StartAction.Back, "Retour", -0.45f, -0.44f, 0.5f);
            Button(StartAction.Launch, "Lancer", 0.35f, -0.44f, 0.8f, 0.14f, 0.75f);
        }

        void LayoutJoin()
        {
            Words("Code de la partie", 0f, 0.45f, 1.6f, 0.5f);
            var code = Code.PadRight(JoinCode.Length, '_');
            Words(code.Substring(0, 3) + "  " + code.Substring(3), 0f, 0.32f, 1.4f, 1f);
            int n = JoinCode.Alphabet.Length;
            for (int i = 0; i < n; i++)
                Button(StartAction.Key, JoinCode.Alphabet[i].ToString(), KeyX + i % KeysPerRow * KeyStepX, KeyY - i / KeysPerRow * KeyStepY, 0.165f,
                    font: 0.6f, index: i, enabled: Code.Length < JoinCode.Length);
            Button(StartAction.Erase, "<", KeyX + n % KeysPerRow * KeyStepX, KeyY - n / KeysPerRow * KeyStepY, 0.165f, font: 0.6f, enabled: Code.Length > 0);
            Button(StartAction.Back, "Retour", -0.55f, -0.41f, 0.4f);
            Button(StartAction.Paste, "Coller", -0.1f, -0.41f, 0.4f);
            Button(StartAction.Join, "Rejoindre", 0.42f, -0.41f, 0.55f, 0.14f, 0.7f, enabled: JoinCode.IsComplete(Code));
        }
    }
}
