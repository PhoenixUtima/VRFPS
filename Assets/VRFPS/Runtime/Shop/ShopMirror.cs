using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Net;

namespace VRFPS.Shop
{
    /// <summary>
    /// Glace : la pièce vue depuis l'œil du joueur, de l'autre côté du verre. Calculée seulement quand il est devant. Au casque, une seule image
    /// pour les deux yeux. Le joueur y voit sa tête, cachée partout ailleurs chez lui.
    /// </summary>
    [DefaultExecutionOrder(400)] // après le corps du joueur
    public sealed class ShopMirror : MonoBehaviour
    {
        [Tooltip("Verre : un carré d'un mètre mis à l'échelle, face avant côté −z.")]
        public Renderer Glass;
        public Vector2 Size = new Vector2(1.1f, 2f);
        /// <summary>Plus loin (m), ou derrière : rien n'est calculé.</summary>
        const float Near = 4.5f;

        Camera _camera;
        RenderTexture _image;
        MaterialPropertyBlock _block;
        PlayerBody _body;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseMapPlace = Shader.PropertyToID("_BaseMap_ST");

        /// <summary>Sans joueur en partie (accueil) : montre celui qu'on se voit être, puis le cache, le temps de l'image de la glace.</summary>
        public System.Action<bool> Reveal;

        /// <summary>Une image vient d'être demandée (essais).</summary>
        public bool Working => _camera && _camera.enabled;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            if (_camera) _camera.enabled = false;
        }

        void Prepare(Camera eye)
        {
            int high = Application.isMobilePlatform ? 640 : 1280;
            _image = new RenderTexture(Mathf.RoundToInt(high * Size.x / Size.y), high, 24, RenderTextureFormat.DefaultHDR) { name = "Glace", antiAliasing = Application.isMobilePlatform ? 1 : 2 };
            _camera = new GameObject("Glace").AddComponent<Camera>();
            _camera.transform.SetParent(transform, false);
            _camera.CopyFrom(eye);
            _camera.enabled = false;
            _camera.stereoTargetEye = StereoTargetEyeMask.None;
            _camera.targetTexture = _image;
            _camera.depth = eye.depth - 5;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = true;
            data.requiresColorTexture = data.requiresDepthTexture = false;
            _block = new MaterialPropertyBlock();
            _block.SetTexture(BaseMap, _image);
            _block.SetVector(BaseMapPlace, new Vector4(-1f, 1f, 1f, 0f)); // sa caméra regarde vers nous : gauche et droite s'échangent
            Glass.SetPropertyBlock(_block);
        }

        void LateUpdate()
        {
            var eye = Camera.main;
            if (!eye || !PlayerAvatar.Local && Reveal == null) { if (_camera) _camera.enabled = false; return; }
            var at = eye.transform.position;
            var glass = Glass.transform;
            // Le verre regarde vers −z : l'œil doit être de ce côté.
            var local = Quaternion.Inverse(glass.rotation) * (at - glass.position);
            bool on = local.z < -0.12f && local.magnitude < Near && Vector3.Dot(eye.transform.forward, glass.position - at) > 0f;
            if (on && !_camera) Prepare(eye);
            if (_camera) _camera.enabled = on;
            if (!on) return;
            if (!_body && PlayerAvatar.Local) _body = PlayerAvatar.Local.GetComponent<PlayerBody>();
            // Œil derrière le verre, tourné vers la pièce ; l'image s'arrête juste aux bords du verre.
            _camera.transform.SetPositionAndRotation(glass.position + glass.rotation * new Vector3(local.x, local.y, -local.z), glass.rotation * Quaternion.Euler(0f, 180f, 0f));
            float near = -local.z, far = near + 60f;
            float w = Size.x * 0.5f, h = Size.y * 0.5f;
            // Repère de cette caméra : sa droite est la gauche du joueur.
            _camera.nearClipPlane = near;
            _camera.farClipPlane = far;
            _camera.projectionMatrix = Matrix4x4.Frustum(-w + local.x, w + local.x, -h - local.y, h - local.y, near, far);
        }

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera) return;
            if (Reveal != null) Reveal(true); else if (_body) _body.InMirror(true);
        }

        void End(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera) return;
            if (Reveal != null) Reveal(false); else if (_body) _body.InMirror(false);
        }

        void OnDestroy()
        {
            if (_camera) { _camera.targetTexture = null; Destroy(_camera.gameObject); }
            if (_image) { _image.Release(); Destroy(_image); }
        }
    }
}
