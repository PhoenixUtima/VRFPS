using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Traces de chaleur, calculées par chaque machine : pas des joueurs et des bots, impacts des balles. Dessinées par <see cref="HeatGlass"/>, donc
    /// seulement dans la lunette thermique : personne d'autre ne les voit ni ne les paie.
    /// </summary>
    [DefaultExecutionOrder(150)] // après les corps, qui posent leurs pieds
    public sealed class HeatTraces : MonoBehaviour
    {
        static HeatTraces s_instance;
        static readonly int NowId = Shader.PropertyToID("_Now");

        public readonly HeatMarks Marks = new HeatMarks();
        readonly Dictionary<Component, LandingSteps> _walkers = new Dictionary<Component, LandingSteps>();
        readonly List<Component> _gone = new List<Component>();
        readonly List<Vector3> _points = new List<Vector3>();
        readonly List<Vector4> _uv = new List<Vector4>(), _life = new List<Vector4>();
        readonly List<int> _corners = new List<int>();
        Mesh _mesh;
        Material _look;
        int _drawn = -1;
        float _clean;
        bool _city;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => s_instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() => Ensure();

        public static HeatTraces Ensure()
        {
            if (s_instance || !Application.isPlaying) return s_instance;
            var go = new GameObject("VRFPS Traces de chaleur");
            DontDestroyOnLoad(go);
            return s_instance = go.AddComponent<HeatTraces>();
        }

        static bool Rain => City.Playing && (City.Current.Weather == WeatherKind.Rain || City.Current.Weather == WeatherKind.Storm);

        void OnEnable() => WeaponFiring.AnyImpact += OnImpact;
        void OnDisable() => WeaponFiring.AnyImpact -= OnImpact;

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (_look) Destroy(_look);
        }

        void OnImpact(WeaponFiring shooter, ImpactInfo info)
        {
            // Un corps emporterait la trace ; au stand, une plaque touchée bascule.
            if (info.Surface == ImpactSurface.Body || (info.Surface == ImpactSurface.Steel && !City.Playing)) return;
            Marks.Impact(info.Point, info.Normal, Time.time, Rain);
        }

        void LateUpdate()
        {
            if (_city != City.Playing) { _city = City.Playing; Marks.Clear(); } // autre décor
            for (int i = 0; i < PlayerAvatar.All.Count; i++)
            {
                var a = PlayerAvatar.All[i];
                if (!a) continue;
                if (!_walkers.TryGetValue(a, out var steps)) _walkers[a] = steps = new LandingSteps();
                if (a.TryGetComponent<PlayerBody>(out var body)) Feed(steps, body.Feet, body.Dims.Factor);
            }
            for (int i = 0; i < Ballistics.Combatants.Count; i++)
            {
                if (!(Ballistics.Combatants[i] is Bot b) || !b) continue;
                if (!_walkers.TryGetValue(b, out var steps)) _walkers[b] = steps = new LandingSteps();
                Feed(steps, b.Feet, 1f);
            }
            if (Time.time < _clean) return;
            _clean = Time.time + 10f;
            _gone.Clear();
            foreach (var w in _walkers.Keys) if (!w) _gone.Add(w);
            foreach (var w in _gone) _walkers.Remove(w);
        }

        void Feed(LandingSteps steps, in FeetState feet, float scale)
        {
            if (!steps.Feed(feet, out var at)) return;
            if (!Ballistics.Scenery(at + Vector3.up * 0.3f, Vector3.down, 0.7f, out var hit) || hit.normal.y < 0.5f) return; // en l'air
            float yaw = (feet.Left.Planted - at).sqrMagnitude < (feet.Right.Planted - at).sqrMagnitude ? feet.Left.Yaw : feet.Right.Yaw;
            Marks.Step(at, hit.point, hit.normal, yaw, scale, Time.time, Rain);
        }

        /// <summary>Dans l'image thermique, après le décor et avant les vitres.</summary>
        public static void Draw(RasterCommandBuffer cmd)
        {
            if (s_instance) s_instance.DrawNow(cmd);
        }

        void DrawNow(RasterCommandBuffer cmd)
        {
            if (!Marks.Any(Time.time)) return;
            if (!_look) _look = new Material(Resources.Load<Shader>("VRFPS/HeatTrace"));
            if (_drawn != Marks.Version) Rebuild();
            _look.SetFloat(NowId, Time.time);
            cmd.DrawMesh(_mesh, Matrix4x4.identity, _look, 0, 0);
        }

        void Rebuild()
        {
            _drawn = Marks.Version;
            if (!_mesh) { _mesh = new Mesh { name = "Traces de chaleur" }; _mesh.MarkDynamic(); }
            _points.Clear(); _uv.Clear(); _life.Clear(); _corners.Clear();
            for (int i = 0; i < Marks.Count; i++)
            {
                ref readonly var m = ref Marks[i];
                var (side, ahead) = HeatMarks.Axes(m);
                var at = m.At + m.Normal * 0.006f;
                int f = _points.Count;
                for (int k = 0; k < 4; k++)
                {
                    float x = k == 0 || k == 3 ? -1f : 1f, y = k < 2 ? -1f : 1f;
                    _points.Add(at + side * x + ahead * y);
                    _uv.Add(new Vector4(x, y, m.Sole ? 1f : 0f, 0f));
                    _life.Add(new Vector4(m.Born, m.Life, m.Heat, 0f));
                }
                _corners.Add(f); _corners.Add(f + 1); _corners.Add(f + 2); _corners.Add(f); _corners.Add(f + 2); _corners.Add(f + 3);
            }
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetUVs(0, _uv);
            _mesh.SetUVs(1, _life);
            _mesh.SetTriangles(_corners, 0, false);
        }
    }
}
