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
        /// <summary>Lumière là où elle éclaire, et autour d'elle ; −1 : pas encore mesurée.</summary>
        float _level = -1f, _around = -1f, _wantLevel, _wantAround, _nextLevel;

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
            if (lit) { s_lit.Add(beam); beam._level = beam._around = -1f; if (beam.Lamp) LampGlare.Ensure(); } else beam.Out();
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
                if (off < (b.Lamp ? LampAngle : LaserAngle)) most = Mathf.Max(most, b.Lamp ? Mathf.Lerp(LampSeen, 1f, b._around) : LaserSeen); // en plein soleil, une lampe ne se remarque plus
            }
            return most;
        }

        /// <summary>De combien la lampe d'un adversaire éblouit ces yeux, 0 à 1, et d'où elle vient.</summary>
        public static float InEyes(ICombatant whose, Pose eyes, out Vector3 from)
        {
            float most = 0f;
            from = Vector3.zero;
            if (!Ballistics.CombatOn) return 0f;
            foreach (var b in s_lit)
            {
                if (!b || !b.Lamp || !b.Lamp.enabled || b._holder == null || ReferenceEquals(b._holder, whose) || !b._holder.Alive || !Ballistics.Enemies(b._holder, whose)) continue;
                var at = b.Lamp.transform.position;
                var to = eyes.position - at;
                float far = to.magnitude;
                float strong = LampRules.Dazzle(Vector3.Angle(b.Lamp.transform.forward, to), Vector3.Angle(eyes.rotation * Vector3.forward, -to), far, Mathf.Max(0f, b._around));
                if (strong <= most || SmokeCloud.Hides(at, eyes.position) || !Ballistics.Clear(at, eyes.position)) continue;
                most = strong;
                from = at;
            }
            return most;
        }

        /// <summary>Mesure la lumière quelques fois par seconde et y glisse : pas de saut en passant une porte.</summary>
        void Measure(Vector3 lit, Vector3 normal, Vector3 here)
        {
            if (Time.time >= _nextLevel || _level < 0f)
            {
                _nextLevel = Time.time + 0.12f;
                _wantLevel = LightLevel.At(lit, normal);
                _wantAround = LightLevel.At(here, Vector3.zero);
            }
            float k = _level < 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 5f);
            _level = Mathf.Lerp(Mathf.Max(0f, _level), _wantLevel, k);
            _around = Mathf.Lerp(Mathf.Max(0f, _around), _wantAround, k);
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
                Measure(from + way * far, wall ? hit.normal : Vector3.zero, from + way * 0.3f);
                Lamp.intensity = LampRules.Power(_level);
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
