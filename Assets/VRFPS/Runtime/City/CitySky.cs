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
        ParticleSystem _smoke, _fire, _tracers, _column;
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
            Distant();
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
                    && (City.Center + p.Foot - at).magnitude < (p.Kind == OpeningKind.Window ? SkyPlan.GlassBlast : SkyPlan.Blast)) CityOpenings.ServerBlow(i);
            }
        }

        // ---------- Mise en scène ----------

        void Prepare()
        {
            _root = new GameObject("Ciel").transform;
            var lib = FxLibrary.Load();
            _smoke = Puffs.Emitter("Fumée", _root, lib ? lib.Smoke : null, 900, true);
            _fire = Puffs.Emitter("Feu", _root, lib ? lib.Glow : null, 400, false);
            _tracers = Puffs.Emitter("Traceuses", _root, lib ? lib.Glow : null, 120, false);
            var r = _tracers.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            r.lengthScale = 2f;
            _engine = Voice(140f, 2500f);
            _flames = Voice(5f, 90f);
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

        internal static AudioClip Clip(SoundId id)
        {
            var bank = SfxPlayer.Ensure() ? SfxPlayer.Ensure().Bank : null;
            var e = bank ? bank.Get(id) : null;
            return e?.Clips != null && e.Clips.Length > 0 ? e.Clips[Random.Range(0, e.Clips.Length)] : null;
        }

        static void Puff(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color32 color) => Puffs.Puff(ps, at, velocity, size, life, color);

        static readonly Color32 Soot = Puffs.Soot, Flame = Puffs.Flame, Hot = Puffs.Hot, Tracer = new Color32(255, 190, 110, 255);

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

        Vector3[] _fires;
        CityPlan _firesOf;
        float _nextDistant;

        /// <summary>Deux colonnes de fumée au pied des montagnes : la guerre est aussi là-bas.</summary>
        void Distant()
        {
            var plan = City.Current ? City.Current.Plan : null;
            if (plan == null || Time.time < _nextDistant) return;
            if (_firesOf != plan) { _firesOf = plan; _fires = CityMountains.Fires(plan); }
            _nextDistant = Time.time + 0.8f;
            foreach (var f in _fires) Puff(_smoke, City.Center + f + Random.insideUnitSphere * 3f, new Vector3(2.6f, Random.Range(4.2f, 6f), 1.3f), Random.Range(38f, 60f), Random.Range(20f, 28f), Soot);
        }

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
            _nextSmoke = Time.time + (Application.isMobilePlatform ? 0.34f : 0.10f);
            var at = Site;
            Puff(_column, at + Vector3.up * 2.6f + Random.insideUnitSphere * 1.4f, Vector3.up * Random.Range(4.2f, 5.6f) + new Vector3(1.0f, 0f, 0.5f) + Random.insideUnitSphere * 0.5f, Random.Range(9f, 14f) * (0.75f + heat * 0.35f), Random.Range(10f, 14f), Color32.Lerp(Soot, new Color32(74, 70, 66, 210), Random.value * 0.6f));
            for (int i = 0; i < 2; i++)
                Puff(_fire, at + _wreck.transform.rotation * new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(0.3f, 1.2f), Random.Range(-3f, 2.5f)), Vector3.up * Random.Range(1.4f, 2.8f), Random.Range(0.8f, 1.9f) * (0.5f + heat * 0.7f), Random.Range(0.35f, 0.7f), Random.value < 0.25f ? Hot : Flame);
            if (_embers) _embers.SetFloat(s_heat, Mathf.Lerp(1f, 0.7f, since / 120f));
            // Étincelles que le vent emporte (pas au téléphone).
            if (_embers && Random.value < 0.6f) Puff(_fire, at + _wreck.transform.rotation * new Vector3(Random.Range(-3f, 3f), 0.5f, Random.Range(-3.5f, 3.5f)), Vector3.up * Random.Range(1.2f, 3.4f) + new Vector3(1.1f, 0f, 0.6f) + Random.insideUnitSphere * 0.8f, Random.Range(0.05f, 0.11f), Random.Range(1.2f, 2.6f), Hot);
            if (_glow) _glow.intensity = heat * (11f + 6f * Mathf.PerlinNoise(Time.time * 7f, 0.3f));
        }

        static readonly int s_heat = Shader.PropertyToID("_Heat");
        Material _embers;

        /// <summary>Terre noircie et braises, posées sur la terre labourée (choix 15B du joueur) ; le téléphone garde la terre brûlée simple.</summary>
        void Embers()
        {
            var soil = _wreck.transform.Find("Terre");
            if (Application.isMobilePlatform || !soil) return;
            if (!_embers) _embers = new Material(Resources.Load<Shader>("VRFPS/Embers"));
            var coat = new GameObject("Braises");
            coat.transform.SetParent(soil, false);
            coat.AddComponent<MeshFilter>().sharedMesh = soil.GetComponent<MeshFilter>().sharedMesh;
            var r = coat.AddComponent<MeshRenderer>();
            r.sharedMaterial = _embers;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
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
            // Couchée comme le terrain : rien en l'air d'un côté, enterré de l'autre.
            turn = Quaternion.FromToRotation(Vector3.up, City.Current.Plan.Terrain.Normal(_site.x, _site.z)) * turn;
            _wreck = Instantiate(Wreck, Site, turn, _root);
            CityGrass.Burn(City.Current.transform, Site, 5.8f);
            Embers();
            _column = Puffs.Emitter("Colonne de l'épave", _root, null, Application.isMobilePlatform ? 45 : 150, true);
            _column.GetComponent<ParticleSystemRenderer>().sharedMaterial = Puffs.Thick;
            // Dedans on brûle, tant qu'elle est là ; ses flammes et son bruit sont déjà montrés ici.
            var fire = new List<Vector3>();
            for (float z = -3.2f; z <= 2.9f; z += FireRules.Cell)
                for (float x = -1.75f; x <= 1.8f; x += FireRules.Cell)
                {
                    var p = Site + _wreck.transform.rotation * new Vector3(x, 0f, z);
                    fire.Add(new Vector3(p.x, City.Center.y + City.Current.Plan.Terrain.Height(p.x - City.Center.x, p.z - City.Center.z), p.z));
                }
            Combat.Fire.Light(fire, float.PositiveInfinity, null, false, _wreck.transform);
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
                _glow.transform.localPosition = Vector3.up * 1.4f; // bas : c'est la terre et le flanc qui rougeoient
                _glow.type = LightType.Point;
                _glow.color = new Color(1f, 0.55f, 0.22f);
                _glow.range = 16f;
                _glow.shadows = LightShadows.None;
            }
            if (since > 3f) return; // arrivé après
            Sfx.PlayPropagated(SoundId.Explosion, Site);
            Fx.Shake.From(Site, 14f, 190f, 2.6f); // toute la ville tremble
            for (int i = 0; i < 26; i++) Puff(_fire, Site + Random.insideUnitSphere * 5f, Random.insideUnitSphere * 9f + Vector3.up * Random.Range(4f, 16f), Random.Range(6f, 15f), Random.Range(0.5f, 1.3f), i % 4 == 0 ? Hot : Flame);
            for (int i = 0; i < 40; i++) Puff(_smoke, Site + Random.insideUnitSphere * 5f, Random.insideUnitSphere * 7f + Vector3.up * Random.Range(3f, 13f), Random.Range(6f, 15f), Random.Range(4f, 9f), i % 3 == 0 ? new Color32(120, 105, 85, 220) : Soot);
        }
    }
}
