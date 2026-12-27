using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// Menu de démarrage (scène « Menu ») : une planque dans la ville, où chaque page a sa place (<see cref="MenuStation"/>) : l'accueil devant
    /// la brèche, la carte sur la table, la radio, l'ardoise des réglages. Au clavier la caméra va de l'une à l'autre ; au casque on se tourne,
    /// on vise au laser ou on touche de la main. C'est aussi lui qui demande casque ou clavier, et qui démarre le casque. Il choisit la partie et
    /// passe la main à la scène de jeu (<see cref="SessionBootstrap.Request"/>). Une ligne de commande qui dit déjà quoi lancer le saute.
    /// </summary>
    public class StartMenu : MonoBehaviour
    {
        /// <summary>Éclat du bord d'un bouton que rien ne vise.</summary>
        const float Rest = 0.12f;
        /// <summary>Trajet de la caméra d'une page à l'autre (s).</summary>
        const float GlideSeconds = 1.1f;
        /// <summary>En route, la vue s'élargit de cette part puis se resserre ; la page grandit depuis cette part de sa taille.</summary>
        const float WideOnTheWay = 0.30f, PageFrom = 0.55f;
        /// <summary>Page qui change sans que l'on bouge, ou au casque : temps pour grandir (s).</summary>
        const float PageSeconds = 0.35f;
        /// <summary>Le casque choisi la dernière fois repart tout seul après tant de secondes.</summary>
        const int AutoSeconds = 5;
        /// <summary>Bout des doigts devant la manette (m).</summary>
        const float Finger = 0.07f;
        const float DesktopEyes = 1.65f, LaserLength = 3f;
        static readonly Color LaserColor = new Color(0.94f, 0.54f, 0.14f, 0.8f);

        public PlayerInputs Inputs;
        public Material PanelMaterial;
        /// <summary>Logo de la première page ; absent : le nom du jeu en lettres.</summary>
        public Texture2D Logo;
        [Tooltip("Photos des cartes, dans l'ordre de MatchMap.")]
        public Texture2D[] MapPhotos = new Texture2D[0];
        public MenuStation[] Stations = new MenuStation[0];
        [Tooltip("La carte de la table : traits de crayon et tampon.")]
        public MapSheet Sheet;
        [Tooltip("Touches, afficheur et lampes de la radio : page Rejoindre.")]
        public RadioFace Radio;
        [Tooltip("Leviers, voyants et curseurs du tableau : page Réglages.")]
        public BoardFace Board;
        [Tooltip("Écran vert du poste de liaison : page Mise à jour.")]
        public TerminalFace Terminal;
        [Tooltip("Télévision : les parties filmées ; un clic dessus y va.")]
        public TapeFace Television;
        [Tooltip("Cases, stabilo, ratures et correcteur de la feuille : page Touches.")]
        public KeySheet Keysheet;
        [Tooltip("Mots au pochoir de la porte : page Quitter.")]
        public DoorFace Door;
        [Tooltip("Caméra sport du décor ; un clic montre ce qu'elle filme.")]
        public MenuCamera Filming;
        [Tooltip("Pièce du magasin, derrière la planque.")]
        public Shop.HomeShop Annex;
        const string WardrobeKey = "vrfps.penderie";
        [Tooltip("Chemin de la planque au magasin, au sol, de part et d'autre de la porte.")]
        public Transform[] Way = new Transform[0];
        MenuWalk _walk;
        ScreenButton _onBoard;
        Renderer _veil;
        bool _blinking;
        Renderer _logo, _shade, _beam, _edge, _arrow;
        Transform _sign;
        readonly Dictionary<int, TapeText> _tapes = new Dictionary<int, TapeText>();
        TapeCrackle _crackle;
        int _bent = -1;
        TextMeshPro _rec;
        /// <summary>On regarde l'image de la caméra sport (écran seulement).</summary>
        public bool Watching { get; private set; }
        static readonly Color Ink = new Color(0.13f, 0.10f, 0.08f), InkOff = new Color(0.45f, 0.40f, 0.33f), InkRed = new Color(0.62f, 0.17f, 0.06f);
        MenuStation _station;
        Pose _from;
        float _glide = 1f, _pop = 1f;
        bool _popWithGlide;
        StartPage? _shownPage;
        readonly float[] _depth = { -1f, -1f };
        bool _opening;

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
                // Partie demandée par la ligne de commande. Au casque, pas encore démarré : sans film.
                if (!launch.Keyboard) SceneManager.LoadScene(SessionBootstrap.GameScene);
                else LoadingScreen.Load(new MatchRequest { Client = launch.Client, Code = launch.Code, Setup = new MatchSetup(launch.City.HasValue ? Opposition.PlayersAndBots : Opposition.Range,
                    MatchRules.MaxPlaces, launch.Access, launch.City is int seed ? seed == 0 ? MatchMap.AnyCity : (MatchMap)((int)MatchMap.Clearing + (int)CityPlan.StyleOf(seed)) : MatchMap.Range, launch.Mode) });
                yield break;
            }
            if (!Application.isMobilePlatform) Application.runInBackground = true; // le logiciel du casque passe devant pendant qu'il démarre
            Build();
            var why = SessionBootstrap.BackToMenu;
            SessionBootstrap.BackToMenu = null;
            SessionBootstrap.Request = null;
            Model.Headset = XrStart.Software;
            Model.Touch = TouchControls.Wanted;
            Model.Newcomer = !Training.Known;
            StartCoroutine(ReadTapes());
            Model.CanMakeIcon = DesktopIcon.Look(out _askIcon);
            Model.Installed = Application.version;
            Model.KeyName = i => KeyMap.NameOf((GameKey)i);
            Model.KeyCode = i => KeyMap.Now[(GameKey)i];
            Model.KeyMoved = i => KeyMap.Moved((GameKey)i);
            Model.PushToTalk = KeyMap.PushToTalk;
            Model.Immersion = SessionRules.Clamp(SettingId.Immersion, PlayerPrefs.GetInt(Weapons.HolsterRig.PrefKey(SettingId.Immersion), 0));
            Model.Remember(Preferences.Load());
            if (Annex) Annex.Dressed = (outfit, figure) => { Model.Wear(outfit, figure); Do(StartOrder.Settings); };
            bool dressed = PlayerPrefs.HasKey(WardrobeKey);
            if (!dressed) PlayerPrefs.SetInt(WardrobeKey, 1); // avant la 0.7.4j, ce nombre était une couleur : on repart de la tenue de départ
            Model.Wear(dressed ? PlayerPrefs.GetInt(Weapons.HolsterRig.PrefKey(SettingId.OutfitColor), Wardrobe.Default) : Wardrobe.WithCamp(Wardrobe.Default, Preferences.Camp), PlayerPrefs.GetInt(Weapons.HolsterRig.PrefKey(SettingId.Figure), 0));
            if (DesktopMode.Keyboard == false) UseHeadset();
            else
            {
                UseScreen();
                bool blocked = XrStart.WasBlocked && !back;
                if (launch.Keyboard || Model.Headset == null || Model.Touch || Preferences.Headset == false || blocked) ChooseKeyboard(false);
                if (blocked) Model.ShowMessage("Le casque n'a pas répondu : son logiciel (" + (Model.Headset ?? "Meta") + ") est bloqué ou très lent. Réessaie dans Réglages ; s'il ne répond toujours pas, redémarre le PC.");
            }
            if (!string.IsNullOrEmpty(why)) Model.ShowMessage(why);
            else if (!DesktopMode.Keyboard.HasValue) Model.AskHow(Preferences.Headset == true || XrStart.Rehearsal ? AutoSeconds : 0);
            // « -menu -magasin 0|1|2 » : droit à la glace, à l'établi ou au comptoir (essais du jeu construit).
            var args = Environment.GetCommandLineArgs();
            int direct = Array.IndexOf(args, "-magasin");
            if (!back && direct >= 0 && direct + 1 < args.Length && int.TryParse(args[direct + 1], out int place)) Model.OpenShop(place);
            direct = Array.IndexOf(args, "-page"); // « -menu -page Create » : une autre page, de même
            if (!back && direct >= 0 && direct + 1 < args.Length && Enum.TryParse(args[direct + 1], out StartPage wanted)) Model.Open(wanted);
            direct = Array.IndexOf(args, "-coupure"); // « -menu -coupure 0.3 » : l'image de la coupure de la caméra, arrêtée à cet instant
            if (!back && direct >= 0 && direct + 1 < args.Length && float.TryParse(args[direct + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at))
                StartCoroutine(CutAt(at));
            Show();
            if (DesktopMode.Keyboard == false) yield return new WaitForSeconds(0.3f); // première position du casque
            Place();
            Ready = true;
            LoadingScreen.Close();
            StartCoroutine(LookForUpdate());
            if (Model.Page == StartPage.Gate && Model.Countdown > 0) StartCoroutine(CountDown());
            if (!back && launch.Code != null && DesktopMode.Keyboard.HasValue) _search = StartCoroutine(Search(launch.Code)); // « -menu -code » : tout de suite dans la partie
        }

        // ---------- Casque ou clavier ----------

        /// <summary>L'image est sur l'écran, tant que le casque n'est pas démarré.</summary>
        void UseScreen()
        {
            _keyboard = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Inputs.UseVirtual();
            foreach (var l in _lasers) if (l) l.enabled = false;
        }

        void UseHeadset()
        {
            _keyboard = false;
            Model.InHeadset = true;
            Inputs.LeaveVirtual();
            Inputs.TriggerPressed -= OnTrigger;
            Inputs.TriggerPressed += OnTrigger;
            Inputs.MenuPressed -= Place;
            Inputs.MenuPressed += Place; // ≡ : se remet face à l'accueil
            for (int i = 0; i < 2; i++) if (!_lasers[i]) _lasers[i] = Laser(i);
        }

        void ChooseKeyboard(bool byHand)
        {
            if (byHand) Preferences.Headset = false;
            DesktopMode.StopXr(); // un casque mis plus tard ne reprend pas la vue
            DesktopMode.Keyboard = true;
            Model.InHeadset = false;
            Inputs.TriggerPressed -= OnTrigger;
            Inputs.MenuPressed -= Place;
            UseScreen();
        }

        IEnumerator CountDown()
        {
            for (int left = AutoSeconds; left > 0; left--)
            {
                Model.Count(left);
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
                {
                    yield return null;
                    if (Model.Page != StartPage.Gate || _opening) yield break;
                }
            }
            StartCoroutine(OpenHeadset());
        }

        /// <summary>Démarre le casque ; l'écran garde la main (« Annuler » : au clavier) jusqu'à ce que l'image y parte.</summary>
        IEnumerator OpenHeadset()
        {
            if (_opening || !DesktopMode.Keyboard.GetValueOrDefault(true)) yield break;
            _opening = true;
            Model.ShowBusy("Démarrage du casque…\nCela peut prendre jusqu'à une minute.");
            yield return null;
            yield return null; // le message est à l'écran avant l'attente
            DesktopMode.Keyboard = null;
            yield return XrStart.Open();
            if (_opening && !DesktopMode.HeadsetAvailable)
            {
                _opening = false;
                ChooseKeyboard(false);
                Model.ShowMessage((Model.Headset ?? "Le casque") + " n'a pas trouvé de casque. Vérifie qu'il est allumé et relié (Link ou Air Link), puis réessaie dans Réglages.");
                yield break;
            }
            if (_opening && !XrStart.Showing) Model.ShowBusy("Mets ton casque.\nLe jeu y passe dès qu'il est sur ta tête.");
            while (_opening && !XrStart.Showing) yield return null;
            if (!_opening) yield break; // annulé
            _opening = false;
            DesktopMode.Keyboard = false;
            Preferences.Headset = true;
            UseHeadset();
            Model.ShowHome();
            yield return new WaitForSeconds(0.3f);
            Place();
            if (DesktopMode.Launch.Code != null && SessionBootstrap.Request == null) _search = StartCoroutine(Search(DesktopMode.Launch.Code));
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
            if (_shadeImage) Destroy(_shadeImage);
        }

        MenuStation StationOf(StartPage page)
        {
            // Le tableau n'a pas de place pour écrire : l'attente du casque s'affiche à l'accueil.
            if (_station?.Surface == MenuSurface.Board && (page == StartPage.Busy || page == StartPage.Message)) page = StartPage.Home;
            foreach (var s in Stations) if (s.Has(page) && (_keyboard || !s.ScreenOnly)) return s;
            return _station ?? (Stations.Length > 0 ? Stations[0] : null); // attente, message : là où l'on est
        }

        /// <summary>Au casque : tourne le joueur face à l'accueil, au milieu de la planque. Au clavier : la caméra à sa place.</summary>
        void Place()
        {
            _placed = true;
            _glide = 1f;
            if (_station == null) return;
            _walk = null;
            if (_keyboard) { Inputs.Head.SetPositionAndRotation(_station.View.position, _station.View.rotation); return; }
            var rig = Inputs.transform;
            var ahead = Vector3.ProjectOnPlane(Inputs.Head.forward, Vector3.up);
            var wanted = _station.Shop ? Vector3.ProjectOnPlane(_station.View.forward, Vector3.up).normalized : Vector3.forward;
            if (ahead.sqrMagnitude > 1e-4f) rig.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(ahead, wanted, Vector3.up), 0f) * rig.rotation;
            var off = Inputs.Head.position - (_station.Shop ? _station.View.position : Vector3.zero);
            rig.position -= new Vector3(off.x, 0f, off.z);
        }

        /// <summary>Pose la page à sa place ; au clavier, la caméra y va.</summary>
        void GoToStation()
        {
            var next = StationOf(Model.Page);
            if (next == null) return;
            if (_shownPage != Model.Page)
            {
                bool grows = _shownPage.HasValue && Application.isPlaying;
                _shownPage = Model.Page;
                _pop = grows ? 0f : 1f;
                _popWithGlide = _keyboard && next != _station;
            }
            if (next == _station) { Pop(0f); return; }
            bool first = _station == null, wasShop = !first && _station.Shop;
            _station = next;
            if (next.Shop) { Annex.Unseen = transform; Annex.Enter(); }
            transform.SetPositionAndRotation(next.Page.position, next.Page.rotation);
            if (_keyboard) _glide = first ? 1f : 0f; // avant la taille de la page : elle suit le trajet
            Pop(0f);
            _depth[0] = _depth[1] = -1f;
            _walk = null;
            if (!_keyboard)
            {
                if (first) return;
                if (next.Shop || wasShop) StartCoroutine(Blink());
                return;
            }
            _from = new Pose(Inputs.Head.position, Inputs.Head.rotation);
            if (!first && (next.Shop || wasShop)) _walk = new MenuWalk(Route(next, next.Shop != wasShop), _from.rotation, next.View.rotation);
            if (first) Inputs.Head.SetPositionAndRotation(next.View.position, next.View.rotation);
        }

        /// <summary>Le chemin à pied : tout droit dans la pièce, par la porte d'une pièce à l'autre.</summary>
        Vector3[] Route(MenuStation to, bool throughDoor)
        {
            var points = new List<Vector3> { _from.position };
            if (throughDoor)
                for (int i = 0; i < Way.Length; i++)
                {
                    var p = Way[to.Shop ? i : Way.Length - 1 - i].position;
                    // Demi-tour en route : il ne repasse pas par là d'où il vient.
                    if (Vector3.Dot(to.View.position - p, p - _from.position) > 0f) points.Add(new Vector3(p.x, DesktopEyes, p.z));
                }
            points.Add(to.View.position);
            return points.ToArray();
        }

        /// <summary>Au casque : la vue s'éteint, on est ailleurs, elle se rallume. Rien ne défile.</summary>
        IEnumerator Blink()
        {
            if (_blinking) yield break; // il arrivera au dernier endroit demandé
            _blinking = true;
            if (!_veil)
            {
                _veil = PanelKit.Quad("Voile", Inputs.Head, Vector2.zero, new Vector2(1.2f, 1.2f), 0.12f, PanelMaterial);
                Own(_veil.sharedMaterial);
                _veil.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
                _veil.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
                _veil.sharedMaterial.renderQueue = 4000;
            }
            _veil.gameObject.SetActive(true);
            const float half = 0.18f;
            for (float t = 0f; t < half; t += Time.unscaledDeltaTime) { Veil(t / half); yield return null; }
            Veil(1f);
            Place();
            if (!_station.Shop) Annex.Leave();
            yield return null;
            yield return null;
            for (float t = 0f; t < half; t += Time.unscaledDeltaTime) { Veil(1f - t / half); yield return null; }
            _veil.gameObject.SetActive(false);
            _blinking = false;
        }

        void Veil(float dark) => _veil.sharedMaterial.SetColor(PanelKit.ColorId, new Color(0f, 0f, 0f, dark));

        /// <summary>La page sort de sa place en grandissant : avec la caméra qui arrive, ou tout de suite si l'on ne bouge pas.</summary>
        void Pop(float dt)
        {
            if (_station == null) return;
            _pop = _popWithGlide ? Mathf.Max(_pop, Mathf.Clamp01((_glide - 0.3f) / 0.7f)) : Mathf.Min(1f, _pop + dt / PageSeconds);
            float u = _pop - 1f;
            transform.localScale = _station.Page.lossyScale * Mathf.LerpUnclamped(PageFrom, 1f, 1f + 1.9f * u * u * u + 0.9f * u * u);
        }

        void Glide()
        {
            if (!_keyboard || _station == null) return;
            if (_walk != null)
            {
                var step = _walk.Step(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
                _glide = Mathf.Min(_walk.Part, 0.999f);
                Inputs.Head.SetPositionAndRotation(step.position, step.rotation);
                if (Inputs.Head.TryGetComponent(out Camera walker)) walker.fieldOfView = Field(walker, 0f);
                if (!_walk.Done) return;
                _walk = null;
                _from = new Pose(_station.View.position, _station.View.rotation);
                _glide = 1f;
                if (!_station.Shop) Annex.Leave();
            }
            _glide = Mathf.Min(1f, _glide + Time.unscaledDeltaTime / GlideSeconds);
            float k = _glide * _glide * (3f - 2f * _glide), t = Time.unscaledTime;
            var sway = new Vector3(Mathf.Sin(t * 0.37f), Mathf.Sin(t * 0.53f + 1f), 0f) * 0.006f; // la caméra respire
            Inputs.Head.SetPositionAndRotation(Vector3.Lerp(_from.position, _station.View.position, k) + _station.View.rotation * sway,
                Quaternion.Slerp(_from.rotation, _station.View.rotation, k));
            var eye = Inputs.Head.GetComponent<Camera>();
            if (Sheet && Sheet.Jolt != Vector3.zero) // la table encaisse le coup de tampon ; au casque, la vue ne bouge jamais
            {
                Inputs.Head.position += Inputs.Head.rotation * Sheet.Jolt;
                Inputs.Head.rotation *= Quaternion.Euler(0f, 0f, Sheet.Roll);
            }
            if (!eye) return;
            eye.fieldOfView = Field(eye, Mathf.Sin(Mathf.PI * _glide)); // on recule, on plonge
        }

        static float Field(Camera eye, float back) =>
            2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(30f * Mathf.Deg2Rad) * Mathf.Max(1f, 1.6f / eye.aspect) * (1f + WideOnTheWay * back));

        // ---------- Caméra sport ----------

        public void StartWatching()
        {
            Watching = true;
            _since = Time.frameCount;
            Sfx.Play2D(SoundId.MenuTape);
            Glow(-1);
            transform.localScale = Vector3.zero;
            _sign.gameObject.SetActive(false);
            if (!_rec)
            {
                _rec = PanelKit.Text("Enregistrement", Inputs.Head, new Vector2(-0.30f, 0.225f), new Vector2(0.5f, 0.1f), 0.26f, TextAlignmentOptions.TopLeft);
                _rec.transform.localPosition += Vector3.forward * 0.5f;
                if (TapeLook.Font) _rec.font = TapeLook.Font;
            }
            _rec.gameObject.SetActive(true);
            Watch();
        }

        void Watch()
        {
            var eye = Inputs.Head.GetComponent<Camera>();
            Inputs.Head.SetPositionAndRotation(Filming.Eye.position, Filming.Eye.rotation);
            eye.fieldOfView = MenuCamera.Field;
            float half = Mathf.Tan(MenuCamera.Field * 0.5f * Mathf.Deg2Rad) * 0.5f, side = half * eye.aspect;
            _rec.rectTransform.pivot = new Vector2(0f, 1f);
            _rec.transform.localPosition = new Vector3(-side + 0.06f, half - 0.05f, 0.5f);
            _rec.text = (Mathf.Repeat(Time.unscaledTime, 1.4f) < 0.9f ? "<color=#E0281E>REC</color>" : "   ") + "  " + System.DateTime.Now.ToString("HH:mm:ss")
                + (Model.Touch ? "\nToucher pour revenir" : "\nClic ou Échap pour revenir");
            Pointer pointer = TouchControls.Wanted ? Touchscreen.current : Mouse.current;
            bool back = pointer != null && pointer.press.wasPressedThisFrame || Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (back && Time.frameCount > _since) StopWatching();
        }

        int _since;

        public void StopWatching()
        {
            Watching = false;
            Sfx.Play2D(SoundId.MenuTape);
            _rec.gameObject.SetActive(false);
            _sign.gameObject.SetActive(true);
            _glide = 1f;
            Pop(0f);
            Glide();
        }

        // ---------- Pointeurs ----------

        bool Aim(Vector3 origin, Vector3 direction, out Vector2 at, out Vector3 world)
        {
            float s = Mathf.Max(1e-3f, transform.lossyScale.x);
            bool hit = ScreenRay.Hit(origin, direction, new Pose(transform.position, transform.rotation), StartMenuModel.PanelSize * s, out world, out at);
            at /= s;
            return hit;
        }

        /// <summary>Doigt qui traverse la page d'avant en arrière : appuie là où il passe.</summary>
        void Touch(HandSide side, Transform hand)
        {
            var p = transform.InverseTransformPoint(hand.position + hand.forward * Finger);
            float before = _depth[(int)side];
            _depth[(int)side] = p.z;
            if (before >= -0.004f || p.z < -0.004f || p.z > 0.15f) return;
            (_dragBy, _dragFinger) = ((int)side, true);
            if (PressAt(new Vector2(p.x, p.y))) VRFPS.Weapons.Haptics.Pulse(side, 0.4f, 0.04f);
        }

        void OnTrigger(HandSide hand)
        {
            var h = Inputs.Hand(hand);
            if (!Ready) return;
            bool page = Aim(h.position, h.forward, out var at, out _);
            if ((!page || Model.IndexAt(at) < 0) && ShowsTelevision(h.position, h.forward))
            {
                TurnOn();
                VRFPS.Weapons.Haptics.Pulse(hand, 0.3f, 0.03f);
                return;
            }
            if ((!page || Model.IndexAt(at) < 0) && Filming && Filming.Pointed(h.position, h.forward))
            {
                Sfx.Play2D(SoundId.MenuSelect);
                Filming.OpenScreen(Inputs.Head.position);
                return;
            }
            if ((!page || Model.IndexAt(at) < 0) && Annex && Annex.Under(new Ray(h.position, h.forward)) is ScreenButton b && b)
            {
                Sfx.Play2D(SoundId.MenuSelect);
                b.Pressed?.Invoke();
                VRFPS.Weapons.Haptics.Pulse(hand, 0.3f, 0.03f);
                return;
            }
            if (!page) return;
            (_dragBy, _dragFinger) = ((int)hand, false);
            if (PressAt(at)) VRFPS.Weapons.Haptics.Pulse(hand, 0.3f, 0.03f);
        }

        /// <summary>Appuie sur le bouton sous ce point du panneau. Faux : pas de bouton actif à cet endroit.</summary>
        public bool PressAt(Vector2 at)
        {
            int i = Model.IndexAt(at);
            return i >= 0 && PressItem(i, at.x);
        }

        bool PressItem(int i, float x = 0f)
        {
            bool on = Model.Items[i].Enabled;
            if (Model.Items[i].Action is StartAction.Volume or StartAction.Mouse)
            {
                _drag = _slider = Model.Items[i].Action;
                Drag(x);
                return true;
            }
            bool lever = _station?.Surface == MenuSurface.Board && Board && on;
            if (lever) Board.Press(Model.Items[i]);
            int key = _station?.Surface == MenuSurface.Radio && Radio ? RadioKeys.Of(Model.Items[i]) : -1;
            if (key >= 0) Radio.Press(key);
            bool pen = _station?.Surface == MenuSurface.Keys && Model.Items[i].Action == StartAction.Bind; // le stylo fait son bruit
            if (key < 0 && !lever && !pen || !on) Sfx.Play2D(on ? SoundId.MenuSelect : SoundId.MenuDenied);
            Do(Model.Press(i));
            return on;
        }

        // Curseur tenu : par la souris ou le doigt sur l'écran (−1), ou au casque par une main (gâchette, ou doigt posé dessus).
        StartAction _drag, _slider = StartAction.Volume;
        int _dragBy;
        bool _dragFinger;

        void Drag(float x)
        {
            var order = Model.Slide(_drag, x);
            if (order == StartOrder.None) return;
            Do(order);
            Sfx.Play2D(SoundId.MenuHover, 0.5f);
            if (_dragBy >= 0) VRFPS.Weapons.Haptics.Pulse((HandSide)_dragBy, 0.15f, 0.015f);
        }

        void HoldSlider()
        {
            if (_drag == StartAction.None) return;
            if (_dragBy < 0)
            {
                Pointer pointer = TouchControls.Wanted ? Touchscreen.current : Mouse.current;
                var eye = Inputs.Head.GetComponent<Camera>();
                if (pointer == null || !pointer.press.isPressed || !eye) { _drag = StartAction.None; return; }
                var ray = eye.ScreenPointToRay(pointer.position.ReadValue());
                if (Aim(ray.origin, ray.direction, out var at, out _)) Drag(at.x);
                return;
            }
            var h = Inputs.Hand((HandSide)_dragBy);
            if (_dragFinger)
            {
                var p = transform.InverseTransformPoint(h.position + h.forward * Finger);
                if (p.z < -0.02f || p.z > 0.15f) _drag = StartAction.None; else Drag(p.x);
            }
            else if (!Inputs.TriggerHeld((HandSide)_dragBy)) _drag = StartAction.None;
            else if (Aim(h.position, h.forward, out var at, out _)) Drag(at.x);
        }

        void Update()
        {
            if (Watching) { Watch(); return; }
            Glide();
            if (Annex && Annex.Shown) Annex.Step(Inputs.Head.position, _keyboard ? (Pose?)null : new Pose(Inputs.Head.position, Inputs.Head.rotation), Model.Outfit, Model.Figure, Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            StripLamp.Attend(_keyboard && _station != null && _station.Surface is MenuSurface.Map or MenuSurface.Board or MenuSurface.Keys, Time.unscaledDeltaTime);
            Shiver();
            if (_pop < 1f) Pop(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            if (Model.Version != _shown && _placed) Show();
            if (!Ready || TouchEditor.Open) return;
            if (_askIcon && Model.Page == StartPage.Home && _glide >= 1f && _walk == null)
            {
                _askIcon = false;
                DesktopIcon.Asked();
                Model.AskIcon();
            }
            bool heard = Listen();
            HoldSlider();
            int hover = -1;
            ScreenButton board = null;
            if (_keyboard)
            {
                Pointer pointer = TouchControls.Wanted ? Touchscreen.current : Mouse.current;
                if (_walk != null && pointer != null && pointer.press.wasPressedThisFrame) { _walk.Finish(); return; } // un clic écourte le trajet
                var eye = Inputs.Head.GetComponent<Camera>();
                if (pointer != null && eye)
                {
                    var ray = eye.ScreenPointToRay(pointer.position.ReadValue());
                    if (Aim(ray.origin, ray.direction, out var at, out _))
                    {
                        hover = Model.IndexAt(at);
                        float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
                        if (wheel != 0f && hover >= 0 && Model.Items[hover].Action is StartAction.Volume or StartAction.Mouse) NudgeSlider(Model.Items[hover].Action, wheel > 0f ? 1 : -1);
                        if (!heard && pointer.press.wasPressedThisFrame) { _dragBy = -1; PressAt(at); }
                    }
                    if (hover < 0 && _walk == null && Annex) board = Annex.Under(ray);
                    if (board && pointer.press.wasPressedThisFrame) { Sfx.Play2D(SoundId.MenuSelect); board.Pressed?.Invoke(); }
                    bool tele = hover < 0 && _glide >= 1f && ShowsTelevision(ray.origin, ray.direction);
                    if (Television) Television.Hint(tele && Mouse.current != null);
                    if (tele && !heard && pointer.press.wasPressedThisFrame) { TurnOn(); return; }
                    if (hover < 0 && !heard && pointer.press.wasPressedThisFrame && _glide >= 1f && Filming && Filming.Pointed(ray.origin, ray.direction)) { StartWatching(); return; }
                }
            }
            else
                foreach (var side in BothHands.Sides)
                {
                    var h = Inputs.Hand(side);
                    if (side == BothHands.Sides[0] && Television) Television.Hint(false);
                    if (Inputs.IsTracked(side) && ShowsTelevision(h.position, h.forward)) Television.Hint(true);
                    Touch(side, h);
                    bool hit = Aim(h.position, h.forward, out var at, out var world);
                    var line = _lasers[(int)side];
                    line.enabled = Inputs.IsTracked(side);
                    line.SetPosition(0, h.position);
                    line.SetPosition(1, hit ? world : h.position + h.forward * LaserLength);
                    if (hit && Model.IndexAt(at) is int i && i >= 0) hover = i;
                    else if (Annex && Annex.Under(new Ray(h.position, h.forward)) is ScreenButton b && b) board = b;
                }
            if (board != _onBoard) { if (_onBoard) _onBoard.SetHover(false); _onBoard = board; if (board) board.SetHover(true); }
            if (!heard) Keys();
            Model.Roll(Time.unscaledDeltaTime);
            Glow(hover);
        }

        /// <summary>
        /// Page « Touches », une commande attend la sienne : la première touche enfoncée est pour elle. Un clic sur un autre bouton de la page
        /// reste un clic. Vrai : l'appui de cette image a servi.
        /// </summary>
        bool Listen()
        {
            if (Model.Listening < 0 || !_keyboard) return false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Model.StopListening(); return true; }
            int code = KeyMap.Heard(Keyboard.current, Mouse.current);
            if (code == 0) return false;
            var eye = Inputs.Head.GetComponent<Camera>();
            if (code == KeyMap.MouseBase && eye)
            {
                var ray = eye.ScreenPointToRay(Mouse.current.position.ReadValue());
                int over = Aim(ray.origin, ray.direction, out var at, out _) ? Model.IndexAt(at) : -1;
                if (over >= 0 && !(Model.Items[over].Action == StartAction.Bind && Model.Items[over].Index == Model.Listening)) return false;
            }
            KeyMap.Set((GameKey)Model.Listening, code);
            if (_station?.Surface != MenuSurface.Keys) Sfx.Play2D(SoundId.MenuSelect);
            Model.StopListening();
            return true;
        }

        void NudgeSlider(StartAction slider, int step)
        {
            _slider = slider;
            var order = Model.Nudge(slider, step);
            if (order == StartOrder.None) return;
            Do(order);
            Sfx.Play2D(SoundId.MenuHover, 0.5f);
        }

        // Poste de liaison et porte : la ligne choisie, à la souris ou aux flèches ; Entrée l'appuie.
        int _cursor = -1;
        (StartAction, int) _again; // bouton déjà survolé avant que la page soit refaite : il ne resonne pas
        bool ByCursor => _station != null && (_station.Surface == MenuSurface.Terminal || _station.Surface == MenuSurface.Door);

        // ---------- Télévision ----------

        bool ShowsTelevision(Vector3 from, Vector3 way) => Television && Model.Page == StartPage.Home && Television.Pointed(from, way);

        bool _askIcon;
        CassetteDeck _deck;
        /// <summary>Allume la télévision, comme d'un clic dessus.</summary>
        public void OpenTelevision() => TurnOn();

        void TurnOn()
        {
            Sfx.Play2D(SoundId.MenuTape);
            if (!_deck) _deck = CassetteDeck.On(Television.transform, Model);
            Model.OpenTapes();
        }

        /// <summary>Lit les parties filmées, sans retenir le menu ; celle qui vient de finir est peut-être encore en train de s'écrire.</summary>
        IEnumerator ReadTapes()
        {
            string folder = TapeRecorder.Folder;
            var read = TapeRecorder.Writing.ContinueWith(_ => VideoTape.Load(folder));
            while (!read.IsCompleted) yield return null;
            if (read.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) { Model.SetTapes(read.Result); LoadingScreen.Tapes = read.Result; }
        }

        void MoveCursor(int step)
        {
            var items = Model.Items;
            for (int i = _cursor < 0 ? (step > 0 ? 0 : items.Count - 1) : _cursor + step; i >= 0 && i < items.Count; i += step)
                if (items[i].Button) { SetCursor(i); Sfx.Play2D(SoundId.MenuHover, 0.35f); return; }
        }

        void SetCursor(int i)
        {
            _cursor = i;
            bool terminal = _station?.Surface == MenuSurface.Terminal;
            if (terminal)
                for (int j = 0; j < Model.Items.Count; j++)
                    if (Model.Items[j].Button)
                    {
                        _texts[j].text = (j == i ? "> " : "  ") + Model.Items[j].Label.ToUpperInvariant();
                        _texts[j].color = j == i ? TerminalFace.Dark : TerminalFace.Ink;
                    }
            if (Terminal && terminal) Terminal.Point(i);
            if (Door) Door.Point(i >= 0 && _station?.Surface == MenuSurface.Door ? Model.Items[i].Action : StartAction.None);
        }

        void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (Model.Page == StartPage.Settings)
            {
                // Flèches : gauche et droite règlent un curseur, haut et bas en changent.
                if (k.upArrowKey.wasPressedThisFrame) _slider = StartAction.Volume;
                if (k.downArrowKey.wasPressedThisFrame) _slider = StartAction.Mouse;
                if (k.leftArrowKey.wasPressedThisFrame) NudgeSlider(_slider, -1);
                if (k.rightArrowKey.wasPressedThisFrame) NudgeSlider(_slider, 1);
            }
            if (ByCursor)
            {
                if (k.upArrowKey.wasPressedThisFrame) MoveCursor(-1);
                if (k.downArrowKey.wasPressedThisFrame) MoveCursor(1);
                if ((k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && _cursor >= 0) { PressItem(_cursor); return; }
            }
            if (Model.Page == StartPage.Tapes)
            {
                bool enter = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                int Step(ButtonControl more, ButtonControl less) => (more.wasPressedThisFrame ? 1 : 0) - (less.wasPressedThisFrame ? 1 : 0);
                if (Model.TapeKey(Step(k.rightArrowKey, k.leftArrowKey), Step(k.downArrowKey, k.upArrowKey), enter)) Sfx.Play2D(enter ? SoundId.MenuTape : SoundId.MenuHover, enter ? 1f : 0.35f);
            }
            bool radio = Radio && Model.Page == StartPage.Join;
            if (k.backspaceKey.wasPressedThisFrame) { if (radio) Radio.Press(RadioKeys.Erase); Model.Erase(); }
            if (k.escapeKey.wasPressedThisFrame && Model.Escape(out var order))
            {
                if (radio) Radio.Press(RadioKeys.Back); else Sfx.Play2D(SoundId.MenuSelect);
                Do(order);
            }
            if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) { if (radio) Radio.Press(RadioKeys.Paste); Do(StartOrder.Paste); }
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { if (radio) Radio.Press(RadioKeys.Join); Do(Model.Enter()); }
        }

        void OnText(char c)
        {
            if (!Ready || char.IsControl(c)) return;
            if (Radio && Model.Page == StartPage.Join && RadioKeys.Of(c) >= 0) Radio.Press(RadioKeys.Of(c)); // la touche s'enfonce comme au doigt
            Model.Type(c.ToString());
        }

        // ---------- Effets ----------

        void Do(StartOrder order)
        {
            switch (order)
            {
                case StartOrder.Host:
                    if (Model.Page == StartPage.Create && Sheet) StartCoroutine(StampThenPlay());
                    else Play(new MatchRequest { Setup = Model.Setup });
                    break;
                case StartOrder.MakeIcon:
                {
                    bool made = DesktopIcon.Make();
                    Model.CanMakeIcon = !made;
                    Model.ShowMessage(made ? "L'icône VRFPS est sur le bureau." : "Windows n'a pas voulu créer l'icône.", "Icône du bureau", false);
                    break;
                }
                case StartOrder.Analyse:
                    if (_deck) _deck.Analyse(); else Model.ReelEnds("");
                    break;
                case StartOrder.StopReel:
                    if (_deck) _deck.Halt();
                    break;
                case StartOrder.Training:
                    Play(new MatchRequest { Setup = MatchSetup.Range, Training = true });
                    break;
                case StartOrder.Join:
                    _search = StartCoroutine(Search(Model.Code));
                    break;
                case StartOrder.Headset:
                    if (!Model.InHeadset) StartCoroutine(OpenHeadset());
                    break;
                case StartOrder.Keyboard:
                    _opening = false;
                    ChooseKeyboard(true);
                    Model.ShowHome();
                    Show();
                    Place();
                    break;
                case StartOrder.Settings:
                    PlayerPrefs.SetInt(Weapons.HolsterRig.PrefKey(SettingId.Immersion), Model.Immersion);
                    PlayerPrefs.SetInt(Weapons.HolsterRig.PrefKey(SettingId.OutfitColor), Model.Outfit);
                    PlayerPrefs.SetInt(Weapons.HolsterRig.PrefKey(SettingId.Figure), Model.Figure);
                    Preferences.Camp = Model.Camp;
                    Preferences.Save(Model.Choices);
                    break;
                case StartOrder.ResetKeys:
                    KeyMap.Reset();
                    Sfx.Play2D(SoundId.TicketPrint, 0.6f); // feuille neuve
                    Model.StopListening();
                    break;
                case StartOrder.TouchKeys:
                    TouchEditor.Begin();
                    break;
                case StartOrder.Update:
                    _search = StartCoroutine(RunUpdate());
                    break;
                case StartOrder.Cancel:
                    _stopFetch?.Cancel();
                    if (_opening) { _opening = false; ChooseKeyboard(false); }
                    if (_search != null) StopCoroutine(_search);
                    _search = null;
                    break;
                case StartOrder.Paste:
                    Model.Type(GUIUtility.systemCopyBuffer);
                    break;
                case StartOrder.Quit:
                    if (!_keyboard) { Application.Quit(); break; }
                    Ready = false;
                    CameraCut.Play(() => { Application.Quit(); if (Application.isEditor) Ready = true; });
                    break;
            }
        }

        IEnumerator CutAt(float at)
        {
            Model.Open(StartPage.Quit);
            yield return new WaitForSecondsRealtime(3f);
            CameraCut.Hold = at;
            Do(StartOrder.Quit);
        }

        // ---------- Mise à jour ----------

        static Release s_update; // gardée d'un retour au menu à l'autre
        static bool s_checked;
        CancellationTokenSource _stopFetch;

        /// <summary>Une fois par lancement, sans rien dire s'il n'y a pas de réseau : le bouton de l'accueil annonce une version plus récente.</summary>
        IEnumerator LookForUpdate()
        {
            if (!s_checked && !Application.isEditor)
            {
                s_checked = true;
                Updater.Tidy();
                var ask = Updater.Check();
                while (!ask.IsCompleted) yield return null;
                s_update = ask.Result.Found;
            }
            if (s_update != null) Model.OfferUpdate(s_update.Version);
            if (s_update != null && Updater.Rehearsal) { Model.Open(StartPage.Update); yield return new WaitForSeconds(2f); Do(StartOrder.Update); }
        }

        static int s_halts; // installations arrêtées depuis que l'appli est téléchargée

        IEnumerator RunUpdate()
        {
            if (s_update == null)
            {
                Model.ShowBusy("Appel du dépôt des versions…", "Recherche");
                var ask = Updater.Check();
                while (!ask.IsCompleted) yield return null;
                var a = ask.Result;
                if (a.Error != null) { Model.ShowMessage(a.Error, "Pas de liaison"); yield break; }
                if (a.PageOnly)
                {
                    Application.OpenURL(Updater.Page);
                    Model.ShowMessage("La page des versions s'ouvre dans ton navigateur" + (Model.InHeadset ? ", sur l'écran du PC." : ".") + $" Tu as la version {Application.version}.", "Page des versions", false);
                    yield break;
                }
                if (a.Found == null) { Model.ShowMessage($"Tu as la dernière version ({Application.version}).", "Tout est à jour", false); yield break; }
                s_update = a.Found;
                Model.OfferUpdate(s_update.Version);
                Model.Open(StartPage.Update); // elle dit laquelle ; rien n'est reçu sans son accord
                Sfx.Play2D(SoundId.Confirm, 0.6f);
                _search = null;
                yield break;
            }
            bool phone = Application.isMobilePlatform;
            if (phone && !Updater.MayInstall)
            {
                // Une seule fois : Android demande d'autoriser le jeu à installer ses mises à jour.
                Model.ShowBusy("Android va te demander d'autoriser le jeu à se mettre à jour. Active l'autorisation, puis reviens ici.", "Autorisation");
                yield return new WaitForSeconds(2.5f);
                Updater.AskToInstall();
                yield return new WaitForSeconds(1f);
                while (!Application.isFocused) yield return null;
                yield return new WaitForSeconds(0.5f);
                if (!Updater.MayInstall) { Model.ShowMessage("Sans cette autorisation, le jeu ne peut pas se mettre à jour tout seul. Tu peux réessayer.", "Autorisation refusée"); yield break; }
            }
            if (phone && s_halts > 0 && Updater.AppReady)
            {
                // Déjà téléchargée et vérifiée : on passe par l'installateur du téléphone, puis en dernier recours par la page des versions.
                string closed = s_halts++ == 1 ? Updater.OpenApp() : "";
                if (closed == null) { Model.ShowMessage("L'installateur du téléphone s'ouvre. Si rien ne change, appuie encore sur « Installer » : la page des versions s'ouvrira.", "Installation"); yield break; }
                Application.OpenURL(Updater.Page);
                Model.ShowMessage((closed.Length > 0 ? closed + " " : "") + "La page des versions s'ouvre : prends le fichier .apk et installe-le par-dessus le jeu, sans le désinstaller.");
                yield break;
            }
            s_halts = 0;
            var progress = new Updater.Progress();
            _stopFetch = new CancellationTokenSource();
            var fetch = Updater.Fetch(s_update, progress, _stopFetch.Token);
            while (!fetch.IsCompleted)
            {
                if (progress.Comparing) Model.ShowProgress("Comparaison avec ta version", "Comparaison", progress.Part, 0);
                else if (progress.Building) Model.ShowProgress("Préparation", "Préparation", progress.Part, 0);
                else Model.ShowProgress($"Téléchargement de la version {s_update.Version}{UpdateRules.Weight(progress.Bytes)}", "Réception de la " + s_update.Version, progress.Part, progress.Bytes);
                yield return null;
            }
            _search = null;
            if (fetch.Result != null) { Model.ShowMessage(fetch.Result); yield break; }
            if (phone)
            {
                Model.ShowBusy("Installation… Le jeu se ferme ; rouvre-le ensuite.", $"Version {s_update.Version} reçue et vérifiée");
                yield return new WaitForSeconds(0.8f);
                string refused = Updater.InstallApp();
                while (refused == null) { yield return new WaitForSeconds(0.3f); refused = Updater.InstallAnswer; }
                if (refused.StartsWith(Updater.Mute) && Updater.OpenApp() == null)
                {
                    s_halts = 2;
                    Model.ShowMessage("L'installateur du téléphone s'ouvre : accepte la mise à jour. Si rien ne s'ouvre, appuie encore sur « Installer » : la page des versions s'ouvrira.", "Installation");
                    yield break;
                }
                if (refused.StartsWith(Updater.Mute)) refused = Updater.Halted + refused.Substring(Updater.Mute.Length);
                bool halted = refused.StartsWith(Updater.Halted);
                s_halts = 1; // la prochaine fois : autrement, sans retélécharger
                string why = halted ? refused.Substring(Updater.Halted.Length) : refused;
                Model.ShowMessage((halted ? "Installation arrêtée par le téléphone" + (why.Length > 0 ? " (" + why + ")." : ".") : why) + " Appuie encore sur « Installer » : le téléphone s'en chargera, sans retélécharger.");
                yield break;
            }
            Model.ShowBusy("Le jeu se ferme, se met à jour et se rouvre…", $"Version {s_update.Version} reçue et vérifiée");
            yield return new WaitForSeconds(1.2f);
            if (Updater.Install()) Application.Quit();
            else Model.ShowMessage("La mise à jour n'a pas pu démarrer. Réessaie plus tard.");
        }

        /// <summary>D'abord autour de soi (réseau local), puis dans l'annuaire.</summary>
        IEnumerator Search(string code)
        {
            Model.Call(code);
            for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime) yield return null; // le temps de voir la radio appeler
            var near = LanBeacon.Search(code);
            while (!near.IsCompleted) yield return null;
            if (near.Result != null)
            {
                yield return Linked();
                Play(new MatchRequest { Client = true, Code = code, Address = near.Result.Address.ToString(), Port = (ushort)near.Result.Port });
                yield break;
            }
            var far = CodeBook.Find(code);
            while (!far.IsCompleted) yield return null;
            var answer = far.Result;
            if (answer.Error != null)
            {
                _search = null;
                Model.NoAnswer(answer.Unknown ? "Aucune partie à ce code" : answer.Error == CodeBook.Silent ? "Pas de réponse : vérifie Internet" : answer.Error);
                Sfx.Play2D(SoundId.MenuDenied);
                yield break;
            }
            yield return Linked();
            Play(new MatchRequest { Client = true, Code = code, Address = BridgeRules.HostName(answer.Address), Bridge = true });
        }

        /// <summary>« RELIÉ » : les lampes se calment, puis la partie se charge.</summary>
        IEnumerator Linked()
        {
            Model.Linked();
            Sfx.Play2D(SoundId.Confirm, 0.6f);
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime) yield return null;
            _search = null;
        }

        /// <summary>« Lancer la partie » : le tampon de son camp s'abat sur la carte, puis la partie se charge.</summary>
        IEnumerator StampThenPlay()
        {
            Ready = false;
            Glow(-1);
            Sheet.Hit(Model.Camp);
            yield return new WaitForSecondsRealtime(MapSheet.Strike);
            if (!_keyboard) foreach (var side in BothHands.Sides) VRFPS.Weapons.Haptics.Pulse(side, 0.7f, 0.06f);
            while (Sheet.Striking) yield return null;
            Play(new MatchRequest { Setup = Model.Setup });
        }

        void Play(MatchRequest request)
        {
            Ready = false;
            if (Model.Page != StartPage.Join) Model.ShowBusy("Chargement…"); // la radio, elle, reste reliée
            SessionBootstrap.Request = request;
            LoadingScreen.Load(request);
        }

        // ---------- Dessin ----------

        void Build()
        {
            if (!PanelMaterial) PanelMaterial = Own(new Material(Shader.Find("VRFPS/Panel")));
            // Ombre douce derrière les lignes de l'accueil : elles se lisent sur le ciel comme sur les murs.
            _shade = PanelKit.Quad("Ombre", transform, new Vector2(-0.25f, 0f), new Vector2(2.1f, 1.9f), 0.01f, PanelMaterial);
            Own(_shade.sharedMaterial);
            _shade.sharedMaterial.SetTexture("_MainTex", Shade());
            _shade.sharedMaterial.SetColor(PanelKit.ColorId, new Color(0.02f, 0.025f, 0.03f, 0.78f));
            _shade.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
            _shade.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
            _shade.sharedMaterial.renderQueue = _shade.sharedMaterial.shader.renderQueue - 5; // toujours sous les boutons
            _beam = Mark("Survol", TapeLook.Fade, new Color(PanelKit.Accent.r, PanelKit.Accent.g, PanelKit.Accent.b, 0.26f), 0.004f);
            _edge = Mark("Bord", Texture2D.whiteTexture, PanelKit.Accent, 0.003f);
            _arrow = Mark("Triangle", TapeLook.Arrow, PanelKit.Accent, 0f);
            // Le titre est accroché dans le décor : il ne suit pas la page.
            _sign = new GameObject("Titre").transform;
            _sign.SetParent(transform.parent, false);
            if (Stations.Length > 0 && Stations[0].Page)
            {
                _sign.SetPositionAndRotation(Stations[0].Page.position, Stations[0].Page.rotation);
                _sign.localScale = Stations[0].Page.lossyScale;
            }
            if (!Logo) return;
            const float wide = 0.95f;
            _logo = PanelKit.Quad("Logo", _sign, new Vector2(-0.80f + wide / 2f, 0.38f), new Vector2(wide, wide * Logo.height / Logo.width), 0f, PanelMaterial);
            Own(_logo.sharedMaterial);
            _logo.sharedMaterial.SetTexture("_MainTex", Logo);
            _logo.sharedMaterial.SetColor(PanelKit.ColorId, Color.white);
            _logo.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
            _logo.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
        }

        Renderer Mark(string name, Texture2D image, Color color, float z)
        {
            var q = PanelKit.Quad(name, transform, Vector2.zero, Vector2.one, z, PanelMaterial);
            var m = Own(q.sharedMaterial);
            m.SetTexture("_MainTex", image);
            m.SetColor(PanelKit.ColorId, color);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            q.gameObject.SetActive(false);
            return q;
        }

        /// <summary>Ligne de l'accueil que l'on vise : fond ambré qui s'efface, bord et triangle.</summary>
        void Underline(int i)
        {
            bool on = i >= 0 && (_station?.Surface ?? MenuSurface.Air) == MenuSurface.Air && Model.Items[i].Button && Model.Items[i].Enabled;
            _beam.gameObject.SetActive(on);
            _edge.gameObject.SetActive(on);
            _arrow.gameObject.SetActive(on);
            if (!on) return;
            var it = Model.Items[i];
            float left = it.Center.x - it.Size.x / 2f, y = it.Center.y, h = it.Size.y;
            void Put(Renderer r, float x, float w, float tall)
            {
                r.transform.localPosition = new Vector3(x + w / 2f, y, r.transform.localPosition.z);
                r.transform.localScale = new Vector3(w, tall, 1f);
                r.sharedMaterial.SetFloat(PanelKit.AspectId, w / tall);
            }
            Put(_beam, left - 0.012f, it.Size.x, h);
            Put(_edge, left - 0.012f, 0.006f, h);
            float side = Mathf.Min(0.036f, h * 0.45f);
            Put(_arrow, left + 0.004f, side, side);
            _quads[i].gameObject.SetActive(false); // le triangle prend la place du repère
        }

        /// <summary>La ligne survolée grésille un instant, comme dans le menu en partie ; pas sur les objets, ni avec le rendu net.</summary>
        void Crackle(int i)
        {
            _crackle ??= new TapeCrackle(System.Environment.TickCount);
            if (!(_keyboard ? Preferences.Film : Model.Immersion > 0) || !_crackle.Enter(Time.unscaledTime)) { Sfx.Play2D(SoundId.MenuHover, 0.35f); return; }
            Calm();
            if (!_tapes.TryGetValue(i, out var tape)) _tapes[i] = tape = new TapeText(_texts[i]);
            tape.Follow();
            tape.Paint(_texts[i].color, 1f);
            _bent = i;
            Sfx.Play2D(SoundId.MenuTape);
        }

        void Shiver()
        {
            if (_bent < 0) return;
            float now = Time.unscaledTime, power = _crackle.Power(now);
            if (power <= 0f) Calm();
            else _tapes[_bent].Bend(power, _crackle.Step(now), 4f);
        }

        void Calm()
        {
            if (_bent < 0) return;
            _tapes[_bent].Bend(0f, 0, 4f);
            _tapes[_bent].Paint(_texts[_bent].color, 0f);
            _bent = -1;
        }

        Texture2D _shadeImage;
        /// <summary>Tache sans bord : pleine à gauche du centre, nulle au bord.</summary>
        Texture2D Shade()
        {
            const int n = 64;
            _shadeImage = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(Mathf.Pow((u + 0.12f) * 1.05f, 4f) + v * v * v * v));
                    _shadeImage.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            _shadeImage.Apply();
            return _shadeImage;
        }

        Material Own(Material m)
        {
            _owned.Add(m);
            return m;
        }

        /// <summary>Refait l'affichage d'après le modèle ; panneaux et textes resservent d'une page à l'autre.</summary>
        readonly List<(StartAction, int)> _drawn = new List<(StartAction, int)>();

        void Show()
        {
            _shown = Model.Version;
            _again = _hover >= 0 && _hover < _drawn.Count ? _drawn[_hover] : default;
            _drawn.Clear();
            foreach (var it in Model.Items) _drawn.Add((it.Action, it.Index));
            _hover = -1;
            Calm();
            GoToStation();
            Underline(-1);
            var items = Model.Items;
            var surface = _station?.Surface ?? MenuSurface.Air;
            if (_shade) _shade.gameObject.SetActive(surface == MenuSurface.Air);
            for (int i = _texts.Count; i < items.Count; i++)
            {
                var q = PanelKit.Quad("Bouton" + i, transform, Vector2.zero, Vector2.one, 0f, PanelMaterial);
                Own(q.sharedMaterial);
                _quads.Add(q);
                _texts.Add(PanelKit.Text("Texte" + i, transform, Vector2.zero, Vector2.one, 1f, TextAlignmentOptions.Center));
            }
            for (int i = 0; i < _texts.Count; i++)
            {
                bool used = i < items.Count;
                _texts[i].gameObject.SetActive(used);
                _quads[i].gameObject.SetActive(used && items[i].Button);
                if (used) Draw(i, items[i], surface);
            }
            if (Radio) Radio.Show(Model, Application.isPlaying);
            if (Board) Board.Show(Model, Application.isPlaying);
            if (Terminal) Terminal.Show(Model, surface == MenuSurface.Terminal ? _texts : null, Application.isPlaying);
            if (Television) Television.Show(Model, surface == MenuSurface.Television);
            if (Keysheet) Keysheet.Show(Model, surface == MenuSurface.Keys ? _texts : null, Application.isPlaying);
            int first = -1;
            if (surface == MenuSurface.Terminal) for (int i = items.Count - 1; i >= 0; i--) if (items[i].Button) first = i;
            SetCursor(first);
            if (!Sheet) return;
            if (surface == MenuSurface.Map) Sheet.Show(items, Application.isPlaying);
            else Sheet.Hide();
        }

        void Draw(int i, StartItem it, MenuSurface surface)
        {
            var t = _texts[i];
            bool photo = it.Action == StartAction.Map, line = surface == MenuSurface.Air;
            const float caption = 0.045f;
            var center = photo ? it.Center + Vector2.down * (it.Size.y - caption) / 2f : it.Center;
            float shift = line ? 0.05f : 0f;
            t.transform.localPosition = new Vector3(center.x + shift, center.y, -0.002f);
            t.rectTransform.sizeDelta = photo ? new Vector2(it.Size.x, caption) : it.Size - new Vector2(shift, 0f);
            t.alignment = line ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            t.textWrappingMode = it.Button ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            t.overflowMode = it.Button ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            t.text = it.Label;
            bool title = it.FontSize >= 0.55f && it.Button && it.Label.Length > 1;
            t.fontStyle = title ? FontStyles.UpperCase | FontStyles.Bold : surface == MenuSurface.Paper && !it.Button ? FontStyles.Bold : FontStyles.Normal;
            t.characterSpacing = title ? 1f : 0f;
            t.enableAutoSizing = surface == MenuSurface.Radio;
            t.fontSize = it.FontSize;
            t.color = TextColor(it, surface, false);
            t.enabled = true;
            bool typed = surface == MenuSurface.Map;
            if (!_plain) _plain = t.font;
            if (typed)
            {
                bool heavy = it.Action == StartAction.Launch || it.Action == StartAction.Back || !it.Button && it.FontSize >= 0.37f;
                t.font = (heavy ? TapeLook.Typed : TapeLook.TypedLight) ?? _plain;
                t.fontStyle = FontStyles.Normal;
                t.characterSpacing = 0f;
                t.overflowMode = TextOverflowModes.Overflow;
                t.transform.localPosition = new Vector3(center.x, center.y, MapSheet.Deep);
            }
            else if (t.font != _plain) t.font = _plain;
            t.OnPreRenderText -= MapSheet.Type;
            if (typed) t.OnPreRenderText += MapSheet.Type;
            if (typed) { _quads[i].gameObject.SetActive(false); return; } // rien que des mots sur la carte ; ses photos y sont punaisées
            t.OnPreRenderText -= MapSheet.TypeSmall;
            if (surface == MenuSurface.Keys)
            {
                _quads[i].gameObject.SetActive(false);
                (t.characterSpacing, t.overflowMode, t.textWrappingMode) = (0f, TextOverflowModes.Overflow, TextWrappingModes.NoWrap);
                KeySheet.Write(t, it, Model);
                t.OnPreRenderText += MapSheet.TypeSmall;
                return;
            }
            if (surface == MenuSurface.Door) { t.gameObject.SetActive(false); _quads[i].gameObject.SetActive(false); return; } // peint sur l'écriteau
            if (surface == MenuSurface.Terminal)
            {
                _quads[i].gameObject.SetActive(false);
                t.font = TapeLook.Screen ?? _plain;
                (t.fontStyle, t.characterSpacing) = (FontStyles.Normal, 0f);
                (t.alignment, t.textWrappingMode, t.overflowMode) = (TextAlignmentOptions.Left, TextWrappingModes.NoWrap, TextOverflowModes.Overflow);
                t.color = it.Enabled ? TerminalFace.Ink : TerminalFace.Asleep;
                t.transform.localPosition = new Vector3(it.Center.x + (it.Button ? 22f * TerminalPage.Pixel : 0f), it.Center.y, TerminalFace.TextDepth);
                return;
            }
            if (surface == MenuSurface.Television)
            {
                _quads[i].gameObject.SetActive(false);
                t.font = TapeLook.Screen ?? _plain;
                (t.fontStyle, t.characterSpacing) = (FontStyles.Normal, 0f);
                (t.alignment, t.textWrappingMode, t.overflowMode) = (!it.Button && it.Index == 1 ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, TextWrappingModes.NoWrap, TextOverflowModes.Overflow);
                t.color = !it.Enabled ? TapeFace.Dim : it.Selected ? TapeDark : TapeFace.Ink;
                t.transform.localPosition = new Vector3(it.Center.x + (it.Button ? (TapePage.Shift + (it.Action == StartAction.Tape ? 8f : 0f)) * TapePage.Pixel : 0f), it.Center.y, TapeFace.TextDepth);
                return;
            }
            if (surface == MenuSurface.Board)
            {
                // Tout est modelé et gravé ; il ne reste que les chiffres des deux afficheurs.
                t.gameObject.SetActive(!it.Button);
                _quads[i].gameObject.SetActive(false);
                t.font = TapeLook.Screen ?? _plain;
                t.text = it.Label.Replace(" %", "<size=64%> %</size>");
                t.transform.localPosition = new Vector3(it.Center.x, it.Center.y, BoardFace.TextDepth);
                return;
            }
            if (surface == MenuSurface.Radio)
            {
                // Les touches sont modelées, leurs lettres peintes dessus ; il ne reste que la ligne lumineuse, au fond de l'afficheur.
                t.gameObject.SetActive(!it.Button);
                _quads[i].gameObject.SetActive(false);
                t.transform.localPosition = new Vector3(it.Center.x, it.Center.y, RadioFace.TextDepth);
                t.fontSizeMax = it.FontSize;
                t.fontSizeMin = it.FontSize * 0.5f;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.characterSpacing = it.Label.Length > 20 ? 6f : 20f;
                return;
            }
            if (!it.Button) return;
            var q = _quads[i];
            var m = q.sharedMaterial;
            var size = it.Size;
            var at = it.Center;
            if (line) (size, at) = (new Vector2(0.012f, it.Size.y * 0.72f), new Vector2(it.Center.x - it.Size.x / 2f + 0.012f, it.Center.y)); // repère ambre au bord de la ligne
            if (photo) (size, at) = (new Vector2(it.Size.x, it.Size.y - caption), it.Center + Vector2.up * caption / 2f);
            q.transform.localPosition = new Vector3(at.x, at.y, 0f);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var image = photo && it.Index < MapPhotos.Length ? MapPhotos[it.Index] : null;
            m.SetTexture("_MainTex", image ? image : Texture2D.whiteTexture);
            m.SetFloat(PanelKit.AspectId, size.x / size.y);
            m.SetFloat(PanelKit.CutId, surface == MenuSurface.Metal && it.Size.x > it.Size.y * 1.6f ? 0.24f : 0f);
            m.SetFloat(PanelKit.EdgeId, line ? 0f : photo ? 0.03f : 0.05f);
            m.SetColor(PanelKit.EdgeColorId, surface == MenuSurface.Paper && !photo ? it.Selected ? InkRed : Ink : photo && !it.Selected ? new Color(0.90f, 0.88f, 0.82f) : PanelKit.Accent);
            m.SetColor(PanelKit.ColorId, Fill(it, surface, photo, false));
            m.SetFloat(PanelKit.GlowId, Edge(it, surface, photo, false));
        }

        static readonly Color TapeDark = new Color32(10, 18, 54, 255);

        static Color TextColor(StartItem it, MenuSurface surface, bool hover) =>
            surface == MenuSurface.Television ? !it.Enabled ? (Color)TapeFace.Dim : hover || it.Selected ? TapeDark : (Color)TapeFace.Ink :
            surface == MenuSurface.Board ? new Color(1f, 0.60f, 0.21f, 1f) :
            surface == MenuSurface.Radio ? new Color(0.85f, 0.52f, 0.20f, 0.9f) :
            surface == MenuSurface.Map ? new Color(0.055f, 0.042f, 0.034f, it.Enabled ? 0.95f : 0.30f) :
            surface == MenuSurface.Paper
                ? !it.Enabled ? InkOff : it.Selected && it.Action != StartAction.Map ? PanelKit.TextOn : it.Selected || hover ? InkRed : Ink
                : !it.Enabled ? PanelKit.TextOff : (hover || it.Selected) && surface == MenuSurface.Air ? PanelKit.Accent : PanelKit.TextOn;

        static Color Fill(StartItem it, MenuSurface surface, bool photo, bool hover)
        {
            if (photo) return hover || it.Selected ? Color.white : new Color(0.72f, 0.70f, 0.66f);
            if (surface == MenuSurface.Air) return hover || it.Selected ? PanelKit.Accent : new Color(PanelKit.TextOn.r, PanelKit.TextOn.g, PanelKit.TextOn.b, it.Enabled ? 0.28f : 0.10f);
            if (surface == MenuSurface.Paper) return it.Selected ? new Color(InkRed.r, InkRed.g, InkRed.b, 0.92f) : new Color(Ink.r, Ink.g, Ink.b, hover ? 0.16f : 0.03f);
            return !it.Enabled ? PanelKit.ButtonOff : it.Selected ? PanelKit.Selected : PanelKit.ButtonOn;
        }

        static float Edge(StartItem it, MenuSurface surface, bool photo, bool hover) =>
            surface == MenuSurface.Air ? 0f : photo ? 1f : surface == MenuSurface.Paper ? (it.Enabled ? 0.85f : 0.3f) : hover ? 1f : Rest;

        TMP_FontAsset _plain;

        /// <summary>Allume le bouton visé (-1 : aucun). Public pour les tests et les captures.</summary>
        public void Glow(int hover)
        {
            if (hover == _hover || _shown != Model.Version) return;
            foreach (int i in new[] { _hover, hover })
            {
                if (i < 0 || i >= Model.Items.Count) continue;
                var it = Model.Items[i];
                bool on = i == hover && it.Enabled, photo = it.Action == StartAction.Map;
                var surface = _station?.Surface ?? MenuSurface.Air;
                var m = _quads[i].sharedMaterial;
                m.SetColor(PanelKit.ColorId, Fill(it, surface, photo, on));
                m.SetFloat(PanelKit.GlowId, Edge(it, surface, photo, on));
                if (!ByCursor && surface != MenuSurface.Keys) _texts[i].color = TextColor(it, surface, on);
                _quads[i].gameObject.SetActive(it.Button && (surface == MenuSurface.Air || surface == MenuSurface.Paper || surface == MenuSurface.Metal));
            }
            if (ByCursor && hover >= 0) SetCursor(hover);
            Underline(hover);
            if (Television && _station?.Surface == MenuSurface.Television) Television.Point(hover);
            if (Keysheet) Keysheet.Point(hover >= 0 && _station?.Surface == MenuSurface.Keys ? Model.Items[hover] : (StartItem?)null);
            if (Board) Board.Point(hover >= 0 && _station?.Surface == MenuSurface.Board ? Model.Items[hover] : (StartItem?)null);
            if (Radio) Radio.Point(hover >= 0 && _station?.Surface == MenuSurface.Radio && Model.Items[hover].Enabled ? RadioKeys.Of(Model.Items[hover]) : -1);
            if (Sheet && _station?.Surface == MenuSurface.Map) Sheet.Point(hover >= 0 ? Model.Items[hover] : (StartItem?)null, hover >= 0 ? _texts[hover].preferredWidth : 0f);
            if (hover >= 0 && Model.Items[hover].Enabled && _again != (Model.Items[hover].Action, Model.Items[hover].Index))
            {
                if ((_station?.Surface ?? MenuSurface.Air) == MenuSurface.Air) Crackle(hover);
                else Sfx.Play2D(SoundId.MenuHover, 0.35f);
            }
            _again = default;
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
