using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Range;

namespace VRFPS.Urban
{
    /// <summary>
    /// Temps qu'il fait dans la ville debout : lumière et brume (par <see cref="TimeOfDay"/>), pluie qui s'arrête aux toits, éclairs et tonnerre.
    /// Posé sur la ville par <see cref="City"/>, disparaît avec elle.
    /// </summary>
    public sealed class CityWeather : MonoBehaviour
    {
        /// <summary>Côté du carré de pluie (m), une case par mètre ; le même nombre que dans le shader.</summary>
        const int Side = 32;
        const int PerFrame = 40;
        const float Dry = 1e4f;
        static readonly int RoofId = Shader.PropertyToID("_VRFPS_RainRoof"), EyeId = Shader.PropertyToID("_VRFPS_RainEye");

        public static CityWeather Current { get; private set; }
        public WeatherKind Kind { get; private set; }
        /// <summary>Force de la pluie, 0 à 1.</summary>
        public float Rain { get; private set; }

        /// <summary>Temps de la ville debout ; dégagé partout ailleurs.</summary>
        public static WeatherKind Now => Current ? Current.Kind : WeatherKind.Clear;

        int _seed;
        Mesh _mesh;
        Transform _drops;
        Texture2D _roof;
        readonly float[] _heights = new float[Side * Side];
        readonly Vector2Int[] _cells = new Vector2Int[Side * Side];
        int _next;
        Camera _eye;
        LineRenderer _bolt;
        int _shown = -1, _heard = -1;

        /// <summary>Quelque chose au-dessus de la tête : à l'abri.</summary>
        public static bool UnderRoof(Vector3 at) => Physics.Raycast(at, Vector3.up, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        public static void Raise(Transform root, WeatherKind kind, int seed, Material rain)
        {
            if (TimeOfDay.Current) TimeOfDay.Current.Weather = kind;
            var w = root.gameObject.AddComponent<CityWeather>();
            w.Kind = kind;
            w.Rain = WeatherRules.Rain(kind);
            w._seed = seed;
            Current = w;
            if (w.Rain > 0f && rain) w.Pour(rain);
        }

        void Pour(Material look)
        {
            _roof = new Texture2D(Side, Side, TextureFormat.RFloat, false, true) { name = "Toits", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (int i = 0; i < _heights.Length; i++) { _heights[i] = Dry; _cells[i] = new Vector2Int(int.MinValue, 0); }
            Send();
            _mesh = Streaks(Application.isMobilePlatform ? 700 : 1700, Application.isMobilePlatform ? 160 : 420);
            _drops = new GameObject("Pluie").transform;
            _drops.SetParent(transform, false);
            _drops.gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = _drops.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        static Mesh Streaks(int streaks, int splashes)
        {
            var rng = new CityRandom(4242);
            int n = streaks + splashes;
            var at = new Vector3[n * 4];
            var uv = new List<Vector2>(n * 4);
            var place = new List<Vector4>(n * 4);
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                // Le dernier nombre porte la hauteur des traits (sous 0,5) ; une éclaboussure en a un plus grand.
                var p = new Vector4(rng.Range(0f, 1f), rng.Range(0f, 1f), rng.Range(0f, 1f), i < streaks ? rng.Range(0f, 0.499f) : 0.9f);
                for (int c = 0; c < 4; c++)
                {
                    uv.Add(new Vector2(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f));
                    place.Add(p);
                }
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            var m = new Mesh { name = "Pluie", vertices = at };
            m.SetUVs(0, uv);
            m.SetUVs(1, place);
            m.triangles = tris;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f); // place calculée par la carte graphique
            m.UploadMeshData(true);
            return m;
        }

        void Send()
        {
            _roof.SetPixelData(_heights, 0);
            _roof.Apply(false);
        }

        void LateUpdate()
        {
            if (Rain <= 0f) return;
            if (!_eye) _eye = Camera.main;
            if (!_eye) return;
            var head = _eye.transform.position;
            Shader.SetGlobalVector(EyeId, new Vector4(head.x, head.y, head.z, Rain));
            if (_roof)
            {
                Shader.SetGlobalTexture(RoofId, _roof);
                Survey(head);
            }
            if (Kind == WeatherKind.Storm) Storm();
        }

        /// <summary>Hauteur où la pluie s'arrête, case par case, en commençant par celles qui viennent d'entrer dans le carré.</summary>
        void Survey(Vector3 head)
        {
            int cx = Mathf.FloorToInt(head.x), cz = Mathf.FloorToInt(head.z), left = PerFrame;
            float top = City.Center.y + 140f;
            bool changed = false;
            for (int k = 0; k < _heights.Length && left > 0; k++)
            {
                int i = _next;
                _next = (_next + 1) % _heights.Length;
                // Case du monde rangée ici : la plus proche de la tête.
                int x = Near(i % Side, cx), z = Near(i / Side, cz);
                if (_cells[i].x == x && _cells[i].y == z) continue;
                left--;
                _cells[i] = new Vector2Int(x, z);
                _heights[i] = Physics.Raycast(new Vector3(x + 0.5f, top, z + 0.5f), Vector3.down, out var hit, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : -Dry;
                changed = true;
            }
            if (changed) Send();
        }

        static int Near(int cell, int centre) => cell + Mathf.FloorToInt((centre - cell) / (float)Side + 0.5f) * Side;

        // ---------- Orage ----------

        void Storm()
        {
            var net = NetworkManager.Singleton;
            float now = net && net.IsListening ? (float)(net.ServerTime.Time % 100000.0) : Time.time;
            int n = Mathf.FloorToInt(now / WeatherRules.BoltEvery);
            var (at, bearing, distance) = WeatherRules.Bolt(_seed, n);
            float since = now - at;
            if (TimeOfDay.Current) TimeOfDay.Current.Lightning = WeatherRules.Flash(since) * Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(250f, 2200f, distance));
            if (since >= 0f && since < 0.5f && _shown != n) { _shown = n; Strike(bearing, distance); }
            if (_bolt) _bolt.enabled = _shown == n && WeatherRules.Flash(since) > 0.18f;
            // Le tonnerre du dernier éclair, même s'il est de la tranche d'avant.
            for (int k = n - 1; k <= n; k++)
            {
                var b = WeatherRules.Bolt(_seed, k);
                float late = now - b.at - WeatherRules.ThunderDelay(b.distance);
                if (late < 0f || late > 0.5f || _heard == k) continue;
                _heard = k;
                var from = Quaternion.Euler(0f, b.bearing, 0f) * Vector3.forward * 60f + Vector3.up * 40f;
                Sfx.Play(SoundId.Thunder, _eye.transform.position + from, WeatherRules.ThunderVolume(b.distance));
            }
        }

        /// <summary>Le trait de l'éclair, brisé, au loin entre les nuages et l'horizon.</summary>
        void Strike(float bearing, float distance)
        {
            if (!_bolt)
            {
                _bolt = new GameObject("Éclair").AddComponent<LineRenderer>();
                _bolt.transform.SetParent(transform, false);
                var lib = FxLibrary.Load();
                if (lib && lib.Glow) _bolt.sharedMaterial = lib.Glow.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                _bolt.shadowCastingMode = ShadowCastingMode.Off;
                _bolt.startColor = _bolt.endColor = new Color(0.85f, 0.9f, 1f);
                _bolt.positionCount = 14;
            }
            float far = Mathf.Min(distance, 600f);
            var foot = City.Center + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * far;
            var rng = new CityRandom(_seed ^ (_shown * 7919));
            var across = Quaternion.Euler(0f, bearing + 90f, 0f) * Vector3.forward;
            float lean = rng.Range(-0.15f, 0.15f);
            for (int i = 0; i < 14; i++)
            {
                float up = i / 13f;
                _bolt.SetPosition(i, foot + Vector3.up * (up * far * 0.7f) + across * ((lean * up + (i == 0 ? 0f : rng.Range(-0.03f, 0.03f))) * far));
            }
            _bolt.widthMultiplier = far * 0.006f;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_mesh) Destroy(_mesh);
            if (_roof) Destroy(_roof);
        }
    }
}
