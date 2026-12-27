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
    /// Pigeons et corbeaux posés en ville. L'hôte dit quand une volée part (tir, explosion, quelqu'un qui passe) et de quel côté : tout le monde voit
    /// et entend le même envol, qui trahit donc celui qui court. Le jour seulement, et pas sous la pluie. Leurs petits gestes posés sont à chacun.
    /// </summary>
    public sealed class BirdLife : MonoBehaviour
    {
        /// <summary>Prefabs : « Pose », puis « Vol0 » à « Vol3 », ailes de plus en plus basses.</summary>
        public const string Model = "VRFPS/Birds";
        const float ShowPerched = 70f, ShowFlying = 170f, Lively = 28f, Beats = 7.5f;
        static readonly int[] s_beat = { 0, 1, 2, 3, 2, 1 };

        public static BirdLife Current { get; private set; }

        enum State : byte { Perched, Leaving, Away, Landing }

        sealed class Bird { public Transform Body; public MeshFilter Look; public Vector3 At; public float Yaw, Late, NextMove, MoveAt; public int Move, Shown = -1; }
        sealed class Flock { public BirdFlock Plan; public Vector3 At; public readonly List<Bird> Birds = new List<Bird>(); public State State; public float Since, Back, Way; public bool Steep, Shown; public Transform Root; }

        readonly List<Flock> _all = new List<Flock>();
        readonly Dictionary<ICombatant, Vector3> _were = new Dictionary<ICombatant, Vector3>();
        Mesh[][] _meshes;
        float _settleAt, _nextLook, _nextWatch, _watched;
        bool _settled;

        public int Count => _all.Count;
        public Vector3 At(int i) => _all[i].At;
        public bool Perched(int i) => _all[i].State == State.Perched;
        public bool Leaving(int i) => _all[i].State == State.Leaving;
        public int Seen(int i) { int n = 0; foreach (var b in _all[i].Birds) if (b.Body.gameObject.activeInHierarchy) n++; return n; }
        public bool Settled => _settled;

        /// <summary>Ils dorment la nuit et s'abritent de la pluie.</summary>
        public static bool Out => (!TimeOfDay.Current || TimeOfDay.Current.Darkness <= StreetLamps.Dusk) && !(CityWeather.Now >= WeatherKind.Rain && CityWeather.Current.Rain > 0f);

        public static BirdLife Raise(CityPlan plan, Transform city)
        {
            var life = new GameObject("Oiseaux").AddComponent<BirdLife>();
            life.transform.SetParent(city, false);
            Current = life;
            var model = Resources.Load<GameObject>(Model);
            if (!Application.isPlaying || !model) return life;
            life._meshes = new Mesh[2][];
            Material look = null;
            for (int k = 0; k < 2; k++)
            {
                var kind = model.transform.GetChild(k);
                life._meshes[k] = new Mesh[5];
                for (int i = 0; i < 5; i++) life._meshes[k][i] = kind.GetChild(i).GetComponent<MeshFilter>().sharedMesh;
                look = kind.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial;
            }
            foreach (var plan1 in StreetBirds.Of(plan))
            {
                var f = new Flock { Plan = plan1, Root = new GameObject(plan1.Crows ? "Corbeaux" : "Pigeons").transform };
                f.Root.SetParent(life.transform, false);
                foreach (var (_, yaw, late) in plan1.Birds)
                {
                    var b = new Bird { Yaw = yaw, Late = late, Body = new GameObject("Oiseau").transform };
                    b.Body.SetParent(f.Root, false);
                    b.Look = b.Body.gameObject.AddComponent<MeshFilter>();
                    b.Body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = look;
                    f.Birds.Add(b);
                }
                f.Root.gameObject.SetActive(false);
                life._all.Add(f);
            }
            life._settleAt = Time.time + 0.5f;
            return life;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        /// <summary>Le dessus du décor sous chaque oiseau ; sans place sûre, il n'existe pas.</summary>
        void Settle()
        {
            _settled = true;
            for (int i = 0; i < _all.Count; i++) // une volée garde son numéro, même vide : c'est lui que l'hôte envoie
            {
                var f = _all[i];
                float sum = 0f;
                for (int k = f.Birds.Count - 1; k >= 0; k--)
                {
                    var p = f.Plan.Birds[k].at;
                    var from = transform.TransformPoint(new Vector3(p.x, 90f, p.y));
                    if (!Ballistics.Scenery(from, Vector3.down, 160f, out var hit) || hit.normal.y < 0.94f || hit.collider.GetComponentInParent<Rigidbody>()) { Destroy(f.Birds[k].Body.gameObject); f.Birds.RemoveAt(k); continue; }
                    f.Birds[k].At = hit.point;
                    sum += hit.point.y;
                }
                var c = transform.TransformPoint(new Vector3(f.Plan.At.x, 0f, f.Plan.At.y));
                f.At = new Vector3(c.x, f.Birds.Count > 0 ? sum / f.Birds.Count : c.y, c.z);
            }
        }

        // ---------- Hôte : ce qui les fait partir, et revenir ----------

        /// <summary>Hôte : un bruit ici, qu'ils craignent jusqu'à cette distance.</summary>
        public static void ServerHeard(Vector3 at, float reach)
        {
            var life = Current;
            if (!life || !life._settled || !Out) return;
            for (int i = 0; i < life._all.Count; i++)
                if (life._all[i].State == State.Perched && (life._all[i].At - at).sqrMagnitude < reach * reach) life.ServerFlush(i, at);
        }

        void ServerFlush(int i, Vector3 from)
        {
            var f = _all[i];
            if (f.Birds.Count == 0) return;
            var away = f.At - from;
            float wish = away.x * away.x + away.z * away.z < 0.01f ? 0f : Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, way = wish;
            bool steep = true;
            foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f }) // là où aucun mur ne les arrête
            {
                var dir = Quaternion.Euler(0f, wish + turn, 0f) * new Vector3(0f, 0.42f, 1f).normalized;
                if (Ballistics.Scenery(f.At + Vector3.up * 0.6f, dir, 40f, out _)) continue;
                (way, steep) = (wish + turn, false);
                break;
            }
            f.Back = Time.time + Random.Range(StreetBirds.AwayLeast, StreetBirds.AwayMost);
            CityOpenings.ServerBirds(i, way, steep, false);
        }

        void Watch()
        {
            float dt = Time.time - _watched;
            _watched = Time.time;
            foreach (var c in Ballistics.Combatants)
            {
                if (!c.Alive) { _were.Remove(c); continue; }
                var p = c.Eyes.position;
                bool known = _were.TryGetValue(c, out var was);
                _were[c] = p;
                if (!known) continue;
                float fright = StreetBirds.Fright(new Vector2(p.x - was.x, p.z - was.z).magnitude / Mathf.Max(dt, 0.01f));
                for (int i = 0; i < _all.Count; i++)
                    if (_all[i].State == State.Perched && (_all[i].At - p).sqrMagnitude < fright * fright + 2.5f) ServerFlush(i, p); // les yeux sont à 1,6 m du sol
            }
            for (int i = 0; i < _all.Count; i++)
            {
                var f = _all[i];
                if (f.State != State.Away || Time.time < f.Back) continue;
                bool calm = true;
                foreach (var c in Ballistics.Combatants) if (c.Alive && (c.Eyes.position - f.At).sqrMagnitude < StreetBirds.Calm * StreetBirds.Calm) { calm = false; break; }
                if (calm) CityOpenings.ServerBirds(i, f.Way, f.Steep, true); else f.Back = Time.time + 10f;
            }
        }

        // ---------- Chez tous ----------

        /// <summary>Cette volée part de ce côté, ou en revient.</summary>
        public void Fly(int i, float way, bool steep, bool back)
        {
            if (i < 0 || i >= _all.Count) return;
            var f = _all[i];
            (f.State, f.Since, f.Way, f.Steep) = (back ? State.Landing : State.Leaving, Time.time, way, steep);
            if (back || !Out || f.Birds.Count == 0) return;
            Sfx.PlayPropagated(SoundId.WingBurst, f.At + Vector3.up * 0.8f, f.Birds.Count > 4 ? 1f : 0.75f);
            if (f.Plan.Crows) Sfx.PlayPropagated(SoundId.CrowCall, f.At + Vector3.up * 2f, 0.9f);
        }

        /// <summary>Nouvelle manche : tous revenus.</summary>
        public void Restore() { foreach (var f in _all) f.State = State.Perched; _were.Clear(); }

        void Update()
        {
            if (!_settled) { if (Time.time < _settleAt || _all.Count == 0) return; Settle(); }
            float now = Time.time;
            var nm = NetworkManager.Singleton;
            if (nm && nm.IsServer && now - _watched > 0.25f && Out) Watch();
            var eye = Camera.main;
            if (!eye) return;
            bool look = now >= _nextLook;
            if (look) _nextLook = now + 0.3f;
            foreach (var f in _all)
            {
                float past = now - f.Since;
                if (f.State == State.Leaving && past > StreetBirds.Flight + 0.5f) f.State = State.Away;
                if (f.State == State.Landing && past > StreetBirds.Flight + 0.5f) f.State = State.Perched;
                bool flying = f.State == State.Leaving || f.State == State.Landing;
                float far = (f.At - eye.transform.position).sqrMagnitude;
                if (look || flying != f.Shown || f.State == State.Away)
                {
                    float reach = flying ? ShowFlying : ShowPerched;
                    bool show = f.State != State.Away && far < reach * reach && Out;
                    if (f.Root.gameObject.activeSelf != show) f.Root.gameObject.SetActive(show);
                    f.Shown = flying;
                }
                if (!f.Root.gameObject.activeSelf) continue;
                if (flying) for (int k = 0; k < f.Birds.Count; k++) Wing(f, k, past);
                else if (far < Lively * Lively) foreach (var b in f.Birds) Idle(b, now);
                else foreach (var b in f.Birds) if (b.Shown != 0) Sit(b, f);
            }
        }

        void Show(Bird b, Flock f, int mesh) { if (b.Shown == mesh) return; b.Shown = mesh; b.Look.sharedMesh = _meshes[f.Plan.Crows ? 1 : 0][mesh]; }

        void Sit(Bird b, Flock f)
        {
            Show(b, f, 0);
            b.Body.SetPositionAndRotation(b.At, Quaternion.Euler(0f, b.Yaw, 0f));
        }

        void Wing(Flock f, int k, float past)
        {
            var b = f.Birds[k];
            bool back = f.State == State.Landing;
            float t = back ? StreetBirds.Flight - past + b.Late : past - b.Late;
            if (t <= 0f) { Sit(b, f); return; }
            var at = StreetBirds.Path(t, f.Way, k, f.Steep);
            var ahead = StreetBirds.Path(t + 0.08f, f.Way, k, f.Steep) - at;
            if (back) ahead = -ahead;
            ahead.y *= 0.55f; // le corps se cabre moins que la montée
            // Coups d'ailes serrés au départ, puis plus lents ; un peu de vol plané au retour.
            float beat = past * Beats * (back ? 0.8f : Mathf.Lerp(1.35f, 0.85f, t / 2.5f)) + k * 0.37f;
            Show(b, f, back && t > 1.2f && Mathf.Repeat(past + k, 3f) < 1.2f ? 2 : 1 + s_beat[(int)(beat * s_beat.Length) % s_beat.Length]);
            b.Body.SetPositionAndRotation(b.At + at, Quaternion.LookRotation(ahead));
        }

        /// <summary>Posé : il picore, tourne, fait deux pas.</summary>
        void Idle(Bird b, float now)
        {
            if (b.Shown != 0) { foreach (var f in _all) if (f.Birds.Contains(b)) { Sit(b, f); break; } b.NextMove = now + Random.Range(0.2f, 3f); }
            float t = now - b.MoveAt;
            if (now >= b.NextMove)
            {
                (b.MoveAt, b.Move, b.NextMove) = (now, Random.Range(0, 4), now + Random.Range(0.9f, 3.5f));
                if (b.Move == 3) b.Yaw += Random.Range(-70f, 70f);
                return;
            }
            if (b.Move <= 1 && t < 0.7f) b.Body.localRotation = Quaternion.Euler(38f * Mathf.Abs(Mathf.Sin(t / 0.35f * Mathf.PI)), b.Yaw, 0f); // deux coups de bec
            else b.Body.localRotation = Quaternion.RotateTowards(b.Body.localRotation, Quaternion.Euler(0f, b.Yaw, 0f), 420f * Time.deltaTime);
        }
    }
}
