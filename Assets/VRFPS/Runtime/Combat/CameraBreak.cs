using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Player;

namespace VRFPS.Combat
{
    /// <summary>
    /// Mort vue par sa propre caméra : elle tombe là où il est tombé, sa vitre se fend au premier choc, casse au second, puis le signal se perd
    /// (<see cref="BreakRules"/>). Au casque la vue ne bouge jamais : seulement les deux temps de la vitre. Ensuite, <see cref="DeathView"/>.
    /// </summary>
    [DefaultExecutionOrder(400)] // la tête est posée : on la remplace pour l'image, on la rend au suivant
    public sealed class CameraBreak : MonoBehaviour
    {
        static CameraBreak s_one;
        static int s_last = -1;

        /// <summary>Essais : cette casse-là ; −1 : au hasard.</summary>
        public static int Only = -1;
        /// <summary>L'image de sa caméra tourne encore.</summary>
        public static bool Active => s_one;
        public static GlassBreak Shown => s_one ? s_one._kind : default;
        /// <summary>Temps depuis la mort (s).</summary>
        public static float Now => s_one ? Time.time - s_one._from : 0f;

        GlassBreak _kind;
        PlayerInputs _inputs;
        DesktopPlayer _desktop;
        float _from, _floor;
        Pose _stood;
        Vector3 _lies;
        Quaternion _laid;
        int _stage;
        readonly List<(Transform part, Pose from, Pose to)> _guns = new List<(Transform, Pose, Pose)>();

        public static CameraBreak Begin(PlayerInputs inputs, float floor, IEnumerable<Weapons.WeaponView> held)
        {
            if (!inputs || !inputs.Head || (inputs.GetComponent<DesktopPlayer>() && !Preferences.Film)) return null;
            if (s_one) s_one.End();
            var b = new GameObject("CameraBreak").AddComponent<CameraBreak>();
            s_one = b;
            s_last = Only >= 0 ? Only : BreakRules.Next(s_last, Random.value);
            b._kind = BreakRules.All[s_last];
            b.Place(inputs, floor, held);
            return b;
        }

        void Place(PlayerInputs inputs, float floor, IEnumerable<Weapons.WeaponView> held)
        {
            _inputs = inputs;
            _from = Time.time;
            _floor = floor;
            _inputs.Suspended = true;
            _desktop = inputs.GetComponent<DesktopPlayer>();
            if (!_desktop) return;
            _desktop.Frozen = true;
            _desktop.Riding = true; // l'image reste celle d'une caméra portée
            var head = _inputs.Head;
            _stood = new Pose(head.position, head.rotation);
            var ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.ProjectOnPlane(head.up, Vector3.up).normalized;
            ahead = Quaternion.Euler(0f, Random.Range(-14f, 14f), 0f) * ahead;
            // Elle ne traverse pas ce qu'il a devant lui.
            var way = ahead * 0.35f;
            float free = Physics.SphereCast(_stood.position, 0.12f, ahead, out var wall, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, wall.distance - 0.05f) : 0.35f;
            _lies = _stood.position + Vector3.ClampMagnitude(way, free);
            _lies.y = Floor(_lies) + BreakRules.Lies;
            _laid = Quaternion.LookRotation(ahead) * Quaternion.Euler(-BreakRules.Up, 0f, 0f) * Quaternion.Euler(0f, 0f, BreakRules.Roll);
            foreach (var v in held) if (v && v.gameObject.activeInHierarchy) LetGo(v, ahead);
        }

        float Floor(Vector3 at) => Physics.Raycast(new Vector3(at.x, _stood.position.y, at.z), Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.point.y - _floor) < 0.6f ? hit.point.y : _floor;

        /// <summary>Son arme, lâchée : elle finit couchée devant la caméra.</summary>
        void LetGo(Weapons.WeaponView v, Vector3 ahead)
        {
            var root = new GameObject("Arme lâchée").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(v.transform.position, v.transform.rotation);
            var block = new MaterialPropertyBlock();
            foreach (var f in v.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                var copy = new GameObject(f.name, typeof(MeshFilter), typeof(MeshRenderer));
                copy.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation);
                copy.transform.localScale = f.transform.lossyScale;
                copy.transform.SetParent(root, true);
                copy.GetComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var to = copy.GetComponent<MeshRenderer>();
                to.sharedMaterials = r.sharedMaterials;
                r.GetPropertyBlock(block);
                to.SetPropertyBlock(block);
            }
            // Couchée sur le flanc, en travers, son milieu en face de la caméra ; jamais dans le sol ni sur l'objectif.
            var flat = Quaternion.LookRotation(Quaternion.Euler(0f, 82f, 0f) * ahead) * Quaternion.Euler(0f, 0f, 90f);
            var box = new Bounds();
            bool any = false;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = flat * m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            var at = _lies + ahead * (0.95f + 0.25f * _guns.Count);
            at.y = Floor(at) + 0.004f;
            at -= new Vector3(box.center.x, box.min.y, box.center.z);
            _guns.Add((root, new Pose(root.position, root.rotation), new Pose(at, flat)));
        }

        void Update()
        {
            float t = Now;
            if (_stage == 0 && t >= BreakRules.FirstHit) { _stage = 1; Hit(0.10f, 0.35f); }
            if (_stage == 1 && t >= BreakRules.SecondHit) { _stage = 2; Hit(0.42f, 0.8f); if (_desktop) Scatter(); }
            if (_stage == 2 && t >= BreakRules.Whole - BreakRules.Lost) { _stage = 3; CameraGlitch.Kick(1f, true); }
        }

        void Hit(float tear, float loud)
        {
            CameraGlitch.Kick(tear);
            var at = _inputs ? _inputs.Head.position : transform.position;
            Sfx.Play(SoundId.GlassBreak, at, loud);
            if (_desktop) Sfx.Play(SoundId.TargetFall, at, loud * 0.8f);
        }

        void LateUpdate()
        {
            if (!_inputs || !_desktop) return;
            float t = Now, up = BreakRules.Bounce(t), ring = BreakRules.Ring(t), drop = BreakRules.Drop(t);
            var at = Vector3.Lerp(_stood.position, _lies, drop);
            at.y = Mathf.Lerp(_stood.position.y, _lies.y, drop) + 0.07f * up + 0.006f * Mathf.Abs(ring);
            var turn = Quaternion.Slerp(_stood.rotation, _laid, BreakRules.Tilt(t)) * Quaternion.Euler(4f * up + 1.5f * ring, 0f, -7f * up + 3f * ring);
            _inputs.Head.SetPositionAndRotation(at, turn);
            foreach (var (part, from, to) in _guns)
            {
                float k = Mathf.Clamp01(t / (BreakRules.Fall * 0.85f));
                var p = Vector3.Lerp(from.position, to.position, k);
                p.y = Mathf.Lerp(from.position.y, to.position.y, k * k);
                part.SetPositionAndRotation(p, Quaternion.Slerp(from.rotation, to.rotation, k));
            }
            Fly(t - BreakRules.SecondHit);
        }

        // ---------- Morceaux de vitre ----------

        struct Shard { public Vector3 From, To; public Quaternion Rests, Spin; public float Starts, Lasts, Hop; public int At, Count; }
        Shard[] _shards;
        Vector3[] _shape, _points, _bumps;
        Mesh _mesh;
        Material _glass;

        /// <summary>Le second choc : ils partent de l'objectif, retombent et se posent au sol devant lui.</summary>
        void Scatter()
        {
            var shader = Resources.Load<Shader>("VRFPS/Shard");
            if (!shader) return;
            var ahead = Vector3.ProjectOnPlane(_laid * Vector3.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, ahead);
            _shards = new Shard[_kind.Shards];
            var shape = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < _shards.Length; i++)
            {
                bool splinter = i % 3 == 2;
                float size = splinter ? Random.Range(0.0015f, 0.004f) : Mathf.Lerp(0.0045f, _kind.Size, Mathf.Pow(Random.value, 1.6f)), far = 0.15f + 0.6f * Mathf.Pow(Random.value, 1.3f);
                var to = _lies + ahead * far + right * (Random.Range(-1f, 1f) * (far + 0.1f) * 0.62f);
                to.y = Floor(to) + 0.002f;
                float starts = Random.Range(0f, 0.05f);
                _shards[i] = new Shard
                {
                    From = _lies + _laid * new Vector3(Random.Range(-0.03f, 0.03f), Random.Range(-0.018f, 0.018f), 0.04f), To = to, Starts = starts, Lasts = Random.Range(0.15f, 0.29f), Hop = Random.value * 0.018f,
                    Rests = Quaternion.Euler(Random.Range(-9f, 9f), Random.value * 360f, Random.Range(-9f, 9f)), Spin = Random.rotationUniform, At = shape.Count,
                };
                // Un éclat à trois ou quatre pointes, jamais régulier ; ses deux faces et sa tranche.
                int n = splinter || Random.value < 0.6f ? 3 : 4, b = shape.Count;
                float thick = Mathf.Min(0.0011f, size * 0.4f), long_ = Random.Range(0.35f, 0.9f), turn = Random.value * 360f;
                for (int side = 0; side < 2; side++)
                    for (int k = 0; k < n; k++)
                    {
                        float a = (k + 0.32f * Mathf.Sin(i * 7.3f + k * 2.1f)) / n * Mathf.PI * 2f;
                        shape.Add(Quaternion.Euler(0f, turn, 0f) * new Vector3(Mathf.Cos(a) * size, side == 0 ? 0f : thick, Mathf.Sin(a) * size * long_));
                    }
                for (int k = 2; k < n; k++) { tris.AddRange(new[] { b, b + k - 1, b + k, b + n, b + n + k, b + n + k - 1 }); }
                for (int k = 0; k < n; k++) { int q = (k + 1) % n; tris.AddRange(new[] { b + k, b + n + k, b + q, b + q, b + n + k, b + n + q }); }
                _shards[i].Count = shape.Count - b;
            }
            _shape = shape.ToArray();
            _points = new Vector3[_shape.Length];
            _bumps = new Vector3[_shape.Length];
            _mesh = new Mesh { name = "Éclats", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _mesh.vertices = _points;
            _mesh.triangles = tris.ToArray();
            _glass = new Material(shader) { hideFlags = HideFlags.DontSave };
            var go = new GameObject("Éclats", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.position = _lies;
            go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _glass;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        bool _settled;

        void Fly(float t)
        {
            if (_shards == null || _settled) return;
            foreach (var s in _shards)
            {
                float k = Mathf.Clamp01((t - s.Starts) / s.Lasts), late = Mathf.Clamp01((k - 0.55f) / 0.45f);
                var p = Vector3.Lerp(s.From, s.To, 1f - Mathf.Pow(1f - k, 1.7f));
                float fall = Mathf.Clamp01(k / 0.55f);
                p.y = Mathf.Max(s.To.y, s.To.y + (s.From.y - s.To.y) * (1f - fall * fall)) + s.Hop * 4f * late * (1f - late);
                var turn = Quaternion.Slerp(s.Spin, s.Rests, k * k);
                for (int i = s.At; i < s.At + s.Count; i++)
                {
                    _points[i] = p - _lies + turn * _shape[i];
                    _bumps[i] = turn * (i < s.At + s.Count / 2 ? Vector3.down : Vector3.up);
                }
            }
            _mesh.vertices = _points;
            _mesh.normals = _bumps;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            _settled = t > 0.4f;
        }

        /// <summary>Fini, ou relevé avant la fin : la tête reprend sa place, à l'appelant de rendre la main ou de changer de vue.</summary>
        public void End()
        {
            if (s_one == this) s_one = null;
            if (_desktop) _desktop.Riding = false;
            if (_inputs && _desktop) _inputs.Head.SetPositionAndRotation(_stood.position, _stood.rotation);
            Destroy(gameObject);
        }

        /// <summary>Relevé avant la fin.</summary>
        public void Cancel()
        {
            End();
            if (_desktop) _desktop.Frozen = false;
            if (_inputs) _inputs.Suspended = false;
        }

        void OnDestroy()
        {
            if (s_one == this) s_one = null;
            if (_mesh) Destroy(_mesh);
            if (_glass) Destroy(_glass);
        }
    }
}
