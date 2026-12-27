using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// Salle de préparation, au stand : grand écran au-dessus des cibles (code de la partie, mode, joueurs) et tablette sur l'établi de chacun
    /// (la partie, son équipement, son équipe, prêt, lancer). On y prend ses armes au râtelier et on tire en attendant. Hors préparation, le grand écran montre
    /// le classement des lignes de tir (LobbyBoard.Ranking).
    /// </summary>
    public sealed partial class LobbyBoard : MonoBehaviour
    {
        public static readonly Vector2 WallSize = new Vector2(7.2f, 2.5f), DeskSize = new Vector2(0.72f, 0.45f);
        /// <summary>Milieu de l'écran de la tablette, depuis la place du joueur ; son inclinaison vers lui est celle de sa béquille (tools/blender/auvent.py, tablet).</summary>
        static readonly Vector3 DeskAt = new Vector3(-0.50f, 1.146f, 1.24f);
        public const float Tilt = 18.8f;

        public Material Panel;
        [Tooltip("Portique et cadre du grand écran ; son origine est le centre de l'écran.")]
        public GameObject Wall;
        [Tooltip("Boîtier de la tablette ; son origine est le centre de l'écran.")]
        public GameObject Desk;
        [Tooltip("Photos des cartes (ordre de MatchMap) et des armes (ordre de WeaponId).")]
        public Texture2D[] MapPhotos = new Texture2D[0], ArmPhotos = new Texture2D[0];

        /// <summary>Pupitre affiché (essais).</summary>
        public PointerScreen Screen { get; private set; }

        sealed class Item { public GameObject Root; public ScreenButton Button; public TextMeshPro Text; public Renderer Face; public Func<string> Label; public Func<bool> On, Shown; public Color Chosen, Idle = PanelKit.ButtonOn; }
        readonly List<Item> _items = new List<Item>();
        readonly List<Material> _owned = new List<Material>();
        TextMeshPro _mode, _goal, _codeTitle, _code, _players, _count, _say, _arm, _hint, _with, _deskMode, _deskMap;
        Renderer _map, _gun, _sidearm;
        Transform _desk, _page;
        float _next;

        static MatchDirector Director => MatchDirector.Current;
        static bool Host => Director && Director.IsServer;

        void Awake()
        {
            Wall.SetActive(false);
            Desk.SetActive(false);
        }

        void OnDestroy()
        {
            foreach (var m in _owned) if (m) Destroy(m);
        }

        void Update()
        {
            bool on = City.InLobby && Director && PlayerAvatar.Local;
            // Au stand, le même grand écran montre le classement des lignes.
            bool ranking = !on && !City.InLobby && !City.Playing && Range.Scoreboard.Instance && PlayerAvatar.Local;
            if (Wall.activeSelf != (on || ranking)) Wall.SetActive(on || ranking);
            if (ranking && !_ranking) BuildRanking();
            if (_ranking && _ranking.gameObject.activeSelf != ranking) _ranking.gameObject.SetActive(ranking);
            if (ranking && Time.time >= _next) { _next = Time.time + 0.25f; RefreshRanking(); }
            if (Desk.activeSelf != on)
            {
                if (on && !Screen) Build();
                _page.gameObject.SetActive(on);
                Desk.SetActive(on);
                if (on) PlaceDesk();
            }
            if (!on) return;
            var keys = Keyboard.current;
            if (HudEye.Centered && !LoadingScreen.Covering && keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) Go();
            if (Time.time < _next) return;
            _next = Time.time + 0.15f;
            Refresh();
        }

        /// <summary>Sur l'établi du couloir de ce joueur.</summary>
        void PlaceDesk()
        {
            var stand = SessionBootstrap.Stand(PlayerAvatar.Local.Spot % SpawnSpots.Lanes);
            var at = stand.position + stand.rotation * DeskAt;
            var away = Vector3.ProjectOnPlane(at - stand.position, Vector3.up);
            Desk.transform.SetPositionAndRotation(at, Quaternion.LookRotation(away) * Quaternion.Euler(Tilt, 0f, 0f));
        }

        void Go()
        {
            if (Host) Director.Launch();
            else Director.SayReady(!Director.LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me) || !me.Ready);
        }

        // ---------- Contenu ----------

        static string ArmText(WeaponId? arm, Optic optic, bool quiet)
        {
            if (!(arm is WeaponId w)) return WeaponCatalog.Get(WeaponId.Pistol).DisplayName + " seul";
            string text = WeaponCatalog.Get(w).DisplayName;
            return (optic == Optic.None ? text : text + " + " + OpticName(optic)) + (quiet ? " + silencieux" : "");
        }

        static string OpticName(Optic o) => o switch
        {
            Optic.RedDot => "point rouge", Optic.Holo => "holo", Optic.Scope4x => "lunette x4", Optic.Scope8x => "lunette x8", Optic.NightVision => "vision nocturne",
            Optic.Thermal => "thermique", _ => o.ToString(),
        };

        static void Set(TextMeshPro t, string s) { if (t.text != s) t.text = s; }

        void Refresh()
        {
            var mode = Director.State.Mode;
            bool teams = MatchModes.TwoTeams(mode), arms = MatchModes.ChoosesWeapon(mode);
            Set(_mode, MatchModes.LongName(mode));
            Set(_goal, MatchRules.Name(City.Current.LobbyMap) + "  ·  " + MatchModes.Goal(mode));
            string line = MatchStatus.Line;
            int colon = line.IndexOf(" : ", StringComparison.Ordinal);
            bool code = line.StartsWith("Code de la partie") && colon > 0;
            Set(_codeTitle, code ? "CODE DE LA PARTIE" : line.Length > 0 ? "PARTIE OUVERTE" : "PARTIE SUR CE PC");
            Set(_code, code ? line.Substring(colon + 3) : line.Length > 0 ? line : "Prends ton arme, puis lance la partie.");
            _code.fontSizeMax = code ? 9.5f : 2.1f;
            _code.textWrappingMode = code ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;

            var list = new StringBuilder();
            int n = 0, ready = 0;
            foreach (var p in Director.LobbyPlayers)
            {
                n++;
                bool set = p.Host || p.Ready;
                if (set) ready++;
                string side = teams && p.Side < 2 ? ColorUtility.ToHtmlStringRGB(Color.Lerp(Camps.Sign(p.Side), Color.white, 0.2f)) : "D9D2C6";
                bool mine = p.Id == PlayerAvatar.Local.NetworkObjectId;
                list.Append("<color=#").Append(side).Append('>').Append(mine ? "Toi" : "Joueur " + (p.Spot + 1)).Append("</color>").Append(p.Host ? "  (hôte)" : "");
                if (arms && Director.Body(p.Id) is Component body && body.TryGetComponent(out Weapons.PlayerLoadout loadout))
                {
                    MatchDirector.StartArm(loadout, out var arm, out var optic, out bool quiet);
                    list.Append("<color=#8D8A84>  ").Append(ArmText(arm, optic, quiet)).Append("</color>");
                }
                if (!p.Host) list.Append(p.Ready ? "<color=#F08A24>  PRÊT</color>" : "<color=#8D8A84>  …</color>");
                list.Append('\n');
            }
            Set(_players, list.ToString());
            int bots = Session.SessionSettings.CurrentValues.Get(SettingId.Bots);
            Set(_count, $"{n} joueur{(n > 1 ? "s" : "")}" + (bots > 0 ? $"  +  {bots} bot{(bots > 1 ? "s" : "")}" : ""));

            Set(_say, Host ? n > 1 ? $"{ready - 1} sur {n - 1} prêt{(ready > 2 ? "s" : "")}" : "Tu lances quand tu veux." : "L'hôte lancera la partie.");
            Set(_deskMode, MatchModes.LongName(mode));
            var map = City.Current.LobbyMap;
            Set(_deskMap, MatchRules.Name(map) + "  ·  " + _count.text);
            Show(_map, (int)map < MapPhotos.Length ? MapPhotos[(int)map] : null);
            bool own = PlayerAvatar.Local.TryGetComponent(out Weapons.PlayerLoadout kit);
            if (arms && own)
            {
                MatchDirector.StartArm(kit, out var arm, out var optic, out bool quiet);
                Set(_with, "TU PARS AVEC");
                Set(_arm, ArmText(arm, optic, quiet));
                Set(_hint, "Change d'arme au râtelier, de viseur au casier.");
                Show(_gun, ArmPhoto(arm ?? WeaponId.Pistol));
                Show(_sidearm, arm.HasValue ? ArmPhoto(WeaponId.Pistol) : null);
            }
            else
            {
                bool free = mode == MatchMode.Free;
                Set(_with, free ? "TU GARDES TON ÉQUIPEMENT" : "AU DÉPART");
                Set(_arm, free ? "Ce que tu portes ici" : WeaponCatalog.Get(WeaponId.Pistol).DisplayName);
                Set(_hint, free ? "Tu entres en ville avec ce que tu as pris au stand." : "Un pistolet. Le reste se trouve en ville.");
                Show(_gun, ArmPhoto(free && own && kit.SoleModel is WeaponId held ? held : WeaponId.Pistol));
                Show(_sidearm, null);
            }

            foreach (var i in _items)
            {
                bool shown = i.Shown == null || i.Shown();
                if (i.Root.activeSelf != shown) i.Root.SetActive(shown);
                if (!shown) continue;
                Set(i.Text, i.Label());
                i.Face.material.SetColor(PanelKit.ColorId, i.On() ? i.Chosen : i.Idle);
            }
        }

        int Count(byte side)
        {
            int n = 0;
            foreach (var p in Director.LobbyPlayers) if (p.Side == side) n++;
            return n;
        }

        static bool Mine(byte side) => Director.LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me) && me.Side == side;

        // ---------- Construction ----------

        void Build()
        {
            var w = _page = Page("Preparation");
            float x = WallSize.x * 0.5f, y = WallSize.y * 0.5f;
            const float split = 0.35f, pad = 0.22f;
            float left = split + x - pad, middle = (-x + pad + split) * 0.5f;
            Words(w, "PRÉPARATION", new Vector2(middle, y - 0.24f), new Vector2(left, 0.26f), 1.7f, PanelKit.Accent, FontStyles.Bold);
            _mode = Words(w, "", new Vector2(middle, y - 0.56f), new Vector2(left, 0.44f), 3.8f, PanelKit.TextOn, FontStyles.Bold | FontStyles.UpperCase);
            _goal = Words(w, "", new Vector2(middle, y - 0.99f), new Vector2(left, 0.44f), 1.7f, PanelKit.TextOn, FontStyles.Normal);
            _goal.textWrappingMode = TextWrappingModes.Normal;
            foreach (var t in new[] { _mode, _goal })
            {
                t.enableAutoSizing = true;
                t.fontSizeMax = t.fontSize;
                t.fontSizeMin = 1.1f;
            }
            _codeTitle = Words(w, "", new Vector2(middle, -0.12f), new Vector2(left, 0.24f), 1.5f, PanelKit.TextOff, FontStyles.Bold);
            _code = Words(w, "", new Vector2(middle, -0.68f), new Vector2(left, 0.86f), 9.5f, PanelKit.Accent, FontStyles.Bold);
            _code.enableAutoSizing = true;
            _code.fontSizeMin = 1.1f;
            var bar = PanelKit.Quad("Filet", w, new Vector2(split + 0.16f, 0f), new Vector2(0.025f, WallSize.y - 0.4f), -0.004f, Panel);
            Paint(bar, PanelKit.Accent);
            float right = split + 0.42f, wide = x - pad - right;
            _count = Words(w, "", new Vector2(right + wide * 0.5f, y - 0.24f), new Vector2(wide, 0.26f), 1.7f, PanelKit.TextOff, FontStyles.Bold);
            _players = Words(w, "", new Vector2(right + wide * 0.5f, -0.18f), new Vector2(wide, WallSize.y - 0.66f), 1.75f, PanelKit.TextOn, FontStyles.Normal);
            _players.alignment = TextAlignmentOptions.TopLeft;
            _players.richText = true;
            _players.enableAutoSizing = true; // dix joueurs tiennent aussi
            _players.fontSizeMax = 1.75f;
            _players.fontSizeMin = 1.1f;

            // Objet à part du boîtier : au clavier et au téléphone, l'écran vient seul devant l'image.
            _desk = new GameObject("Ecran").transform;
            _desk.SetParent(Desk.transform, false);
            Screen = _desk.gameObject.AddComponent<PointerScreen>();
            Screen.Size = DeskSize;
            Screen.Flat = () => FlatMenu.Current.Show(Screen, Panel);
            Back(_desk, DeskSize);
            // Même page que le grand écran : titre ambre, filet, texte rangé à gauche. À gauche la partie, à droite ce que l'on emporte.
            bool teams = MatchModes.TwoTeams(Director.State.Mode);
            const float edge = 0.336f, half = 0.31f, leftAt = -edge + half * 0.5f, rightAt = edge - half * 0.5f;
            float low = teams ? -0.058f : -0.112f; // bas des deux colonnes
            Words(_desk, "PRÉPARATION", new Vector2(leftAt, 0.198f), new Vector2(half, 0.03f), 0.20f, PanelKit.Accent, FontStyles.Bold);
            _with = Fit(Words(_desk, "", new Vector2(rightAt, 0.198f), new Vector2(half, 0.03f), 0.20f, PanelKit.TextOff, FontStyles.Bold));
            _map = Picture("Carte", new Vector2(leftAt, (0.172f + low + 0.062f) * 0.5f), new Vector2(half, 0.172f - low - 0.062f));
            _deskMode = Fit(Words(_desk, "", new Vector2(leftAt, low + 0.040f), new Vector2(half, 0.036f), 0.28f, PanelKit.TextOn, FontStyles.Bold | FontStyles.UpperCase));
            _deskMap = Fit(Words(_desk, "", new Vector2(leftAt, low + 0.011f), new Vector2(half, 0.024f), 0.17f, PanelKit.TextOff, FontStyles.Normal));
            Paint(PanelKit.Quad("Filet", _desk, new Vector2(0f, (0.212f + low) * 0.5f), new Vector2(0.003f, 0.212f - low), -0.002f, Panel), PanelKit.Accent);
            _gun = Picture("Arme", new Vector2(rightAt, 0.118f), new Vector2(half, half * 0.375f));
            _sidearm = Picture("Pistolet", new Vector2(edge - 0.045f, 0.045f), new Vector2(0.09f, 0.09f * 0.375f));
            _arm = Fit(Words(_desk, "", new Vector2(rightAt, 0.022f), new Vector2(half, 0.034f), 0.24f, PanelKit.TextOn, FontStyles.Bold));
            _hint = Fit(Words(_desk, "", new Vector2(rightAt, -0.022f), new Vector2(half, 0.046f), 0.17f, PanelKit.TextOff, FontStyles.Normal));
            _hint.textWrappingMode = TextWrappingModes.Normal;
            if (teams)
                for (byte side = 0; side < 2; side++)
                {
                    byte s = side;
                    Add(new Vector2(s == 0 ? leftAt : rightAt, -0.102f), new Vector2(half, 0.060f), 0.27f, () => $"{Camps.Names[s]}  ({Count(s)})", () => Mine(s), null,
                        () => Director.ChooseSide(Mine(s) ? MatchModes.Nobody : s), Camps.Sign(s));
                }
            string key = HudEye.Centered && !TouchControls.Wanted ? "  (Entrée)" : "";
            var at = new Vector2(0f, -0.178f);
            var size = new Vector2(edge * 2f, 0.066f);
            Launch(Add(at, size, 0.32f, () => "Lancer la partie" + key, () => true, () => Host, Go, PanelKit.Accent));
            Launch(Add(at, size, 0.32f, () => (Ready ? "Prêt : en attente de l'hôte" : "Je suis prêt") + key, () => Ready, () => !Host, Go, PanelKit.Accent));
            _say = Fit(Words(_desk, "", new Vector2(edge - 0.115f, -0.178f), new Vector2(0.21f, 0.05f), 0.17f, PanelKit.TextOff, FontStyles.Normal));
            _say.alignment = TextAlignmentOptions.Right;
            _say.textWrappingMode = TextWrappingModes.Normal;
            _say.transform.localPosition += Vector3.back * 0.002f;
        }

        static bool Ready => Director.LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me) && me.Ready;

        /// <summary>Le bouton principal fait partie de la page : ambre sur fond à peine teinté, texte rangé à gauche comme le reste.</summary>
        static void Launch(Item i)
        {
            i.Chosen = i.Idle = Color.Lerp(PanelKit.Back, PanelKit.Accent, 0.13f);
            i.Text.color = PanelKit.Accent;
            i.Text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            i.Text.alignment = TextAlignmentOptions.Left;
            i.Text.rectTransform.sizeDelta = new Vector2(0.44f, 0.05f);
            i.Text.transform.localPosition += new Vector3(-0.336f + 0.22f + 0.018f, 0f, 0f);
            Fit(i.Text);
        }

        static TextMeshPro Fit(TextMeshPro t)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = t.fontSize * 0.55f;
            return t;
        }

        Renderer Picture(string name, Vector2 at, Vector2 size)
        {
            var q = PanelKit.Quad(name, _desk, at, size, -0.002f, Panel);
            Paint(q, Color.white);
            q.enabled = false;
            return q;
        }

        static void Show(Renderer r, Texture2D image)
        {
            r.enabled = image;
            if (image && r.sharedMaterial.GetTexture("_MainTex") != image) r.sharedMaterial.SetTexture("_MainTex", image);
        }

        Texture2D ArmPhoto(WeaponId w) => (int)w < ArmPhotos.Length ? ArmPhotos[(int)w] : null;

        void Back(Transform on, Vector2 size)
        {
            var back = PanelKit.Quad("Fond", on, Vector2.zero, size, 0.004f, Panel);
            Paint(back, new Color(PanelKit.Back.r, PanelKit.Back.g, PanelKit.Back.b, 1f));
            back.sharedMaterial.renderQueue = back.sharedMaterial.shader.renderQueue - 5; // toujours sous les boutons
        }

        void Paint(Renderer r, Color c)
        {
            var m = r.sharedMaterial;
            _owned.Add(m);
            m.SetColor(PanelKit.ColorId, c);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
        }

        internal static TextMeshPro Words(Transform on, string text, Vector2 at, Vector2 size, float font, Color color, FontStyles style)
        {
            var t = PanelKit.Text("Texte", on, at, size, font, TextAlignmentOptions.Left);
            t.transform.localPosition = new Vector3(at.x, at.y, -0.008f);
            t.color = color;
            t.fontStyle = style;
            t.text = text;
            return t;
        }

        Item Add(Vector2 at, Vector2 size, float font, Func<string> label, Func<bool> on, Func<bool> shown, Action press, Color chosen)
        {
            var root = new GameObject("Bouton").transform;
            root.SetParent(_desk, false);
            root.localPosition = new Vector3(at.x, at.y, -0.002f);
            var b = root.gameObject.AddComponent<ScreenButton>();
            b.Size = size;
            b.Pressed = press;
            var face = PanelKit.Quad("Face", root, Vector2.zero, size, 0f, Panel);
            face.sharedMaterial.SetFloat(PanelKit.AspectId, size.x / size.y);
            _owned.Add(face.sharedMaterial);
            b.Face = face;
            var t = PanelKit.Text("Texte", root, Vector2.zero, size, font, TextAlignmentOptions.Center);
            t.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            var item = new Item { Root = root.gameObject, Button = b, Text = t, Face = face, Label = label, On = on, Shown = shown, Chosen = Color.Lerp(chosen, Color.black, 0.3f) };
            _items.Add(item);
            return item;
        }

        /// <summary>Appuie sur le bouton de ce nom (essais).</summary>
        public bool Press(string label)
        {
            foreach (var i in _items) if (i.Root.activeSelf && i.Label().StartsWith(label)) { i.Button.Pressed(); return true; }
            return false;
        }
    }
}
