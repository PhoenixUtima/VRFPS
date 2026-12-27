using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Urban
{
    /// <summary>
    /// Lumières de la ville la nuit : lampadaires (en panne, qui clignotent, cassés d'une balle) et quelques fenêtres éclairées. Un seul maillage pour
    /// toutes ; seules les lampes les plus proches de l'œil portent une vraie lumière, sans ombre. Ce qui est cassé est partagé par <see cref="CityOpenings"/>.
    /// </summary>
    public sealed class CityLights : MonoBehaviour
    {
        const int Real = 3, RealOnPhone = 1, Most = 255, Window = 255;
        const float RealReach = 26f, Power = 60f;
        static readonly Color Warm = new Color(1f, 0.72f, 0.40f);
        static readonly int LitId = Shader.PropertyToID("_LampLit"), NearId = Shader.PropertyToID("_LampNear"), HazeId = Shader.PropertyToID("_LampHaze");

        public static CityLights Current { get; private set; }
        public static int Count => Current ? Current._lamps.Count : 0;
        public static StreetLamp Get(int i) => Current._lamps[i];
        /// <summary>Lumière de cette lampe maintenant, de 0 à 1.</summary>
        public static float LitOf(int i) => Current._lit[i];

        List<StreetLamp> _lamps;
        readonly float[] _lit = new float[256], _near = new float[256], _warm = new float[256];
        readonly HashSet<int> _broken = new HashSet<int>();
        readonly List<(Light light, int lamp)> _real = new List<(Light, int)>();
        Mesh _mesh;
        Material _look;
        MeshRenderer _shown;
        bool _asleep;

        public static CityLights Raise(CityPlan plan, Transform city, Material glass = null)
        {
            var go = new GameObject("Lumières");
            go.transform.SetParent(city, false);
            var c = go.AddComponent<CityLights>();
            c._lamps = StreetLamps.Of(plan);
            if (c._lamps.Count > Most) c._lamps.RemoveRange(Most, c._lamps.Count - Most);
            c._mesh = c.Draw(plan);
            go.AddComponent<MeshFilter>().sharedMesh = c._mesh;
            c._shown = go.AddComponent<MeshRenderer>();
            c._look = new Material(Resources.Load<Shader>("VRFPS/LampLight")) { renderQueue = 2980 }; // rang écrit : sinon la lunette thermique la prend pour un opaque
            c._shown.sharedMaterial = c._look;
            c._shown.shadowCastingMode = ShadowCastingMode.Off;
            c._shown.receiveShadows = false;
            for (int i = 0; i < (Application.isMobilePlatform ? RealOnPhone : Real); i++)
            {
                var l = new GameObject("Lampadaire allumé").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.rotation = Quaternion.LookRotation(Vector3.down);
                l.type = LightType.Spot;
                l.spotAngle = 112f;
                l.innerSpotAngle = 40f;
                l.range = 9.5f;
                l.color = Warm;
                l.shadows = LightShadows.None;
                l.enabled = false;
                c._real.Add((l, -1));
            }
            Current = c;
            c.Step(100f);
            return c;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var o in new Object[] { _mesh, _look }) if (o) if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---------- Cassées ----------

        public void Restore() => _broken.Clear();

        /// <summary>Cette ampoule est cassée ; <paramref name="loud"/> : à l'instant.</summary>
        public void Break(int i, bool loud)
        {
            if (i < 0 || i >= _lamps.Count || !_broken.Add(i)) return;
            if (!loud) return;
            var at = transform.TransformPoint(_lamps[i].Bulb);
            Audio.Sfx.PlayPropagated(Audio.SoundId.GlassBreak, at, 0.7f);
            if (Fx.FxManager.Instance) Fx.FxManager.Instance.Shatter(at, Quaternion.LookRotation(Vector3.up), new Vector2(0.25f, 0.4f), true, 0.35f);
        }

        /// <summary>Hôte : les ampoules sur le trajet d'une balle.</summary>
        public static void ServerShoot(Vector3 from, Vector3 way, float reach)
        {
            var c = Current;
            if (!c) return;
            for (int i = 0; i < c._lamps.Count; i++)
                if (!c._broken.Contains(i) && StreetLamps.Hit(c.transform.TransformPoint(c._lamps[i].Bulb), from, way, reach)) CityOpenings.ServerBreakLamp(i);
        }

        /// <summary>Hôte : une explosion souffle les ampoules qu'elle voit.</summary>
        public static void ServerBlast(Vector3 at, float reach)
        {
            var c = Current;
            if (!c) return;
            for (int i = 0; i < c._lamps.Count; i++)
            {
                var bulb = c.transform.TransformPoint(c._lamps[i].Bulb);
                if (!c._broken.Contains(i) && (bulb - at).sqrMagnitude < reach * reach && Combat.Ballistics.Clear(at + Vector3.up * 0.2f, bulb + Vector3.down * 0.3f)) CityOpenings.ServerBreakLamp(i);
            }
        }

        // ---------- Ce que la lumière montre ----------

        /// <summary>De combien un bot voit de plus loin quelqu'un dont les pieds sont là : il est sous un lampadaire, la nuit. 1 : non.</summary>
        public static float Seen(Vector3 feet)
        {
            var c = Current;
            if (!c || c._asleep) return 1f;
            float most = 0f;
            for (int i = 0; i < c._lamps.Count; i++)
            {
                if (c._lit[i] < 0.3f) continue;
                var gap = feet - c.transform.TransformPoint(c._lamps[i].Bulb);
                if (gap.y > 0f || gap.y < -8f) continue;
                gap.y = 0f;
                most = Mathf.Max(most, StreetLamps.Share(gap.magnitude));
            }
            return Mathf.Lerp(1f, StreetLamps.Seen, Mathf.Clamp01(most * 1.6f));
        }

        // ---------- Chaque image ----------

        void Update() => Step(Time.deltaTime);

        void Step(float dt)
        {
            float dark = TimeOfDay.Current ? TimeOfDay.Current.Darkness : 0f;
            var nm = NetworkManager.Singleton;
            float now = nm && nm.IsListening ? nm.ServerTime.TimeAsFloat : Time.time;
            bool any = false;
            for (int i = 0; i < _lamps.Count; i++)
            {
                bool on = _lamps[i].State != LampState.Dead && !_broken.Contains(i) && dark > StreetLamps.Dusk + (i * 37 % 10) * 0.006f;
                // Une lampe à vapeur chauffe lentement, et s'éteint d'un coup.
                _warm[i] = on ? Mathf.MoveTowards(_warm[i], 1f, dt / (1.5f + i * 13 % 7 * 0.4f)) : 0f;
                float k = _warm[i];
                if (k > 0f && k < 0.35f && Mathf.PerlinNoise(now * 14f, i) < 0.45f) k = 0f; // elle hésite avant de prendre
                _lit[i] = _lamps[i].State == LampState.Flickers ? k * StreetLamps.Flicker(i, now) : k;
                any |= _warm[i] > 0f;
            }
            _lit[Window] = Mathf.Clamp01((dark - StreetLamps.Dusk) * 5f);
            _asleep = !any && _lit[Window] <= 0f;
            _shown.enabled = !_asleep;
            if (_asleep) { foreach (var (l, _) in _real) l.enabled = false; return; }
            Lend(dt);
            Shader.SetGlobalFloatArray(LitId, _lit);
            Shader.SetGlobalFloatArray(NearId, _near);
            var sky = City.Current ? City.Current.Weather : WeatherKind.Clear;
            Shader.SetGlobalFloat(HazeId, sky == WeatherKind.Fog ? 1f : WeatherRules.Rain(sky));
        }

        /// <summary>Prête les vraies lumières aux lampes les plus proches de l'œil ; chacune arrive et repart en douceur.</summary>
        void Lend(float dt)
        {
            var eye = Camera.main;
            if (!eye) return;
            var from = eye.transform.position;
            float Away(int i) => (transform.TransformPoint(_lamps[i].Bulb) - from).sqrMagnitude;
            for (int r = 0; r < _real.Count; r++)
            {
                var (light, lamp) = _real[r];
                // La meilleure sans lumière, si celle-ci est nettement plus loin.
                int best = -1;
                float near = lamp >= 0 ? Away(lamp) * 0.8f : RealReach * RealReach;
                if (lamp >= 0 && (_warm[lamp] <= 0f || Away(lamp) > RealReach * RealReach)) near = RealReach * RealReach;
                bool leaves = lamp >= 0 && near >= RealReach * RealReach;
                for (int i = 0; i < _lamps.Count; i++)
                {
                    if (_warm[i] <= 0f || i == lamp || _real.Exists(o => o.lamp == i)) continue;
                    float d = Away(i);
                    if (d < near) { near = d; best = i; }
                }
                if (lamp >= 0)
                {
                    bool stay = best < 0 && !leaves;
                    _near[lamp] = Mathf.MoveTowards(_near[lamp], stay ? 1f : 0f, dt * 2.5f);
                    light.intensity = Power * _near[lamp] * _lit[lamp];
                    light.enabled = light.intensity > 0.01f;
                    if (!stay && _near[lamp] <= 0f) _real[r] = (light, -1);
                }
                else if (best >= 0)
                {
                    _real[r] = (light, best);
                    light.transform.position = transform.TransformPoint(_lamps[best].Bulb + Vector3.down * 0.05f);
                }
            }
        }

        // ---------- Dessin ----------

        Mesh Draw(CityPlan plan)
        {
            var p = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var k = new List<Vector4>(); var tri = new List<int>();
            void Point(Vector3 at, Vector2 u, Vector4 kind, Color tint) { p.Add(at); uv.Add(u); k.Add(kind); c.Add(tint); }
            void Quad(Vector3 a, Vector3 right, Vector3 up, Vector4 kind, Color tint)
            {
                int f = p.Count;
                for (int i = 0; i < 4; i++) { var u = new Vector2(i % 2 * 2 - 1, i / 2 * 2 - 1); Point(a + right * u.x + up * u.y, u, kind, tint); }
                tri.AddRange(new[] { f, f + 2, f + 1, f + 1, f + 2, f + 3 });
            }
            for (int i = 0; i < _lamps.Count; i++)
            {
                var l = _lamps[i];
                if (l.State == LampState.Dead) continue;
                var bulb = l.Bulb;
                Vector3 along = l.AlongX ? Vector3.right : Vector3.forward, across = l.AlongX ? Vector3.forward : Vector3.right;
                Quad(bulb + Vector3.down * 0.012f, along * 0.1f, across * 0.19f, new Vector4(i, 2f, 0f, 9f), Warm);
                Quad(bulb, Vector3.zero, Vector3.zero, new Vector4(i, 1f, 0.75f, 1.6f), Warm);
                // Flaque : une grille qui suit la pente.
                const int cells = 8;
                int first = p.Count;
                for (int y = 0; y <= cells; y++)
                    for (int x = 0; x <= cells; x++)
                    {
                        var u = new Vector2(x, y) * (2f / cells) - Vector2.one;
                        float gx = bulb.x + u.x * StreetLamps.Pool, gz = bulb.z + u.y * StreetLamps.Pool;
                        Point(new Vector3(gx, plan.Terrain.Height(gx, gz) + 0.035f, gz), u, new Vector4(i, 0f, 0f, 0.50f), Warm);
                    }
                for (int y = 0; y < cells; y++)
                    for (int x = 0; x < cells; x++)
                    {
                        int f = first + y * (cells + 1) + x;
                        tri.AddRange(new[] { f, f + cells + 1, f + 1, f + 1, f + cells + 1, f + cells + 2 });
                    }
            }
            // Fenêtres : une lueur derrière la vitre ; en ville on voit au travers, au loin elle est pleine.
            void Windows(IReadOnlyList<CityBuilding> houses, float share, float power)
            {
                foreach (var w in CityPassages.Of(houses))
                {
                    if (w.Kind != OpeningKind.Window || w.Bare || w.Lost != 0) continue;
                    var rng = new CityRandom(CityDetail.SeedOf(new Vector2(w.Foot.x, w.Foot.z)) ^ Mathf.RoundToInt(w.Foot.y * 10f) * 7919);
                    if (!rng.Chance(share)) continue;
                    var tint = rng.Chance(0.2f) ? new Color(0.55f, 0.72f, 1f) : Color.Lerp(Warm, Color.white, rng.Range(0f, 0.35f)); // écran allumé, ou lampe
                    Quad(w.At(0f, w.Height * 0.5f, CityPassages.Plane(OpeningKind.Window) - 0.05f), w.Turn * Vector3.right * (w.Width * 0.5f - 0.03f), Vector3.up * (w.Height * 0.5f - 0.03f), new Vector4(Window, 3f, 0f, power * rng.Range(0.6f, 1f)), tint);
                }
            }
            Windows(plan.Buildings, 0.06f, 0.30f);
            Windows(plan.Beyond.Buildings, 0.14f, 0.8f);
            var mesh = new Mesh { name = "Lumières", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(p); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetUVs(1, k); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
