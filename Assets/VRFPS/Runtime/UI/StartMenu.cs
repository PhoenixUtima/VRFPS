using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;

namespace VRFPS.UI
{
    /// <summary>
    /// Menu de démarrage (scène « Menu ») : grand panneau visé au laser des manettes ou à la souris. Il choisit la partie et
    /// passe la main à la scène de jeu (<see cref="SessionBootstrap.Request"/>). Une ligne de commande qui dit déjà quoi lancer le saute.
    /// </summary>
    public class StartMenu : MonoBehaviour
    {
        /// <summary>Distance du panneau au joueur, et hauteur de son centre par rapport aux yeux (m).</summary>
        const float Distance = 1.9f, BelowEyes = 0.1f;
        /// <summary>Plus près au clavier : le panneau remplit la fenêtre.</summary>
        const float DesktopDistance = 1.2f;
        /// <summary>Éclat du bord d'un bouton que rien ne vise.</summary>
        const float Rest = 0.12f;
        const float DesktopEyes = 1.65f, LaserLength = 3f;
        static readonly Color LaserColor = new Color(0.94f, 0.54f, 0.14f, 0.8f);

        public PlayerInputs Inputs;
        public Material PanelMaterial;
        /// <summary>Logo de la première page ; absent : le nom du jeu en lettres.</summary>
        public Texture2D Logo;
        Renderer _logo;

        public StartMenuModel Model { get; } = new StartMenuModel();
        /// <summary>Casque ou clavier choisi : le menu répond.</summary>
        public bool Ready { get; private set; }

        readonly List<Renderer> _quads = new List<Renderer>();
        readonly List<TextMeshPro> _texts = new List<TextMeshPro>();
        readonly LineRenderer[] _lasers = new LineRenderer[2];
        readonly List<Material> _owned = new List<Material>();
        int _shown = -1, _hover = -1;
        bool _keyboard, _placed;
        Coroutine _search;

        IEnumerator Start()
        {
            var launch = DesktopMode.Launch;
            bool back = SessionBootstrap.BackToMenu != null;
            if (!back && (launch.Client || (!Application.isEditor && !launch.Menu)))
            {
                SceneManager.LoadScene(SessionBootstrap.GameScene);
                yield break;
            }
            Build();
            if (!string.IsNullOrEmpty(SessionBootstrap.BackToMenu)) Model.ShowMessage(SessionBootstrap.BackToMenu);
            SessionBootstrap.BackToMenu = null;
            SessionBootstrap.Request = null;
            yield return HeadsetStart.Choose(gameObject);
            _keyboard = DesktopMode.Keyboard == true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (_keyboard)
            {
                Inputs.UseVirtual();
                Inputs.Head.SetLocalPositionAndRotation(new Vector3(0f, DesktopEyes, 0f), Quaternion.identity);
            }
            else
            {
                Inputs.TriggerPressed += OnTrigger;
                Inputs.MenuPressed += Place; // ≡ : ramène le panneau devant soi
                for (int i = 0; i < 2; i++) _lasers[i] = Laser(i);
                yield return new WaitForSeconds(0.3f); // première position du casque
            }
            Place();
            Ready = true;
            if (!back && launch.Code != null) _search = StartCoroutine(Search(launch.Code)); // « -menu -code » : tout de suite dans la partie
        }

        void OnEnable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;
        }

        void OnDisable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
        }

        void OnDestroy()
        {
            if (Inputs)
            {
                Inputs.TriggerPressed -= OnTrigger;
                Inputs.MenuPressed -= Place;
            }
            foreach (var m in _owned) if (m) Destroy(m);
        }

        /// <summary>Panneau devant le regard, droit, à hauteur des yeux.</summary>
        void Place()
        {
            var head = Inputs.Head;
            var ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.forward;
            ahead.Normalize();
            transform.SetPositionAndRotation(head.position + (_keyboard ? ahead * DesktopDistance : ahead * Distance + Vector3.down * BelowEyes), Quaternion.LookRotation(ahead, Vector3.up));
            _placed = true;
        }

        // ---------- Pointeurs ----------

        bool Aim(Vector3 origin, Vector3 direction, out Vector2 at, out Vector3 world) =>
            ScreenRay.Hit(origin, direction, new Pose(transform.position, transform.rotation), StartMenuModel.PanelSize, out world, out at);

        void OnTrigger(HandSide hand)
        {
            var h = Inputs.Hand(hand);
            if (!Ready || !Aim(h.position, h.forward, out var at, out _)) return;
            if (PressAt(at)) VRFPS.Weapons.Haptics.Pulse(hand, 0.3f, 0.03f);
        }

        /// <summary>Appuie sur le bouton sous ce point du panneau. Faux : pas de bouton actif à cet endroit.</summary>
        public bool PressAt(Vector2 at)
        {
            int i = Model.IndexAt(at);
            if (i < 0) return false;
            bool on = Model.Items[i].Enabled;
            Sfx.Play2D(on ? SoundId.MenuSelect : SoundId.MenuDenied);
            Do(Model.Press(i));
            return on;
        }

        void Update()
        {
            if (Model.Version != _shown && _placed) Show();
            if (!Ready) return;
            int hover = -1;
            if (_keyboard)
            {
                Pointer pointer = TouchControls.Wanted ? Touchscreen.current : Mouse.current;
                var eye = Inputs.Head.GetComponent<Camera>();
                if (pointer != null && eye)
                {
                    var ray = eye.ScreenPointToRay(pointer.position.ReadValue());
                    if (Aim(ray.origin, ray.direction, out var at, out _))
                    {
                        hover = Model.IndexAt(at);
                        if (pointer.press.wasPressedThisFrame) PressAt(at);
                    }
                }
            }
            else
                foreach (var side in BothHands.Sides)
                {
                    var h = Inputs.Hand(side);
                    bool hit = Aim(h.position, h.forward, out var at, out var world);
                    var line = _lasers[(int)side];
                    line.enabled = Inputs.IsTracked(side);
                    line.SetPosition(0, h.position);
                    line.SetPosition(1, hit ? world : h.position + h.forward * LaserLength);
                    if (hit && Model.IndexAt(at) is int i && i >= 0) hover = i;
                }
            Keys();
            Glow(hover);
        }

        void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.backspaceKey.wasPressedThisFrame) Model.Erase();
            if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) Do(StartOrder.Paste);
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Do(Model.Enter());
        }

        void OnText(char c)
        {
            if (Ready && !char.IsControl(c)) Model.Type(c.ToString());
        }

        // ---------- Effets ----------

        void Do(StartOrder order)
        {
            switch (order)
            {
                case StartOrder.Host:
                    Play(new MatchRequest { Setup = Model.Setup });
                    break;
                case StartOrder.Join:
                    _search = StartCoroutine(Search(Model.Code));
                    break;
                case StartOrder.Cancel:
                    if (_search != null) StopCoroutine(_search);
                    _search = null;
                    break;
                case StartOrder.Paste:
                    Model.Type(GUIUtility.systemCopyBuffer);
                    break;
                case StartOrder.Quit:
                    Application.Quit();
                    break;
            }
        }

        /// <summary>D'abord autour de soi (réseau local), puis dans l'annuaire.</summary>
        IEnumerator Search(string code)
        {
            Model.ShowBusy("Recherche de la partie " + JoinCode.Pretty(code) + "…");
            var near = LanBeacon.Search(code);
            while (!near.IsCompleted) yield return null;
            if (near.Result != null)
            {
                Play(new MatchRequest { Client = true, Code = code, Address = near.Result.Address.ToString(), Port = (ushort)near.Result.Port });
                yield break;
            }
            var far = CodeBook.Find(code);
            while (!far.IsCompleted) yield return null;
            _search = null;
            if (far.Result.Error != null) Model.ShowMessage(far.Result.Error);
            else Play(new MatchRequest { Client = true, Code = code, Address = BridgeRules.HostName(far.Result.Address), Bridge = true });
        }

        void Play(MatchRequest request)
        {
            Ready = false;
            Model.ShowBusy("Chargement…");
            SessionBootstrap.Request = request;
            SceneManager.LoadSceneAsync(SessionBootstrap.GameScene);
        }

        // ---------- Dessin ----------

        void Build()
        {
            if (!PanelMaterial) PanelMaterial = Own(new Material(Shader.Find("VRFPS/Panel")));
            var back = PanelKit.Quad("Fond", transform, Vector2.zero, StartMenuModel.PanelSize, 0.01f, PanelMaterial);
            Own(back.sharedMaterial);
            back.sharedMaterial.SetColor(PanelKit.ColorId, PanelKit.Back);
            back.sharedMaterial.SetFloat(PanelKit.EdgeId, 0.004f);
            back.sharedMaterial.SetFloat(PanelKit.CutId, 0.07f);
            back.sharedMaterial.SetFloat(PanelKit.AspectId, StartMenuModel.PanelSize.x / StartMenuModel.PanelSize.y);
            back.sharedMaterial.renderQueue = back.sharedMaterial.shader.renderQueue - 5; // toujours sous les boutons
            if (!Logo) return;
            _logo = PanelKit.Quad("Logo", transform, new Vector2(0f, 0.395f), new Vector2(0.84f, 0.84f * Logo.height / Logo.width), 0f, PanelMaterial);
            Own(_logo.sharedMaterial);
            _logo.sharedMaterial.SetTexture("_MainTex", Logo);
            _logo.sharedMaterial.SetColor(PanelKit.ColorId, Color.white);
            _logo.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
            _logo.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
        }

        Material Own(Material m)
        {
            _owned.Add(m);
            return m;
        }

        /// <summary>Refait l'affichage d'après le modèle ; panneaux et textes resservent d'une page à l'autre.</summary>
        void Show()
        {
            _shown = Model.Version;
            _hover = -1;
            var items = Model.Items;
            if (_logo) _logo.gameObject.SetActive(Model.Page == StartPage.Home);
            for (int i = _texts.Count; i < items.Count; i++)
            {
                var q = PanelKit.Quad("Bouton" + i, transform, Vector2.zero, Vector2.one, 0f, PanelMaterial);
                Own(q.sharedMaterial);
                _quads.Add(q);
                _texts.Add(PanelKit.Text("Texte" + i, transform, Vector2.zero, Vector2.one, 1f, TextAlignmentOptions.Center));
            }
            for (int i = 0; i < _texts.Count; i++)
            {
                bool used = i < items.Count && !(_logo && i == 0 && Model.Page == StartPage.Home); // le logo remplace le titre
                _texts[i].gameObject.SetActive(used);
                _quads[i].gameObject.SetActive(used && items[i].Button);
                if (!used) continue;
                var it = items[i];
                var t = _texts[i];
                t.transform.localPosition = new Vector3(it.Center.x, it.Center.y, -0.002f);
                t.rectTransform.sizeDelta = it.Size;
                t.textWrappingMode = it.Button ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
                t.overflowMode = it.Button ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
                t.text = it.Label;
                bool title = it.FontSize >= 0.55f && it.Button && it.Label.Length > 1;
                t.fontStyle = title ? FontStyles.UpperCase | FontStyles.Bold : FontStyles.Normal;
                t.characterSpacing = title ? 1f : 0f;
                t.fontSize = it.FontSize;
                t.color = it.Enabled ? PanelKit.TextOn : PanelKit.TextOff;
                if (!it.Button) continue;
                _quads[i].transform.localPosition = new Vector3(it.Center.x, it.Center.y, 0f);
                _quads[i].transform.localScale = new Vector3(it.Size.x, it.Size.y, 1f);
                _quads[i].sharedMaterial.SetFloat(PanelKit.AspectId, it.Size.x / it.Size.y);
                _quads[i].sharedMaterial.SetColor(PanelKit.ColorId,
                    !it.Enabled ? PanelKit.ButtonOff : it.Selected ? PanelKit.Selected : PanelKit.ButtonOn);
                _quads[i].sharedMaterial.SetFloat(PanelKit.CutId, it.Size.x > it.Size.y * 1.6f ? 0.24f : 0f);
                _quads[i].sharedMaterial.SetFloat(PanelKit.GlowId, Rest);
            }
        }

        void Glow(int hover)
        {
            if (hover == _hover || _shown != Model.Version) return;
            if (_hover >= 0) _quads[_hover].sharedMaterial.SetFloat(PanelKit.GlowId, Rest);
            if (hover >= 0) _quads[hover].sharedMaterial.SetFloat(PanelKit.GlowId, 1f);
            _hover = hover;
        }

        LineRenderer Laser(int i)
        {
            var line = new GameObject("Laser" + i).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = 0.004f;
            line.endWidth = 0.002f;
            line.sharedMaterial = Own(new Material(PanelMaterial));
            line.sharedMaterial.SetColor(PanelKit.ColorId, LaserColor);
            line.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
            line.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }
    }
}
