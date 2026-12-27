using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Urban
{
    /// <summary>
    /// Haut-parleurs des rues : l'hôte choisit de temps en temps un poteau près d'un joueur et un message, tout le monde l'entend venir de là. Ils
    /// ont leur batterie : une coupure de courant ne les arrête pas. Une balle les fait taire pour de bon (partagé par <see cref="CityOpenings"/>).
    /// </summary>
    public sealed class StreetVoice : MonoBehaviour
    {
        /// <summary>Prefab : « Devant », « Derrière » ; messages : numéro à deux chiffres.</summary>
        public const string Model = "VRFPS/StreetSpeaker", Lines = "VRFPS/Marechal/HP-";
        /// <summary>Volume, plus bas que les pas proches ; et sous un tir ou un pas.</summary>
        const float Loud = 0.34f, Under = 0.35f;
        const float Reach = 120f, OpenTone = 6500f, WallTone = 1100f;

        public static StreetVoice Current { get; private set; }

        List<StreetSpeaker> _all;
        Transform[] _models;
        readonly HashSet<int> _broken = new HashSet<int>();
        readonly List<int> _said = new List<int>();
        AudioSource _mouth;
        AudioLowPassFilter _wall;
        ResourceRequest _coming;
        float _next, _duckedUntil, _duck = 1f, _nextWall, _lastShot = -999f;
        Vector3 _shotAt;
        bool _fading;

        public int Count => _all.Count;
        public StreetSpeaker Get(int i) => _all[i];
        public bool Works(int i) => !_broken.Contains(i);
        /// <summary>Celui qui parle ; −1 : aucun. Et le message en cours.</summary>
        public int Speaking { get; private set; } = -1;
        public int Line { get; private set; }
        public AudioSource Mouth => _mouth;
        /// <summary>Milieu d'une cloche (monde).</summary>
        public static Vector3 HornOf(int i, int horn) => Current.transform.TransformPoint(Current._all[i].Horn(horn));
        static Vector3 PostOf(int i) => Current.transform.TransformPoint(Current._all[i].Post);

        public static StreetVoice Raise(CityPlan plan, Transform city)
        {
            var v = new GameObject("Haut-parleurs").AddComponent<StreetVoice>();
            v.transform.SetParent(city, false);
            v._all = StreetSpeakers.Of(plan);
            v._models = new Transform[v._all.Count];
            var model = Resources.Load<GameObject>(Model);
            for (int i = 0; i < v._all.Count && model; i++)
            {
                v._models[i] = Instantiate(model, v.transform).transform;
                v._models[i].SetLocalPositionAndRotation(v._all[i].Post, Quaternion.Euler(0f, v._all[i].Yaw, 0f));
            }
            Current = v;
            v._next = Time.time + Random.Range(StreetSpeakers.FirstLeast, StreetSpeakers.FirstMost);
            return v;
        }

        void Awake()
        {
            var go = new GameObject("Voix");
            go.transform.SetParent(transform, false);
            _mouth = go.AddComponent<AudioSource>();
            _mouth.playOnAwake = false;
            _mouth.spatialBlend = 1f;
            _mouth.dopplerLevel = 0f;
            _mouth.rolloffMode = AudioRolloffMode.Logarithmic;
            _mouth.minDistance = 9f;
            _mouth.maxDistance = Reach;
            _mouth.priority = 40;
            _wall = go.AddComponent<AudioLowPassFilter>();
            _wall.cutoffFrequency = OpenTone;
        }

        void OnEnable() => Sfx.Played += OnPlayed;
        void OnDisable() => Sfx.Played -= OnPlayed;
        void OnDestroy() { if (Current == this) Current = null; }

        // ---------- Hôte : qui parle, et quand ----------

        /// <summary>Hôte : un tir part d'ici.</summary>
        public static void ServerHeard(Vector3 shot) { if (Current) { Current._shotAt = shot; Current._lastShot = Time.time; } }

        void Conduct()
        {
            if (Time.time < _next) return;
            _next = Time.time + Random.Range(StreetSpeakers.Least, StreetSpeakers.Longest);
            var near = new List<Vector3>();
            foreach (var c in Ballistics.Combatants) if (!c.IsBot && c.Alive) near.Add(c.Eyes.position);
            if (near.Count > 0) ServerSpeak(Nearest(near[Random.Range(0, near.Count)]));
        }

        int Nearest(Vector3 at)
        {
            int best = -1;
            for (int i = 0; i < _all.Count; i++)
                if (Works(i) && (best < 0 || (PostOf(i) - at).sqrMagnitude < (PostOf(best) - at).sqrMagnitude)) best = i;
            return best >= 0 && (PostOf(best) - at).sqrMagnitude < Reach * Reach ? best : -1;
        }

        /// <summary>Ce qui se passe autour de ce poteau (hôte).</summary>
        public SpeakerMood MoodOf(int i)
        {
            if (Time.time - _lastShot < StreetSpeakers.FightLasts && (_shotAt - PostOf(i)).sqrMagnitude < StreetSpeakers.FightNear * StreetSpeakers.FightNear) return SpeakerMood.Fight;
            if (!TimeOfDay.Current || TimeOfDay.Current.Darkness <= StreetLamps.Dusk) return SpeakerMood.Day;
            return CityLights.CutAt(_all[i].Post) ? SpeakerMood.Dark : SpeakerMood.Night;
        }

        /// <summary>Hôte : ce poteau passe un message maintenant.</summary>
        public void ServerSpeak(int i)
        {
            if (i >= 0 && Works(i)) CityOpenings.ServerSay(i, StreetSpeakers.Next(MoodOf(i), _said, () => Random.value));
        }

        // ---------- Partout : le son ----------

        /// <summary>Ce poteau commence ce message ; jamais deux à la fois.</summary>
        public void Say(int i, int line)
        {
            if (i < 0 || i >= _all.Count || !Works(i)) return;
            Speaking = i;
            Line = line;
            _fading = false;
            _mouth.Stop();
            _mouth.transform.position = PostOf(i);
            _nextWall = 0f;
            _coming = Resources.LoadAsync<AudioClip>(Lines + line.ToString("00"));
        }

        void Shut()
        {
            _mouth.Stop();
            _mouth.clip = null;
            _coming = null;
            Speaking = -1;
        }

        void OnPlayed(SoundId id, Vector3 at)
        {
            if (Speaking < 0) return;
            bool shot = id <= SoundId.ShotSmgFar || id == SoundId.Explosion;
            if (!shot && id != SoundId.FootstepGravel && id != SoundId.BulletCrack && id != SoundId.DoorOpen) return;
            _duckedUntil = Time.time + (shot ? 0.9f : 0.45f);
            if (shot && (at - _mouth.transform.position).sqrMagnitude < StreetSpeakers.Hush * StreetSpeakers.Hush) _fading = true; // la bande s'arrête
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm && nm.IsServer) Conduct();
            if (Speaking < 0) return;
            if (_coming != null)
            {
                if (!_coming.isDone) return;
                _mouth.clip = _coming.asset as AudioClip;
                _coming = null;
                if (!_mouth.clip) { Shut(); return; }
                _duck = 1f;
                _mouth.volume = Loud * Sfx.MasterVolume;
                _mouth.pitch = 1f;
                _mouth.Play();
            }
            if (!_mouth.isPlaying) { Shut(); return; }
            _duck = Mathf.MoveTowards(_duck, _fading ? 0f : Time.time < _duckedUntil ? Under : 1f, Time.deltaTime * (_fading ? 2.2f : Time.time < _duckedUntil ? 9f : 1.6f));
            if (_fading) _mouth.pitch = Mathf.Lerp(0.55f, 1f, _duck); // la bande ralentit
            if (_fading && _duck <= 0f) { Shut(); return; }
            _mouth.volume = Loud * _duck * Sfx.MasterVolume;
            var eye = Camera.main;
            if (!eye) return;
            if (Time.time >= _nextWall)
            {
                _nextWall = Time.time + 0.25f;
                var way = eye.transform.position - _mouth.transform.position;
                _open = way.magnitude < 0.9f || Ballistics.Clear(eye.transform.position, _mouth.transform.position + way.normalized * 0.6f);
            }
            _wall.cutoffFrequency = Mathf.MoveTowards(_wall.cutoffFrequency, _open ? OpenTone : WallTone, Time.deltaTime * 12000f);
        }
        bool _open = true;

        // ---------- Cassés ----------

        public void Restore()
        {
            foreach (int i in _broken) if (_models[i])
            {
                _models[i].Find("Devant").localRotation = Quaternion.identity;
                _models[i].Find("Derrière").localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            _broken.Clear();
        }

        /// <summary>Ces haut-parleurs sont cassés : ils pendent, la bouche vers le sol ; <paramref name="loud"/> : à l'instant.</summary>
        public void Break(int i, bool loud)
        {
            if (i < 0 || i >= _all.Count || !_broken.Add(i)) return;
            if (Speaking == i) Shut();
            if (_models[i])
            {
                _models[i].Find("Devant").localRotation = Quaternion.Euler(68f, 0f, 11f);
                _models[i].Find("Derrière").localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(34f, 8f, -19f);
            }
            if (!loud) return;
            var at = PostOf(i);
            Sfx.PlayPropagated(SoundId.SteelDing, at, 0.7f);
            Sfx.PlayPropagated(SoundId.PowerCut, at, 0.35f);
            if (Fx.FxManager.Instance) for (int k = 0; k < 2; k++)
                Fx.FxManager.Instance.Impact(new Weapons.ImpactInfo(WeaponId.Rifle, HornOf(i, k), (Random.insideUnitSphere + Vector3.up).normalized, Weapons.ImpactSurface.Steel, at + Vector3.up * 2f));
        }

        /// <summary>Hôte : les haut-parleurs sur le trajet d'une balle.</summary>
        public static void ServerShoot(Vector3 from, Vector3 way, float reach)
        {
            var v = Current;
            if (!v) return;
            for (int i = 0; i < v._all.Count; i++)
                if (v.Works(i) && (StreetSpeakers.Hit(HornOf(i, 0), from, way, reach) || StreetSpeakers.Hit(HornOf(i, 1), from, way, reach))) CityOpenings.ServerBreakSpeaker(i, PostOf(i));
        }

        /// <summary>Hôte : une explosion fait taire ceux qu'elle voit.</summary>
        public static void ServerBlast(Vector3 at, float reach)
        {
            var v = Current;
            if (!v) return;
            for (int i = 0; i < v._all.Count; i++)
                if (v.Works(i) && (PostOf(i) - at).sqrMagnitude < reach * reach && Ballistics.Clear(at + Vector3.up * 0.2f, HornOf(i, 0))) CityOpenings.ServerBreakSpeaker(i, PostOf(i));
        }
    }
}
