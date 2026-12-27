using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player.Hands;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>
    /// Corps d'un joueur ou d'un bot qui vient d'être mis hors combat : copie de ce qu'on voyait de lui (corps, gants, équipement), articulée,
    /// qui s'écroule dans le sens de la balle ; l'arme tenue tombe à part. Propre à chaque machine : rien n'est partagé.
    /// </summary>
    public sealed class FallenBody : MonoBehaviour
    {
        /// <summary>« Ignore Raycast » : ni les balles ni les mains ne le rencontrent.</summary>
        const int Layer = 2;
        /// <summary>Élan donné au buste par la balle (m/s).</summary>
        const float Push = 2.3f;
        /// <summary>Un corps retient un peu sa chute : pesanteur allégée d'autant, le temps de s'écrouler (s).</summary>
        const float Hold = 0.5f, HoldSeconds = 1.3f;

        /// <summary>Sa propre chute se voit au ralenti (le jeu, lui, continue) : vitesses multipliées d'autant.</summary>
        const float OwnSlow = 0.62f;

        readonly List<Rigidbody> _bones = new List<Rigidbody>();
        readonly List<Collider> _colliders = new List<Collider>();
        readonly List<Object> _owned = new List<Object>();
        MaterialPropertyBlock _block;
        Rigidbody _pelvis;
        Vector3 _way;
        float _fallsAt, _spin, _force, _slow = 1f;
        bool _landed;

        public Rigidbody Torso { get; private set; }
        public Rigidbody Head { get; private set; }
        public IReadOnlyList<Rigidbody> Bones => _bones;
        /// <summary>Genoux et coudes (essais).</summary>
        public IReadOnlyList<HingeJoint> Hinges => _hinges;
        readonly List<HingeJoint> _hinges = new List<HingeJoint>();

        /// <param name="player">Corps du joueur ou du bot, encore affiché.</param>
        /// <param name="held">Ses armes en main : elles tombent à part.</param>
        /// <param name="from">D'où est parti le tir.</param>
        /// <param name="wait">Reste debout tant de secondes : celui qui tombe voit ainsi toute sa chute.</param>
        public static FallenBody Create(PlayerBody player, IEnumerable<WeaponView> held, Vector3 from, float wait)
        {
            var f = new GameObject("FallenBody").AddComponent<FallenBody>();
            f.Build(player, held, from);
            f._fallsAt = Time.time + wait;
            if (wait > 0f) f._slow = OwnSlow;
            return f;
        }

        /// <summary>Copie qui rejoue un passage et ne tombe jamais (<see cref="DeathTape"/>).</summary>
        public static FallenBody Ghost(PlayerBody player, IEnumerable<WeaponView> held)
        {
            var f = new GameObject("Copie").AddComponent<FallenBody>();
            f.Build(player, held, player.Pose.Torso.position + Vector3.forward);
            f._fallsAt = float.PositiveInfinity;
            foreach (var c in f._colliders) c.enabled = false;
            return f;
        }

        /// <summary>Attend l'ordre de tomber (<see cref="Drop"/>), et prend d'ici là les postures qu'on lui donne.</summary>
        /// <param name="drops">Son arme est déjà au sol pour de vrai : la copie disparaît au moment de tomber.</param>
        public void Await(bool drops) { _fallsAt = float.PositiveInfinity; _dropsGuns = drops; }

        /// <summary>Pas encore montré : on voit par sa propre caméra, qui est au milieu de lui.</summary>
        public void Unseen(bool on) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = on; }

        public void Drop()
        {
            if (!float.IsPositiveInfinity(_fallsAt)) return;
            _fallsAt = Time.time;
            foreach (var b in _bones) b.interpolation = RigidbodyInterpolation.Interpolate;
            if (!_dropsGuns) return;
            foreach (var g in _guns)
                if (g) { _bones.Remove(g); foreach (var c in g.GetComponents<Collider>()) _colliders.Remove(c); Destroy(g.gameObject); }
        }

        bool _dropsGuns;
        readonly Rigidbody[] _guns = new Rigidbody[2], _uppers = new Rigidbody[2], _fores = new Rigidbody[2], _thighs = new Rigidbody[2], _shins = new Rigidbody[2];

        /// <summary>Posture entre deux images d'un passage ; les armes : gauche, droite.</summary>
        public void Take(in BodyPose a, in BodyPose b, Pose leftA, Pose leftB, Pose rightA, Pose rightB, float k)
        {
            void Set(Rigidbody bone, Vector3 p, Vector3 q, Quaternion r, Quaternion s)
            {
                if (!bone) return;
                if (bone.interpolation != RigidbodyInterpolation.None) bone.interpolation = RigidbodyInterpolation.None;
                bone.transform.SetPositionAndRotation(Vector3.Lerp(p, q, k), Quaternion.Slerp(r, s, k));
            }
            Set(_pelvis, a.Pelvis.position, b.Pelvis.position, a.Pelvis.rotation, b.Pelvis.rotation);
            Set(Torso, a.Torso.position, b.Torso.position, a.Torso.rotation, b.Torso.rotation);
            Set(Head, a.Head.position, b.Head.position, a.Head.rotation, b.Head.rotation);
            foreach (var side in BothHands.Sides)
            {
                int i = (int)side;
                ArmPose m = a.Arm(side), n = b.Arm(side);
                Set(_uppers[i], m.Shoulder, n.Shoulder, m.Upper, n.Upper);
                Set(_fores[i], m.Elbow, n.Elbow, m.Lower, n.Lower);
                LegPose u = a.Leg(side), v = b.Leg(side);
                Set(_thighs[i], u.Hip, v.Hip, u.Upper, v.Upper);
                Set(_shins[i], u.Knee, v.Knee, u.Lower, v.Lower);
            }
            void Gun(Rigidbody gun, Pose p, Pose q)
            {
                if (!gun) return;
                bool had = p.rotation != default && q.rotation != default; // pas encore en main à cet instant
                if (gun.gameObject.activeSelf != had) gun.gameObject.SetActive(had);
                if (had) Set(gun, p.position, q.position, p.rotation, q.rotation);
            }
            Gun(_guns[0], leftA, leftB);
            Gun(_guns[1], rightA, rightB);
        }

        /// <summary>Le corps est là : celui qui se relève ici, c'est lui.</summary>
        public bool Near(Vector3 feet) => Torso && Vector3.ProjectOnPlane(Torso.position - feet, Vector3.up).sqrMagnitude < 9f && Mathf.Abs(Torso.position.y - feet.y) < 2f;

        void OnDestroy()
        {
            foreach (var o in _owned) Destroy(o);
        }

        void Build(PlayerBody player, IEnumerable<WeaponView> held, Vector3 from)
        {
            _block = new MaterialPropertyBlock();
            var pose = player.Pose;
            var d = player.Dims;
            float s = d.Factor;
            _floor = pose.FloorY;

            var pelvis = _pelvis = Bone("Pelvis", pose.Pelvis, 12f);
            Box(pelvis, new Vector3(0f, -d.PelvisHeight / 2f, 0f), new Vector3(d.PelvisWidth * 0.85f, d.PelvisHeight, d.PelvisDepth * 0.85f));
            Torso = Bone("Torso", pose.Torso, 26f);
            Box(Torso, new Vector3(0f, -d.TorsoLength / 2f, 0f), new Vector3(d.TorsoWidth * 0.85f, d.TorsoLength * 0.95f, d.TorsoDepth));
            Head = Bone("Head", pose.Head, 5f);
            Ball(Head, new Vector3(0f, 0.01f, -0.07f) * s, 0.12f * s);
            Socket(Torso, pelvis, pose.Pelvis.position, 12f, 22f);
            Socket(Head, Torso, pose.Torso.position, 30f, 32f);

            var limbs = new Dictionary<PlayerBody.Part, Rigidbody>
            {
                [PlayerBody.Part.Pelvis] = pelvis,
                [PlayerBody.Part.Torso] = Torso, [PlayerBody.Part.Backpack] = Torso,
                [PlayerBody.Part.Head] = Head, [PlayerBody.Part.Helmet] = Head, [PlayerBody.Part.Neck] = Head,
            };
            var forearms = new Rigidbody[2];
            foreach (var side in BothHands.Sides)
            {
                bool left = side == HandSide.Left;
                var arm = pose.Arm(side);
                var upper = Bone("UpperArm" + side, new Pose(arm.Shoulder, arm.Upper), 2.5f);
                var fore = Bone("Forearm" + side, new Pose(arm.Elbow, arm.Lower), 2f);
                Rod(upper, d.UpperArm, 0.05f * s);
                Rod(fore, d.Forearm + 0.08f * s, 0.042f * s);
                Socket(upper, Torso, arm.Shoulder, 35f, 75f);
                Hinge(fore, upper, arm.Elbow, 140f);
                forearms[(int)side] = fore;
                (_uppers[(int)side], _fores[(int)side]) = (upper, fore);
                limbs[left ? PlayerBody.Part.UpperArmL : PlayerBody.Part.UpperArmR] = upper;
                limbs[left ? PlayerBody.Part.ForearmL : PlayerBody.Part.ForearmR] = fore;

                var leg = pose.Leg(side);
                var thigh = Bone("Thigh" + side, new Pose(leg.Hip, leg.Upper), 8f);
                var shin = Bone("Shin" + side, new Pose(leg.Knee, leg.Lower), 4.5f);
                Rod(thigh, d.Thigh, 0.072f * s);
                Rod(shin, d.Shin, 0.055f * s);
                var foot = shin.gameObject.AddComponent<SphereCollider>(); // la botte tient à la jambe
                foot.center = shin.transform.InverseTransformPoint(leg.Ankle + leg.Foot * new Vector3(0f, -0.03f, 0.07f) * s);
                foot.radius = 0.055f * s;
                _colliders.Add(foot);
                Socket(thigh, pelvis, leg.Hip, 20f, 50f);
                Hinge(shin, thigh, leg.Knee, 135f);
                (_thighs[(int)side], _shins[(int)side]) = (thigh, shin);
                limbs[left ? PlayerBody.Part.ThighL : PlayerBody.Part.ThighR] = thigh;
                limbs[left ? PlayerBody.Part.ShinL : PlayerBody.Part.ShinR] = shin;
                limbs[left ? PlayerBody.Part.BootL : PlayerBody.Part.BootR] = shin;
            }

            Dress(player, held, limbs, forearms);
            Settle();

            // La balle pousse le haut du corps ; les genoux cèdent tout seuls.
            var way = Vector3.ProjectOnPlane(pose.Torso.position - from, Vector3.up);
            _way = way.sqrMagnitude > 1e-4f ? way.normalized : -(pose.Torso.rotation * Vector3.forward);
            // Jamais deux fois la même chute : il s'affaisse, part en arrière, ou tourne sur lui-même.
            float kind = Random.value;
            _force = kind < 0.35f ? 0.55f : kind < 0.75f ? 1.35f : 0.95f;
            _spin = Random.Range(1f, kind >= 0.75f ? 5f : 2f) * (Random.value < 0.5f ? -1f : 1f);
            foreach (var b in _bones) b.isKinematic = true;
        }

        Vector3 _lies, _pulledTo;
        bool _placed;
        float _pulledUntil;

        /// <summary>Où l'hôte dit qu'il est couché : si cela change, on le traîne, et le corps suit par le buste.</summary>
        public void Lies(Vector3 at)
        {
            if (!_placed) { _placed = true; _lies = at; return; }
            if ((at - _lies).sqrMagnitude < 0.0004f) return;
            _lies = _pulledTo = at;
            _pulledUntil = Time.time + 1.5f;
        }

        void Trail()
        {
            if (Time.time > _pulledUntil || Torso.isKinematic) return;
            var to = _pulledTo + Vector3.up * 0.34f - Torso.position;
            if (Vector3.ProjectOnPlane(to, Vector3.up).magnitude < 0.12f) return;
            Torso.linearVelocity = Vector3.ClampMagnitude(to * 7f, 2.6f);
        }

        void FixedUpdate()
        {
            float since = Time.time - _fallsAt;
            if (since < 0f) return;
            if (since > 0.5f) Trail();
            if (Torso.isKinematic)
            {
                foreach (var b in _bones) b.isKinematic = false;
                VRFPS.Fx.FxManager.Ensure().BodyHit(Torso.position + Vector3.down * 0.15f, _way);
                float push = Push * _force * _slow;
                Torso.linearVelocity = Head.linearVelocity = _way * push + Vector3.up * (0.35f * push);
                _pelvis.linearVelocity = _way * (push * 0.45f);
                Torso.angularVelocity = Vector3.up * (_spin * _slow);
                foreach (var b in _bones) // les bras s'ouvrent
                    if (b.name.StartsWith("Forearm") || b.name.StartsWith("UpperArm"))
                        b.linearVelocity = Torso.linearVelocity + (Vector3.up * 1.3f + Random.insideUnitSphere) * (1.1f * _slow);
            }
            if (!_landed && since > 0.2f && Torso.position.y - _floor < 0.42f) Land();
            if (since > HoldSeconds / _slow) return;
            float hold = 1f - (1f - Hold) * _slow * _slow; // au ralenti, tout tombe moins vite d'autant
            foreach (var b in _bones) b.AddForce(Physics.gravity * -hold, ForceMode.Acceleration);
        }

        float _floor;

        /// <summary>Le corps touche le sol : poussière et bruit sourd.</summary>
        void Land()
        {
            _landed = true;
            var at = new Vector3(Torso.position.x, _floor, Torso.position.z);
            VRFPS.Fx.FxManager.Ensure().TargetDust(at, true);
            Audio.Sfx.Play(Audio.SoundId.TargetFall, at, 0.7f);
        }

        // ---------- Os et articulations ----------

        Rigidbody Bone(string name, Pose at, float mass)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at.position, at.rotation);
            var b = go.AddComponent<Rigidbody>();
            b.mass = mass;
            b.angularDamping = 2.5f;
            b.linearDamping = 0.05f;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            b.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            b.solverIterations = 16;
            b.solverVelocityIterations = 4;
            b.maxDepenetrationVelocity = 1.5f;
            _bones.Add(b);
            return b;
        }

        void Box(Rigidbody bone, Vector3 center, Vector3 size)
        {
            var c = bone.gameObject.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            _colliders.Add(c);
        }

        void Ball(Rigidbody bone, Vector3 center, float radius)
        {
            var c = bone.gameObject.AddComponent<SphereCollider>();
            c.center = center;
            c.radius = radius;
            _colliders.Add(c);
        }

        /// <summary>Membre le long de −y.</summary>
        void Rod(Rigidbody bone, float length, float radius)
        {
            var c = bone.gameObject.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.center = new Vector3(0f, -length / 2f, 0f);
            c.height = length;
            c.radius = radius;
            _colliders.Add(c);
        }

        static void Attach(Joint j, Rigidbody to, Vector3 at)
        {
            j.connectedBody = to;
            j.anchor = j.transform.InverseTransformPoint(at);
            j.enablePreprocessing = false;
            j.enableCollision = false;
        }

        /// <summary>Rotule : torsion et balancement au plus (degrés).</summary>
        static void Socket(Rigidbody bone, Rigidbody to, Vector3 at, float twist, float swing)
        {
            var j = bone.gameObject.AddComponent<CharacterJoint>();
            j.axis = Vector3.up;
            j.swingAxis = Vector3.right;
            Attach(j, to, at);
            j.lowTwistLimit = new SoftJointLimit { limit = -twist };
            j.highTwistLimit = new SoftJointLimit { limit = twist };
            j.swing1Limit = new SoftJointLimit { limit = swing };
            j.swing2Limit = new SoftJointLimit { limit = swing };
            j.enableProjection = true;
        }

        /// <summary>Genou ou coude : plie dans le sens où il plie déjà, jamais à l'envers.</summary>
        void Hinge(Rigidbody bone, Rigidbody to, Vector3 at, float most)
        {
            var upper = to.transform.rotation * Vector3.down;
            var lower = bone.transform.rotation * Vector3.down;
            var axis = Vector3.Cross(upper, lower);
            axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : bone.transform.right;
            float bent = Vector3.Angle(upper, lower);
            var j = bone.gameObject.AddComponent<HingeJoint>();
            j.axis = bone.transform.InverseTransformDirection(axis);
            Attach(j, to, at);
            j.useLimits = true;
            j.limits = new JointLimits { min = Mathf.Min(0f, 3f - bent), max = Mathf.Max(5f, most - bent) };
            _hinges.Add(j);
        }

        /// <summary>Ce qui se touche déjà debout ne se repousse pas : sinon le corps éclaterait au premier instant.</summary>
        void Settle()
        {
            for (int i = 0; i < _colliders.Count; i++)
                for (int k = 0; k < i; k++)
                {
                    Collider a = _colliders[i], b = _colliders[k];
                    if (a.attachedRigidbody == b.attachedRigidbody
                        || Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out _))
                        Physics.IgnoreCollision(a, b);
                }
            foreach (var walker in FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var c in _colliders) Physics.IgnoreCollision(walker, c);
        }

        // ---------- Apparence ----------

        void Dress(PlayerBody player, IEnumerable<WeaponView> held, Dictionary<PlayerBody.Part, Rigidbody> limbs, Rigidbody[] forearms)
        {
            var done = new HashSet<Renderer>();
            Skin(player, limbs, done);
            foreach (var part in limbs)
            {
                var r = player.RendererOf(part.Key);
                if (!done.Add(r) && r is SkinnedMeshRenderer) continue; // déjà habillé d'un seul tenant
                bool worn = part.Key == PlayerBody.Part.Helmet || r.gameObject.activeInHierarchy;
                if (worn) Copy(r, part.Value); // même la tête, que le joueur ne voit pas d'ordinaire sur lui
            }
            var guns = new Dictionary<WeaponView, Rigidbody>();
            int hand = 0;
            foreach (var v in held)
            {
                if (v && v.gameObject.activeInHierarchy && !guns.ContainsKey(v))
                {
                    guns[v] = Weapon(v);
                    if (hand < 2) _guns[hand] = guns[v];
                }
                hand++;
            }
            foreach (var r in player.GetComponentsInChildren<Renderer>())
            {
                if (done.Contains(r) || !r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                var view = r.GetComponentInParent<WeaponView>();
                if (view && guns.TryGetValue(view, out var gun)) { Copy(r, gun); continue; }
                var glove = r.GetComponentInParent<HandVisual>();
                Copy(r, glove ? forearms[(int)glove.Side] : Nearest(r.bounds.center));
            }
        }

        /// <summary>Corps et tête articulés : la même peau, tirée par les os qui tombent.</summary>
        void Skin(PlayerBody player, Dictionary<PlayerBody.Part, Rigidbody> limbs, HashSet<Renderer> done)
        {
            if (!player.BodySkin) return;
            var bones = new Transform[PlayerBody.SkinParts.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var part = PlayerBody.SkinParts[i];
                var from = player.Segment(part);
                var to = bones[i] = new GameObject(part.ToString()).transform;
                to.SetPositionAndRotation(from.position, from.rotation);
                to.localScale = from.lossyScale;
                to.SetParent(limbs[part].transform, true);
            }
            foreach (var source in new[] { player.BodySkin, player.HeadSkin })
            {
                done.Add(source);
                var r = new GameObject(source.name) { layer = Layer }.AddComponent<SkinnedMeshRenderer>();
                r.transform.SetParent(transform, false);
                r.sharedMesh = source.sharedMesh;
                r.sharedMaterials = source.sharedMaterials;
                r.bones = bones;
                r.rootBone = Torso.transform;
                r.localBounds = source.localBounds;
                r.quality = source.quality;
                r.lightProbeUsage = source.lightProbeUsage;
                Paint(source, r);
            }
        }

        Rigidbody Weapon(WeaponView view)
        {
            var b = Bone("Weapon", new Pose(view.transform.position, view.transform.rotation), 3.5f);
            var all = new Bounds();
            bool any = false;
            foreach (var f in view.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<MeshRenderer>();
                if (!f.sharedMesh || !r || !r.enabled) continue;
                var m = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    var p = b.transform.InverseTransformPoint(f.transform.TransformPoint(corner));
                    if (any) all.Encapsulate(p); else { all = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            Box(b, all.center, any ? Vector3.Max(all.size * 0.85f, Vector3.one * 0.03f) : Vector3.one * 0.1f);
            return b;
        }

        /// <summary>Os le plus proche (plastron, étui, armes du dos, chargeurs).</summary>
        Rigidbody Nearest(Vector3 at)
        {
            Rigidbody best = Torso;
            float least = float.PositiveInfinity;
            foreach (var c in _colliders)
            {
                float d = (c.ClosestPoint(at) - at).sqrMagnitude;
                if (d >= least || c.attachedRigidbody.name == "Weapon") continue;
                least = d;
                best = c.attachedRigidbody;
            }
            return best;
        }

        void Copy(Renderer source, Rigidbody bone)
        {
            Mesh mesh = null;
            if (source is SkinnedMeshRenderer skin)
            {
                mesh = new Mesh { name = "FallenBody" };
                skin.BakeMesh(mesh, true);
                _owned.Add(mesh);
            }
            else if (source is MeshRenderer && !source.GetComponent<TMP_Text>() && source.TryGetComponent<MeshFilter>(out var filter)) mesh = filter.sharedMesh;
            if (!mesh) return;
            var go = new GameObject(source.name) { layer = Layer };
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            go.transform.localScale = source.transform.lossyScale;
            go.transform.SetParent(bone.transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = source.sharedMaterials;
            r.lightProbeUsage = source.lightProbeUsage;
            Paint(source, r);
        }

        /// <summary>Couleur de la tenue, chaleur pour la lunette thermique.</summary>
        void Paint(Renderer source, Renderer r)
        {
            if (!source.HasPropertyBlock()) return;
            source.GetPropertyBlock(_block);
            if (!_block.isEmpty) r.SetPropertyBlock(_block);
            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                source.GetPropertyBlock(_block, i);
                if (!_block.isEmpty) r.SetPropertyBlock(_block, i);
            }
        }
    }
}
