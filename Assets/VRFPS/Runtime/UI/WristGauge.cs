using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>Au casque : petit écran au poignet de la main faible, comme une montre. Santé, plaques, et avancée d'un soin. Rien dans la vue.</summary>
    [DefaultExecutionOrder(325)]
    public sealed class WristGauge : MonoBehaviour
    {
        const float Wide = 0.052f, Tall = 0.026f, Bar = 0.044f;
        /// <summary>Montrée même sans casque (captures).</summary>
        public static bool Always;

        PlayerAvatar _avatar;
        PlayerHealth _health;
        PlayerCare _care;
        HolsterRig _holsters;
        Camera _eye;
        Transform _screen, _life, _pose;
        readonly Transform[] _plates = new Transform[2];
        Material _tint;

        /// <summary>Écran affiché (essais).</summary>
        public bool Visible => _screen && _screen.gameObject.activeSelf;
        public Transform Face => _screen;

        public static void Attach(PlayerAvatar avatar)
        {
            var g = avatar.gameObject.AddComponent<WristGauge>();
            g._avatar = avatar;
            g._health = avatar.GetComponent<PlayerHealth>();
            g._care = avatar.GetComponent<PlayerCare>();
            g._holsters = avatar.GetComponent<HolsterRig>();
        }

        void OnDestroy() { if (_screen) Destroy(_screen.gameObject); }

        void Build()
        {
            _screen = new GameObject("Poignet").transform;
            var shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shell.GetComponent<Collider>());
            shell.transform.SetParent(_screen, false);
            shell.transform.localPosition = new Vector3(0f, 0f, 0.0045f);
            shell.transform.localScale = new Vector3(Wide + 0.006f, Tall + 0.006f, 0.008f);
            shell.GetComponent<Renderer>().sharedMaterial = new Material(FxShell());
            Quad(new Color(0.015f, 0.02f, 0.022f, 1f), 0f, 0f, Wide, Tall, 0f, out _);
            Quad(new Color(0.13f, 0.14f, 0.14f, 1f), 0f, -0.001f, Bar, 0.006f, 1f, out _);
            _life = Quad(Color.white, 0f, -0.001f, Bar, 0.006f, 2f, out _tint);
            for (int i = 0; i < 2; i++) _plates[i] = Quad(new Color(0.4f, 0.65f, 0.95f, 1f), 0f, 0.0075f, Bar * 0.48f, 0.004f, 1f, out _);
            _pose = Quad(new Color(1f, 0.7f, 0.25f, 1f), 0f, -0.0085f, Bar, 0.0025f, 1f, out _);
        }

        static Material FxShell()
        {
            var m = new Material(VRFPS.Fx.FxLibrary.Load().ShellPlastic);
            m.SetColor("_BaseColor", new Color(0.06f, 0.065f, 0.06f));
            return m;
        }

        Transform Quad(Color c, float x, float y, float w, float h, float layer, out Material paint)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(_screen, false);
            q.transform.localPosition = new Vector3(x, y, -0.0004f * layer);
            q.transform.localScale = new Vector3(w, h, 1f);
            paint = new Material(Shader.Find("VRFPS/Panel") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            paint.SetColor("_Color", c);
            paint.SetColor("_BaseColor", c);
            if (paint.HasProperty("_Edge")) paint.SetFloat("_Edge", 0f);
            if (paint.HasProperty("_EdgeGlow")) paint.SetFloat("_EdgeGlow", 0f);
            paint.renderQueue += (int)layer;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q.transform;
        }

        /// <summary>Barre qui part du bord gauche.</summary>
        static void Fill(Transform bar, float left, float wide, float share)
        {
            bar.gameObject.SetActive(share > 0.001f);
            bar.localScale = new Vector3(wide * share, bar.localScale.y, 1f);
            bar.localPosition = new Vector3(left + wide * share * 0.5f, bar.localPosition.y, bar.localPosition.z);
        }

        void LateUpdate()
        {
            if (!_eye) _eye = Camera.main;
            bool on = _eye && (_eye.stereoEnabled || Always) && !_health.Out;
            if (!on) { if (_screen) _screen.gameObject.SetActive(false); return; }
            if (!_screen) Build();
            _screen.gameObject.SetActive(true);
            bool left = !(_holsters && _holsters.LeftHanded);
            var hand = _avatar.Hand(left ? HandSide.Left : HandSide.Right);
            // Sur le dessus du poignet, tournée un peu vers le dehors : se lit en levant la main.
            var normal = hand.rotation * new Vector3(left ? -0.6f : 0.6f, 0.8f, 0f);
            _screen.SetPositionAndRotation(hand.position - hand.forward * 0.10f + normal * 0.042f, Quaternion.LookRotation(-normal, hand.forward));
            float life = Mathf.Clamp01(_health.Health / Vitality.Max), armor = _health.Armor / Vitality.PlateArmor;
            Fill(_life, -Bar * 0.5f, Bar, life);
            var tint = life > 0.5f ? new Color(0.88f, 0.92f, 0.86f) : Color.Lerp(new Color(0.95f, 0.15f, 0.1f), new Color(1f, 0.66f, 0.2f), (life - 0.2f) / 0.3f);
            _tint.SetColor("_Color", tint);
            _tint.SetColor("_BaseColor", tint);
            for (int i = 0; i < 2; i++) Fill(_plates[i], i == 0 ? -Bar * 0.5f : Bar * 0.02f, Bar * 0.48f, Mathf.Clamp01(armor - i));
            Fill(_pose, -Bar * 0.5f, Bar, _care ? _care.Share : 0f);
        }
    }
}
