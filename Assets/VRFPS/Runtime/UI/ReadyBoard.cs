using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// Panneau de préparation, devant le joueur avant chaque manche : son équipe, son arme de départ, « Prêt ». Il se clique au laser, comme
    /// les autres écrans ; au clavier, en le regardant.
    /// </summary>
    public sealed class ReadyBoard : MonoBehaviour
    {
        const float Width = 1.16f, Away = 1.25f, Settle = 0.5f;
        static readonly WeaponId[] Arms = { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Sniper };
        static readonly string[] ArmNames = { "Pistolet", "Fusil d'assaut", "Fusil à pompe", "Précision" };

        public MatchDirector Director;
        /// <summary>Affiché en ce moment (essais).</summary>
        public PointerScreen Screen { get; private set; }

        sealed class Item { public ScreenButton Button; public TextMeshPro Text; public Renderer Face; public System.Func<bool> On; public System.Func<string> Label; }
        readonly List<Item> _items = new List<Item>();
        readonly List<Material> _owned = new List<Material>();
        TextMeshPro _title;
        WeaponId _arm = MatchDirector.FirstArm;
        float _openAt = -1f, _next;
        int _round = -1;
        bool _said;

        void OnDestroy()
        {
            foreach (var i in _items) if (i.Face) Destroy(i.Face.material);
            if (Screen) Destroy(Screen.gameObject);
            foreach (var m in _owned) Destroy(m);
        }

        static bool Useful(MatchMode m) => MatchModes.TwoTeams(m) || MatchModes.ChoosesWeapon(m);

        void Update()
        {
            var s = Director.State;
            var me = PlayerAvatar.Local;
            bool on = MatchDirector.Active && s.Phase == GamePhase.Prepare && Useful(s.Mode) && me && City.Playing && !LoadingScreen.Covering && !_said;
            if (s.Round != _round) { _round = s.Round; _said = false; _openAt = -1f; }
            if (!on)
            {
                _openAt = -1f;
                if (Screen) Screen.gameObject.SetActive(false);
                return;
            }
            if (_openAt < 0f) _openAt = Time.time + Settle; // d'abord arriver à sa place
            if (Time.time < _openAt) return;
            if (!Screen) Build(s.Mode);
            var head = me.Head;
            if (!Screen.gameObject.activeSelf || Vector3.Distance(head.position, Screen.transform.position) > Away + 1.2f) Place(head);
            if (Time.time < _next) return;
            _next = Time.time + 0.15f;
            Refresh(s);
        }

        void Place(Transform head)
        {
            var ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.ProjectOnPlane(head.up, Vector3.up);
            ahead.Normalize();
            float away = Ballistics.Scenery(head.position, ahead, Away + 0.1f, out var wall) ? Mathf.Max(0.6f, wall.distance - 0.1f) : Away;
            Screen.transform.SetPositionAndRotation(head.position + ahead * away + Vector3.down * 0.12f, Quaternion.LookRotation(ahead));
            Screen.gameObject.SetActive(true);
        }

        int Count(byte side)
        {
            int n = 0;
            for (int i = 0; i < Director.Fighters.Count; i++) if (Director.Fighters[i].Side == side) n++;
            return n;
        }

        bool Mine(byte side) => Director.Find(PlayerAvatar.Local.NetworkObjectId, out var f) && f.Side == side;

        void Build(MatchMode mode)
        {
            bool teams = MatchModes.TwoTeams(mode), arms = MatchModes.ChoosesWeapon(mode);
            float high = 0.32f + (teams ? 0.18f : 0f) + (arms ? 0.18f : 0f);
            var material = PlayerAvatar.Local.GetComponent<Player.MenuHands>()?.PanelMaterial;
            Screen = new GameObject("Préparation").AddComponent<PointerScreen>();
            Screen.gameObject.SetActive(false);
            Screen.Size = new Vector2(Width, high);
            var back = PanelKit.Quad("Fond", Screen.transform, Vector2.zero, Screen.Size, 0.012f, material);
            if (back.sharedMaterial) { back.sharedMaterial.SetColor(PanelKit.ColorId, PanelKit.Back); back.sharedMaterial.SetFloat(PanelKit.AspectId, Width / high); back.sharedMaterial.SetFloat(PanelKit.EdgeId, 0.008f / high);
                back.sharedMaterial.renderQueue = back.sharedMaterial.shader.renderQueue - 5; /* toujours sous les boutons */ _owned.Add(back.sharedMaterial); }
            float y = high / 2f - 0.065f;
            _title = PanelKit.Text("Titre", Screen.transform, new Vector2(0f, y), new Vector2(Width - 0.06f, 0.08f), 0.42f, TextAlignmentOptions.Center);
            y -= 0.12f;
            if (teams)
            {
                for (byte side = 0; side < 2; side++)
                {
                    byte s = side;
                    Add(new Vector2(side == 0 ? -0.28f : 0.28f, y), new Vector2(0.53f, 0.13f), 0.42f, () => $"{(s == 0 ? "Bleus" : "Rouges")}  ({Count(s)})", () => Mine(s),
                        () => Director.ChooseSide(s), material, s == 0 ? MatchDirector.Blue : MatchDirector.Red);
                }
                y -= 0.18f;
            }
            if (arms)
            {
                for (int i = 0; i < Arms.Length; i++)
                {
                    int k = i;
                    Add(new Vector2(-0.4125f + i * 0.275f, y), new Vector2(0.262f, 0.13f), 0.27f, () => ArmNames[k], () => _arm == Arms[k],
                        () => { _arm = Arms[k]; Director.ChooseWeapon(_arm); }, material, PanelKit.Selected);
                }
                y -= 0.18f;
            }
            Add(new Vector2(0f, y + 0.015f), new Vector2(0.4f, 0.1f), 0.36f, () => "Prêt", () => false, () => { _said = true; Director.SayReady(); }, material, PanelKit.Selected);
        }

        void Add(Vector2 at, Vector2 size, float font, System.Func<string> label, System.Func<bool> on, System.Action press, Material material, Color chosen)
        {
            var root = new GameObject("Bouton").transform;
            root.SetParent(Screen.transform, false);
            root.localPosition = new Vector3(at.x, at.y, 0f);
            var b = root.gameObject.AddComponent<ScreenButton>();
            b.Size = size;
            b.Pressed = press;
            var face = PanelKit.Quad("Face", root, Vector2.zero, size, 0f, material);
            if (face.sharedMaterial) { face.sharedMaterial.SetFloat(PanelKit.AspectId, size.x / size.y); _owned.Add(face.sharedMaterial); }
            b.Face = face;
            var t = PanelKit.Text("Texte", root, Vector2.zero, size, font, TextAlignmentOptions.Center);
            t.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            _items.Add(new Item { Button = b, Text = t, Face = face, On = on, Label = label });
            _colors.Add(Color.Lerp(chosen, Color.black, 0.25f));
        }

        readonly List<Color> _colors = new List<Color>();

        void Refresh(MatchStateNet s)
        {
            int left = Mathf.CeilToInt(Mathf.Max(0f, s.Prepare - Director.PhaseSeconds));
            string title = MatchModes.LongName(s.Mode) + (s.Lonely ? " : en attente d'un adversaire" : $" : début dans {left}");
            if (_title.text != title) _title.text = title;
            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                string text = item.Label();
                if (item.Text.text != text) item.Text.text = text;
                item.Face.material.SetColor(PanelKit.ColorId, item.On() ? _colors[i] : PanelKit.ButtonOn);
            }
        }

        /// <summary>Appuie sur le bouton de ce nom (essais).</summary>
        public bool Press(string label)
        {
            foreach (var i in _items) if (i.Label().StartsWith(label)) { i.Button.Pressed(); return true; }
            return false;
        }
    }
}
