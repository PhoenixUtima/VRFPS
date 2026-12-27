using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>
    /// Les dernières secondes de tout le monde, gardées en postures et en tirs, pas en images : très léger. Quand le joueur de cette machine tombe,
    /// une autre caméra les revoit : lui et ceux qui étaient près, à leur place d'alors, jusqu'à la balle ; puis son corps s'écroule. Rien n'est partagé.
    /// </summary>
    [DefaultExecutionOrder(220)] // après PlayerBody (210) : les corps de cette image sont posés
    public sealed class DeathTape : MonoBehaviour
    {
        struct Frame { public float At; public BodyPose Pose; public Pose Left, Right; }

        sealed class Track
        {
            public PlayerBody Body;
            public PlayerHealth Player;
            public Bot Bot;
            public readonly Frame[] Frames = new Frame[Kept];
            public int Count, Next;
            public WeaponView Left, Right;

            public void Add(in Frame f) { Frames[Next] = f; Next = (Next + 1) % Kept; Count = Mathf.Min(Count + 1, Kept); }
            public ref Frame this[int ago] => ref Frames[(Next - 1 - ago + Kept * 2) % Kept];

            /// <summary>Les deux images autour de cet instant ; faux : rien d'aussi ancien.</summary>
            public bool At(float time, out Frame a, out Frame b, out float k)
            {
                (a, b, k) = (default, default, 0f);
                for (int i = 0; i < Count; i++)
                {
                    if (this[i].At > time) continue;
                    a = this[i];
                    b = i > 0 ? this[i - 1] : a;
                    k = b.At > a.At ? Mathf.Clamp01((time - a.At) / (b.At - a.At)) : 0f;
                    return true;
                }
                return false;
            }
        }

        const int Kept = (int)(DeathRules.Replay * DeathRules.ReplayRate) + 8;
        const float Around = 45f;
        static int Copies => Application.isMobilePlatform ? 2 : 4;

        readonly List<Track> _tracks = new List<Track>();
        readonly List<(float at, WeaponId id, Vector3 muzzle, Vector3 way)> _shots = new List<(float, WeaponId, Vector3, Vector3)>();
        readonly List<(Track track, FallenBody copy)> _copies = new List<(Track, FallenBody)>();
        readonly List<Renderer> _seen = new List<Renderer>();
        PlayerHealth _me;
        Track _mine;
        FallenBody _fallen;
        float _nextFrame, _nextLook, _from, _died, _started, _shown;
        bool _playing;

        /// <summary>Le passage tourne.</summary>
        public bool Playing => _playing;
        /// <summary>Retard de ce qu'on voit sur maintenant (s) : la date incrustée le suit jusqu'au retour.</summary>
        public static float Behind { get; private set; }
        static DeathTape s_playing;
        Vector3 _feet;

        /// <summary>Lâché là par lui, mais pas encore à ce moment du passage.</summary>
        public static bool Hides(Vector3 at) => s_playing && s_playing._playing && (at - s_playing._feet).sqrMagnitude < 16f;

        /// <summary>Copies montrées en plus de la sienne (essais).</summary>
        public int Others => _copies.Count;

        public static DeathTape Attach(PlayerHealth me)
        {
            var t = me.gameObject.AddComponent<DeathTape>();
            t._me = me;
            Behind = 0f;
            return t;
        }

        void OnEnable()
        {
            WeaponFiring.AnyShot += OnShot;
            Bot.AnyShot += Keep;
        }

        void OnDisable()
        {
            WeaponFiring.AnyShot -= OnShot;
            Bot.AnyShot -= Keep;
            Stop();
        }

        void OnShot(WeaponFiring _, WeaponId id, Vector3 muzzle, Vector3 way) => Keep(id, muzzle, way);

        void Keep(WeaponId id, Vector3 muzzle, Vector3 way)
        {
            _shots.RemoveAll(s => s.at < Time.time - 2f * DeathRules.Seconds);
            _shots.Add((Time.time, id, muzzle, way));
        }

        void LateUpdate()
        {
            if (_playing) { Play(); return; }
            if (_me.Out) return;
            float now = Time.time;
            if (now >= _nextLook) { _nextLook = now + 1f; Look(); }
            if (now < _nextFrame) return;
            _nextFrame = now + 1f / DeathRules.ReplayRate;
            foreach (var t in _tracks) Take(t, now);
        }

        void Look()
        {
            _tracks.RemoveAll(t => !t.Body);
            foreach (var p in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
                if (p.TryGetComponent<PlayerBody>(out var body) && !_tracks.Exists(t => t.Body == body))
                {
                    var t = new Track { Body = body, Player = p };
                    _tracks.Add(t);
                    if (p == _me) _mine = t;
                }
            foreach (var b in FindObjectsByType<Bot>(FindObjectsSortMode.None))
                if (b.Body && !_tracks.Exists(t => t.Body == b.Body)) _tracks.Add(new Track { Body = b.Body, Bot = b });
            _known.Clear();
            var net = _me.NetworkManager;
            if (net && net.SpawnManager != null) foreach (var o in net.SpawnManager.SpawnedObjectsList) _known.Add(o.NetworkObjectId);
        }

        static void Take(Track t, float now)
        {
            if (!t.Body || !t.Body.Built || (t.Bot ? t.Bot.Down : t.Player.Out)) { t.Count = 0; return; }
            t.Left = t.Bot ? null : t.Player.HeldIn(HandSide.Left);
            t.Right = t.Bot ? t.Bot.Gun : t.Player.HeldIn(HandSide.Right);
            var pose = t.Body.Pose;
            // Posé ailleurs d'un coup : ce qui précède n'est pas le même moment.
            if (t.Count > 0 && (t[0].Pose.Pelvis.position - pose.Pelvis.position).sqrMagnitude > 4f) t.Count = 0;
            t.Add(new Frame { At = now, Pose = pose, Left = Of(t.Left), Right = Of(t.Right) });
        }

        static Pose Of(WeaponView v) => v ? new Pose(v.transform.position, v.transform.rotation) : default;

        /// <summary>Il tombe : le passage s'arrête à cet instant, même s'il n'est revu qu'après la chute de sa caméra.</summary>
        /// <param name="most">Durée revue au plus (s).</param>
        public void Mark(float most) => (_died, _most) = (Time.time, most);
        float _most = DeathRules.Replay;

        /// <summary>Il vient de tomber : combien de temps on revoit (s) ; 0 : trop peu enregistré.</summary>
        public float Length => _mine == null || _mine.Count == 0 ? 0f : Mathf.Min(_most, _died - _mine[_mine.Count - 1].At) is float s && s >= DeathRules.ReplayLeast ? s : 0f;

        /// <summary>Ses pieds, du début du passage à la chute.</summary>
        public List<Vector3> Path(Vector3 feet)
        {
            var path = new List<Vector3>();
            for (int i = _mine.Count - 1; i >= 0; i -= 6)
                if (_mine[i].At >= _died - _most) path.Add(new Vector3(_mine[i].Pose.Pelvis.position.x, _mine[i].Pose.FloorY, _mine[i].Pose.Pelvis.position.z));
            path.Add(feet);
            return path;
        }

        /// <summary>Rejoue. <paramref name="fallen"/> : son corps, qui attend pour tomber.</summary>
        public void Begin(FallenBody fallen, Vector3 shotFrom)
        {
            _fallen = fallen;
            _started = Time.time + DeathRules.CutHold;
            _from = _died - Length;
            _shown = _from;
            Behind = _started - _from;
            _playing = true;
            s_playing = this;
            _feet = new Vector3(_me.Eyes.position.x, _me.FeetY, _me.Eyes.position.z);
            // Le tireur d'abord, puis les plus proches.
            var near = new List<(float d, Track t)>();
            foreach (var t in _tracks)
            {
                if (t == _mine || !t.Body || !t.At(_died, out var last, out _, out _) || last.At < _died - 0.2f) continue;
                float d = Vector3.Distance(last.Pose.Head.position, _me.Eyes.position), s = Vector3.Distance(last.Pose.Head.position, shotFrom);
                if (d < Around || s < 1.5f) near.Add((s < 1.5f ? -1f : d, t));
            }
            near.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < near.Count && i < Copies; i++) _waiting.Enqueue(near[i].t);
            Pose(_mine, _fallen, _from);
        }

        readonly Queue<Track> _waiting = new Queue<Track>();
        /// <summary>Objets partagés qui étaient déjà là à la seconde d'avant ; ce qu'il a lâché en tombant ne se voit pas pendant le passage.</summary>
        readonly HashSet<ulong> _known = new HashSet<ulong>();

        void HideNew(bool on)
        {
            var net = _me ? _me.NetworkManager : null;
            if (!net || net.SpawnManager == null) return;
            foreach (var o in net.SpawnManager.SpawnedObjectsList)
            {
                if (_known.Contains(o.NetworkObjectId) || o.GetComponent<PlayerHealth>() || o.GetComponent<Bot>()) continue;
                o.GetComponentsInChildren(true, _seen);
                foreach (var r in _seen) r.forceRenderingOff = on;
            }
        }

        void Play()
        {
            // Une copie par image, dans le noir du début.
            if (_waiting.Count > 0 && _waiting.Dequeue() is Track next && next.Body && next.Body.Built && next.Body.gameObject.activeInHierarchy)
                _copies.Add((next, FallenBody.Ghost(next.Body, new[] { next.Left, next.Right })));
            float now = _from + Mathf.Max(0f, Time.time - _started);
            if (now >= _died || !_fallen) { Stop(); return; }
            Pose(_mine, _fallen, now);
            HideNew(true);
            foreach (var (track, copy) in _copies)
            {
                bool there = Pose(track, copy, now);
                if (copy.gameObject.activeSelf != there) copy.gameObject.SetActive(there);
                Hide(track, true);
            }
            foreach (var s in _shots)
                if (s.at > _shown && s.at <= now)
                {
                    FxManager.Ensure().Shot(null, s.id, s.muzzle, s.way);
                    Audio.SfxPlayer.Ensure().PlayShot(s.id, s.muzzle, 0.6f);
                }
            _shown = now;
        }

        static bool Pose(Track t, FallenBody copy, float at)
        {
            if (!copy || !t.At(at, out var a, out var b, out float k)) return false;
            copy.Take(a.Pose, b.Pose, a.Left, b.Left, a.Right, b.Right, k);
            return true;
        }

        /// <summary>Les vrais, qui ont continué leur partie, ne se voient pas en double.</summary>
        void Hide(Track t, bool on)
        {
            if (!t.Body) return;
            t.Body.GetComponentsInChildren(true, _seen);
            foreach (var r in _seen) r.forceRenderingOff = on;
        }

        /// <summary>Fini, ou relevé avant la fin.</summary>
        public void Stop()
        {
            if (!_playing) return;
            _playing = false;
            HideNew(false);
            _waiting.Clear();
            foreach (var (track, copy) in _copies)
            {
                if (copy) Destroy(copy.gameObject);
                if (!(track.Player && track.Player.Out)) Hide(track, false);
            }
            _copies.Clear();
            if (_fallen) _fallen.Drop();
            _fallen = null;
        }

        /// <summary>De retour : on revoit le présent.</summary>
        public void Live() { Stop(); Behind = 0f; _shots.Clear(); foreach (var t in _tracks) t.Count = 0; }
    }
}
