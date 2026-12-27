using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Menus au clavier et au téléphone : posés à plat devant l'image, on clique ou on touche ce qu'on veut, sans viser. Une seconde caméra les
    /// dessine par-dessus la vue ; ils sont posés loin sous la carte, avec leur propre éclairage. Au casque rien ne change : on vise ou on touche.
    /// Unité : la hauteur de l'écran vaut 1, le milieu est à l'origine.
    /// </summary>
    public sealed class FlatMenu : MonoBehaviour
    {
        const float Field = 40f;
        static readonly Vector3 Place = new Vector3(0f, -300f, 0f);
        /// <summary>Distance où un mètre fait la hauteur de l'écran.</summary>
        public static readonly float Distance = 0.5f / Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad);
        /// <summary>Longueur de regard au plus ; ce qui compte est la portée de main, au sol (<see cref="Seen"/>).</summary>
        const float Look = 6f;

        public static FlatMenu Current { get; private set; }
        /// <summary>Un menu à plat est ouvert : le joueur ne bouge ni ne tire, la souris est libre.</summary>
        public static bool IsOpen => Current && Current._open;

        public DesktopPlayer Player;
        Camera _eye, _under;
        Transform _stage;
        Material _shade;
        bool _open;
        int _openedAt;
        Action _closed;
        MenuTablet _tablet;
        Renderer _lines;
        /// <summary>Le menu de la partie est filmé avec le jeu : une seule courbure pour les deux, posée en dernier.</summary>
        public bool Filmed => _open && _tablet && Preferences.Film;
        /// <summary>Calque du volume de l'objectif : la caméra du jeu ne le voit pas.</summary>
        const int LensLayer = 2;
        Volume _lens;
        VolumeProfile _lensProfile;
        bool _filmed;

        void Film(bool on)
        {
            if (_filmed == on && _lens) return;
            _filmed = on;
            if (!_lens)
            {
                _lensProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                var bend = _lensProfile.Add<LensDistortion>();
                bend.intensity.Override(-FilmLook.LensBend);
                bend.scale.Override(FilmLook.LensScale);
                _lensProfile.Add<ChromaticAberration>().intensity.Override(0.10f);
                _lens = new GameObject("Objectif du menu") { layer = LensLayer }.AddComponent<Volume>();
                _lens.transform.SetParent(_eye.transform, false);
                _lens.sharedProfile = _lensProfile;
            }
            _lens.enabled = on;
            var data = _eye.GetUniversalAdditionalCameraData();
            data.volumeLayerMask = 1 << LensLayer;
            data.renderPostProcessing = on;
            if (_tablet) Fit(_tablet);
        }

        /// <summary>L'objectif agrandit les bords : le menu filmé est un peu plus petit, pour que ses coins restent dans l'image.</summary>
        void Fit(MenuTablet tablet) => tablet.transform.localScale = Vector3.one * ((_filmed ? 0.89f : 1f) * Mathf.Min(0.95f / MenuTablet.Height, Width * 0.96f / MenuTablet.Width));

        /// <summary>Rayon sous ce point de l'écran, courbure comprise.</summary>
        Ray Under(Vector2 at)
        {
            if (!_filmed) return _eye.ScreenPointToRay(at);
            var seen = OverlayFilm.Behind(new Vector2(at.x / Mathf.Max(1, Screen.width), at.y / Mathf.Max(1, Screen.height)));
            return _eye.ViewportPointToRay(seen);
        }

        readonly List<(Light lamp, float power)> _lamps = new List<(Light, float)>();
        readonly List<PointerScreen> _screens = new List<PointerScreen>();
        PointerScreen _moved;
        Transform _home;
        Vector3 _homeAt, _homeScale;
        Quaternion _homeTurn;
        ScreenButton _hover;
        bool _dragging;
        Vector2 _last;

        /// <summary>Où poser ce que l'on montre ; vidé à la fermeture.</summary>
        public Transform Stage => _stage;
        /// <summary>Largeur sûre de l'écran (hors encoche), en hauteurs d'écran.</summary>
        public float Width => Mathf.Max(1.2f, 2f * Mathf.Min(Screen.safeArea.xMax - Screen.width * 0.5f, Screen.width * 0.5f - Screen.safeArea.xMin) / Mathf.Max(1, Screen.height));
        /// <summary>Doigt ou souris qui glisse à côté des écrans (parts de la hauteur) : tourner ce qui est montré.</summary>
        public Vector2 Dragged { get; private set; }
        /// <summary>Molette, pour s'approcher.</summary>
        public float Wheel { get; private set; }

        void Awake() => Current = this;

        void OnDestroy()
        {
            Close();
            if (Current == this) Current = null;
            if (_stage) Destroy(_stage.parent.gameObject);
            if (_shade) Destroy(_shade);
            if (_lensProfile) Destroy(_lensProfile);
        }

        // ---------- Ouvrir, fermer ----------

        /// <summary>Ouvre une page vide. <paramref name="dark"/> : ce qui cache le jeu derrière, 0 à 1.</summary>
        public Transform Open(Material panel, float dark, Action closed = null)
        {
            Close();
            Build(panel);
            _closed = closed;
            _shade.SetColor(PanelKit.ColorId, new Color(0.020f, 0.022f, 0.025f, dark));
            _under = Camera.main;
            var stack = _under ? _under.GetUniversalAdditionalCameraData().cameraStack : null;
            if (stack != null && !stack.Contains(_eye)) stack.Add(_eye);
            _stage.parent.gameObject.SetActive(true);
            Dim(1f);
            _open = true;
            _openedAt = Time.frameCount;
            _dragging = false;
            return _stage;
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            if (_lens) { _filmed = false; _lens.enabled = false; _eye.GetUniversalAdditionalCameraData().renderPostProcessing = false; }
            Hover(null);
            if (_under) _under.GetUniversalAdditionalCameraData().cameraStack?.Remove(_eye);
            if (_tablet)
            {
                var t = _tablet;
                _tablet = null;
                if (t.IsOpen) t.Close();
                t.transform.localScale = Vector3.one;
                t.Flat = false;
                t.gameObject.SetActive(false);
            }
            if (_moved)
            {
                _moved.transform.SetParent(_home, false);
                _moved.transform.localPosition = _homeAt;
                _moved.transform.localRotation = _homeTurn;
                _moved.transform.localScale = _homeScale;
                _moved = null;
            }
            if (_lines)
            {
                Destroy(_lines.sharedMaterial.mainTexture);
                Destroy(_lines.sharedMaterial);
                _lines = null;
            }
            _screens.Clear();
            foreach (Transform t in _stage) Destroy(t.gameObject);
            _stage.parent.gameObject.SetActive(false);
            var closed = _closed;
            _closed = null;
            closed?.Invoke();
        }

        /// <summary>Le menu de la partie.</summary>
        public void Show(MenuTablet tablet)
        {
            Open(tablet.Material, 0.62f);
            _tablet = tablet;
            DrawLines(tablet.Material);
            tablet.Flat = true;
            tablet.OpenAt(new Pose(_stage.position, _stage.rotation));
            Film(Preferences.Film);
            Fit(tablet);
        }

        /// <summary>Lignes de l'image de caméscope, par-dessus le menu de la partie ; ôtées avec le rendu « Net ».</summary>
        void DrawLines(Material panel)
        {
            const float ahead = 0.004f;
            float part = (Distance - ahead) / Distance;
            _lines = PanelKit.Quad("Lignes", _stage, Vector2.zero, new Vector2(4f, part), -ahead, panel);
            var m = _lines.sharedMaterial;
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            m.SetColor(PanelKit.ColorId, new Color(0f, 0f, 0f, 0.20f));
            m.SetTexture("_MainTex", TapeLook.Lines(Screen.height));
            m.renderQueue = 3100; // après les textes
            _lines.enabled = Preferences.Film;
        }

        /// <summary>Un écran du décor, amené devant l'image puis remis à sa place.</summary>
        public void Show(PointerScreen screen, Material panel)
        {
            var home = screen.transform.parent;
            Open(panel, 0.55f);
            _moved = screen;
            _home = home;
            var t = screen.transform;
            (_homeAt, _homeTurn, _homeScale) = (t.localPosition, t.localRotation, t.localScale);
            t.SetParent(_stage, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * Mathf.Min(0.72f / screen.Size.y, Width * 0.9f / screen.Size.x);
            _screens.Add(screen);
            CloseButton(panel);
            Sfx.Play2D(SoundId.MenuOpen);
        }

        /// <summary>Écran posé à plat, qui se clique.</summary>
        public GameObject Frame(string name, Vector2 center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_stage, false);
            go.transform.localPosition = center;
            return go;
        }

        /// <summary>Force des lampes de la page, 1 à l'ouverture : moins pour des objets clairs, l'essentiel étant réglé pour des armes noires.</summary>
        public void Dim(float part, bool white = false)
        {
            for (int i = 0; i < _lamps.Count; i++)
            {
                _lamps[i].lamp.intensity = _lamps[i].power * part;
                _lamps[i].lamp.color = white ? new Color(0.84f, 0.94f, 1f) : Tints[i]; // atelier : lumière blanche
            }
        }
        static readonly Color[] Tints = { new Color(1f, 0.95f, 0.87f), new Color(0.80f, 0.88f, 1f), new Color(1f, 0.92f, 0.84f) };

        public void Listen(PointerScreen screen) => _screens.Add(screen);

        void CloseButton(Material panel)
        {
            var size = new Vector2(0.26f, 0.09f);
            var frame = Frame("Fermer", new Vector2(Width * 0.5f - 0.15f, 0.44f));
            var screen = frame.AddComponent<PointerScreen>();
            screen.Size = size;
            var b = frame.AddComponent<ScreenButton>();
            b.Size = size;
            b.Pressed = Close;
            b.Face = PanelKit.Quad("Face", frame.transform, Vector2.zero, size, 0f, panel);
            b.Face.sharedMaterial.SetFloat(PanelKit.AspectId, size.x / size.y);
            b.Face.sharedMaterial.SetColor(PanelKit.ColorId, PanelKit.ButtonOn);
            var t = PanelKit.Text("Texte", frame.transform, Vector2.zero, size, 0.42f, TMPro.TextAlignmentOptions.Center);
            t.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            t.text = "FERMER";
            _screens.Add(screen);
        }

        void Build(Material panel)
        {
            if (_stage) return;
            var root = new GameObject("Menus à plat").transform;
            root.position = Place;
            _stage = new GameObject("Page").transform;
            _stage.SetParent(root, false);
            _stage.localPosition = new Vector3(0f, 0f, Distance);
            _eye = new GameObject("Vue des menus").AddComponent<Camera>();
            _eye.transform.SetParent(root, false);
            _eye.fieldOfView = Field;
            _eye.nearClipPlane = 0.05f;
            _eye.farClipPlane = 12f;
            _eye.stereoTargetEye = StereoTargetEyeMask.None;
            var data = _eye.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            data.renderShadows = false;
            var back = PanelKit.Quad("Voile", root, Vector2.zero, new Vector2(40f, 20f), 8f, panel);
            _shade = back.sharedMaterial;
            _shade.SetFloat(PanelKit.EdgeId, 0f);
            _shade.SetFloat(PanelKit.GlowId, 0f);
            _shade.renderQueue = _shade.shader.renderQueue - 9;
            void Lamp(Vector3 at, float power)
            {
                var l = new GameObject("Lampe").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = at;
                l.type = LightType.Point;
                l.range = 9f;
                l.intensity = power;
                l.color = Tints[_lamps.Count];
                l.shadows = LightShadows.None;
                _lamps.Add((l, power));
            }
            Lamp(new Vector3(-1.6f, 1.5f, 0.1f), 2.4f);
            Lamp(new Vector3(1.7f, 0.5f, 0.3f), 1.1f);
            Lamp(new Vector3(0.2f, -1.2f, 0.4f), 0.35f);
            root.gameObject.SetActive(false);
        }

        // ---------- Souris, doigt ----------

        void Update()
        {
            Dragged = Vector2.zero;
            Wheel = 0f;
            if (!_open) return;
            bool gone = _tablet ? !_tablet.IsOpen : _moved && _home && !_home.gameObject.activeInHierarchy;
            if (gone || !Player || !Player.Ready || Player.Frozen || LoadingScreen.Covering || !_under) { Close(); return; }
            if (_lines) _lines.enabled = Preferences.Film;
            if (_tablet) Film(Preferences.Film);
            Pointer pointer = TouchControls.Wanted ? Touchscreen.current : Mouse.current;
            if (pointer == null) return;
            if (!TouchControls.Wanted && Mouse.current != null) Wheel = Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f);
            // Retour d'Android.
            if (TouchControls.Wanted && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Back(); return; }
            bool held = pointer.press.isPressed, press = pointer.press.wasPressedThisFrame && Time.frameCount > _openedAt;
            var at = pointer.position.ReadValue();
            if (held && !press && _dragging) Dragged = (at - _last) / Mathf.Max(1, Screen.height);
            _last = at;
            if (!held) _dragging = false;
            if (_tablet && _tablet.Model.Listening >= 0 && !TouchControls.Wanted && Heard(Under(at))) return;
            Point(Under(at), held || !TouchControls.Wanted, press);
        }

        /// <summary>Échap du menu : renonce à changer une touche, quitte la page des touches, ou ferme.</summary>
        public void Back()
        {
            if (_tablet && _tablet.Model.Listening >= 0) _tablet.Hear(0, null);
            else if (_tablet && _tablet.Model.KeysShown) _tablet.TryPressAt(_tablet.ButtonCenter(new TabletButton(TabletButtonKind.KeysBack, 0)));
            else Close();
        }

        /// <summary>Une commande attend sa touche : celle qu'on vient d'enfoncer est pour elle.</summary>
        bool Heard(Ray ray)
        {
            int code = KeyMap.Heard(Keyboard.current, Mouse.current);
            return code != 0 && _tablet.Hear(code, OnTablet(ray, out var point) ? point : (Vector3?)null);
        }

        bool OnTablet(Ray ray, out Vector3 point) => ScreenRay.Hit(ray.origin, ray.direction, new Pose(_tablet.transform.position, _tablet.transform.rotation),
            new Vector2(MenuTablet.Width, MenuTablet.Height) * _tablet.transform.localScale.x, out point, out _);

        /// <summary>Ce qui est sous ce point de la page (unités de la page) est cliqué, comme à la souris (essais).</summary>
        public void Click(Vector3 world) { if (_open) Point(new Ray(_eye.transform.position, (world - _eye.transform.position).normalized), true, true); }

        void Point(Ray ray, bool shown, bool press)
        {
            if (_tablet)
            {
                bool on = OnTablet(ray, out var point);
                _tablet.LaserPoint = on && shown ? point : (Vector3?)null;
                if (press && on) _tablet.TryPressAt(point);
                return;
            }
            ScreenButton over = null;
            bool any = false;
            foreach (var s in _screens)
            {
                if (!s) continue;
                float size = s.Scale;
                if (!ScreenRay.Hit(ray.origin, ray.direction, s.Pose, s.Size * size, out _, out var local)) continue;
                any = true;
                over = s.ButtonAt(local / size);
                if (over) break;
            }
            Hover(shown ? over : null);
            if (!press) return;
            if (over) { Sfx.Play2D(SoundId.MenuSelect); over.Pressed?.Invoke(); }
            else if (!any) _dragging = true;
        }

        void Hover(ScreenButton b)
        {
            if (_hover == b) return;
            if (_hover) _hover.SetHover(false);
            _hover = b;
            if (b) b.SetHover(true);
        }

        // ---------- Écrans du décor ----------

        /// <summary>Écran du décor sur ce rayon, à portée de main, et sa distance ; les murs ne comptent pas. Portée comptée au sol : un écran accroché
        /// haut s'ouvre quand on est devant.</summary>
        public static PointerScreen Seen(Ray ray, out float near)
        {
            PointerScreen best = null;
            near = Look;
            foreach (var s in PointerScreen.All)
            {
                if (!ScreenRay.Hit(ray.origin, ray.direction, s.Pose, s.Size * s.transform.lossyScale.x, out var p, out _, near)) continue;
                near = Vector3.Distance(p, ray.origin);
                var flat = p - ray.origin;
                flat.y = 0f;
                best = flat.magnitude <= DesktopPlayer.HandReach ? s : null; // trop loin, il cache quand même ceux de derrière
            }
            return best;
        }

        /// <summary>Ouvre à plat ce que montre cet écran.</summary>
        public void Use(PointerScreen screen)
        {
            if (!screen || _open || !Player || !Player.Ready || Player.Frozen) return;
            if (screen.Flat != null) screen.Flat();
            else Player.OpenMenu();
        }
    }
}
