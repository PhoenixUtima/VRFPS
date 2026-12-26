using System.Collections.Generic;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Lampe ou laser fixé sur une arme, allumé ou non ; chaque machine le calcule d'après l'état partagé de l'arme. Il suit le canon : le point
    /// rouge tombe là où l'arme pointe vraiment, bouge avec elle, et tout le monde le voit. Une lampe braquée sur un bot la lui fait voir de plus loin.
    /// </summary>
    [DefaultExecutionOrder(900)] // l'arme est à sa place pour cette image
    public sealed class SideBeam : MonoBehaviour
    {
        /// <summary>Verre éclairé, montré quand c'est allumé.</summary>
        public Renderer Glow;
        /// <summary>Lampe seulement.</summary>
        public Light Lamp;
        /// <summary>Laser seulement : matière du point.</summary>
        public Material Dot;

        /// <summary>Portée de la lampe et du laser (m) ; demi-angles où un bot les voit braqués sur lui (degrés).</summary>
        public const float LampReach = 45f, LaserReach = 150f, LampAngle = 20f, LaserAngle = 5f;
        /// <summary>De combien il voit alors son porteur de plus loin.</summary>
        public const float LampSeen = 1.6f, LaserSeen = 1.25f;

        static readonly List<SideBeam> s_lit = new List<SideBeam>();
        Transform _muzzle, _spot;
        ICombatant _holder;

        public bool Lit { get; private set; }
        /// <summary>Où tombe le point du laser ; null : éteint, ou rien à portée.</summary>
        public Vector3? Point { get; private set; }

        /// <summary>Règle l'accessoire de cette arme ; à rappeler quand son état change.</summary>
        public static void Set(WeaponView view, bool lit, ICombatant holder)
        {
            if (!view || !view.Side || !view.Side.TryGetComponent(out SideBeam beam)) return;
            beam._muzzle = view.Muzzle;
            beam._holder = holder;
            if (beam.Lit == lit) return;
            beam.Lit = lit;
            beam.enabled = lit;
            if (lit) s_lit.Add(beam); else beam.Out();
        }

        void Out()
        {
            s_lit.Remove(this);
            Lit = false;
            Point = null;
            if (Glow) Glow.enabled = false;
            if (Lamp) Lamp.enabled = false;
            if (_spot) _spot.gameObject.SetActive(false);
        }

        void OnDisable() => Out();
        void OnDestroy() { if (_spot) Destroy(_spot.gameObject); }

        /// <summary>De combien ce porteur se voit de plus loin depuis ces yeux : sa lampe ou son laser est braqué dessus. 1 : non.</summary>
        public static float Seen(ICombatant holder, Vector3 eyes)
        {
            float most = 1f;
            foreach (var b in s_lit)
            {
                if (!b || !b._muzzle || b._holder == null || !ReferenceEquals(b._holder, holder)) continue;
                float off = Vector3.Angle(b._muzzle.forward, eyes - b._muzzle.position);
                if (off < (b.Lamp ? LampAngle : LaserAngle)) most = Mathf.Max(most, b.Lamp ? LampSeen : LaserSeen);
            }
            return most;
        }

        void LateUpdate()
        {
            var eye = Camera.main;
            Aim(eye ? eye.transform : null);
        }

        /// <summary>Place le faisceau et le point pour cette image, vus de ces yeux.</summary>
        public void Aim(Transform eye)
        {
            if (!Lit || !_muzzle) return;
            if (Glow) Glow.enabled = true;
            var from = Glow ? Glow.transform.position : transform.position;
            var way = _muzzle.forward;
            float max = Lamp ? LampReach : LaserReach;
            bool wall = Ballistics.Scenery(from, way, max, out var hit);
            float far = wall ? hit.distance : max;
            if (Lamp)
            {
                Lamp.enabled = true;
                // La lumière part juste devant la bouche : trop près du canon, elle le brûlerait.
                float ahead = Mathf.Clamp(Vector3.Dot(_muzzle.position - from, way) + 0.03f, 0f, Mathf.Max(0f, far - 0.15f));
                Lamp.transform.SetPositionAndRotation(from + way * ahead, _muzzle.rotation);
                Lamp.range = Mathf.Min(LampReach, far - ahead + 3f); // pas d'ombres : elle n'éclaire pas la pièce d'à côté
                return;
            }
            var normal = hit.normal;
            foreach (var c in Ballistics.Combatants) // un corps arrête le point ; pas celui de son porteur
                if (!ReferenceEquals(c, _holder) && c.Alive && BodyHit.Ray(from, way, c.Eyes, c.FeetY, far, out float d, out _, c.Aside, c.Lying)) { far = d; wall = true; normal = -way; }
            Point = wall ? from + way * far : (Vector3?)null;
            if (!Dot) return;
            if (!_spot) _spot = MakeSpot();
            _spot.gameObject.SetActive(wall);
            if (!wall) return;
            float seen = eye ? Vector3.Distance(eye.position, Point.Value) : far;
            _spot.SetPositionAndRotation(Point.Value + normal * 0.004f, Quaternion.LookRotation(-normal));
            _spot.localScale = Vector3.one * (0.012f + seen * 0.0055f); // un point de loin, jamais une tache de près
        }

        Transform MakeSpot()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Point du laser";
            if (Application.isPlaying) Destroy(go.GetComponent<Collider>()); else DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Dot;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }
    }
}
