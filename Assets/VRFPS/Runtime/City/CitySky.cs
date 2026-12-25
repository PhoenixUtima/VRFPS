using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Fx;
using Random = UnityEngine.Random;

namespace VRFPS.Urban
{
    /// <summary>Un événement du ciel, le même chez tous : quoi, quelle graine, à quelle heure du serveur.</summary>
    public struct SkyNet : INetworkSerializeByMemcpy, IEquatable<SkyNet>
    {
        public SkyEventKind Kind;
        public int Seed;
        public double At;
        public bool Equals(SkyNet o) => Kind == o.Kind && Seed == o.Seed && At == o.At;
    }

    /// <summary>
    /// Avions qui passent, artillerie au loin, combat aérien : l'un des deux avions s'écrase pour de bon sur la carte, au même endroit chez tous.
    /// L'hôte tire au sort et compte les dégâts ; chaque machine calcule les trajets (<see cref="SkyPlan"/>). L'épave reste, on s'abrite derrière.
    /// </summary>
    public class CitySky : NetworkBehaviour
    {
        public static CitySky Current { get; private set; }
        /// <summary>Essais et lancement « -ciel » : cet événement tout de suite, puis plus rien d'imposé.</summary>
        public static SkyEventKind Forced;

        [Tooltip("Chasseur, avion de transport, épave.")]
        public GameObject Jet, Cargo, Wreck;

        readonly NetworkVariable<SkyNet> _event = new NetworkVariable<SkyNet>();
        /// <summary>Le combat aérien de cette ville : son épave reste après l'événement.</summary>
        readonly NetworkVariable<SkyNet> _crash = new NetworkVariable<SkyNet>();

        readonly List<Transform> _planes = new List<Transform>();
        SkyNet _shown;
        Transform _root;
        GameObject _wreck;
        ParticleSystem _smoke, _fire, _tracers;
        AudioSource _engine, _flames;
        Light _glow;
        Vector3 _site;
        float _nextFire, _nextPass, _nextSmoke;
        int _burst, _shell, _count;
        double _nextAt = -1;
        bool _hitDone, _struck;

        double Now => NetworkManager.ServerTime.Time;
        public SkyEventKind Playing => _event.Value.Kind;
        /// <summary>L'épave est au sol sur cette machine.</summary>
        public GameObject WreckOnGround => _wreck;
        public Vector3 Site => City.Center + _site;

        void Awake() => Current = this;
        public override void OnNetworkSpawn() => Current = this;

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            Sweep();
            base.OnDestroy();
        }

        void Sweep()
        {
            if (_root) Destroy(_root.gameObject);
            _root = null;
            _wreck = null;
            _planes.Clear();
            _shown = default;
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (!City.Playing)
            {
                if (_root) Sweep();
                if (IsServer && _nextAt >= 0)
                {
                    _event.Value = default;
                    _crash.Value = default;
                    _nextAt = -1;
                    _count = 0;
                }
                return;
            }
            if (IsServer) Schedule();
            if (!_root) Prepare();
            if (_crash.Value.Kind != SkyEventKind.None) FindSite(_crash.Value.Seed);
            var e = _event.Value;
            if (!e.Equals(_shown)) Begin(e);
            float t = (float)(Now - e.At);
            if (e.Kind != SkyEventKind.None && t < SkyPlan.Seconds(e.Kind) + 0.5f) Fly(e, t);
            else if (_planes.Count > 0) { foreach (var p in _planes) Destroy(p.gameObject); _planes.Clear(); _engine.Stop(); }
            Burn();
        }

        // ---------- Hôte ----------

        void Schedule()
        {
            if (_nextAt < 0)
            {
                _nextAt = Now + Random.Range(SkyPlan.FirstMin, SkyPlan.FirstMax);
                if (Forced == SkyEventKind.None) Forced = Desktop.DesktopMode.Launch.Sky;
            }
            if (Forced != SkyEventKind.None && _event.Value.Kind == SkyEventKind.None) { Launch(Forced); Forced = SkyEventKind.None; return; }
            if (Now < _nextAt) return;
            Launch(SkyPlan.Next(_count, _crash.Value.Kind != SkyEventKind.None, new CityRandom(Random.Range(1, int.MaxValue))));
        }

        /// <summary>Hôte : lance cet événement pour tout le monde. <paramref name="already"/> : commencé depuis tant de secondes (essais).</summary>
        public void Launch(SkyEventKind kind, float already = 0f)
        {
            int seed = Random.Range(1, int.MaxValue);
            if (kind == SkyEventKind.Duel && (_crash.Value.Kind != SkyEventKind.None || !SkyPlan.CrashSite(City.Current.Plan, seed, out _))) kind = SkyEventKind.Patrol;
            _count++;
            _nextAt = Now + SkyPlan.Seconds(kind) + Random.Range(SkyPlan.GapMin, SkyPlan.GapMax);
            var e = new SkyNet { Kind = kind, Seed = seed, At = Now - already };
            _event.Value = e;
            if (kind == SkyEventKind.Duel) { _crash.Value = e; _struck = false; }
        }

        /// <summary>Hôte : la chute blesse ce qui est autour, et souffle les vitres.</summary>
        void Strike()
        {
            _struck = true;
            var at = Site + Vector3.up;
            if (Ballistics.CombatOn)
                foreach (var c in new List<ICombatant>(Ballistics.Combatants))
                {
                    if (!c.Alive) continue;
                    var chest = Vector3.Lerp(new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z), c.Eyes.position, 0.7f);
                    float hurt = SkyPlan.Damage(Vector3.Distance(chest, at));
                    if (hurt > 0f && (hurt >= 1000f || Ballistics.Clear(at + Vector3.up, chest))) c.ServerHit(hurt, at);
                }
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if (CityOpenings.StateOf(i) == LeafState.Closed && p.Kind != OpeningKind.Gate
                    && (City.Center + p.Foot - at).magnitude < (p.Kind == OpeningKind.Window ? SkyPlan.GlassBlast : SkyPlan.Blast)) CityOpenings.ServerSet(i, LeafState.Broken);
            }
        }

        // ---------- Mise en scène ----------

        void Prepare()
        {
            _root = new GameObject("Ciel").transform;
            var lib = FxLibrary.Load();
            Material Of(ParticleSystem ps) => ps ? ps.GetComponent<ParticleSystemRenderer>().sharedMaterial : null;
            _smoke = Emitter("Fumée", Of(lib ? lib.Smoke : null), 900, true);
            _fire = Emitter("Feu", Of(lib ? lib.Glow : null), 400, false);
            _tracers = Emitter("Traceuses", Of(lib ? lib.Glow : null), 120, false);
            var r = _tracers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            r.lengthScale = 2f;
            _engine = Voice(140f, 2500f);
            _flames = Voice(5f, 90f);
        }

        ParticleSystem Emitter(string name, Material look, int most, bool fades)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startSpeed = 0f;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, fades ? AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f) : AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));
            var tint = ps.colorOverLifetime;
            tint.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
            tint.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (look) r.sharedMaterial = look;
            r.maxParticleSize = 3f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        AudioSource Voice(float near, float far)
        {
            var s = new GameObject("Voix du ciel").AddComponent<AudioSource>();
            s.transform.SetParent(_root, false);
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.minDistance = near;
            s.maxDistance = far;
            s.priority = 10;
            return s;
        }

        static AudioClip Clip(SoundId id)
        {
            var bank = SfxPlayer.Ensure() ? SfxPlayer.Ensure().Bank : null;
            var e = bank ? bank.Get(id) : null;
            return e?.Clips != null && e.Clips.Length > 0 ? e.Clips[Random.Range(0, e.Clips.Length)] : null;
        }

        static void Puff(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color32 color) =>
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, rotation = Random.Range(0f, 360f), startColor = color }, 1);

        static readonly Color32 Soot = new Color32(38, 36, 34, 235), Flame = new Color32(255, 150, 60, 255), Hot = new Color32(255, 220, 150, 255), Tracer = new Color32(255, 190, 110, 255);

        void Begin(SkyNet e)
        {
            _shown = e;
            foreach (var p in _planes) Destroy(p.gameObject);
            _planes.Clear();
            _burst = _shell = 0;
            _hitDone = Now - e.At > SkyPlan.HitAt + 0.5f;
            _nextPass = 0f;
            _engine.Stop();
            var look = e.Kind == SkyEventKind.Cargo ? Cargo : Jet;
            for (int i = 0; look && i < SkyPlan.Planes(e.Kind); i++)
            {
                var go = Instantiate(look, _root);
                go.transform.position = City.Center + Vector3.down * 500f;
                _planes.Add(go.transform);
            }
            while (_burst < SkyPlan.Bursts.Length && SkyPlan.Bursts[_burst] < Now - e.At - 1f) _burst++;
            while (_shell < SkyPlan.Shells && SkyPlan.Shell(e.Seed, _shell).at < Now - e.At - 1f) _shell++;
        }

        void Fly(SkyNet e, float t)
        {
            if (e.Kind == SkyEventKind.Barrage) { Bombard(e, t); return; }
            for (int i = 0; i < _planes.Count; i++)
            {
                bool gone = e.Kind == SkyEventKind.Duel && i == 0 && t >= SkyPlan.CrashAt;
                if (_planes[i].gameObject.activeSelf == gone) _planes[i].gameObject.SetActive(!gone);
                if (gone) continue;
                var at = SkyPlan.At(e.Kind, e.Seed, i, t, _site);
                _planes[i].SetPositionAndRotation(City.Center + at.position, at.rotation);
                foreach (Transform part in _planes[i]) if (part.name.StartsWith("Hélice")) part.Rotate(0f, 0f, 1400f * Time.deltaTime, Space.Self);
            }
            if (_planes.Count == 0) return;
            bool falling = e.Kind == SkyEventKind.Duel && t >= SkyPlan.HitAt && t < SkyPlan.CrashAt;
            _engine.transform.position = _planes[0].position;
            // Le passage enregistré culmine en son milieu : calé sur le survol, ou relancé à chaque tour du combat.
            if (e.Kind == SkyEventKind.Duel)
            {
                if (t >= _nextPass && t < SkyPlan.CrashAt - 1f) { _nextPass = t + 7.5f; Play(SoundId.JetPass, falling ? 0.75f : 1f); }
                if (t > SkyPlan.CrashAt) _engine.transform.position = _planes[1].position;
                Fight(e, t);
            }
            else if (_nextPass == 0f && t > (e.Kind == SkyEventKind.Patrol ? 2.4f : 10f)) { _nextPass = 1f; Play(e.Kind == SkyEventKind.Cargo ? SoundId.PlaneDrone : SoundId.JetPass, 1f); }
        }

        void Play(SoundId id, float pitch)
        {
            _engine.clip = Clip(id);
            if (!_engine.clip) return;
            _engine.pitch = pitch * Random.Range(0.94f, 1.06f);
            _engine.volume = 0.9f * Sfx.MasterVolume;
            _engine.Play();
        }

        void Bombard(SkyNet e, float t)
        {
            if (_shell >= SkyPlan.Shells) return;
            var (at, where) = SkyPlan.Shell(e.Seed, _shell);
            if (t < at) return;
            _shell++;
            var p = City.Center + where;
            for (int i = 0; i < 5; i++) Puff(_fire, p + Random.insideUnitSphere * 7f, Vector3.up * 6f, Random.Range(18f, 34f), 0.35f, Flame);
            for (int i = 0; i < 12; i++) Puff(_smoke, p + Random.insideUnitSphere * 9f, Vector3.up * Random.Range(3f, 9f) + Random.insideUnitSphere * 2f, Random.Range(16f, 34f), Random.Range(6f, 11f), new Color32(80, 76, 70, 190));
            if (_shell % 3 == 1) Sfx.PlayPropagated(SoundId.DistantBattle, p);
        }

        void Fight(SkyNet e, float t)
        {
            while (_burst < SkyPlan.Bursts.Length && t >= SkyPlan.Bursts[_burst])
            {
                _burst++;
                Sfx.PlayPropagated(SoundId.AirGuns, _planes[1].position);
            }
            float since = _burst > 0 ? t - SkyPlan.Bursts[_burst - 1] : 99f;
            if (since < 0.8f && Time.time >= _nextFire)
            {
                _nextFire = Time.time + 0.06f;
                var nose = _planes[1];
                var toward = (_planes[0].position - nose.position).normalized + Random.insideUnitSphere * (_burst == SkyPlan.Bursts.Length ? 0.006f : 0.035f);
                Puff(_tracers, nose.position + nose.forward * 8f, toward * 420f, 1.1f, 0.6f, Tracer);
            }
            if (t < SkyPlan.HitAt || t >= SkyPlan.CrashAt) return;
            var hurt = _planes[0].position;
            if (!_hitDone)
            {
                _hitDone = true;
                for (int i = 0; i < 10; i++) Puff(_fire, hurt + Random.insideUnitSphere * 4f, Random.insideUnitSphere * 10f, Random.Range(6f, 13f), 0.5f, i % 3 == 0 ? Hot : Flame);
                Sfx.PlayPropagated(SoundId.Explosion, hurt, 0.7f);
            }
            if (Time.time < _nextSmoke) return;
            _nextSmoke = Time.time + 0.035f;
            var back = -_planes[0].forward;
            Puff(_smoke, hurt + back * 5f, back * 6f + Random.insideUnitSphere * 2f, Random.Range(6f, 11f), Random.Range(5f, 8f), Soot);
            Puff(_fire, hurt + back * Random.Range(1f, 7f) + Random.insideUnitSphere, back * 12f, Random.Range(3f, 6f), 0.35f, Flame);
        }

        // ---------- Épave ----------

        void Burn()
        {
            var c = _crash.Value;
            if (c.Kind == SkyEventKind.None) return;
            float since = (float)(Now - c.At) - SkyPlan.CrashAt;
            if (since < 0f) return;
            if (IsServer && !_struck) Strike();
            if (!_wreck) Crash(since);
            if (Time.time < _nextSmoke) return;
            // Grand feu d'abord, puis il couve : la colonne de fumée reste, un repère vu de partout.
            float heat = Mathf.Lerp(1f, 0.35f, since / 60f);
            _nextSmoke = Time.time + (Application.isMobilePlatform ? 0.16f : 0.09f);
            var at = Site;
            Puff(_smoke, at + Vector3.up * 1.5f + Random.insideUnitSphere * 1.6f, Vector3.up * Random.Range(2.6f, 4.2f) + new Vector3(0.8f, 0f, 0.4f), Random.Range(3.5f, 6.5f) * (0.6f + heat * 0.6f), Random.Range(7f, 11f), Soot);
            for (int i = 0; i < 2; i++)
                Puff(_fire, at + _wreck.transform.rotation * new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(0.3f, 1.2f), Random.Range(-3f, 2.5f)), Vector3.up * Random.Range(1.4f, 2.8f), Random.Range(0.8f, 1.9f) * (0.5f + heat * 0.7f), Random.Range(0.35f, 0.7f), Random.value < 0.25f ? Hot : Flame);
            if (_glow) _glow.intensity = heat * (28f + 14f * Mathf.PerlinNoise(Time.time * 7f, 0.3f));
        }

        int _siteOf;

        void FindSite(int seed)
        {
            if (_siteOf == seed) return;
            _siteOf = seed;
            SkyPlan.CrashSite(City.Current.Plan, seed, out _site);
        }

        void Crash(float since)
        {
            var into = SkyPlan.Position(SkyEventKind.Duel, _crash.Value.Seed, 0, SkyPlan.CrashAt - 0.3f, _site) - _site;
            var turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(-into, Vector3.up).normalized);
            _wreck = Instantiate(Wreck, Site, turn, _root);
            if (IsServer)
                foreach (var box in _wreck.GetComponentsInChildren<BoxCollider>())
                {
                    var hole = box.gameObject.AddComponent<NavMeshObstacle>(); // les bots le contournent
                    hole.center = box.center;
                    hole.size = box.size;
                    hole.carving = true;
                }
            _flames.transform.position = Site;
            _flames.clip = Clip(SoundId.FireLoop);
            _flames.loop = true;
            _flames.volume = 0.8f * Sfx.MasterVolume;
            if (_flames.clip) _flames.Play();
            if (!Application.isMobilePlatform)
            {
                _glow = new GameObject("Lueur").AddComponent<Light>();
                _glow.transform.SetParent(_wreck.transform, false);
                _glow.transform.localPosition = Vector3.up * 2.2f;
                _glow.type = LightType.Point;
                _glow.color = new Color(1f, 0.55f, 0.22f);
                _glow.range = 16f;
                _glow.shadows = LightShadows.None;
            }
            if (since > 3f) return; // arrivé après
            Sfx.PlayPropagated(SoundId.Explosion, Site);
            for (int i = 0; i < 26; i++) Puff(_fire, Site + Random.insideUnitSphere * 5f, Random.insideUnitSphere * 9f + Vector3.up * Random.Range(4f, 16f), Random.Range(6f, 15f), Random.Range(0.5f, 1.3f), i % 4 == 0 ? Hot : Flame);
            for (int i = 0; i < 40; i++) Puff(_smoke, Site + Random.insideUnitSphere * 5f, Random.insideUnitSphere * 7f + Vector3.up * Random.Range(3f, 13f), Random.Range(6f, 15f), Random.Range(4f, 9f), i % 3 == 0 ? new Color32(120, 105, 85, 220) : Soot);
        }
    }
}
