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

        public static int TextureSize(Optic optic) => ScopeOptics.Magnification(optic) >= 8f ? 1024 : 768;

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
                if (_rt) { _rt.Release(); Destroy(_rt); }
                _rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "ScopeRT", antiAliasing = 2 };
            }
            Camera.targetTexture = _rt;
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
            if (_rt) _block.SetTexture(ScopeTexId, _rt);
            _block.SetFloat(ActiveId, active ? 1f : 0f);
            r.SetPropertyBlock(_block);
        }

        void OnDestroy()
        {
            if (_rt) { _rt.Release(); Destroy(_rt); }
            if (s_local == this) s_local = null;
        }
    }
}
