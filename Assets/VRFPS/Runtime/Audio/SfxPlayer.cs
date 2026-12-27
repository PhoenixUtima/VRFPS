using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Audio
{
    /// <summary>
    /// Lecteur des sons, créé tout seul au chargement de la scène (aucun objet de scène à câbler).
    /// <list type="bullet">
    /// <item>Pool de 23 AudioSource + 2 sources dédiées au vent et à la nuit (25 voix au plus), limite par importance (VoiceAllocator).</item>
    /// <item>Spatialisation 3D (spatialBlend 1, atténuation logarithmique réglée par son), passe-bas selon la distance
    /// à l'auditeur, recalculé chaque image ; pas d'effet Doppler (la tête bouge trop en VR).</item>
    /// <item>File de sons différés : retard de propagation (distance / 343 m/s), séquences de rechargement,
    /// pompe et verrou après le tir, douilles.</item>
    /// <item>Branché sur les événements du jeu : WeaponFiring.AnyShot / AnyImpact / AnyDryFire /
    /// AnyFireModeChanged, Target.AnyDownChanged ; observe la prise de l'arme et le viseur du joueur local.</item>
    /// <item>Ambiance : vent en boucle (2D), oiseaux ou grillons selon l'heure, chiens et grondement du front en ville, étouffés sous un toit ; pas sur le gravier selon la marche de la tête.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SfxPlayer : MonoBehaviour
    {
        /// <summary>Trois voix sont réservées au vent, aux bruits de la nuit et à la pluie.</summary>
        public const int PoolSize = Sfx.MaxVoices - 3;
        /// <summary>Retard ajouté à la chute d'une cible : la plaque met environ 0,1 s à basculer.</summary>
        public const float FallDelay = 0.08f;
        const float ImpactMergeSeconds = 0.06f, ImpactMergeMeters = 0.6f;
        public const float HeadToFloor = 1.6f;

        static SfxPlayer s_Instance;
        static bool s_Quitting;

        public static SfxPlayer Instance => s_Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            s_Quitting = false;
            Sfx.AutoCasings = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            Ensure();
        }

        static void OnQuitting() => s_Quitting = true;

        /// <summary>Renvoie le lecteur, en le créant si besoin (null hors du mode Play).</summary>
        public static SfxPlayer Ensure()
        {
            if (s_Instance) return s_Instance;
            if (!Application.isPlaying || s_Quitting) return null;
            var go = new GameObject("VRFPS Sfx");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<SfxPlayer>();
            return s_Instance;
        }

        sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public bool Spatial;
            public SoundId Id;
        }

        struct Cue
        {
            public float Time;
            public SoundId Id;
            public Vector3 Position;
            public Transform Follow;
            public float Volume;
            public bool Casing;
            public bool HasOwner;
            public WeaponFiring Owner;
            public WeaponId Weapon;
        }

        SoundBank _bank;
        Voice[] _voices;
        VoiceAllocator _alloc;
        AudioSource _wind, _night, _rain;
        bool _windStarted;
        float _dark, _indoors, _nextRoof, _nextFar, _nextDog;
        bool _roof;
        readonly List<Cue> _cues = new List<Cue>();
        readonly Dictionary<SoundId, int> _lastVariant = new Dictionary<SoundId, int>();
        readonly System.Random _rng = new System.Random();
        AudioListener _listener;
        float _nextListenerSearch, _nextBird;
        readonly LandingSteps _steps = new LandingSteps();
        Net.PlayerBody _legs;
        Player.BodyHeight _height;
        readonly List<(float time, Vector3 pos, ImpactSurface surface)> _recentImpacts = new List<(float, Vector3, ImpactSurface)>();

        PlayerAvatar _obsAvatar;
        PlayerLoadout _obsLoadout;
        HandsNet _lastGrip;
        LoadoutNet _lastLoadout;

        public SoundBank Bank => _bank;
        /// <summary>Voix du pool occupées (le vent n'est pas compté).</summary>
        public int ActiveVoices => _alloc?.Active(Time.time) ?? 0;
        public int PendingCues => _cues.Count;

        /// <summary>Exemplaires d'un son en cours de lecture.</summary>
        public int CountActive(SoundId id)
        {
            int n = 0;
            for (int i = 0; i < _voices.Length; i++) if (_voices[i].Id == id && _alloc.IsActive(i, Time.time)) n++;
            return n;
        }
        public AudioListener Listener => _listener;
        /// <summary>Source de la dernière voix lancée (diagnostic, tests).</summary>
        public AudioSource LastSource { get; private set; }

        public Vector3 ListenerPosition
        {
            get
            {
                if (_listener) return _listener.transform.position;
                var cam = Camera.main;
                return cam ? cam.transform.position : Vector3.zero;
            }
        }

        float Signed() => (float)_rng.NextDouble() * 2f - 1f;
        float Range(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        // ---------- Cycle de vie ----------

        void Awake()
        {
            if (s_Instance && s_Instance != this) { Destroy(gameObject); return; }
            s_Instance = this;
            _bank = Resources.Load<SoundBank>(SoundBank.ResourcePath);
            if (!_bank) Debug.LogWarning("[VRFPS] banque de sons absente (Resources/VRFPS/SoundBank) : lancer SceneBuilder.BuildAll");

            bool spatializer = !string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName());
            _alloc = new VoiceAllocator(PoolSize);
            _voices = new Voice[PoolSize];
            // Un filtre ajouté à une source sans clip fait râler Unity : chaque voix reçoit d'abord un court silence.
            var silence = AudioClip.Create("Silence", 64, 1, 48000, false);
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Voix " + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.spread = 0f;
                src.spatialize = spatializer;
                src.clip = silence;
                var lp = go.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = Acoustics.OpenCutoff;
                lp.lowpassResonanceQ = 1f;
                lp.enabled = false;
                _voices[i] = new Voice { Source = src, LowPass = lp };
            }
            AudioSource Bed()
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.loop = true;
                a.spatialBlend = 0f;
                a.priority = 0;
                return a;
            }
            _wind = Bed();
            _night = Bed();
            _rain = Bed();
            _nextBird = Time.time + Range(4f, 10f);
            _nextFar = Time.time + Range(8f, 25f);
            _nextDog = Time.time + Range(12f, 40f);
        }

        void OnEnable()
        {
            WeaponFiring.AnyShot += OnShot;
            WeaponFiring.AnyImpact += OnImpact;
            WeaponFiring.AnyDryFire += OnDryFire;
            WeaponFiring.AnyFireModeChanged += OnFireMode;
            Target.AnyDownChanged += OnTargetDown;
        }

        void OnDisable()
        {
            WeaponFiring.AnyShot -= OnShot;
            WeaponFiring.AnyImpact -= OnImpact;
            WeaponFiring.AnyDryFire -= OnDryFire;
            WeaponFiring.AnyFireModeChanged -= OnFireMode;
            Target.AnyDownChanged -= OnTargetDown;
        }

        void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = _cues.Count - 1; i >= 0; i--)
            {
                if (_cues[i].Time > now) continue;
                var cue = _cues[i];
                _cues.RemoveAt(i);
                Fire(cue);
            }

            if (!_listener && now >= _nextListenerSearch) FindListener(now);
            var lpos = ListenerPosition;
            foreach (var v in _voices)
                if (v.Spatial && v.Source.isPlaying) UpdateLowPass(v, lpos);

            Ambience(now, lpos);
            Footsteps();
            WatchLocalLoadout();
        }

        /// <summary>L'écouteur est sur la caméra du rig XR ; s'il manque, on l'ajoute à la caméra principale.</summary>
        void FindListener(float now)
        {
            _nextListenerSearch = now + 1f;
            _listener = FindAnyObjectByType<AudioListener>();
            if (_listener) return;
            var cam = Camera.main;
            if (cam) _listener = cam.gameObject.AddComponent<AudioListener>();
        }

        // ---------- Lecture ----------

        /// <summary>Joue un son tout de suite. Renvoie faux si la banque n'a pas ce son ou si aucune voix n'est disponible.</summary>
        public bool PlayNow(SoundId id, Vector3 position, float volume, bool spatial3D, float pitchMul)
        {
            if (!_bank) return false;
            var e = _bank.Get(id);
            if (e == null || e.Clips == null || e.Clips.Length == 0) return false;
            int last = _lastVariant.TryGetValue(id, out var l) ? l : -1;
            int variant = VariantPicker.Next(e.Clips.Length, last, (float)_rng.NextDouble());
            var clip = e.Clips[variant];
            if (!clip) return false;

            float pitch = Mathf.Max(0.1f, pitchMul * (1f + e.PitchJitter * Signed()));
            float vol = volume * e.Volume * (1f + e.VolumeJitter * Signed()) * Sfx.MasterVolume;
            if (vol <= 0.001f) return false;
            float now = Time.time, duration = clip.length / pitch + 0.05f;
            int oldest = -1, instances = 0;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Id != id || !_alloc.IsActive(i, now)) continue;
                instances++;
                if (oldest < 0 || _alloc.StartTime(i) < _alloc.StartTime(oldest)) oldest = i;
            }
            // Rafale du fusil d'assaut : au-delà de MaxInstances, la queue la plus ancienne laisse sa place,
            // ce qui garde des voix libres pour les « ding » et le reste.
            int slot = e.MaxInstances > 0 && instances >= e.MaxInstances
                ? _alloc.Reassign(oldest, e.Importance, now, duration)
                : _alloc.Allocate(e.Importance, now, duration);
            if (slot < 0) return false;
            _lastVariant[id] = variant;

            bool spatial = spatial3D && e.Spatial;
            var voice = _voices[slot];
            var src = voice.Source;
            src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(vol);
            src.pitch = pitch;
            src.loop = false;
            src.spatialBlend = spatial ? 1f : 0f;
            src.minDistance = e.MinDistance;
            src.maxDistance = e.MaxDistance;
            src.priority = Mathf.Clamp(256 - e.Importance * 2, 0, 256);
            src.transform.position = spatial ? position : transform.position;
            voice.Spatial = spatial;
            voice.Id = id;
            UpdateLowPass(voice, ListenerPosition);
            src.Play();
            LastSource = src;
            Sfx.RaisePlayed(id, spatial ? position : Vector3.zero);
            return true;
        }

        /// <summary>Coupe toutes les voix et oublie les sons en attente (changement de scène, tests). Le vent continue.</summary>
        public void StopAll()
        {
            _cues.Clear();
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].Source.Stop();
                _alloc.Release(i, Time.time);
            }
        }

        void UpdateLowPass(Voice v, Vector3 listener)
        {
            float cutoff = v.Spatial ? Acoustics.LowPassCutoff(Vector3.Distance(v.Source.transform.position, listener)) : Acoustics.OpenCutoff;
            bool on = cutoff < Acoustics.OpenCutoff - 1f;
            if (v.LowPass.enabled != on) v.LowPass.enabled = on;
            if (on) v.LowPass.cutoffFrequency = cutoff;
        }

        public void PlayPropagated(SoundId id, Vector3 position, float volume, float extraDelay = 0f) =>
            Schedule(id, position, Acoustics.PropagationDelay(position, ListenerPosition) + extraDelay, volume);

        public void Schedule(SoundId id, Vector3 position, float delay, float volume)
        {
            if (delay < 0.005f) { PlayNow(id, position, volume, true, 1f); return; }
            _cues.Add(new Cue { Time = Time.time + delay, Id = id, Position = position, Volume = volume });
        }

        /// <summary>Tir : versions proche et lointaine mélangées à puissance constante selon la distance, retard de propagation.</summary>
        public void PlayShot(WeaponId weapon, Vector3 muzzle, float volume)
        {
            float d = Vector3.Distance(muzzle, ListenerPosition);
            float far = Acoustics.FarBlend(d);
            float delay = Acoustics.PropagationDelay(d);
            float nearGain = Mathf.Cos(far * Mathf.PI * 0.5f), farGain = Mathf.Sin(far * Mathf.PI * 0.5f);
            if (nearGain > 0.03f) Schedule(Acoustics.ShotSound(weapon), muzzle, delay, volume * nearGain);
            if (farGain > 0.03f) Schedule(Acoustics.FarShotSound(weapon), muzzle, delay, volume * farGain);
        }

        public void PlayCasingNow(Vector3 position, WeaponId weapon) =>
            PlayNow(Acoustics.CasingSound(weapon), position, 1f, true, Acoustics.CasingPitch(weapon));

        void Fire(in Cue c)
        {
            if (c.HasOwner)
            {
                // Arme rangée ou changée entre-temps (ou joueur parti) : la séquence s'interrompt.
                if (!c.Owner) return;
                var loadout = c.Owner.GetComponent<PlayerLoadout>();
                if (loadout && !loadout.Loadout.Value.HoldsModel(c.Weapon)) return;
            }
            var pos = c.Follow ? c.Follow.position : c.Position;
            if (c.Casing)
            {
                if (Sfx.AutoCasings) PlayCasingNow(pos, c.Weapon);
                return;
            }
            PlayNow(c.Id, pos, c.Volume, true, 1f);
        }

        // ---------- Événements du jeu ----------

        static Transform WeaponTransform(WeaponFiring f, WeaponId weapon) => f.ViewFor(weapon) is WeaponView v && v ? v.transform : f.transform;

        void AddWeaponCue(WeaponFiring f, WeaponId weapon, float delay, SoundId id)
        {
            var t = WeaponTransform(f, weapon);
            _cues.Add(new Cue
            {
                Time = Time.time + delay, Id = id, Position = t.position, Follow = t, Volume = 1f,
                HasOwner = true, Owner = f, Weapon = weapon,
            });
        }

        void OnShot(WeaponFiring f, WeaponId weapon, Vector3 muzzle, Vector3 direction)
        {
            var view = f ? f.ViewFor(weapon, muzzle) : null;
            if (view && view.Suppressor) PlayPropagated(Acoustics.QuietShotSound(weapon), muzzle, 1f);
            else PlayShot(weapon, muzzle, 1f);
            foreach (var c in ShotCycle.For(weapon)) AddWeaponCue(f, weapon, c.Time, c.Id);
            if (!Sfx.AutoCasings || !VRFPS.Fx.FxRules.EjectsOnShot(weapon)) return; // fusil à pompe : douille éjectée au pompage

            // Douille simulée : éjectée à droite de l'arme, elle tombe sur ce qu'il y a dessous (sol, établi).
            var dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = f.transform.right;
            right.Normalize();
            var from = muzzle + right * 0.6f - dir * 0.5f;
            var land = Physics.Raycast(from, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point : from + Vector3.down * 1.3f;
            _cues.Add(new Cue { Time = Time.time + ShotCycle.CasingLandingTime(weapon), Casing = true, Weapon = weapon, Position = land, Volume = 1f });
        }

        void OnImpact(WeaponFiring f, ImpactInfo info)
        {
            float now = Time.time;
            _recentImpacts.RemoveAll(r => now - r.time > ImpactMergeSeconds);
            foreach (var r in _recentImpacts)
                if (r.surface == info.Surface && (r.pos - info.Point).sqrMagnitude < ImpactMergeMeters * ImpactMergeMeters)
                    return; // les plombs groupés d'une même cartouche ne sonnent qu'une fois
            _recentImpacts.Add((now, info.Point, info.Surface));
            var id = info.Surface == ImpactSurface.Steel ? SoundId.SteelDing : info.Surface == ImpactSurface.Wood ? SoundId.WoodBreak : SoundId.ImpactDirt;
            PlayPropagated(id, info.Point, info.Surface == ImpactSurface.Wood ? 0.35f : info.Weapon == WeaponId.Shotgun ? 0.8f : 1f);
        }

        void OnDryFire(WeaponFiring f, WeaponId weapon) => PlayNow(SoundId.DryFire, WeaponTransform(f, weapon).position, 1f, true, 1f);

        void OnFireMode(WeaponFiring f, WeaponId weapon, FireMode mode) =>
            PlayNow(SoundId.FireSelector, WeaponTransform(f, weapon).position, 1f, true, 1f);

        void OnTargetDown(Target target, bool down)
        {
            var pos = target.Pivot ? target.Pivot.position + target.Pivot.up * 0.4f : target.transform.position + Vector3.up;
            if (down) PlayPropagated(SoundId.TargetFall, pos, 1f, FallDelay);
            else PlayPropagated(SoundId.TargetRaise, pos, 1f);
        }

        // ---------- Joueur local : prise de l'arme, viseur ----------

        static bool Holds(HandsNet g, HandSide side) => g.Holds(side);

        void WatchLocalLoadout()
        {
            var avatar = PlayerAvatar.Local;
            if (avatar != _obsAvatar)
            {
                _obsAvatar = avatar;
                _obsLoadout = avatar ? avatar.GetComponent<PlayerLoadout>() : null;
                if (_obsLoadout)
                {
                    _lastGrip = _obsLoadout.Hands.Value;
                    _lastLoadout = _obsLoadout.Loadout.Value;
                }
                return;
            }
            if (!_obsLoadout || !_obsLoadout.IsSpawned) return;

            var grip = _obsLoadout.Hands.Value;
            if (!grip.Equals(_lastGrip))
            {
                foreach (var side in BothHands.Sides)
                {
                    bool was = Holds(_lastGrip, side), now = Holds(grip, side);
                    if (was == now) continue;
                    var hand = avatar.Hand(side);
                    var pos = hand ? hand.position : avatar.transform.position;
                    PlayNow(now ? SoundId.WeaponGrab : SoundId.WeaponRelease, pos, 1f, true, 1f);
                }
                _lastGrip = grip;
            }

            var loadout = _obsLoadout.Loadout.Value;
            if (!loadout.Equals(_lastLoadout))
            {
                foreach (var side in BothHands.Sides)
                {
                    // Viseur posé ou retiré sur une arme tenue (de chaque main), déjà tenue avant.
                    if (!(loadout.InHand(side) is ItemId item) || !_lastLoadout.IsHeld(item)) continue;
                    var before = _lastLoadout.Get(item).Optic;
                    var after = loadout.Get(item).Optic;
                    if (before != after) PlayNow(after == Optic.None ? SoundId.OpticDetach : SoundId.OpticAttach, RailPosition(item), 1f, true, 1f);
                    bool quiet = loadout.Get(item).Suppressed;
                    if (quiet != _lastLoadout.Get(item).Suppressed) PlayNow(quiet ? SoundId.OpticAttach : SoundId.OpticDetach, RailPosition(item), 1f, true, 0.85f);
                    var part = loadout.Get(item).Side;
                    if (part != _lastLoadout.Get(item).Side) PlayNow(part != Optic.None ? SoundId.OpticAttach : SoundId.OpticDetach, RailPosition(item), 1f, true, 1.15f);
                    else if (loadout.Get(item).Lit != _lastLoadout.Get(item).Lit) PlayNow(SoundId.OpticAttach, RailPosition(item), 0.35f, true, 1.9f); // petit clic
                    if (loadout.Get(item).PortOpen && !_lastLoadout.Get(item).PortOpen) PlayNow(SoundId.OpticDetach, RailPosition(item), 0.4f, true, 1.7f); // volet de la fenêtre
                }
                _lastLoadout = loadout;
            }
        }

        Vector3 RailPosition(ItemId item)
        {
            var rig = _obsLoadout.GetComponent<WeaponRig>();
            var view = rig ? rig.ViewOf(item) : null;
            if (view && view.RailStart && view.RailEnd) return (view.RailStart.position + view.RailEnd.position) * 0.5f;
            return view ? view.transform.position : _obsLoadout.transform.position;
        }

        // ---------- Ambiance ----------

        void Ambience(float now, Vector3 listener)
        {
            bool want = Sfx.AmbienceEnabled && _bank;
            // Sous un toit, le dehors s'étouffe ; la nuit, les grillons remplacent les oiseaux.
            if (now >= _nextRoof)
            {
                _nextRoof = now + 0.4f;
                _roof = Physics.Raycast(listener, Vector3.up, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            _indoors = Mathf.MoveTowards(_indoors, _roof ? 1f : 0f, Time.deltaTime * 1.6f);
            bool dark = VRFPS.Range.TimeOfDay.Current && VRFPS.Range.TimeOfDay.Current.Applied >= DayPreset.Dusk;
            _dark = Mathf.MoveTowards(_dark, dark ? 1f : 0f, Time.deltaTime * 0.5f);
            Night(want);
            Rain(want);
            var wind = want ? _bank.Get(SoundId.WindLoop) : null;
            if (wind != null && wind.Clips.Length > 0 && wind.Clips[0])
            {
                _wind.volume = wind.Volume * Sfx.MasterVolume * Mathf.Lerp(1f, 0.35f, _indoors);
                if (!_windStarted)
                {
                    _windStarted = true;
                    var clip = wind.Clips[_rng.Next(wind.Clips.Length)]; // un des vents enregistrés, au hasard
                    if (!clip) clip = wind.Clips[0];
                    _wind.clip = clip;
                    _wind.time = Range(0f, clip.length * 0.9f);
                    _wind.Play();
                    Sfx.RaisePlayed(SoundId.WindLoop, Vector3.zero);
                }
            }
            else if (_windStarted)
            {
                _windStarted = false;
                _wind.Stop();
            }

            if (!want) return;
            if (now >= _nextBird)
            {
                _nextBird = now + Range(7f, 20f);
                if (!dark && !(VRFPS.Urban.CityWeather.Now >= WeatherKind.Rain && VRFPS.Urban.CityWeather.Current.Rain > 0f)) PlayNow(_rng.Next(4) == 0 ? SoundId.CrowCall : SoundId.BirdCall, Around(listener, 25f, 60f, 5f, 14f), 1f - 0.5f * _indoors, true, 1f);
            }
            if (!VRFPS.Urban.City.Playing) return;
            if (now >= _nextDog)
            {
                _nextDog = now + Range(35f, 100f);
                PlayNow(SoundId.DogBark, Around(listener, 70f, 130f, 0f, 2f), 1f - 0.4f * _indoors, true, 1f);
            }
            // Le front n'est pas loin : on l'entend gronder derrière les collines.
            if (now < _nextFar) return;
            _nextFar = now + Range(28f, 80f);
            PlayNow(SoundId.DistantBattle, Around(listener, 420f, 650f, 5f, 20f), 1f - 0.4f * _indoors, true, 1f);
        }

        Vector3 Around(Vector3 center, float near, float far, float low, float high)
        {
            float angle = Range(0f, Mathf.PI * 2f), radius = Range(near, far);
            return center + new Vector3(Mathf.Cos(angle) * radius, Range(low, high), Mathf.Sin(angle) * radius);
        }

        void Night(bool want)
        {
            var e = want && _dark > 0f ? _bank.Get(SoundId.NightLoop) : null;
            if (e == null || e.Clips.Length == 0 || !e.Clips[0]) { if (_night.isPlaying) _night.Stop(); return; }
            _night.volume = e.Volume * Sfx.MasterVolume * _dark * Mathf.Lerp(1f, 0.3f, _indoors);
            if (_night.isPlaying) return;
            _night.clip = e.Clips[0];
            _night.time = Range(0f, _night.clip.length * 0.9f);
            _night.Play();
        }

        /// <summary>Pluie : forte dehors, sourde sous un toit.</summary>
        void Rain(bool want)
        {
            var weather = VRFPS.Urban.CityWeather.Current;
            float force = weather ? want ? weather.Rain : 0f : Sfx.HideoutRain;
            var e = force > 0f ? _bank.Get(SoundId.RainLoop) : null;
            if (e == null || e.Clips.Length == 0 || !e.Clips[0]) { if (_rain.isPlaying) _rain.Stop(); return; }
            _rain.volume = e.Volume * Sfx.MasterVolume * (weather ? Mathf.Lerp(0.55f, 1f, force) * Mathf.Lerp(1f, 0.4f, _indoors) : 0.45f * force);
            if (_rain.isPlaying) return;
            _rain.clip = e.Clips[0];
            _rain.time = Range(0f, _rain.clip.length * 0.9f);
            _rain.Play();
        }

        void Footsteps()
        {
            var avatar = PlayerAvatar.Local;
            var head = avatar ? avatar.Head : null;
            if (!head) { _steps.Reset(); return; }
            if (!_height || _height.gameObject != avatar.gameObject) _height = avatar.GetComponent<Player.BodyHeight>();
            if (!_legs || _legs.gameObject != avatar.gameObject) { _legs = avatar.GetComponent<Net.PlayerBody>(); _steps.Reset(); }
            if (_legs && _steps.Feed(_legs.Feet, out var at) && !FootstepSound.Quiet(_height)) Footstep(at);
        }

        public bool Footstep(Vector3 feet) => PlayNow(SoundId.FootstepGravel, feet, 1f, true, 1f);
    }
}
