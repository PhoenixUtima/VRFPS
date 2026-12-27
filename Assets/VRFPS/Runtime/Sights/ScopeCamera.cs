using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Sights
{
    /// <summary>
    /// Caméra de lunette, une seule chez le joueur local. Filme depuis la lentille un champ
    /// CameraFovDeg(rayon, distance œil-lentille, grossissement) dans une texture affichée par la lentille.
    /// Coupée si aucune lunette n'est montée sur l'arme en main ou si l'œil est à plus de 0,3 m.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class ScopeCamera : MonoBehaviour
    {
        public const float MaxEyeDistance = 0.3f;
        /// <summary>Cosinus minimal entre l'axe de la lunette et la direction de l'œil (cône d'environ 60°).</summary>
        public const float MinAxisCos = 0.5f;
        /// <summary>
        /// Écart latéral maximal de l'œil central (entre les deux yeux) à l'axe de l'oculaire : au-delà, aucun œil
        /// n'est dans le masque de la lentille (2,5 cm) et le rendu serait perdu.
        /// </summary>
        public const float MaxLateral = 0.06f;
        static readonly int ScopeTexId = Shader.PropertyToID("_ScopeTex");
        static readonly int ActiveId = Shader.PropertyToID("_Active");
        static readonly int MipsId = Shader.PropertyToID("_ScopeMips");
        static readonly int MilId = Shader.PropertyToID("_MilUnits");
        static readonly int FlatId = Shader.PropertyToID("_FlatScreen");
        static readonly int InfoId = Shader.PropertyToID("_Info");
        static readonly int InfoTexId = Shader.PropertyToID("_InfoTex");

        static ScopeCamera s_local;
        public static bool HasLocal => s_local;
        public static ScopeCamera Local
        {
            get
            {
                if (!s_local) s_local = new GameObject("ScopeCamera").AddComponent<ScopeCamera>();
                return s_local;
            }
        }

        /// <summary>Index du renderer de chaleur (URP_Thermal) dans la liste de l'asset URP ; 0 = renderer normal.</summary>
        public const int ThermalRenderer = 1;
        /// <summary>Fond du thermique : ciel froid.</summary>
        public static readonly Color ColdBackground = new Color(0.03f, 0.03f, 0.03f, 1f);

        /// <summary>Thermique : renderer de chaleur, fond froid, sans ombres. Sinon : renderer par défaut, ciel.</summary>
        public static void ApplyMode(Camera cam, Optic optic)
        {
            bool thermal = optic == Optic.Thermal;
            var data = cam.GetUniversalAdditionalCameraData();
            data.SetRenderer(thermal ? ThermalRenderer : -1);
            data.renderShadows = !thermal;
            cam.clearFlags = thermal ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            cam.backgroundColor = ColdBackground;
        }

        static readonly System.Reflection.FieldInfo RendererIndexField = typeof(UniversalAdditionalCameraData)
            .GetField("m_RendererIndex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>Renderer choisi pour une caméra (-1 = par défaut). Pour les tests.</summary>
        public static int RendererIndexOf(Camera cam) =>
            RendererIndexField != null ? (int)RendererIndexField.GetValue(cam.GetUniversalAdditionalCameraData()) : -1;

        public static int TextureSize(Optic optic) => ScopeOptics.Magnification(optic) >= 8f ? 1024 : 768;

        public Camera Camera { get; private set; }
        public OpticView Bound { get; private set; }

        MaterialPropertyBlock _block;
        RenderTexture _rt;
        /// <summary>Petit écran de la thermique : cap, distance.</summary>
        public readonly ThermalInfo Info = new ThermalInfo();

        void Awake()
        {
            Camera = gameObject.AddComponent<Camera>();
            Camera.enabled = false;
            Camera.stereoTargetEye = StereoTargetEyeMask.None;
            Camera.farClipPlane = 1000f;
            var data = gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            _block = new MaterialPropertyBlock();
        }

        public void Bind(OpticView scope)
        {
            if (Bound == scope) return;
            Unbind();
            Bound = scope;
            int size = TextureSize(scope.Type);
            // Vision nocturne : HDR (gain fort, sinon bandes). NV et thermique : mipmaps (gain automatique, halo, flou)
            // et sans MSAA (le grain le masque, et une texture multiéchantillonnée n'a pas de mipmaps).
            var format = ScopeOptics.IsHdr(scope.Type) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            bool mips = ScopeOptics.LensMode(scope.Type) != 0;
            if (!_rt || _rt.width != size || _rt.format != format || _rt.useMipMap != mips)
            {
                if (_rt) { Camera.targetTexture = null; _rt.Release(); Destroy(_rt); }
                _rt = new RenderTexture(size, size, 24, format)
                {
                    name = "ScopeRT", antiAliasing = mips ? 1 : Application.isMobilePlatform ? 2 : 4, useMipMap = mips, autoGenerateMips = mips,
                };
            }
            Camera.targetTexture = _rt;
            ApplyMode(Camera, scope.Type);
        }

        public void Unbind()
        {
            SetLens(false);
            Bound = null;
            Camera.enabled = false;
        }

        void LateUpdate()
        {
            if (!Bound || !Bound.isActiveAndEnabled)
            {
                if (Camera.enabled) { Camera.enabled = false; SetLens(false); }
                return;
            }
            var eye = UnityEngine.Camera.main;
            var lens = Bound.LensCenter;
            float mag = ScopeOptics.Magnification(Bound.Type);
            bool rear = false;
            if (eye)
            {
                var e = eye.transform.position;
                var d = e - lens.position;
                // Œil proche ET dans un cône autour de l'axe (arme portée près du visage, œil sur le côté : rien).
                rear = d.magnitude <= MaxEyeDistance && Vector3.Dot(d.normalized, -lens.forward) > MinAxisCos
                    && Vector3.ProjectOnPlane(d, lens.forward).magnitude <= MaxLateral;
            }
            if (rear)
            {
                // Image fixe : champ constant, caméra dans l'axe, l'intérieur du tube hors champ.
                transform.SetPositionAndRotation(lens.position, lens.rotation);
                Camera.nearClipPlane = Mathf.Max(0.05f, Bound.TubeLength + 0.02f);
                Camera.fieldOfView = ScopeOptics.FixedFovDeg(Bound.LensRadius, mag);
                if (Bound.Type == Optic.Thermal) Info.Tick(lens, Camera.nearClipPlane, mag);
            }
            Camera.enabled = rear;
            SetLens(rear);
        }

        void SetLens(bool active)
        {
            if (!Bound) return;
            var r = Bound.Lens;
            if (!r) return;
            r.GetPropertyBlock(_block);
            if (_rt)
            {
                _block.SetTexture(ScopeTexId, _rt);
                _block.SetFloat(MipsId, _rt.useMipMap ? _rt.mipmapCount - 1 : 0f);
            }
            _block.SetFloat(ActiveId, active ? 1f : 0f);
            _block.SetFloat(MilId, ScopeOptics.MilInLens(Bound.LensRadius, ScopeOptics.Magnification(Bound.Type)));
            // Au casque, l'œil bouge vraiment : pas d'ombre qui le punisse (choix de l'utilisateur). À l'écran, elle suit le recul.
            _block.SetFloat(FlatId, UI.HudEye.Centered ? 1f : 0f);
            bool info = active && Bound.Type == Optic.Thermal && Info.Texture;
            _block.SetFloat(InfoId, info ? 1f : 0f);
            if (info) _block.SetTexture(InfoTexId, Info.Texture);
            r.SetPropertyBlock(_block);
        }

        void OnDestroy()
        {
            if (_rt) { _rt.Release(); Destroy(_rt); }
            Info.Drop();
            if (s_local == this) s_local = null;
        }
    }
}
