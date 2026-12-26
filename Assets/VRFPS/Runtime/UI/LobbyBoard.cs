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
    /// Salle de préparation, au stand : grand écran au-dessus des cibles (code de la partie, mode, joueurs) et pupitre sur l'établi de chacun
    /// (équipe, prêt, lancer). On y prend ses armes au râtelier et on tire en attendant. Visible seulement pendant la préparation.
    /// </summary>
    public sealed class LobbyBoard : MonoBehaviour
    {
        public static readonly Vector2 WallSize = new Vector2(7.2f, 2.5f), DeskSize = new Vector2(0.98f, 0.50f);
        /// <summary>Pupitre, depuis la place du joueur.</summary>
        static readonly Vector3 DeskAt = new Vector3(-0.42f, 1.24f, 1.5f);

        public Material Panel;
        [Tooltip("Portique et cadre du grand écran ; son origine est le centre de l'écran.")]
        public GameObject Wall;
        [Tooltip("Boîtier du pupitre ; son origine est le centre de l'écran.")]
        public GameObject Desk;

        /// <summary>Pupitre affiché (essais).</summary>
        public PointerScreen Screen { get; private set; }

        sealed class Item { public GameObject Root; public ScreenButton Button; public TextMeshPro Text; public Renderer Face; public Func<string> Label; public Func<bool> On, Shown; public Color Chosen; }
        readonly List<Item> _items = new List<Item>();
        readonly List<Material> _owned = new List<Material>();
        TextMeshPro _mode, _goal, _codeTitle, _code, _players, _count, _say, _arm;
        Transform _desk;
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
            if (Wall.activeSelf != on)
            {
                if (on && !Screen) Build();
                Wall.SetActive(on);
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
            var eye = stand.position + Vector3.up * 1.6f;
            Desk.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - eye));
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
                string side = !teams ? "D9D2C6" : p.Side == 0 ? "6E94FF" : p.Side == 1 ? "FF6A5C" : "D9D2C6";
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

            Set(_say, Host ? n > 1 ? $"{ready - 1} sur {n - 1} prêt{(ready > 2 ? "s" : "")}. Tu lances quand tu veux." : "Tu lances quand tu veux." : "L'hôte lancera la partie.");
            if (arms && PlayerAvatar.Local.TryGetComponent(out Weapons.PlayerLoadout own))
            {
                MatchDirector.StartArm(own, out var arm, out var optic, out bool quiet);
                Set(_arm, "Tu pars avec : pistolet" + (arm.HasValue ? " et " + ArmText(arm, optic, quiet).ToLowerInvariant() : " seul") + "\n<size=80%><color=#8D8A84>Change d'arme au râtelier, de viseur au casier.</color></size>");
            }
            else Set(_arm, mode == MatchMode.Free ? "Tu gardes en ville ce que tu portes ici." : "Au départ : un pistolet. Le reste se trouve en ville.");

            foreach (var i in _items)
            {
                bool shown = i.Shown == null || i.Shown();
                if (i.Root.activeSelf != shown) i.Root.SetActive(shown);
                if (!shown) continue;
                Set(i.Text, i.Label());
                i.Face.material.SetColor(PanelKit.ColorId, i.On() ? i.Chosen : PanelKit.ButtonOn);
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
            var w = Wall.transform;
            Back(w, WallSize);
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
            var mode = Director.State.Mode;
            bool teams = MatchModes.TwoTeams(mode);
            _say = Words(_desk, "", new Vector2(0f, 0.205f), new Vector2(0.92f, 0.05f), 0.32f, PanelKit.TextOff, FontStyles.Normal);
            _say.alignment = TextAlignmentOptions.Center;
            _arm = Words(_desk, "", new Vector2(0f, teams ? 0.12f : 0.08f), new Vector2(0.92f, 0.1f), 0.36f, PanelKit.TextOn, FontStyles.Normal);
            _arm.alignment = TextAlignmentOptions.Center;
            if (teams)
                for (byte side = 0; side < 2; side++)
                {
                    byte s = side;
                    Add(new Vector2(s == 0 ? -0.235f : 0.235f, 0.005f), new Vector2(0.45f, 0.1f), 0.42f, () => $"{(s == 0 ? "Bleus" : "Rouges")}  ({Count(s)})", () => Mine(s), null,
                        () => Director.ChooseSide(Mine(s) ? MatchModes.Nobody : s), s == 0 ? MatchDirector.Blue : MatchDirector.Red);
                }
            string key = HudEye.Centered && !TouchControls.Wanted ? "  (Entrée)" : "";
            var at = new Vector2(0f, -0.15f);
            var size = new Vector2(0.92f, 0.13f);
            Add(at, size, 0.52f, () => "Lancer la partie" + key, () => true, () => Host, Go, PanelKit.Accent);
            Add(at, size, 0.52f, () => (Director.LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me) && me.Ready ? "Prêt : en attente de l'hôte" : "Je suis prêt") + key,
                () => Director.LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me) && me.Ready, () => !Host, Go, PanelKit.Accent);
        }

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

        static TextMeshPro Words(Transform on, string text, Vector2 at, Vector2 size, float font, Color color, FontStyles style)
        {
            var t = PanelKit.Text("Texte", on, at, size, font, TextAlignmentOptions.Left);
            t.transform.localPosition = new Vector3(at.x, at.y, -0.008f);
            t.color = color;
            t.fontStyle = style;
            t.text = text;
            return t;
        }

        void Add(Vector2 at, Vector2 size, float font, Func<string> label, Func<bool> on, Func<bool> shown, Action press, Color chosen)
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
            _items.Add(new Item { Root = root.gameObject, Button = b, Text = t, Face = face, Label = label, On = on, Shown = shown, Chosen = Color.Lerp(chosen, Color.black, 0.3f) });
        }

        /// <summary>Appuie sur le bouton de ce nom (essais).</summary>
        public bool Press(string label)
        {
            foreach (var i in _items) if (i.Root.activeSelf && i.Label().StartsWith(label)) { i.Button.Pressed(); return true; }
            return false;
        }
    }
}
