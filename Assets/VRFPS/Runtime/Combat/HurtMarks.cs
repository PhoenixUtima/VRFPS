using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Combat
{
    /// <summary>
    /// Taches de sang au bord de la vue du joueur touché, du côté d'où vient le tir : en haut devant, en bas derrière.
    /// Une tache reste où elle est apparue, même si le joueur se tourne : à lui de retenir d'où venait le tir.
    /// </summary>
    public sealed class HurtMarks : MonoBehaviour
    {
        /// <summary>Pleine force puis fondu (s), distance à l'œil (m), écart au centre de la vue au plus (degrés).</summary>
        public const float Hold = 1.2f, Fade = 1.3f, Distance = 0.7f, Wide = 30f, High = 23f;
        /// <summary>Deux tirs venus d'aussi près (degrés) partagent leur tache.</summary>
        const float Same = 25f;
        const int Max = 5;

        struct Mark { public float Angle, Until; public Transform Quad; public Renderer Look; }

        static readonly int Alpha = Shader.PropertyToID("_Alpha"), Seed = Shader.PropertyToID("_Seed");
        readonly Mark[] _marks = new Mark[Max];
        Transform _head;
        Camera _eye;
        Mesh _mesh;
        Material _material;
        MaterialPropertyBlock _block;

        public static HurtMarks Create(Transform head)
        {
            var m = new GameObject("HurtMarks").AddComponent<HurtMarks>();
            m._head = head;
            m.Prepare();
            return m;
        }

        /// <summary>Taches visibles.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                foreach (var m in _marks) if (Time.time < m.Until) n++;
                return n;
            }
        }

        void Prepare()
        {
            _block = new MaterialPropertyBlock();
            _material = new Material(Resources.Load<Shader>("HurtMark")) { name = "HurtMark" };
            _mesh = new Mesh { name = "HurtMark" };
            _mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            _mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            _mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            for (int i = 0; i < Max; i++)
            {
                var go = new GameObject("Tache");
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.34f, 0.17f, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                _marks[i].Quad = go.transform;
                _marks[i].Look = r;
            }
        }

        void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }

        /// <summary>Un tir parti de ce point du monde a touché.</summary>
        public void Add(Vector3 from)
        {
            float angle = HurtSide.Angle(new Pose(_head.position, _head.rotation), from);
            int slot = 0;
            for (int i = 0; i < Max; i++)
            {
                if (Time.time < _marks[i].Until && Mathf.Abs(Mathf.DeltaAngle(angle, _marks[i].Angle)) < Same)
                {
                    _marks[i].Until = Time.time + Hold + Fade; // même tache, ravivée sur place
                    return;
                }
                if (_marks[i].Until < _marks[slot].Until) slot = i; // sinon la plus ancienne
            }
            _marks[slot].Angle = angle;
            _marks[slot].Until = Time.time + Hold + Fade;
        }

        public void Clear()
        {
            for (int i = 0; i < Max; i++) _marks[i].Until = 0f;
        }

        void LateUpdate()
        {
            if (!_head) return;
            transform.SetPositionAndRotation(_head.position, _head.rotation);
            // Au clavier, l'image est plus étroite que dans le casque, et plus encore en visant : la tache reste dedans.
            if (!_eye) _eye = Camera.main;
            float high = High, wide = Wide;
            if (_eye && !_eye.stereoEnabled)
            {
                float half = _eye.fieldOfView * 0.5f;
                high = Mathf.Min(high, half * 0.8f);
                wide = Mathf.Min(wide, Mathf.Atan(Mathf.Tan(half * Mathf.Deg2Rad) * _eye.aspect) * Mathf.Rad2Deg * 0.8f);
            }
            float size = high / High;
            for (int i = 0; i < Max; i++)
            {
                var m = _marks[i];
                float left = m.Until - Time.time;
                bool on = left > 0f;
                if (m.Quad.gameObject.activeSelf != on) m.Quad.gameObject.SetActive(on);
                if (!on) continue;
                var at = HurtSide.Place(m.Angle, wide, high);
                var dir = new Vector3(Mathf.Tan(at.x * Mathf.Deg2Rad), Mathf.Tan(at.y * Mathf.Deg2Rad), 1f) * Distance;
                m.Quad.localPosition = dir;
                m.Quad.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, -m.Angle);
                m.Quad.localScale = new Vector3(0.34f, 0.17f, 1f) * size;
                _block.SetFloat(Alpha, Mathf.Clamp01(left / Fade));
                _block.SetFloat(Seed, i * 7.3f + 1f);
                m.Look.SetPropertyBlock(_block);
            }
        }
    }
}
