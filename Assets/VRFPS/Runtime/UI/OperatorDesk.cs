using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Player;

namespace VRFPS.UI
{
    /// <summary>
    /// Menu du casque pendant une partie (choix 8 B du joueur) : un court noir, et l'on est assis au poste de celui qui regarde la caméra. L'écran du bas
    /// montre toujours ce qu'elle filme, le menu est sur le grand. La pièce suit le joueur et rien n'y bouge ; ses murs et ses lumières sont cuits
    /// (tools/blender/regie.py), les yeux ne voient plus qu'elle : la partie n'est dessinée qu'une fois, en petit.
    /// </summary>
    public sealed class OperatorDesk : MonoBehaviour
    {
        public const string Path = "VRFPS/Regie";
        /// <summary>Calque de la pièce : la caméra du poste ne voit que lui, celle de la partie ne le voit pas.</summary>
        public const int Layer = 27;
        /// <summary>Où sont les yeux dans la pièce, tournés vers −z (tools/blender/regie.py).</summary>
        public static readonly Vector3 Eye = new Vector3(0f, 1.50f, 2.15f);
        /// <summary>Moitié du noir (s).</summary>
        const float Half = 0.16f;
        const int Wide = 768, High = 432;

        [Tooltip("Grand écran (le menu), écran du bas (la caméra).")]
        public Renderer Big, Low;

        /// <summary>On est au poste.</summary>
        public bool Shown { get; private set; }
        /// <summary>On y est, on y va ou on en part : les commandes de la partie sont coupées.</summary>
        public bool Busy => Shown || _want || _dark > 0f;

        PlayerInputs _inputs;
        Camera _eye, _film;
        MenuTablet _tablet;
        RenderTexture _image;
        Renderer _veil;
        bool _want;
        float _dark;
        int _mask, _volumes;
        CameraClearFlags _clear;
        Color _sky;
        static readonly int MainId = Shader.PropertyToID("_MainTex");

        public static OperatorDesk Make(OperatorDesk model, PlayerInputs inputs, MenuTablet tablet)
        {
            var d = Instantiate(model);
            d.name = "Poste de l'opérateur";
            (d._inputs, d._tablet) = (inputs, tablet);
            d._eye = inputs.Head.GetComponentInChildren<Camera>();
            d._veil = PanelKit.Quad("Voile du poste", inputs.Head, Vector2.zero, new Vector2(1.6f, 1.6f), 0.12f, tablet.Material);
            var m = d._veil.sharedMaterial;
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            m.renderQueue = 4000;
            d._veil.enabled = false;
            foreach (Transform t in d.transform) t.gameObject.SetActive(false);
            return d;
        }

        public void Go()
        {
            _want = true;
            _inputs.AtDesk = true;
        }

        /// <param name="now">Sans fondu : mort, changement de ville.</param>
        public void Leave(bool now = false)
        {
            _want = false;
            if (!now) return;
            if (Shown) Swap(false);
            Fade(0f);
            if (_inputs) _inputs.AtDesk = false;
        }

        void Update()
        {
            if (!_inputs || !_eye) { Destroy(gameObject); return; }
            if (_want != Shown)
            {
                Fade(Mathf.MoveTowards(_dark, 1f, Time.unscaledDeltaTime / Half));
                if (_dark >= 1f) Swap(_want);
            }
            else if (_dark > 0f) Fade(Mathf.MoveTowards(_dark, 0f, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Half));
            else if (!Shown && _inputs.AtDesk) _inputs.AtDesk = false;
        }

        void Fade(float dark)
        {
            _dark = dark;
            if (!_veil) return;
            _veil.enabled = dark > 0f;
            _veil.sharedMaterial.SetColor(PanelKit.ColorId, new Color(0f, 0f, 0f, dark));
        }

        void Swap(bool on)
        {
            Shown = on;
            var data = _eye.GetUniversalAdditionalCameraData();
            foreach (Transform t in transform) t.gameObject.SetActive(on);
            _veil.gameObject.layer = on ? Layer : 0;
            if (on)
            {
                (_mask, _volumes, _clear, _sky) = (_eye.cullingMask, data.volumeLayerMask, _eye.clearFlags, _eye.backgroundColor);
                Place();
                Film(true);
                _eye.cullingMask = 1 << Layer;
                data.volumeLayerMask = 0; // le temps qu'il fait en ville ne teinte pas la pièce
                (_eye.clearFlags, _eye.backgroundColor) = (CameraClearFlags.SolidColor, Color.black);
                _tablet.transform.SetParent(Big.transform.parent, false);
                _tablet.OnDesk = true;
                var at = Big.transform;
                _tablet.OpenAt(new Pose(at.position - at.forward * 0.006f, at.rotation));
                _tablet.transform.localScale = Vector3.one * (Mathf.Min(at.localScale.x / MenuTablet.Width, at.localScale.y / MenuTablet.Height) * 0.96f);
                Paint(_tablet.transform, Layer);
                return;
            }
            Film(false);
            _eye.cullingMask = _mask;
            data.volumeLayerMask = _volumes;
            (_eye.clearFlags, _eye.backgroundColor) = (_clear, _sky);
            if (!_tablet) return;
            if (_tablet.IsOpen) _tablet.Close();
            _tablet.transform.SetParent(null, true);
            _tablet.transform.localScale = Vector3.one;
            _tablet.gameObject.SetActive(false);
            _tablet.OnDesk = false;
            Paint(_tablet.transform, 0);
        }

        static void Paint(Transform t, int layer)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer;
        }

        /// <summary>Les yeux à la hauteur du poste, assis ou debout, face aux écrans ; ensuite la pièce ne bouge plus autour de lui.</summary>
        void Place()
        {
            var head = _inputs.Head;
            var ahead = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.ProjectOnPlane(head.up, Vector3.up);
            var turn = Quaternion.LookRotation(-ahead.normalized, Vector3.up);
            transform.SetParent(_inputs.transform, false);
            transform.SetPositionAndRotation(head.position - turn * Eye, turn);
            var s = _inputs.transform.lossyScale;
            transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        }

        void Film(bool on)
        {
            if (!on)
            {
                if (_film) _film.gameObject.SetActive(false);
                if (_image) _image.Release();
                return;
            }
            if (!_film)
            {
                _image = new RenderTexture(Wide, High, 24, RenderTextureFormat.Default) { name = "Image du poste", useMipMap = true, autoGenerateMips = true, antiAliasing = 2 };
                _film = new GameObject("Caméra du poste").AddComponent<Camera>();
                _film.transform.SetParent(_inputs.transform, false);
                foreach (var r in new[] { Big, Low }) r.material.SetTexture(MainId, _image);
            }
            var was = _eye.GetUniversalAdditionalCameraData();
            _film.nearClipPlane = _eye.nearClipPlane;
            _film.farClipPlane = _eye.farClipPlane;
            _film.clearFlags = _eye.clearFlags;
            _film.backgroundColor = _eye.backgroundColor;
            _film.cullingMask = _eye.cullingMask & ~(1 << Layer);
            _film.fieldOfView = 62f;
            _film.stereoTargetEye = StereoTargetEyeMask.None;
            _film.targetTexture = _image;
            _film.depth = _eye.depth - 1f;
            var data = _film.GetUniversalAdditionalCameraData();
            data.allowXRRendering = false;
            data.volumeLayerMask = was.volumeLayerMask;
            data.renderPostProcessing = was.renderPostProcessing && !Application.isMobilePlatform;
            data.renderShadows = was.renderShadows;
            _film.gameObject.SetActive(true);
            _film.enabled = true;
        }

        void LateUpdate()
        {
            if (!Shown || !_film) return;
            _film.transform.SetPositionAndRotation(_inputs.Head.position, _inputs.Head.rotation);
            _film.enabled = Time.frameCount % (Application.isMobilePlatform ? 3 : 2) == 0; // une image de surveillance, pas la vue du joueur
        }

        void OnDestroy()
        {
            if (Shown && _eye) Swap(false);
            if (_inputs) _inputs.AtDesk = false;
            if (_veil) { Destroy(_veil.sharedMaterial); Destroy(_veil.gameObject); }
            if (_film) Destroy(_film.gameObject);
            if (_image) Destroy(_image);
        }
    }
}
