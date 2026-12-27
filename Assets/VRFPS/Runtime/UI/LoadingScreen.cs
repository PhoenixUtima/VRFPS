using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// La télévision de la planque, dans le noir (choix 7 du joueur) : elle passe la ville où l'on va, le lieu et le but écrits à l'écran, l'avancée dessous.
    /// Du menu à la partie : un fondu, une courte scène filmée dans le genre de ville choisi (Resources/VRFPS/Cinema), le nom du lieu, le but et un
    /// conseil, jusqu'à ce que la partie soit prête. À l'écran la pièce remplit l'image ; au casque la télévision est immobile dans le noir :
    /// rien ne bouge autour du joueur. Placé devant la caméra du moment, il passe d'une scène à l'autre.
    /// </summary>
    [DefaultExecutionOrder(900)] // après tout ce qui place la caméra
    public class LoadingScreen : MonoBehaviour
    {
        /// <summary>La scène filmée reste au moins ce temps, même si la partie est prête avant ; un clic la passe (s).</summary>
        public static float MinSeconds = 6f;
        const float FadeIn = 0.35f, FadeOut = 0.7f, TipSeconds = 5f, GiveUp = 90f;
        const float VrDistance = 3.4f, VrWidth = 3.4f;

        static readonly string[] Tips =
        {
            "Les bots commencent avec un pistolet. Ils vont chercher mieux dans les bâtiments : passe avant eux.",
            "Une arme longue posée sur l'épaule tremble moins qu'à la hanche.",
            "La tache rouge montre d'où vient le tir : en haut, devant toi ; en bas, derrière.",
            "Cloison, tôle et bois freinent une balle sans l'arrêter. Béton et brique, si.",
            "Compte tes cartouches : un chargeur presque plein vaut mieux qu'un chargeur vide.",
            "La nuit, la lunette thermique voit les corps, pas les murs.",
            "Accroupi derrière une voiture, on dépasse encore de la tête.",
            "Un chargeur jeté à terre se ramasse. Ses balles aussi.",
            "Une vitre brisée s'entend de loin. Une fenêtre qu'on ouvre, beaucoup moins.",
            "Une porte fermée cache. Elle n'arrête pas les balles.",
            "Quand un avion tombe, ne reste pas à le regarder.",
            "L'épave d'un avion fait un bon abri, une fois le feu passé.",
            "Le silencieux étouffe le coup, pas le claquement de la balle.",
            "Deux entrées valent mieux qu'une : pense aux fenêtres.",
            "Marcher fait moins de bruit que courir.",
            "À l'abri dans une pièce, on entend mieux ce qui se passe dedans que dehors.",
            "Les gâchettes sont à l'envers. Le cerveau du créateur aussi.", // à retirer avec detente.patch
        };

        static LoadingScreen s_current;
        /// <summary>Il cache la partie : rien d'autre ne doit se dessiner par-dessus.</summary>
        public static bool Covering => s_current && s_current._alpha > 0.01f;

        readonly System.Collections.Generic.List<Object> _owned = new System.Collections.Generic.List<Object>();
        Transform _frame;
        Renderer _black, _film, _low, _bar, _barBack;
        Vector4 _screen;
        static readonly int RoomId = Shader.PropertyToID("_Screen"), AlphaId = Shader.PropertyToID("_Alpha"), SeenId = Shader.PropertyToID("_Seen"),
            SoftId = Shader.PropertyToID("_Soft"), ClockId = Shader.PropertyToID("_Clock"), JumpId = Shader.PropertyToID("_Jump");
        TextMeshPro _place, _what, _tip, _note;
        VideoPlayer _player;
        RenderTexture _image;
        float _seen, _alpha, _target, _since, _progress, _shown;
        int _tipAt;
        static int s_film = -1, s_tip = -1;
        AudioSource _bed, _hit;
        float _bedVolume;
        bool _starting, _skip, _closing, _menu, _plain, _headset;
        Quaternion _facing;
        bool _faced;

        /// <summary>Charge la scène de jeu derrière l'écran de chargement.</summary>
        public static void Load(MatchRequest request)
        {
            var s = Make();
            s.Describe(request);
            s.StartCoroutine(s.Run());
        }

        /// <summary>
        /// D'un lieu à l'autre de la même partie. <paramref name="map"/> : le genre de ville où l'on va, avec son film ; null : rien que le noir (retour).
        /// </summary>
        public static void Pass(MatchMap? map, MatchMode mode, System.Func<bool> there)
        {
            var s = Make();
            if (map.HasValue) s.Describe(new MatchRequest { Setup = new MatchSetup(Opposition.PlayersAndBots, MatchRules.MaxPlaces, MatchAccess.Solo, map.Value, mode) });
            else s._plain = true;
            s.StartCoroutine(s.Wait(there));
        }

        IEnumerator Wait(System.Func<bool> there)
        {
            _target = 1f;
            while (_alpha < 1f) yield return null;
            while (!there() && !_closing && _since < GiveUp)
            {
                _progress = Mathf.MoveTowards(_progress, 0.95f, Time.unscaledDeltaTime * 0.12f);
                yield return null;
            }
            _progress = 1f;
            float least = _plain ? 1f : MinSeconds;
            while (_since < least && !_skip && !_closing) yield return null;
            _closing = true;
        }

        /// <summary>Rien que le noir, le temps de revenir au menu.</summary>
        public static void Cover()
        {
            if (s_current) return;
            var s = Make();
            s._menu = true;
            s._alpha = 1f;
        }

        /// <summary>Le menu est prêt : l'écran s'efface.</summary>
        public static void Close() { if (s_current) s_current._closing = true; }

        static LoadingScreen Make()
        {
            if (s_current) Destroy(s_current.gameObject);
            var s = s_current = new GameObject("LoadingScreen").AddComponent<LoadingScreen>();
            DontDestroyOnLoad(s.gameObject);
            s.Build();
            return s;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => s_current = null;

        IEnumerator Run()
        {
            _target = 1f;
            while (_alpha < 1f) yield return null;
            // Le film d'abord : lancé après, le chargement lui passe devant et l'image reste noire plusieurs secondes.
            while (_player && _player.frame <= 0 && _since < 2.5f) yield return null;
            SessionBootstrap.Arrived = false;
            var load = SceneManager.LoadSceneAsync(SessionBootstrap.GameScene);
            load.allowSceneActivation = false;
            while (load.progress < 0.9f) { _progress = load.progress * 0.45f; yield return null; }
            // La scène suivante fige l'image un instant : on laisse d'abord vivre le film.
            while (_since < MinSeconds * 0.6f && !_skip) yield return null;
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
            while (!SessionBootstrap.Arrived && !_closing && _since < GiveUp)
            {
                _progress = Mathf.MoveTowards(_progress, City.Current ? 0.95f : 0.6f, Time.unscaledDeltaTime * 0.12f);
                yield return null;
            }
            _progress = 1f;
            while (_since < MinSeconds && !_skip && !_closing) yield return null;
            _closing = true;
        }

        void Describe(MatchRequest r)
        {
            var map = r.Setup.Map;
            _place.text = r.Client ? "Partie " + JoinCode.Pretty(r.Code ?? "") : MatchRules.Name(map);
            _what.text = r.Client ? "On rejoint les autres" : map == MatchMap.Range ? "Entraînement" : MatchModes.Name(r.Setup.Mode) + "  ·  " + MatchModes.Goal(r.Setup.Mode);
            _tipAt = s_tip = LoadingRules.Pick(Tips.Length, s_tip, Random.value);
            if (map != MatchMap.Range && Tapes.Count > 0 && Random.value < TapeChance) { ShowTape(Tapes[Random.Range(0, Tapes.Count)]); return; }
            // Ville au hasard ou partie d'un autre : une ville parmi les quatre, sans dire laquelle.
            var shown = r.Client || map == MatchMap.AnyCity ? (MatchMap)((int)MatchMap.Clearing + Random.Range(0, 4)) : map;
            int films = 0;
            while (films < 9 && Resources.Load<VideoClip>("VRFPS/Cinema/" + LoadingRules.Film(shown, films))) films++;
            s_film = LoadingRules.Pick(films, s_film, Random.value);
            Listen(s_film);
            var clip = Resources.Load<VideoClip>("VRFPS/Cinema/" + LoadingRules.Film(shown, s_film));
            if (!clip) return;
            _image = new RenderTexture((int)clip.width, (int)clip.height, 0) { useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear }; // sa couleur moyenne éclaire le mur
            _stamp.text = $"CAM {s_film + 1:00}";
            _owned.Add(_image);
            _film.sharedMaterial.SetTexture("_MainTex", _image);
            _player = gameObject.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _player.clip = clip;
            _player.isLooping = true;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.targetTexture = _image;
            _player.audioOutputMode = VideoAudioOutputMode.None;
            _player.skipOnDrop = false; // sinon, une première image en retard et le film reste figé tout un tour
            _player.prepareCompleted += p => p.Play();
            _player.Prepare();
        }

        /// <summary>Le lieu s'entend déjà : vent ou nuit, et selon le film le front au loin ou un avion qui passe.</summary>
        void Listen(int film)
        {
            var bank = Resources.Load<SoundBank>(SoundBank.ResourcePath);
            if (!bank || !Sfx.AmbienceEnabled) return;
            AudioSource Source(SoundId id, bool loop, float volume, float delay)
            {
                var e = bank.Get(id);
                if (e == null || e.Clips.Length == 0 || !e.Clips[0]) return null;
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                a.loop = loop;
                a.clip = e.Clips[Random.Range(0, e.Clips.Length)];
                a.volume = 0f;
                a.PlayDelayed(delay);
                if (loop) _bedVolume = volume; else _hitVolume = volume;
                return a;
            }
            _bed = Source(film == 2 ? SoundId.NightLoop : SoundId.WindLoop, true, 0.16f, 0f);
            _hit = Source(film == 1 ? SoundId.JetPass : SoundId.DistantBattle, false, film == 1 ? 0.4f : 0.3f, film == 1 ? 0.2f : 1.2f);
        }
        float _hitVolume, _loud = 1f;

        // ---------- Passage d'une partie jouée ----------

        /// <summary>Parties filmées par les caméras de surveillance, lues par le menu ; de temps en temps, l'une d'elles remplace le film.</summary>
        public static System.Collections.Generic.IReadOnlyList<VideoTape> Tapes = new VideoTape[0];
        public static float TapeChance = 0.3f;
        VideoTape _tape;
        Texture2D _still;
        TextMeshPro _stamp;
        byte[] _held;

        void ShowTape(VideoTape tape)
        {
            _tape = tape;
            Listen(0);
            _still = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            _owned.Add(_still);
            _film.sharedMaterial.SetTexture("_MainTex", _still);
        }

        /// <summary>La bande tourne en boucle ; en haut à droite, ce que la caméra écrivait.</summary>
        void PlayTape()
        {
            float at = Mathf.Repeat(_since, _tape.Seconds), into = at;
            if (!_tape.At(at, out var shot, out int frame)) return;
            foreach (var s in _tape.Shots) { if (s == shot) break; into -= s.Seconds; }
            string words = $"DÉJÀ JOUÉ   {shot.At.AddSeconds(into):dd-MM  HH:mm:ss}   CAM {shot.Camera:00}";
            if (_stamp.text != words) _stamp.text = words;
            if (ReferenceEquals(_held, shot.Frames[frame])) return;
            _held = shot.Frames[frame];
            _still.LoadImage(_held);
        }

        // ---------- Dessin ----------

        void Build()
        {
            _headset = DesktopMode.Keyboard == false;
            _frame = new GameObject("Cadre").transform;
            _frame.SetParent(transform, false);
            _black = Sheet("Noir", 0, Color.black);
            _film = Sheet("Pièce", 1, Color.white);
            var room = new Material(Resources.Load<Material>("VRFPS/Veillee")) { renderQueue = 4501 };
            _owned.Add(room);
            room.SetTexture("_MainTex", Texture2D.blackTexture);
            room.SetFloat(SoftId, _headset ? 1f : 0f);
            _film.sharedMaterial = room;
            _screen = room.GetVector(RoomId);
            _low = Sheet("Ombre", 2, Color.black);
            _low.sharedMaterial.SetTexture("_MainTex", Slope());
            _barBack = Sheet("Barre", 3, new Color(1f, 1f, 1f, 0.16f));
            _bar = Sheet("Avance", 4, PanelKit.Accent);
            _place = Words(FontStyles.UpperCase);
            _what = Words(FontStyles.UpperCase);
            _tip = Words(FontStyles.Normal);
            _note = Words(FontStyles.UpperCase);
            foreach (var t in new[] { _what, _tip }) { t.textWrappingMode = TextWrappingModes.Normal; t.alignment = TextAlignmentOptions.BottomLeft; t.lineSpacing = -12f; }
            _stamp = Words(FontStyles.Normal);
            _stamp.alignment = TextAlignmentOptions.Right;
            _place.text = _what.text = "";
        }

        Renderer Sheet(string name, int order, Color color)
        {
            var r = PanelKit.Quad(name, _frame, Vector2.zero, Vector2.one, 0f, null);
            var m = new Material(Shader.Find("VRFPS/Panel")) { renderQueue = 4500 + order };
            _owned.Add(m);
            m.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            m.SetColor(PanelKit.ColorId, color);
            r.sharedMaterial = m;
            return r;
        }

        TextMeshPro Words(FontStyles style)
        {
            var t = PanelKit.Text("Texte", _frame, Vector2.zero, Vector2.one, 1f, TextAlignmentOptions.Left);
            t.fontStyle = style;
            t.overflowMode = TextOverflowModes.Overflow;
            if (TapeLook.Screen) t.font = TapeLook.Screen;
            var m = new Material(t.font.material) { shader = Resources.Load<Material>("VRFPS/OverText").shader, renderQueue = 4510 };
            _owned.Add(m);
            t.fontMaterial = m;
            return t;
        }

        Texture2D Slope()
        {
            var t = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) t.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Pow(1f - (y + 0.5f) / 32f, 1.1f) * 0.88f));
            t.Apply();
            _owned.Add(t);
            return t;
        }

        void OnDestroy()
        {
            if (s_current == this) s_current = null;
            foreach (var o in _owned) if (o) Destroy(o);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _since += dt;
            if (_closing && !_starting && !_headset && !_menu && Desktop.Preferences.Film)
            {
                _starting = true;
                CameraStart.Play(() => { if (this) Destroy(gameObject); });
            }
            if (_starting) { _alpha = Mathf.Max(_alpha, 0.02f); _target = _alpha; }
            else if (_closing) _target = 0f;
            _alpha = Mathf.MoveTowards(_alpha, _menu && !_closing ? 1f : _target, dt / (_target > _alpha ? FadeIn : FadeOut));
            if (_closing && !_starting && _alpha <= 0f) { Destroy(gameObject); return; }
            if (_since > 1f && (Pressed(Keyboard.current?.anyKey) || Pressed(Mouse.current?.leftButton) || Pressed(Touchscreen.current?.primaryTouch.press))) _skip = true;
            _shown = Mathf.MoveTowards(_shown, _progress, dt * 0.6f);
            if (_starting) _loud = Mathf.MoveTowards(_loud, 0f, dt / 0.15f);
            if (_bed) _bed.volume = _loud * _bedVolume * _alpha * Sfx.MasterVolume;
            if (_hit) _hit.volume = _loud * _hitVolume * _alpha * Sfx.MasterVolume;
            var eye = Camera.main;
            _frame.gameObject.SetActive(eye);
            if (!eye) return;
            if (_headset) LayInRoom(eye); else LayOnScreen(eye);
            Paint();
        }

        static bool Pressed(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.wasPressedThisFrame;

        void LayOnScreen(Camera eye)
        {
            // Juste devant l'œil : rien ne passe entre les deux.
            const float d = 0.5f;
            float h = 2f * d * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad), w = h * eye.aspect;
            _frame.SetPositionAndRotation(eye.transform.position + eye.transform.forward * d, eye.transform.rotation);
            Lay(_black, Vector2.zero, new Vector2(w, h) * 1.05f);
            // La pièce remplit l'image, sans jamais couper la télévision.
            float room = Mathf.Min(Mathf.Max(w / RoomAspect, h), w / (RoomAspect * _screen.z * 1.08f));
            LayRoom(new Vector2(room * RoomAspect, room));
        }

        /// <summary>Au casque : écran fixe face au joueur ; le noir l'entoure et suit sa tête.</summary>
        void LayInRoom(Camera eye)
        {
            if (!_faced || eye.transform.parent != _room)
            {
                var ahead = Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up);
                if (ahead.sqrMagnitude > 1e-4f) { _facing = Quaternion.LookRotation(ahead); _faced = true; }
                _room = eye.transform.parent;
            }
            _frame.SetPositionAndRotation(eye.transform.position + _facing * Vector3.forward * VrDistance, _facing);
            float wide = VrWidth / _screen.z * 0.8f;
            LayRoom(new Vector2(wide, wide / RoomAspect));
            _black.transform.SetPositionAndRotation(eye.transform.position + eye.transform.forward * 0.4f, eye.transform.rotation);
            _black.transform.localScale = new Vector3(6f, 6f, 1f);
        }
        Transform _room;

        static void Lay(Renderer r, Vector2 at, Vector2 size)
        {
            r.transform.localPosition = at;
            r.transform.localRotation = Quaternion.identity;
            r.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        const float RoomAspect = 2.4f;

        /// <summary>La pièce, puis ce qui est écrit sur l'écran de la télévision, dans son cadre.</summary>
        void LayRoom(Vector2 room)
        {
            if (_tape != null) PlayTape();
            Lay(_film, Vector2.zero, room);
            float w = room.x * _screen.z, h = room.y * _screen.w;
            var middle = new Vector2((_screen.x + _screen.z * 0.5f - 0.5f) * room.x, (_screen.y + _screen.w * 0.5f - 0.5f) * room.y);
            float left = middle.x - w * 0.5f + w * 0.045f, wide = w * 0.91f;
            Lay(_low, middle + new Vector2(0f, -h * 0.31f), new Vector2(w, h * 0.38f));
            void Put(TextMeshPro t, float y, float size)
            {
                t.transform.localPosition = new Vector3(left + wide * 0.5f, middle.y + y * h, 0f);
                t.rectTransform.sizeDelta = new Vector2(wide, h * 0.15f);
                t.fontSize = size * h * 10f; // TextMeshPro : dix points par mètre de haut
            }
            Put(_note, 0.415f, 0.066f);
            Put(_stamp, 0.415f, 0.066f);
            Put(_place, -0.225f, 0.155f);
            Put(_what, -0.355f, 0.058f); // deux lignes au plus, calées en bas
            Put(_tip, -0.355f, 0.058f);
            Lay(_barBack, new Vector2(middle.x, middle.y - h * 0.46f), new Vector2(wide, h * 0.010f));
            Lay(_bar, new Vector2(left + wide * _shown * 0.5f, middle.y - h * 0.46f), new Vector2(wide * _shown, h * 0.010f));
        }

        void Paint()
        {
            // Le noir vient d'abord et part en dernier ; l'image passe en fondu par-dessus.
            float cover = _closing && !_starting ? _alpha : Mathf.Clamp01(_alpha * 2f), over = _closing && !_starting ? _alpha * _alpha : Mathf.Clamp01(_alpha * 2f - 1f);
            Set(_black, Color.black, cover);
            bool words = !_menu && !_plain;
            if (words && (_tape != null || _image && _player.isPrepared && _player.frame > 0)) _seen = Mathf.MoveTowards(_seen, 1f, Time.unscaledDeltaTime / 0.6f); // il arrive en fondu, prêt ou pas à temps
            var room = _film.sharedMaterial;
            _film.enabled = words && over > 0.002f;
            room.SetFloat(AlphaId, over);
            room.SetFloat(SeenId, _seen);
            room.SetFloat(ClockId, _since);
            room.SetFloat(JumpId, Mathf.Clamp01(1f - _seen) * 0.6f); // la bande se cale en arrivant
            Set(_low, Color.black, words ? 0.75f * over : 0f);
            Set(_barBack, Color.black, words ? 0.55f * over : 0f);
            Set(_bar, Letters, words ? over : 0f);
            // Le but d'abord, puis les conseils, à la même place.
            int turn = (int)(_since / TipSeconds);
            float k = Mathf.Repeat(_since, TipSeconds) / TipSeconds, seen = Mathf.Clamp01(Mathf.Min(k, 1f - k) * 10f);
            _tip.text = Tips[(_tipAt + Mathf.Max(0, turn - 1)) % Tips.Length];
            _note.text = _progress < 1f || _headset ? "> Lecture" : "> Clique pour passer";
            _place.alpha = _note.alpha = _stamp.alpha = words ? over : 0f;
            _what.alpha = words && turn == 0 ? over * Mathf.Clamp01((1f - k) * 10f) : 0f;
            _tip.alpha = words && turn > 0 ? over * seen : 0f;
        }
        /// <summary>Blanc cassé de la bande : l'ambre reste à ce qu'on choisit.</summary>
        static readonly Color Letters = new Color(0.90f, 0.88f, 0.82f);

        static void Set(Renderer r, Color c, float alpha)
        {
            c.a = alpha;
            r.enabled = alpha > 0.002f;
            r.sharedMaterial.SetColor(PanelKit.ColorId, c);
        }
    }
}
