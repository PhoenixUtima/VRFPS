using System;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Clin d'œil : la caméra sport qui filme la planque. Pas posée au même endroit d'un lancement à l'autre ; on clique dessus pour voir ce qu'elle filme.</summary>
    public class MenuCamera : MonoBehaviour
    {
        [Serializable]
        public struct Spot
        {
            public Vector3 At, LookAt;
            [Tooltip("Pendue sous une poutre.")]
            public bool Hanging;
        }

        const string LastKey = "vrfps.accueil.camera";
        /// <summary>Champ de la caméra sport (degrés, à la verticale), durée au casque (s).</summary>
        public const float Field = 78f, HeadsetSeconds = 12f;
        /// <summary>Tolérance du clic autour d'elle (degrés, puis m).</summary>
        const float Near = 1.1f, Size = 0.055f;

        public Spot[] Spots = new Spot[0];
        [Tooltip("Boîtier, tourné vers ce qu'il filme ; son pied reste droit.")]
        public Transform Body;
        public Renderer Lamp;
        public Material ScreenMaterial;
        Material _lamp;
        Camera _eye;
        RenderTexture _image;
        Renderer _screen;
        float _left;

        public int Place { get; private set; }
        public Pose Eye => new Pose(Body.position + Body.forward * 0.03f, Quaternion.LookRotation(Body.forward, Vector3.up));

        void Awake()
        {
            int last = PlayerPrefs.GetInt(LastKey, -1), n = Spots.Length;
            Put(n < 2 ? 0 : last < 0 || last >= n ? UnityEngine.Random.Range(0, n) : (last + 1 + UnityEngine.Random.Range(0, n - 1)) % n);
            PlayerPrefs.SetInt(LastKey, Place);
        }

        /// <summary>Public pour les captures de l'éditeur.</summary>
        public void Put(int place)
        {
            Place = place;
            if (Spots.Length == 0) return;
            var s = Spots[place];
            var flat = Vector3.ProjectOnPlane(s.LookAt - s.At, Vector3.up);
            transform.SetPositionAndRotation(s.At, Quaternion.LookRotation(flat, s.Hanging ? Vector3.down : Vector3.up));
            Body.rotation = Quaternion.LookRotation(s.LookAt - Body.position, transform.up);
        }

        public bool Pointed(Vector3 from, Vector3 way)
        {
            var to = Body.position - from;
            float slack = Mathf.Atan2(Size, to.magnitude) * Mathf.Rad2Deg + Near;
            return Vector3.Angle(to, way) < slack && !Physics.Linecast(from, Body.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void Update()
        {
            if (Lamp)
            {
                if (!_lamp) Lamp.sharedMaterial = _lamp = new Material(Lamp.sharedMaterial);
                _lamp.SetColor("_BaseColor", Mathf.Repeat(Time.unscaledTime, 2f) < 1.25f ? new Color(3.2f, 0.10f, 0.05f) : new Color(0.10f, 0.012f, 0.01f));
            }
            if (_left > 0f && (_left -= Time.unscaledDeltaTime) <= 0f) Shut();
        }

        /// <summary>Au casque : la vue ne bouge jamais ; l'image s'ouvre sur un petit écran au-dessus de la caméra.</summary>
        public void OpenScreen(Vector3 viewer)
        {
            if (!_eye)
            {
                _image = new RenderTexture(640, 360, 24) { antiAliasing = 2 };
                _eye = new GameObject("Œil").AddComponent<Camera>();
                _eye.transform.SetParent(transform, false);
                _eye.stereoTargetEye = StereoTargetEyeMask.None;
                _eye.fieldOfView = Field;
                _eye.nearClipPlane = 0.05f;
                _eye.targetTexture = _image;
                _screen = PanelKit.Quad("Image", null, Vector2.zero, new Vector2(0.48f, 0.27f), 0f, ScreenMaterial);
                _screen.transform.SetParent(transform.parent, true);
                _screen.sharedMaterial.SetTexture("_MainTex", _image);
                _screen.sharedMaterial.SetColor(PanelKit.ColorId, Color.white);
                _screen.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
                _screen.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
            }
            _eye.transform.SetPositionAndRotation(Eye.position, Eye.rotation);
            var at = Body.position + Vector3.up * (Spots[Place].Hanging ? -0.24f : 0.24f);
            _screen.transform.SetPositionAndRotation(Vector3.MoveTowards(at, viewer, 0.15f), Quaternion.LookRotation(at - viewer));
            _eye.enabled = _screen.enabled = true;
            _left = HeadsetSeconds;
        }

        void Shut() => _eye.enabled = _screen.enabled = false;

        void OnDestroy()
        {
            if (_lamp) Destroy(_lamp);
            if (_screen) Destroy(_screen.sharedMaterial);
            if (_image) { _image.Release(); Destroy(_image); }
        }
    }
}
