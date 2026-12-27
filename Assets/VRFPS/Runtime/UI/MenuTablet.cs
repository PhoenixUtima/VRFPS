using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Range;
using VRFPS.Session;

namespace VRFPS.UI
{
    /// <summary>
    /// Menu ≡ de la partie, façon caméscope : la liste des pages à gauche, leurs réglages à droite, la date et la pile en haut. Fixe dans le monde
    /// au casque, visé au laser ; à plat devant l'image au clavier et au téléphone (<see cref="FlatMenu"/>).
    /// Repère local : x à droite, y en haut, écran dans le plan z = 0, joueur du côté −z (avant = du joueur vers l'écran).
    /// </summary>
    public class MenuTablet : MonoBehaviour
    {
        public const float Width = 0.42f, Height = 0.24f;
        const int MaxRows = 8;
        // Au doigt, des lignes plus hautes : le téléphone n'en a jamais plus de sept.
        static float RowStep => TouchControls.Wanted ? 0.0215f : 0.0190f;
        const float RowTop = 0.057f, ListTop = 0.066f, ListStep = 0.0245f, ListX = -0.134f, ListWidth = 0.128f;
        const float FootY = -0.1045f, HintY = -0.0885f, TopY = 0.106f;
        const int KeyRows = (KeyChoices.Count + 1) / 2;
        const float KeysTop = 0.080f, KeysStep = 0.0109f;
        const float HoverDistance = 0.03f;
        /// <summary>Sur un écran : part de sa hauteur occupée, et décalage devant sa surface (m).</summary>
        const float DockFill = 0.96f, DockOffset = 0.006f;

        /// <summary>Part de la luminosité gardée en nuit noire (comme les textes du stand).</summary>
        const float NightScale = 0.4f;

        /// <summary>Pages, lignes et boutons ; <see cref="TabletMenuModel.CanEdit"/> réglé par le propriétaire.</summary>
        public TabletMenuModel Model { get; private set; } = new TabletMenuModel(false);
        /// <summary>Valeurs affichées (réglages de la partie, avec les réglages personnels du joueur).</summary>
        public Func<SessionValues> Values = () => SessionSettings.CurrentValues;
        /// <summary>Réglage personnel demandé (main forte) : à appliquer au joueur local.</summary>
        public event Action<SettingId, int> PersonalChanged;
        /// <summary>Partie en créatif (page « Armes »).</summary>
        public Func<bool> Creative = () => false;
        /// <summary>Ses armes au sol, lues à chaque rafraîchissement (lignes de la page « Armes »).</summary>
        public Func<IReadOnlyList<RecallRow>> Weapons = () => Array.Empty<RecallRow>();
        /// <summary>« Rappel » touché sur une ligne utilisable de la page « Armes » (rang de la ligne).</summary>
        public event Action<int> RecallPressed;
        /// <summary>« Recalibrer la taille » touché (page Joueur) : vrai si la taille a été remesurée.</summary>
        public Func<bool> RecalibratePressed;
        /// <summary>« Retour au menu » confirmé.</summary>
        public event Action LeavePressed;
        /// <summary>Une case de la liste vient de grésiller (petite vibration au casque).</summary>
        public event Action Crackled;
        /// <summary>Le code à donner, ou ce qui empêche d'ouvrir la partie.</summary>
        public Func<string> Status = () => "";
        /// <summary>Page « Armes » : distances relues à ce rythme (s) ; réglages de la machine aussi (F11 change la fenêtre).</summary>
        const float WeaponsRefresh = 0.25f;

        public bool IsOpen { get; private set; }
        /// <summary>La fenêtre grandit devant soi, dépasse à peine sa taille et se pose ; elle repart plus vite (s).</summary>
        public const float OpenSeconds = 0.45f, CloseSeconds = 0.22f;
        /// <summary>Tout ce qui se voit. Seul lui grandit ou saute : les boutons, eux, sont tout de suite à leur place.</summary>
        Transform _window;
        float _shownPart;
        public string HintText => _hint ? _hint.text : "";

        sealed class Hit
        {
            /// <summary>Se touche.</summary>
            public bool Live;
            public TabletButton Button;
            public Vector2 Center, Size;
            public Renderer Quad;
            public TextMeshPro Text;
            /// <summary>Case sans cadre, écrite comme sur la bande : la liste et le bas de l'image.</summary>
            public TapeText Tape;
        }

        readonly List<Hit> _hits = new List<Hit>();
        readonly List<Material> _owned = new List<Material>();
        readonly TextMeshPro[] _labels = new TextMeshPro[MaxRows], _values = new TextMeshPro[MaxRows];
        readonly GameObject[] _rowRoots = new GameObject[MaxRows];
        readonly List<Renderer> _marks = new List<Renderer>();
        readonly List<Color> _markColors = new List<Color>();
        /// <summary>Liste et réglages ; page des touches ; ce qui montre la case choisie.</summary>
        Transform _main, _keys, _chosen;
        TapeText _title, _date, _live, _goesOn, _keysTitle;
        readonly Renderer[] _cells = new Renderer[4];
        TextMeshPro _hint, _status;
        string _shownStatus = "";
        Material _material;
        SessionValues _shown;
        float _shownDarkness = -1f;
        bool _shownCanEdit, _shownCreative, _shownTape, _built;
        float _nextWeapons;
        MenuPage _shownPage;
        int _hover = -1, _bent = -1, _second = -1;
        bool _jumped;
        Renderer _back;
        TapeCrackle _crackle;

        public static MenuTablet Create(string name, Material material = null)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var t = go.AddComponent<MenuTablet>();
            t._material = material ? material : FallbackMaterial();
            return t;
        }

        static Material FallbackMaterial()
        {
            var s = Shader.Find("VRFPS/Panel");
            return s ? new Material(s) : null;
        }

        /// <summary>Écran où la tablette est affichée à la place de son contenu (écran des scores), ou null si elle flotte.</summary>
        public PointerScreen DockedOn { get; private set; }
        /// <summary>À plat devant l'image (clavier, téléphone) : jamais assombrie par la nuit, on clique dessus.</summary>
        public bool Flat;
        /// <summary>Sur le grand écran du poste de l'opérateur (<see cref="OperatorDesk"/>) : ni nuit, ni fond, l'image est derrière.</summary>
        public bool OnDesk;
        public Material Material => _material;
        /// <summary>Point visé au laser sur la tablette (affichée sur un écran), ou null : son bouton s'éclaire.</summary>
        public Vector3? LaserPoint;

        /// <summary>« Rendu caméra » : sans lui, ni franges, ni grésillement, ni saut.</summary>
        bool Tape => HudEye.Centered ? Preferences.Film : Values().Get(SettingId.Immersion) > 0;

        public void OpenAt(Pose pose)
        {
            if (!_built) Build();
            Undock();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            Appear();
        }

        /// <summary>Affiche la tablette sur cet écran, à sa place, agrandie à sa hauteur ; on la vise au canon.</summary>
        public void DockOn(PointerScreen screen)
        {
            if (!_built) Build();
            Undock();
            transform.SetParent(screen.transform, false);
            transform.localPosition = new Vector3(0f, 0f, -DockOffset);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * (Mathf.Min(screen.Size.x / Width, screen.Size.y / Height) * DockFill);
            DockedOn = screen;
            screen.ShowMenu(this);
            Appear();
        }

        void Appear()
        {
            Model.ResetClose();
            Model.Touch = TouchControls.Wanted;
            Model.InHeadset = !HudEye.Centered;
            IsOpen = true;
            _crackle ??= new TapeCrackle(Environment.TickCount);
            _crackle.Opened(Time.unscaledTime);
            gameObject.SetActive(true);
            _shownPart = Application.isPlaying ? 0f : 1f; // captures de l'éditeur : tout de suite entière
            Grow(0f);
            Refresh();
        }

        public void Close()
        {
            IsOpen = false;
            LaserPoint = null;
            Model.ShowKeys(false);
            // Sur un écran, le score reprend la place tout de suite.
            if (DockedOn || !Application.isPlaying) gameObject.SetActive(false);
            Undock();
        }

        void Grow(float dt)
        {
            _shownPart = Mathf.MoveTowards(_shownPart, IsOpen ? 1f : 0f, dt / (IsOpen ? OpenSeconds : CloseSeconds));
            float u = _shownPart - 1f;
            float size = IsOpen ? 1f + 2.1f * u * u * u + 1.1f * u * u : _shownPart * _shownPart * (3f - 2f * _shownPart);
            _window.localScale = Vector3.one * Mathf.Max(0.001f, size);
            if (!IsOpen && _shownPart <= 0f) gameObject.SetActive(false);
        }

        void Undock()
        {
            if (!DockedOn) return;
            DockedOn.ShowMenu(null);
            DockedOn = null;
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            Grow(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            if (!IsOpen) return;
            var v = Values();
            float d = Shader.GetGlobalFloat(TimeOfDay.DarknessId);
            bool again = (Model.Page == MenuPage.Armes || Model.Page == MenuPage.Reglages) && Time.unscaledTime >= _nextWeapons;
            if (v != _shown || Model.CanEdit != _shownCanEdit || Model.Page != _shownPage || d != _shownDarkness
                || Creative() != _shownCreative || again || Status() != _shownStatus || Tape != _shownTape) Refresh();
            Clock();
            Shiver();
        }

        /// <summary>Date et heure de la caméra ; la pile est celle de l'appareil, pleine s'il n'en a pas.</summary>
        void Clock()
        {
            var now = DateTime.Now;
            if (now.Second == _second) return;
            _second = now.Second;
            _date.Write(now.ToString("yyyy-MM-dd  HH:mm:ss") + $"\n{CameraTag.Text}   VRFPS");
            float charge = SystemInfo.batteryLevel;
            int full = charge < 0f ? _cells.Length : Mathf.Clamp(Mathf.CeilToInt(charge * _cells.Length), 1, _cells.Length);
            for (int i = 0; i < _cells.Length; i++) _cells[i].enabled = i < full;
        }

        /// <summary>La case survolée grésille un instant ; à plat, l'image du menu saute, rarement. Rien de ce qui se clique ne bouge.</summary>
        void Shiver()
        {
            float now = Time.unscaledTime, power = _shownTape && _bent >= 0 ? _crackle.Power(now) : 0f;
            if (_bent >= 0)
            {
                _hits[_bent].Tape.Bend(power, _crackle.Step(now), Flat ? 1f : 0.5f);
                if (power <= 0f) _bent = -1;
            }
            bool jump = Flat && _shownTape && _crackle.Jumping(now);
            if (jump == _jumped) return;
            _jumped = jump;
            _window.localPosition = jump ? new Vector3(0.0022f, -0.0012f, 0f) : Vector3.zero;
            foreach (var h in _hits)
                if (h.Tape != null && h.Live) h.Tape.Bend(jump ? 0.5f : 0f, 1, 1f);
        }

        /// <summary>Bouton sous ce point (projeté sur l'écran) ; <paramref name="depth"/> : distance signée au plan, positive côté joueur.</summary>
        public bool TryHit(Vector3 world, out TabletButton b, out float depth)
        {
            b = default;
            var local = transform.InverseTransformPoint(world);
            depth = -local.z;
            if (!IsOpen) return false;
            int i = IndexAt(local);
            if (i < 0) return false;
            b = _hits[i].Button;
            return true;
        }

        int IndexAt(Vector3 local)
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                var h = _hits[i];
                if (!h.Live) continue;
                if (Mathf.Abs(local.x - h.Center.x) <= h.Size.x * 0.5f && Mathf.Abs(local.y - h.Center.y) <= h.Size.y * 0.5f) return i;
            }
            return -1;
        }

        /// <summary>Centre d'un bouton dans le monde (tests, visée de l'étape 7).</summary>
        public Vector3 ButtonCenter(TabletButton b)
        {
            if (!_built) Build();
            foreach (var h in _hits)
                if (h.Button.Kind == b.Kind && h.Button.Index == b.Index) return transform.TransformPoint(h.Center);
            return transform.position;
        }

        /// <summary>Appuie sur le bouton sous ce point : clic (ou refus si la ligne est grisée), demande, écran rafraîchi.</summary>
        public bool TryPressAt(Vector3 world)
        {
            if (IsOpen) Refresh(); // armes au sol et mode à jour avant de viser un bouton
            if (!TryHit(world, out var b, out _)) return false;
            _crackle.Clicked(Time.unscaledTime);
            var v = Values();
            switch (b.Kind)
            {
                case TabletButtonKind.Recall:
                    bool ok = Model.RecallEnabled(b.Index);
                    Sfx.Play2D(ok ? SoundId.MenuSelect : SoundId.MenuDenied);
                    if (ok) RecallPressed?.Invoke(b.Index);
                    Refresh();
                    return true;
                case TabletButtonKind.Recalibrate:
                    bool done = Model.RecalibrateShown && RecalibratePressed != null && RecalibratePressed();
                    Sfx.Play2D(done ? SoundId.MenuSelect : SoundId.MenuDenied);
                    Refresh();
                    return true;
                case TabletButtonKind.Leave:
                    Sfx.Play2D(SoundId.MenuSelect);
                    if (Model.PressLeave()) LeavePressed?.Invoke();
                    Refresh();
                    return true;
                case TabletButtonKind.Keys when Model.Touch: // au téléphone : les boutons, à leur vraie place
                    Sfx.Play2D(SoundId.MenuSelect);
                    Model.Press(new TabletButton(TabletButtonKind.Close, 0), v, out _, out _);
                    TouchEditor.Begin();
                    return true;
                case TabletButtonKind.KeysReset:
                    KeyMap.Reset();
                    break;
            }
            bool row = b.Kind == TabletButtonKind.Minus || b.Kind == TabletButtonKind.Plus;
            if (row && Model.Page == MenuPage.Reglages)
            {
                bool changed = Model.PressChoice(b);
                if (changed) Preferences.Save(Model.Choices);
                Sfx.Play2D(changed ? SoundId.MenuSelect : SoundId.MenuDenied);
                Refresh();
                return true;
            }
            bool request = Model.Press(b, v, out var id, out var value);
            Sfx.Play2D(row && !request ? SoundId.MenuDenied : SoundId.MenuSelect);
            if (request)
            {
                if (SessionRules.IsPersonal(id)) PersonalChanged?.Invoke(id, value);
                else if (SessionSettings.Current) SessionSettings.Current.Request(id, value);
            }
            Refresh();
            return true;
        }

        /// <summary>
        /// Page des touches, une commande attend la sienne : ce qu'on vient d'enfoncer est pour elle ; 0 : on y renonce. Un clic sur un autre
        /// bouton de la page reste un clic : faux, rien n'a servi.
        /// </summary>
        public bool Hear(int code, Vector3? pointed)
        {
            if (Model.Listening < 0) return false;
            if (code == KeyMap.MouseBase && pointed.HasValue && TryHit(pointed.Value, out var b, out _)
                && !(b.Kind == TabletButtonKind.Bind && b.Index == Model.Listening)) return false;
            if (code != 0)
            {
                KeyMap.Set((GameKey)Model.Listening, code);
                Sfx.Play2D(SoundId.MenuSelect);
            }
            Model.StopListening();
            Refresh();
            return true;
        }

        /// <summary>Éclaire le bouton le plus proche d'un doigt (moins de 3 cm de l'écran) ou visé ; une case de la liste grésille.</summary>
        public void Hover(Vector3? fingerA, Vector3? fingerB)
        {
            int best = -1;
            for (int k = 0; k < 3; k++)
            {
                var f = k == 0 ? fingerA : k == 1 ? fingerB : LaserPoint;
                if (!f.HasValue) continue;
                var local = transform.InverseTransformPoint(f.Value);
                if (k < 2 && Mathf.Abs(local.z) > HoverDistance) continue;
                int i = IndexAt(local);
                if (i >= 0) best = i;
            }
            if (best == _hover) return;
            _hover = best;
            for (int i = 0; i < _hits.Count; i++) Glow(i);
            if (best < 0 || _hits[best].Tape == null || !_shownTape || !_crackle.Enter(Time.unscaledTime)) return;
            if (_bent >= 0) _hits[_bent].Tape.Bend(0f, 0, 1f);
            _bent = best;
            Sfx.Play2D(SoundId.MenuTape, Flat ? 1f : 0.6f);
            Crackled?.Invoke();
        }

        void Glow(int i)
        {
            var m = _hits[i].Quad.sharedMaterial;
            if (!m) return;
            if (_hits[i].Tape != null) m.SetColor(PanelKit.ColorId, new Color(PanelKit.TextOn.r, PanelKit.TextOn.g, PanelKit.TextOn.b, i == _hover ? 0.09f : 0f));
            else
            {
                m.SetFloat(PanelKit.GlowId, i == _hover ? 1f : 0.3f);
                m.SetColor(PanelKit.EdgeColorId, i == _hover ? PanelKit.Accent : PanelKit.TextOn);
            }
        }

        public string RowValueText(int row) => row >= 0 && row < MaxRows && _values[row] ? _values[row].text : "";

        void Refresh()
        {
            if (!_built) Build();
            var v = Values();
            _shown = v;
            _shownCanEdit = Model.CanEdit;
            _shownTape = Tape;
            Model.Creative = _shownCreative = Creative();
            Model.Weapons = Weapons() ?? Array.Empty<RecallRow>();
            Model.Choices = Preferences.Load();
            _nextWeapons = Time.unscaledTime + WeaponsRefresh;
            var rows = Model.Rows(v); // revient à la première page si « Armes » a disparu
            _shownPage = Model.Page;
            bool armes = Model.Page == MenuPage.Armes, keys = Model.KeysShown;
            _shownDarkness = Shader.GetGlobalFloat(TimeOfDay.DarknessId);
            float k = Flat || OnDesk ? 1f : SunMath.NightTint(_shownDarkness, NightScale), fringes = !_shownTape ? 0f : Flat ? 1f : 0.5f;
            _main.gameObject.SetActive(!keys);
            _keys.gameObject.SetActive(keys);
            for (int i = 0; i < MaxRows; i++)
            {
                bool used = i < rows.Count;
                _rowRoots[i].SetActive(used);
                if (!used) continue;
                var r = rows[i];
                _labels[i].text = r.Hint.Length > 0 ? $"{r.Label}  <size=70%>({r.Hint})</size>" : r.Label;
                _values[i].text = r.Value;
                _labels[i].color = _values[i].color = Dim(r.Editable ? PanelKit.TextOn : PanelKit.TextOff, k);
            }
            foreach (var h in _hits)
            {
                int n = h.Button.Index;
                bool on = true, shown;
                switch (h.Button.Kind)
                {
                    case TabletButtonKind.Tab: shown = !keys && Model.PageVisible((MenuPage)n); break;
                    case TabletButtonKind.Recall: shown = armes && n < rows.Count; on = Model.RecallEnabled(n); break;
                    case TabletButtonKind.Recalibrate: shown = Model.RecalibrateShown; break;
                    case TabletButtonKind.Leave: shown = Model.LeaveShown; h.Tape.Write(Model.LeaveLabel.ToUpper()); break;
                    case TabletButtonKind.Keys: shown = Model.KeysOffered; h.Text.text = Model.KeysLabel; break;
                    case TabletButtonKind.Close: shown = !keys; break;
                    case TabletButtonKind.KeysBack:
                    case TabletButtonKind.KeysReset: shown = keys; break;
                    case TabletButtonKind.Bind: shown = keys; if (keys) h.Text.text = Model.Listening == n ? "…" : KeyMap.NameOf((GameKey)n) + (KeyMap.ClashOf((GameKey)n).clash switch { KeyClash.Bad => "  !", KeyClash.Fine => "  =", _ => "" }); break;
                    default: shown = !keys && !armes && n < rows.Count; on = shown && rows[n].Editable; break;
                }
                h.Live = shown;
                h.Quad.gameObject.SetActive(shown);
                if (h.Tape != null)
                {
                    h.Tape.Main.transform.parent.gameObject.SetActive(shown);
                    h.Tape.Paint(Dim(PanelKit.TextOn, k), fringes);
                    continue;
                }
                h.Text.gameObject.SetActive(shown);
                bool waiting = h.Button.Kind == TabletButtonKind.Bind && Model.Listening == n;
                SetColor(h.Quad, Dim(waiting ? PanelKit.Selected : new Color(0.08f, 0.09f, 0.10f, on ? 0.72f : 0.35f), k));
                h.Text.color = Dim(on ? PanelKit.TextOn : PanelKit.TextOff, k);
            }
            _chosen.localPosition = new Vector3(0f, ListY(Model.Page), 0f);
            _title.Write(TabletMenuModel.PageNames[(int)Model.Page].ToUpper());
            _title.Paint(Dim(PanelKit.Accent, k), fringes);
            _keysTitle.Write(Model.Listening < 0 ? (KeyMap.Trouble(out string trouble) ? trouble.ToUpper() : "TOUCHES") : "APPUIE SUR UNE TOUCHE OU UN BOUTON DE SOURIS   [ÉCHAP] GARDER");
            _keysTitle.Paint(Dim(PanelKit.Accent, k), fringes);
            _date.Paint(Dim(PanelKit.TextOn, k * 0.85f), fringes);
            _live.Paint(Dim(PanelKit.TextOn, k * 0.85f), fringes);
            _goesOn.Paint(Dim(PanelKit.TextOn, k * 0.85f), fringes);
            for (int i = 0; i < _marks.Count; i++) SetColor(_marks[i], Dim(_markColors[i], k));
            // À plat, le jeu assombri se voit derrière ; au casque et sur un écran, un fond.
            SetColor(_back, new Color(PanelKit.Back.r, PanelKit.Back.g, PanelKit.Back.b, Flat || OnDesk ? 0f : PanelKit.Back.a));
            _shownStatus = Status();
            _status.text = _shownStatus;
            _status.color = Dim(PanelKit.TextOn, k);
            _hint.color = Dim(PanelKit.TextOff, k);
            bool personal = Model.Page == MenuPage.Joueur || Model.Page == MenuPage.Equipement || Model.Page == MenuPage.Reglages;
            _hint.text = armes ? (rows.Count == 0 ? "Aucune de vos armes au sol"
                    : DockedOn ? "Plus de 10 m : visez « Rappel » et tirez" : "Plus de 10 m : touchez « Rappel »")
                : !(Model.CanEdit || personal) ? "Réglages : hôte seulement"
                : HudEye.Centered ? ""
                : DockedOn ? "Visez + / − et tirez" : "Visez + / − et appuyez";
        }

        static float ListY(MenuPage page) => ListTop - Array.IndexOf(TabletMenuModel.Order, page) * ListStep;

        void Build()
        {
            _built = true;
            _window = new GameObject("Window").transform;
            _window.SetParent(transform, false);
            _back = Quad("Back", Vector2.zero, new Vector2(Width, Height), 0.002f);
            if (_back.sharedMaterial)
            {
                _back.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
                _back.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
                // Toujours sous les boutons : le tri par distance dessinerait sinon les boutons excentrés avant le fond.
                _back.sharedMaterial.renderQueue = _back.sharedMaterial.shader.renderQueue - 5;
            }
            _main = Root("Page");
            _keys = Root("Keys");
            BuildTop();

            // La liste : la case choisie a son trait et son triangle ambre.
            _chosen = new GameObject("Chosen").transform;
            _chosen.SetParent(_main, false);
            Mark("Fond", _chosen, new Vector2(ListX, 0f), new Vector2(ListWidth, ListStep * 0.9f), With(PanelKit.Accent, 0.24f), TapeLook.Fade);
            Mark("Trait", _chosen, new Vector2(ListX - ListWidth * 0.5f, 0f), new Vector2(0.0012f, ListStep * 0.9f), PanelKit.Accent);
            Mark("Triangle", _chosen, new Vector2(ListX - ListWidth * 0.5f + 0.006f, 0f), new Vector2(0.0055f, 0.0065f), PanelKit.Accent, TapeLook.Arrow);
            foreach (var page in TabletMenuModel.Order)
                AddTape(new TabletButton(TabletButtonKind.Tab, (int)page), new Vector2(ListX, ListY(page)), new Vector2(ListWidth, ListStep * 0.96f),
                    TabletMenuModel.PageNames[(int)page].ToUpper(), 0.165f, TextAlignmentOptions.Left, 0.0135f, _main);
            Mark("Séparation", _main, new Vector2(-0.063f, -0.008f), new Vector2(0.0004f, 0.165f), With(PanelKit.TextOn, 0.35f));
            _title = new TapeText("Title", _main, new Vector2(0.04f, 0.077f), new Vector2(0.18f, 0.02f), 0.115f, TextAlignmentOptions.Left);

            for (int i = 0; i < MaxRows; i++)
            {
                float y = RowTop - i * RowStep;
                var root = new GameObject("Row" + i);
                root.transform.SetParent(_main, false);
                _rowRoots[i] = root;
                _labels[i] = PanelKit.Text("Label", root.transform, new Vector2(0.012f, y), new Vector2(0.124f, 0.02f), 0.102f, TextAlignmentOptions.Left);
                _values[i] = PanelKit.Text("Value", root.transform, new Vector2(0.1395f, y), new Vector2(0.071f, 0.02f), 0.102f, TextAlignmentOptions.Center);
                _values[i].fontStyle = FontStyles.Bold;
                _values[i].enableAutoSizing = true;
                (_values[i].fontSizeMin, _values[i].fontSizeMax) = (0.07f, 0.102f);
                AddButton(new TabletButton(TabletButtonKind.Minus, i), new Vector2(0.088f, y), new Vector2(0.030f, 0.0185f), "-", 0.19f, root.transform);
                AddButton(new TabletButton(TabletButtonKind.Plus, i), new Vector2(0.191f, y), new Vector2(0.030f, 0.0185f), "+", 0.14f, root.transform);
                AddButton(new TabletButton(TabletButtonKind.Recall, i), new Vector2(0.186f, y), new Vector2(0.040f, 0.0185f), "Rappel", 0.095f, root.transform);
                if (i > 0) Mark("Ligne", root.transform, new Vector2(0.078f, y + RowStep * 0.5f), new Vector2(0.256f, 0.0003f), With(PanelKit.TextOn, 0.14f));
            }
            _hint = PanelKit.Text("Hint", _main, new Vector2(0.078f, HintY), new Vector2(0.256f, 0.014f), 0.08f, TextAlignmentOptions.Left);
            AddButton(new TabletButton(TabletButtonKind.Recalibrate, 0), new Vector2(0.028f, FootY), new Vector2(0.105f, 0.0185f),
                TabletMenuModel.RecalibrateLabel, 0.09f, _window);
            AddButton(new TabletButton(TabletButtonKind.Keys, 0), new Vector2(0.028f, FootY), new Vector2(0.105f, 0.0185f), "", 0.10f, _window); // même place : jamais sur la même page

            bool escape = HudEye.Centered && !TouchControls.Wanted;
            AddTape(new TabletButton(TabletButtonKind.Close, 0), new Vector2(-0.1255f, FootY), new Vector2(0.145f, 0.021f),
                escape ? "RETOUR AU JEU [ÉCHAP]" : "RETOUR AU JEU", 0.105f, TextAlignmentOptions.Left, 0.012f, _window, true);
            AddTape(new TabletButton(TabletButtonKind.Leave, 0), new Vector2(0.146f, FootY), new Vector2(0.112f, 0.021f), "", 0.105f, TextAlignmentOptions.Right, 0.004f, _window);
            BuildKeys();
        }

        /// <summary>Haut de l'image : date et caméra, le code de la partie, « EN DIRECT » et la pile. La partie continue pendant qu'on règle.</summary>
        void BuildTop()
        {
            _date = new TapeText("Date", _main, new Vector2(-0.140f, TopY), new Vector2(0.118f, 0.02f), 0.076f, TextAlignmentOptions.Left);
            _status = PanelKit.Text("Status", _main, new Vector2(0f, TopY), new Vector2(0.155f, 0.022f), 0.088f, TextAlignmentOptions.Center);
            _status.textWrappingMode = TextWrappingModes.Normal;
            const float line = 0.0041f;
            _live = new TapeText("Direct", _main, new Vector2(0.140f, TopY + line), new Vector2(0.080f, 0.01f), 0.076f, TextAlignmentOptions.Right);
            _live.Write("EN DIRECT");
            _goesOn = new TapeText("Continue", _main, new Vector2(0.141f, TopY - line), new Vector2(0.118f, 0.01f), 0.076f, TextAlignmentOptions.Right);
            _goesOn.Write("LA PARTIE CONTINUE");
            Mark("Point", _main, new Vector2(0.1345f, TopY + line), new Vector2(0.0042f, 0.0042f), new Color(0.85f, 0.14f, 0.11f), TapeLook.Disc);
            var at = new Vector2(0.1915f, TopY + line);
            var box = Mark("Pile", _main, at, new Vector2(0.015f, 0.0066f), With(PanelKit.TextOn, 0f));
            if (box.sharedMaterial)
            {
                box.sharedMaterial.SetFloat(PanelKit.AspectId, 0.015f / 0.0066f);
                box.sharedMaterial.SetFloat(PanelKit.EdgeId, 0.09f);
                box.sharedMaterial.SetFloat(PanelKit.GlowId, 0.8f);
                box.sharedMaterial.SetColor(PanelKit.EdgeColorId, PanelKit.TextOn);
            }
            Mark("Borne", _main, at + new Vector2(0.0085f, 0f), new Vector2(0.0012f, 0.003f), With(PanelKit.TextOn, 0.8f));
            for (int i = 0; i < _cells.Length; i++)
                _cells[i] = Mark("Charge", _main, at + new Vector2(-0.0047f + i * 0.00313f, 0f), new Vector2(0.0024f, 0.0042f), With(PanelKit.TextOn, 0.85f));
        }

        /// <summary>Toutes les commandes sur deux colonnes, chacune avec sa touche à toucher pour la changer.</summary>
        void BuildKeys()
        {
            _keysTitle = new TapeText("Titre", _keys, new Vector2(0f, 0.102f), new Vector2(Width - 0.02f, 0.02f), 0.105f, TextAlignmentOptions.Left);
            for (int i = 0; i < KeyChoices.Count; i++)
            {
                float x = i < KeyRows ? 0f : 0.212f, y = KeysTop - i % KeyRows * KeysStep;
                var name = PanelKit.Text("Commande" + i, _keys, new Vector2(-0.146f + x, y), new Vector2(0.108f, KeysStep), 0.077f, TextAlignmentOptions.Left);
                name.text = KeyChoices.Names[i];
                AddButton(new TabletButton(TabletButtonKind.Bind, i), new Vector2(-0.050f + x, y), new Vector2(0.080f, KeysStep * 0.92f), "", 0.077f, _keys);
            }
            AddTape(new TabletButton(TabletButtonKind.KeysBack, 0), new Vector2(-0.1455f, FootY), new Vector2(0.105f, 0.019f), "RETOUR", 0.105f, TextAlignmentOptions.Left, 0.012f, _keys, true);
            AddTape(new TabletButton(TabletButtonKind.KeysReset, 0), new Vector2(0.135f, FootY), new Vector2(0.134f, 0.019f), "TOUCHES D'ORIGINE", 0.105f, TextAlignmentOptions.Right, 0.004f, _keys);
        }

        Transform Root(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_window, false);
            return t;
        }

        static Color With(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Trait, point ou triangle, sans bord ; suit la nuit.</summary>
        Renderer Mark(string name, Transform parent, Vector2 at, Vector2 size, Color color, Texture image = null)
        {
            var r = Quad(name, at, size, 0.0005f, parent);
            _marks.Add(r);
            _markColors.Add(color);
            if (!r.sharedMaterial) return r;
            r.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
            r.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
            r.sharedMaterial.renderQueue = r.sharedMaterial.shader.renderQueue - 1;
            if (image) r.sharedMaterial.SetTexture("_MainTex", image);
            return r;
        }

        /// <summary>Case écrite sur la bande, sans cadre ; <paramref name="back"/> : un triangle vers la gauche devant.</summary>
        void AddTape(TabletButton b, Vector2 center, Vector2 size, string label, float fontSize, TextAlignmentOptions align, float margin, Transform parent, bool back = false)
        {
            var q = Quad(b.Kind + "" + b.Index, center, size, 0f, parent);
            if (q.sharedMaterial) q.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
            var root = new GameObject("Tape" + b.Kind + b.Index).transform;
            root.SetParent(parent, false);
            bool left = align == TextAlignmentOptions.Left;
            var t = new TapeText("Text", root, center + new Vector2((left ? margin : -margin) * 0.5f, 0f), size - new Vector2(margin, 0f), fontSize, align);
            t.Write(label);
            if (back)
            {
                var m = Mark("Retour", root, center + new Vector2(0.0045f - size.x * 0.5f, 0f), new Vector2(0.0055f, 0.0065f), PanelKit.TextOn, TapeLook.Arrow);
                m.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }
            _hits.Add(new Hit { Button = b, Center = center, Size = size, Quad = q, Tape = t });
            Glow(_hits.Count - 1);
        }

        void AddButton(TabletButton b, Vector2 center, Vector2 size, string label, float fontSize, Transform parent)
        {
            var q = Quad(b.Kind + "" + b.Index, center, size, 0f, parent);
            if (q.sharedMaterial) q.sharedMaterial.SetFloat(PanelKit.AspectId, size.x / size.y);
            var t = PanelKit.Text("Text" + b.Kind + b.Index, parent, center, size, fontSize, TextAlignmentOptions.Center);
            t.text = label;
            t.overflowMode = TextOverflowModes.Overflow; // un signe plus haut que son bouton s'effacerait
            _hits.Add(new Hit { Button = b, Center = center, Size = size, Quad = q, Text = t });
            Glow(_hits.Count - 1);
        }

        Renderer Quad(string name, Vector2 center, Vector2 size, float z, Transform parent = null)
        {
            var r = PanelKit.Quad(name, parent ? parent : _window, center, size, z, _material);
            if (_material) _owned.Add(r.sharedMaterial);
            return r;
        }

        static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        static void SetColor(Renderer r, Color c)
        {
            if (r.sharedMaterial) r.sharedMaterial.SetColor(PanelKit.ColorId, c);
        }

        void OnDestroy()
        {
            foreach (var m in _owned)
                if (m) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
            _owned.Clear();
        }
    }
}
