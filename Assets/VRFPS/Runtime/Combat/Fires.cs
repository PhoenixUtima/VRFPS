using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>
    /// Un feu au sol, le même sur chaque machine. Il brûle qui est dedans (<see cref="Fires"/>, hôte seul), les bots le contournent, la lunette
    /// thermique le voit. Celui de l'épave a déjà ses flammes et son bruit : <c>shown</c> faux.
    /// </summary>
    public sealed class Fire : MonoBehaviour
    {
        internal static readonly List<Fire> All = new List<Fire>();
        static Material s_warm;

        List<Vector3> _cells;
        Vector3 _middle;
        float _age, _lasts, _reach, _next;
        bool _shown;
        internal PlayerHealth By;
        NavMeshObstacle _hole;
        Transform _hot, _tongues;
        Material _flames;
        Light _light;
        AudioSource _voice;

        public IReadOnlyList<Vector3> Cells => _cells;
        public float Left => _lasts - _age;
        /// <summary>Il baisse avant de s'éteindre ; il ne brûle plus tout à la fin.</summary>
        float Strong => Mathf.Clamp01(_age / 0.3f) * Mathf.Clamp01(Left / 1.2f);
        internal bool Burning => Left > 0.4f;

        /// <param name="lasts">Durée (s) ; infinie : jusqu'à la destruction de l'objet.</param>
        /// <param name="by">Qui l'a mis : ses alliés n'y risquent rien, lui si. Null : il brûle tout le monde.</param>
        public static Fire Light(List<Vector3> cells, float lasts, PlayerHealth by, bool shown, Transform parent = null)
        {
            if (cells.Count == 0) return null;
            var f = new GameObject("Feu").AddComponent<Fire>();
            f.transform.SetParent(parent, true);
            foreach (var c in cells) f._middle += c / cells.Count;
            foreach (var c in cells) f._reach = Mathf.Max(f._reach, Vector3.Distance(c, f._middle) + FireRules.Touch);
            f.transform.SetPositionAndRotation(f._middle, Quaternion.identity);
            (f._cells, f._lasts, f.By, f._shown) = (cells, lasts, by, shown);
            f.Prepare();
            All.Add(f);
            Fires.Ensure();
            return f;
        }

        void OnDestroy() { All.Remove(this); if (_hot) Destroy(_hot.GetComponent<MeshFilter>().sharedMesh); if (_tongues) Destroy(_tongues.GetComponent<MeshFilter>().sharedMesh); if (_flames) Destroy(_flames); }

        void Prepare()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsServer)
            {
                _hole = gameObject.AddComponent<NavMeshObstacle>();
                _hole.shape = NavMeshObstacleShape.Capsule;
                _hole.radius = _reach + 0.2f;
                _hole.height = 2f;
                _hole.carving = true;
                _hole.enabled = false; // seulement une fois les bots sortis : pris dedans, ils perdraient le sol
            }
            if (!s_warm) s_warm = new Material(Resources.Load<Shader>("VRFPS/HeatOnly"));
            _hot = new GameObject("Chaleur").transform;
            _hot.SetParent(transform, false);
            _hot.gameObject.AddComponent<MeshFilter>().sharedMesh = Tongues();
            var r = _hot.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = s_warm;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _hot.gameObject.AddComponent<HeatSource>();
            _tongues = new GameObject("Flammes").transform;
            _tongues.SetParent(transform, false);
            _tongues.gameObject.AddComponent<MeshFilter>().sharedMesh = Sheets();
            r = _tongues.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _flames = new Material(Resources.Load<Shader>("VRFPS/Flames"));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!_shown) return;
            bool lit = !Application.isMobilePlatform || !All.Exists(o => o._light);
            if (lit)
            {
                _light = new GameObject("Lueur").AddComponent<Light>();
                _light.transform.SetParent(transform, false);
                _light.transform.localPosition = Vector3.up * 0.9f;
                _light.type = LightType.Point;
                _light.color = new Color(1f, 0.52f, 0.2f);
                _light.range = 11f;
                _light.shadows = LightShadows.None;
            }
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.clip = CitySky.Clip(SoundId.FireLoop);
            _voice.loop = true;
            _voice.spatialBlend = 1f;
            _voice.minDistance = 2.5f;
            _voice.maxDistance = 45f;
            _voice.dopplerLevel = 0f;
            _voice.volume = 0f;
            if (_voice.clip) _voice.Play();
        }

        /// <summary>Langues de feu grossières, pour la lunette thermique.</summary>
        Mesh Tongues()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < _cells.Count; i++)
            {
                var foot = _cells[i] - _middle;
                float high = 0.45f + 0.55f * ((i * 37 % 11) / 10f);
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.PI * 0.5f, b = a + Mathf.PI * 0.5f;
                    var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.33f; var q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * 0.33f;
                    int f = v.Count;
                    v.Add(foot + p); v.Add(foot + Vector3.up * high); v.Add(foot + q);
                    for (int j = 0; j < 3; j++) n.Add((p + q).normalized);
                    t.Add(f); t.Add(f + 1); t.Add(f + 2);
                }
            }
            var m = new Mesh { name = "Chaleur" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            return m;
        }

        /// <summary>Panneaux des flammes : hautes au milieu, basses au bord ; un foyer sur deux au téléphone, plus large.</summary>
        Mesh Sheets()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var k = new List<Vector3>(); var t = new List<int>();
            bool phone = Application.isMobilePlatform;
            for (int i = 0; i < _cells.Count; i += phone ? 2 : 1)
            {
                float roll = (i * 53 % 17) / 16f, edge = 1f - Mathf.Clamp01(Vector3.Distance(_cells[i], _middle) / (_reach + 0.1f));
                float high = (0.6f + 0.95f * Mathf.Sqrt(edge)) * (0.65f + 0.7f * roll), wide = (0.45f + 0.25f * roll) * (phone ? 1.35f : 1f);
                var foot = _cells[i] - _middle + new Vector3((i * 29 % 13) / 12f - 0.5f, 0f, (i * 41 % 11) / 10f - 0.5f) * 0.4f;
                int f = v.Count;
                for (int j = 0; j < 4; j++) { v.Add(foot); uv.Add(new Vector2(j % 2 * 2 - 1, j / 2)); k.Add(new Vector3((i * 0.618f) % 1f, wide, high)); }
                t.AddRange(new[] { f, f + 2, f + 1, f + 1, f + 2, f + 3 });
            }
            var m = new Mesh { name = "Flammes" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, k); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.up, Vector3.one * (_reach + 1.5f) * 2f);
            return m;
        }

        static readonly int StrongId = Shader.PropertyToID("_Strong");

        void Update()
        {
            _age += Time.deltaTime;
            if (Left <= 0f) { Destroy(gameObject); return; }
            float strong = Strong, dance = Mathf.PerlinNoise(Time.time * 7f, _middle.x);
            _hot.localScale = new Vector3(1f, strong * (0.75f + 0.5f * dance), 1f);
            _flames.SetFloat(StrongId, _shown ? strong : strong * 0.75f);
            if (_hole)
            {
                bool free = true;
                foreach (var c in Ballistics.Combatants) free &= !c.IsBot || !c.Alive || FireRules.Away(_cells, Fires.Feet(c)) > 0.6f;
                if (_hole.enabled != free) _hole.enabled = free;
            }
            if (!_shown) return;
            if (_light) _light.intensity = strong * (9f + 6f * dance);
            _voice.volume = strong * 0.7f * Sfx.MasterVolume;
            Fires.Flames(this, ref _next, strong);
        }
    }

    /// <summary>Tous les feux : l'hôte brûle qui est dedans, chaque machine montre les flammes sur les corps et fait sentir la chaleur à son joueur.</summary>
    public sealed class Fires : MonoBehaviour
    {
        struct Burn { public float Inside, Until, Hurt; public PlayerHealth By; }

        static Fires s_one;
        readonly Dictionary<ICombatant, Burn> _burns = new Dictionary<ICombatant, Burn>();
        static readonly List<ICombatant> s_who = new List<ICombatant>();
        ParticleSystem _glow, _ball, _smoke;
        float _nextHurt, _nextBuzz, _warm;
        Transform _edge;
        Material _edgeLook;
        static readonly int Heat = Shader.PropertyToID("_Heat");

        /// <summary>Quand le joueur d'ici a brûlé pour la dernière fois.</summary>
        static float s_mine = float.NegativeInfinity;
        public static bool JustBurnt => Time.time - s_mine < 1.5f;
        /// <summary>Chaleur au visage du joueur d'ici, 0 à 1.</summary>
        public static float Warmth => s_one ? s_one._warm : 0f;
        public static int Count => Fire.All.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { s_mine = float.NegativeInfinity; Fire.All.Clear(); s_one = null; }

        internal static void Ensure()
        {
            if (s_one) return;
            s_one = new GameObject("Feux").AddComponent<Fires>();
            s_one.Prepare();
        }

        internal static Vector3 Feet(ICombatant c) => new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z);

        /// <summary>Distance aux flammes les plus proches (m).</summary>
        public static float Away(Vector3 feet)
        {
            float best = float.PositiveInfinity;
            foreach (var f in Fire.All) if (f.Burning) best = Mathf.Min(best, FireRules.Away(f.Cells, feet));
            return best;
        }

        /// <summary>Hôte : ces pieds sont dans un feu, ou tout contre ; son milieu.</summary>
        public static Vector3? Fear(Vector3 feet)
        {
            foreach (var f in Fire.All) if (f.Burning && FireRules.Away(f.Cells, feet) < 0.4f) return f.transform.position;
            return null;
        }

        void Prepare()
        {
            var lib = FxLibrary.Load();
            bool phone = Application.isMobilePlatform;
            _glow = Puffs.Emitter("Lueurs", transform, lib ? lib.Glow : null, phone ? 90 : 220, false);
            _ball = Puffs.Emitter("Flammes", transform, lib ? lib.Smoke : null, phone ? 90 : 260, false);
            if (lib)
            {
                var paint = new Material(lib.Smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Flammes" };
                paint.SetColor("_BaseColor", new Color(2.4f, 1.3f, 0.7f, 1f));
                _ball.GetComponent<ParticleSystemRenderer>().sharedMaterial = paint;
            }
            _smoke = Puffs.Emitter("Suie", transform, lib ? lib.Smoke : null, phone ? 40 : 120, true);
        }

        void Flame(Vector3 at, float size)
        {
            Puffs.Puff(_ball, at, Vector3.up * Random.Range(1f, 2.1f) + Random.insideUnitSphere * 0.25f, size * Random.Range(0.55f, 1f), Random.Range(0.3f, 0.6f), Random.value < 0.4f ? new Color32(255, 170, 70, 230) : new Color32(255, 96, 18, 230));
            Puffs.Puff(_glow, at + Vector3.up * 0.1f, Vector3.up * Random.Range(1.2f, 2.4f), size * Random.Range(0.5f, 1f), Random.Range(0.25f, 0.5f), Random.value < 0.3f ? Puffs.Hot : Puffs.Flame);
        }

        /// <summary>L'essence s'enflamme d'un coup.</summary>
        internal static void Burst(Vector3 at)
        {
            Ensure();
            for (int i = 0; i < 12; i++) s_one.Flame(at + Vector3.up * 0.3f + Random.insideUnitSphere * 0.9f, Random.Range(0.7f, 1.4f));
        }

        internal static void Flames(Fire f, ref float next, float strong)
        {
            if (!s_one || Time.time < next) return;
            next = Time.time + (Application.isMobilePlatform ? 0.16f : 0.07f);
            var at = f.Cells[Random.Range(0, f.Cells.Count)] + new Vector3(Random.Range(-0.25f, 0.25f), 0.12f, Random.Range(-0.25f, 0.25f));
            // Braises qui montent, et la suie.
            Puffs.Puff(s_one._glow, at + Vector3.up * 0.3f, Vector3.up * Random.Range(1.2f, 2.6f) + Random.insideUnitSphere * 0.5f, Random.Range(0.04f, 0.09f), Random.Range(0.5f, 1.1f), Puffs.Hot);
            if (Random.value < 0.6f) Puffs.Puff(s_one._smoke, at + Vector3.up * 0.8f, Vector3.up * Random.Range(1f, 1.8f) + new Vector3(0.3f, 0f, 0.15f), Random.Range(0.9f, 1.8f), Random.Range(1.4f, 2.6f), new Color32(38, 36, 34, 120));
        }

        void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            var nm = NetworkManager.Singleton;
            bool host = nm && nm.IsServer, hurt = now >= _nextHurt;
            if (hurt) _nextHurt = now + FireRules.Every;
            float warm = 0f;
            s_who.Clear();
            s_who.AddRange(Ballistics.Combatants);
            foreach (var c in s_who)
            {
                bool mine = c is PlayerHealth p && p.IsOwner;
                if (!c.Alive) { _burns.Remove(c); continue; }
                var feet = Feet(c);
                Fire inside = null;
                foreach (var f in Fire.All)
                {
                    if (!f.Burning) continue;
                    float away = FireRules.Away(f.Cells, feet);
                    if (mine) warm = Mathf.Max(warm, 1f - away / FireRules.Warm);
                    if (away > 0f || (f.By && !ReferenceEquals(f.By, c) && !Ballistics.Enemies(f.By, c))) continue;
                    inside = f;
                }
                _burns.TryGetValue(c, out var b);
                if (inside)
                {
                    b.Inside += dt;
                    b.Until = now + FireRules.After;
                    b.By = inside.By && !ReferenceEquals(inside.By, c) ? inside.By : null;
                    _burns[c] = b;
                }
                else if (now >= b.Until) { if (b.Until > 0f) _burns.Remove(c); continue; }
                if (mine) { s_mine = now; warm = 1f; }
                else if (Random.value < dt * 22f) Flame(Vector3.Lerp(feet, c.Eyes.position, Random.Range(0.05f, 0.75f)) + Random.insideUnitSphere * 0.18f, 0.4f);
                b.Hurt += (inside ? FireRules.PerSecond(b.Inside) : FireRules.AfterHurt) * dt;
                if (hurt && host && Ballistics.CombatOn)
                {
                    // De nulle part : ni flèche de tir, ni point pour qui s'y brûle tout seul.
                    c.ServerHit(b.Hurt, c.Eyes.position, b.By);
                    b.Hurt = 0f;
                }
                if (_burns.ContainsKey(c)) _burns[c] = b;
            }
            Feel(warm, dt, now);
        }

        /// <summary>Le joueur d'ici : bord de la vue qui rougeoie, et manettes qui tremblent, de plus en plus en approchant.</summary>
        void Feel(float warm, float dt, float now)
        {
            _warm = Mathf.MoveTowards(_warm, Mathf.Clamp01(warm), dt * 4f);
            var eye = Camera.main;
            bool on = _warm > 0.02f && eye;
            if (on && !_edge) Ring();
            if (_edge && _edge.gameObject.activeSelf != on) _edge.gameObject.SetActive(on);
            if (!on) return;
            _edge.SetPositionAndRotation(eye.transform.position, eye.transform.rotation);
            _edgeLook.SetFloat(Heat, _warm * _warm);
            if (_warm < 0.35f || now < _nextBuzz) return;
            _nextBuzz = now + Mathf.Lerp(0.35f, 0.12f, _warm);
            foreach (var h in BothHands.Sides) Haptics.Pulse(h, Mathf.Lerp(0.05f, 0.45f, _warm * _warm), 0.06f);
        }

        void Ring()
        {
            const int around = 48;
            var v = new Vector3[(around + 1) * 2]; var uv = new Vector2[v.Length]; var t = new int[around * 6];
            for (int i = 0; i <= around; i++)
                for (int k = 0; k < 2; k++)
                {
                    float a = i * 2f * Mathf.PI / around, wide = (k == 0 ? 16f : 62f) * Mathf.Deg2Rad;
                    // Plus large que haut, comme un écran et comme la vue.
                    v[i * 2 + k] = new Vector3(Mathf.Cos(a) * Mathf.Tan(wide) * 1.15f, Mathf.Sin(a) * Mathf.Tan(wide) * 0.62f, 1f) * 0.7f;
                    uv[i * 2 + k] = new Vector2((float)i / around, k);
                    if (i < around && k == 0) for (int j = 0; j < 6; j++) t[i * 6 + j] = i * 2 + new[] { 0, 1, 2, 2, 1, 3 }[j];
                }
            var m = new Mesh { name = "Chaleur", vertices = v, uv = uv, triangles = t };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
            _edge = new GameObject("Bord brûlant").transform;
            _edge.SetParent(transform, false);
            _edge.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = _edge.gameObject.AddComponent<MeshRenderer>();
            _edgeLook = r.material = new Material(Resources.Load<Shader>("VRFPS/HeatEdge"));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
