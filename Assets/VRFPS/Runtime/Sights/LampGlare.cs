using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Sights
{
    /// <summary>
    /// Le joueur d'ici ébloui par la lampe d'un adversaire. L'éblouissement vient d'un coup et passe en une seconde, là où était la lampe. Au casque :
    /// un halo seulement, jamais tout blanc, et la vue ne bouge pas.
    /// </summary>
    [DefaultExecutionOrder(950)] // après les lampes et la vue
    public sealed class LampGlare : MonoBehaviour
    {
        static LampGlare s_one;
        static readonly int Force = Shader.PropertyToID("_Force"), Wash = Shader.PropertyToID("_Wash");

        /// <summary>0 à 1.</summary>
        public static float Now => s_one ? s_one._force : 0f;

        float _force;
        Vector3 _where = Vector3.forward;
        Transform _veil;
        Material _look;

        internal static void Ensure() { if (!s_one && Application.isPlaying) s_one = new GameObject("Éblouissement").AddComponent<LampGlare>(); }

        void OnDestroy() { if (_look) Destroy(_look); if (_veil) Destroy(_veil.GetComponent<MeshFilter>().sharedMesh); }

        void LateUpdate()
        {
            var eye = Camera.main;
            if (!eye) return;
            var me = VRFPS.Net.PlayerAvatar.Local ? VRFPS.Net.PlayerAvatar.Local.GetComponent<Combat.ICombatant>() : null;
            float strong = 0f;
            var from = Vector3.zero;
            if (me != null && me.Alive) strong = SideBeam.InEyes(me, new Pose(eye.transform.position, eye.transform.rotation), out from);
            bool headset = eye.stereoEnabled;
            _force = Mathf.Max(Mathf.MoveTowards(_force, 0f, Time.deltaTime / LampRules.Recover), Mathf.MoveTowards(_force, strong, Time.deltaTime * 9f));
            if (strong > 0.02f) _where = eye.transform.InverseTransformPoint(from).normalized;
            bool on = _force > 0.01f;
            if (on && !_veil) Make();
            if (_veil && _veil.gameObject.activeSelf != on) _veil.gameObject.SetActive(on);
            if (!on) return;
            var way = eye.transform.TransformDirection(_where);
            _veil.SetPositionAndRotation(eye.transform.position + way * 0.6f, Quaternion.LookRotation(way, eye.transform.up));
            _look.SetFloat(Force, _force * (headset ? LampRules.Headset : 1f));
            _look.SetFloat(Wash, headset ? 0f : 1f);
        }

        void Make()
        {
            const float half = 3f;
            var m = new Mesh
            {
                name = "Éblouissement",
                vertices = new[] { new Vector3(-half, -half), new Vector3(half, -half), new Vector3(half, half), new Vector3(-half, half) },
                uv = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), Vector2.one, new Vector2(-1f, 1f) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            _veil = new GameObject("Voile").transform;
            _veil.SetParent(transform, false);
            _veil.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = _veil.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _look = new Material(Resources.Load<Shader>("VRFPS/Dazzle"));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
