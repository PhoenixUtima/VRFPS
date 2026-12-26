using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Pluie sur l'objectif (<see cref="LensDrops"/>), au clavier et au téléphone, avec le rendu caméra ; au casque, seulement si le
    /// joueur l'a demandé (<see cref="HeadsetLook"/>). Rien n'est ajouté au rendu quand l'objectif est sec.
    /// </summary>
    public class LensRain : MonoBehaviour
    {
        const float RoofEvery = 0.2f;
        /// <summary>Essais : pluie imposée, au lieu de celle de la ville.</summary>
        public static float? Forced;

        public DesktopPlayer Player;
        /// <summary>Au casque : les gouttes sont posées dans la même direction pour les deux yeux, sur un carré de cette hauteur (tangente).</summary>
        const float WornTall = 1.9f;
        static readonly int WornId = Shader.PropertyToID("_Worn");
        LensDrops _water;
        Material _look;
        Mesh _mesh;
        Pass _pass;
        Camera _camera;
        Vector3[] _corners;
        Vector4[] _inside, _middle;
        Quaternion _before;
        float _roofAt;
        bool _roof, _turned;

        public LensDrops Water => _water;

        void Awake()
        {
            int most = Application.isMobilePlatform ? 70 : 130;
            _water = new LensDrops(most, 7);
            _corners = new Vector3[most * 4];
            _inside = new Vector4[most * 4];
            _middle = new Vector4[most * 4];
            _mesh = new Mesh { name = "Gouttes" };
            _mesh.MarkDynamic();
            _mesh.vertices = _corners;
            var tris = new int[most * 6];
            for (int i = 0; i < most; i++)
            {
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            _mesh.triangles = tris;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
            RenderPipelineManager.beginCameraRendering += Render;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Render;
            if (_mesh) Destroy(_mesh);
            if (_look) Destroy(_look);
        }

        void LateUpdate()
        {
            if (!_camera) _camera = Camera.main;
            if (!_camera) return;
            var eye = _camera.transform;
            var weather = CityWeather.Current;
            float rain = Forced ?? (weather ? weather.Rain : 0f);
            if (rain <= 0f && _water.Count == 0) { _turned = false; return; }
            if (Time.time >= _roofAt)
            {
                _roofAt = Time.time + RoofEvery;
                _roof = CityWeather.UnderRoof(eye.position);
            }
            // Vers le ciel, l'objectif prend tout ; vers le sol, presque rien.
            float open = _roof ? 0f : Mathf.Clamp01(0.55f + 0.6f * eye.forward.y);
            var down = eye.InverseTransformDirection(Vector3.down);
            var turn = Vector2.zero;
            if (_turned && Time.deltaTime > 1e-5f)
            {
                // Où est passé, dans l'image, ce qui était devant : le contraire du mouvement de la caméra.
                var was = eye.InverseTransformDirection(_before * Vector3.forward);
                float tall = _camera.stereoEnabled ? WornTall : 2f * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                turn = -new Vector2(was.x, was.y) / (tall * Time.deltaTime);
            }
            _before = eye.rotation;
            _turned = true;
            float aspect = _camera.stereoEnabled ? 1f : _camera.aspect;
            _water.Step(Time.deltaTime, rain * open, aspect, new Vector2(down.x, down.y), Vector2.ClampMagnitude(turn, 12f));
            Draw(aspect);
        }

        void Draw(float aspect)
        {
            int n = _water.Count;
            for (int i = 0; i < _corners.Length / 4; i++)
            {
                int v = i * 4;
                if (i >= n) { _corners[v] = _corners[v + 1] = _corners[v + 2] = _corners[v + 3] = Vector3.zero; continue; }
                var d = _water[i];
                // Une goutte qui file s'étire ; posée, elle pend un peu.
                float pace = d.Speed.magnitude, stretch = 1f + Mathf.Min(0.9f, pace * 2.2f);
                var along = pace > 0.01f ? d.Speed / pace : Vector2.down;
                var across = new Vector2(-along.y, along.x);
                float wide = d.Radius * 1.35f, tall = d.Radius * 1.35f * stretch;
                for (int c = 0; c < 4; c++)
                {
                    float x = c == 0 || c == 3 ? -1f : 1f, y = c < 2 ? -1f : 1f;
                    var off = across * (x * wide) + along * (y * tall);
                    _corners[v + c] = new Vector3((d.At.x + off.x) / aspect, d.At.y + off.y, 0f);
                    var plain = across * x + along * y; // la même place, sans l'étirement : reflet et image droits
                    _inside[v + c] = new Vector4(plain.x, plain.y, plain.x, plain.y);
                    _middle[v + c] = new Vector4(d.At.x / aspect, d.At.y, aspect, d.Seed);
                }
            }
            _mesh.SetVertices(_corners);
            _mesh.SetUVs(0, _inside);
            _mesh.SetUVs(1, _middle);
        }

        void Render(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _water.Count == 0 || !(camera.stereoEnabled ? HeadsetLook.Level == 2 : Preferences.Film)) return;
            if (!_look)
            {
                var shader = City.Current ? City.Current.LensDrop : null;
                if (!shader) return;
                _look = new Material(shader);
            }
            _look.SetFloat(WornId, camera.stereoEnabled ? WornTall : 0f);
            _pass ??= new Pass();
            _pass.Mesh = _mesh;
            _pass.Look = _look;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        /// <summary>Copie l'image en plus petit, puis dessine les gouttes, qui montrent cette copie. Avant le grain et la courbure de l'objectif.</summary>
        sealed class Pass : ScriptableRenderPass
        {
            static readonly int View = Shader.PropertyToID("_DropsView");
            readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
            public Mesh Mesh;
            public Material Look;

            class Data
            {
                public TextureHandle Copy;
                public Mesh Mesh;
                public Material Look;
                public MaterialPropertyBlock Block;
            }

            public Pass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                var desc = graph.GetTextureDesc(res.activeColorTexture);
                desc.name = "Vue des gouttes";
                desc.width = Mathf.Max(1, desc.width / 3);
                desc.height = Mathf.Max(1, desc.height / 3);
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.clearBuffer = false;
                desc.filterMode = FilterMode.Bilinear;
                desc.wrapMode = TextureWrapMode.Clamp;
                var copy = graph.CreateTexture(desc);
                graph.AddBlitPass(res.activeColorTexture, copy, Vector2.one, Vector2.zero, passName: "Copie pour les gouttes", file: "LensRain");
                using var pass = graph.AddRasterRenderPass<Data>("Gouttes sur l'objectif", out var data, "LensRain", 0); // sans quoi le chemin du dossier de travail part dans le jeu
                data.Copy = copy;
                data.Mesh = Mesh;
                data.Look = Look;
                data.Block = _block;
                pass.UseTexture(copy);
                pass.SetRenderAttachment(res.activeColorTexture, 0);
                pass.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                {
                    d.Block.SetTexture(View, d.Copy);
                    ctx.cmd.DrawMesh(d.Mesh, Matrix4x4.identity, d.Look, 0, 0, d.Block);
                });
            }
        }
    }
}
