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
        static readonly int ScopeTexId = Shader.PropertyToID("_ScopeTex");
        static readonly int ActiveId = Shader.PropertyToID("_Active");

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

        public static int TextureSize(Optic optic) => optic == Optic.Scope8x ? 1024 : 768;

        public Camera Camera { get; private set; }
        public OpticView Bound { get; private set; }

        MaterialPropertyBlock _block;
        RenderTexture _rt;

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
            if (!_rt || _rt.width != size)
            {
                if (_rt) _rt.Release();
                _rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "ScopeRT", antiAliasing = 2 };
            }
            Camera.targetTexture = _rt;
            Camera.nearClipPlane = Mathf.Max(0.05f, scope.TubeLength + 0.02f);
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
            bool on = false;
            if (eye)
            {
                var d = eye.transform.position - lens.position;
                float dist = d.magnitude;
                on = dist <= MaxEyeDistance && Vector3.Dot(d, lens.forward) < 0f;
                if (on)
                {
                    transform.SetPositionAndRotation(lens.position, lens.rotation);
                    Camera.fieldOfView = ScopeOptics.CameraFovDeg(Bound.LensRadius, dist, ScopeOptics.Magnification(Bound.Type));
                }
            }
            Camera.enabled = on;
            SetLens(on);
        }

        void SetLens(bool active)
        {
            if (!Bound || !Bound.Lens) return;
            Bound.Lens.GetPropertyBlock(_block);
            if (_rt) _block.SetTexture(ScopeTexId, _rt);
            _block.SetFloat(ActiveId, active ? 1f : 0f);
            Bound.Lens.SetPropertyBlock(_block);
        }

        void OnDestroy()
        {
            if (_rt) _rt.Release();
            if (s_local == this) s_local = null;
        }
    }
}
