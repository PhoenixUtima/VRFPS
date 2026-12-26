using System;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Player.Hands
{
    /// <summary>
    /// Main gantée visible, enfant du repère de prise (<c>PlayerAvatar.LeftGrip/RightGrip</c>).
    /// Libre : suit la manette, doigts selon les gâchettes. Sur la poignée : collée au <c>GripPoint</c> de l'arme,
    /// pose crosse. Sur le canon : collée au garde-main (point le plus proche de la zone), pose de soutien.
    /// Mêmes règles chez le propriétaire et chez les autres joueurs (flexion reçue par <see cref="HandPoseSync"/>).
    /// Aucun collider : rien ne doit gêner les rayons de tir. Aucune allocation par image.
    /// </summary>
    [DefaultExecutionOrder(200)] // après WeaponRig (100) : l'arme est déjà posée pour cette image
    public class HandVisual : MonoBehaviour
    {
        public HandSide Side;
        public SkinnedMeshRenderer Skin;
        public Transform[] Bones = new Transform[HandSkeleton.BoneCount];

        [Header("Réglages au casque")]
        [Tooltip("Position de la main libre dans le repère de prise (m).")]
        public Vector3 FreeOffset = Vector3.zero;
        [Tooltip("Rotation de la main libre dans le repère de prise (degrés).")]
        public Vector3 FreeEuler = Vector3.zero;
        [Tooltip("Part du rayon de la zone du canon prise comme rayon du garde-main.")]
        public float SupportRadiusFactor = 0.85f;

        public HandPoseMode Mode { get; private set; } = HandPoseMode.Free;
        /// <summary>Avancement de la transition vers la pose actuelle (0 → 1 en <see cref="HandPoseInput.AttachSeconds"/>).</summary>
        public float Transition { get; private set; } = 1f;
        public HandFlex Flex => _flex;

        PlayerLoadoutView _owner;
        HandFlex _flex;
        Vector3 _attachedPos, _fromPos;
        Quaternion _attachedRot = Quaternion.identity, _fromRot = Quaternion.identity;
        readonly float[] _target = new float[HandJoint.Count];
        readonly float[] _from = new float[HandJoint.Count];
        readonly float[] _shown = new float[HandJoint.Count];
        HandSkeleton.Bone[] _defs;

        /// <summary>Construit la main (os + maillage skinné) sous le repère de prise.</summary>
        public static HandVisual Create(Transform gripFrame, HandSide side, Material material = null)
        {
            var go = new GameObject(side == HandSide.Left ? "LeftHandVisual" : "RightHandVisual");
            go.transform.SetParent(gripFrame, false);
            var hv = go.AddComponent<HandVisual>();
            hv.Side = side;
            var defs = HandSkeleton.Get(side);
            for (int i = 0; i < HandSkeleton.BoneCount; i++)
            {
                // Noms uniques dans le prefab (G/D) : la régénération garde les mêmes identifiants (pas de bruit git).
                var t = new GameObject(defs[i].Name + (side == HandSide.Left ? "_G" : "_D")).transform;
                t.SetParent(defs[i].Parent < 0 ? go.transform : hv.Bones[defs[i].Parent], false);
                t.localPosition = defs[i].LocalPos;
                t.localRotation = defs[i].BaseRot;
                hv.Bones[i] = t;
            }
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = GloveMeshBuilder.Get(side);
            smr.bones = hv.Bones;
            smr.rootBone = hv.Bones[HandSkeleton.Palm];
            smr.quality = SkinQuality.Bone1;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(new Vector3(0f, 0f, 0.02f), new Vector3(0.3f, 0.3f, 0.3f));
            if (material) smr.sharedMaterial = material;
            hv.Skin = smr;
            hv.InitPose();
            return hv;
        }

        void Awake()
        {
            if (Skin)
            {
                if (!Skin.sharedMesh) Skin.sharedMesh = GloveMeshBuilder.Get(Side);
                if (!Skin.sharedMaterial) Skin.sharedMaterial = GloveTexture.Fallback();
            }
            _owner = new PlayerLoadoutView(this);
            InitPose();
        }

        void InitPose()
        {
            _defs = HandSkeleton.Get(Side);
            HandPoses.Free(HandFlex.Open, _shown);
            ApplyAngles(_shown);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _flex = HandFlex.Smooth(_flex, _owner.Flex(Side), dt, HandPoseInput.SmoothTime);

            var mode = HandPoseMode.Free;
            var view = _owner.ViewHeldBy(Side, out var grip);
            if (view && view.gameObject.activeInHierarchy)
            {
                if (grip.GripHand == Side && view.GripPoint) mode = HandPoseMode.Crosse;
                else if (grip.BarrelHand == Side && (view.SupportHold || view.BarrelZone is CapsuleCollider)) mode = HandPoseMode.Support;
            }

            var frame = transform.parent;
            if (mode != HandPoseMode.Free && frame)
            {
                var world = mode == HandPoseMode.Crosse ? Slid(CrossePose(view, Side), view)
                    : view.SupportHold // pistolet : poing sous la poignée, fixe par rapport à l'arme
                        ? new Pose(view.SupportHold.position, HandPoseSnap.UnderGrip(view.transform.rotation, Side == HandSide.Right ? 1f : -1f))
                        : SupportPose((CapsuleCollider)view.BarrelZone, frame.position);
                _attachedPos = frame.InverseTransformPoint(world.position);
                _attachedRot = Quaternion.Inverse(frame.rotation) * world.rotation;
            }

            if (mode != Mode)
            {
                // Nouvelle pose : on part de ce qui est affiché (aucun saut), en AttachSeconds.
                _fromPos = transform.localPosition;
                _fromRot = transform.localRotation;
                Array.Copy(_shown, _from, _shown.Length);
                Transition = 0f;
                Mode = mode;
            }
            Transition = HandPoseInput.StepAttach(Transition, true, dt);
            float w = HandPoseInput.Ease(Transition);

            Vector3 pos; Quaternion rot;
            if (mode == HandPoseMode.Free) { pos = FreeOffset; rot = Quaternion.Euler(FreeEuler); }
            else { pos = _attachedPos; rot = _attachedRot; }
            HandPoses.Solve(mode, _flex, _target, mode == HandPoseMode.Crosse ? view.HandFit : null);
            if (mode == HandPoseMode.Crosse && view.Selector && view.Selector.Hold > 0f) HandPoses.ThumbOnSelector(_target, view.HandFit, view.Selector.At, view.Selector.Hold);

            if (w >= 1f)
            {
                transform.localPosition = pos;
                transform.localRotation = rot;
                Array.Copy(_target, _shown, _target.Length);
            }
            else
            {
                transform.localPosition = Vector3.Lerp(_fromPos, pos, w);
                transform.localRotation = Quaternion.Slerp(_fromRot, rot, w);
                HandPoses.Blend(_from, _target, w, _shown);
            }
            ApplyAngles(_shown);
        }

        /// <summary>Le pouce va au sélecteur : la main glisse un peu sur la poignée, comme on le fait pour l'atteindre.</summary>
        Pose Slid(Pose at, WeaponView view)
        {
            var s = view.Selector;
            if (s && s.Hold > 0f) at.position += view.transform.rotation * CrosseFit.SlideFor(view.HandFit, Side, s.At) * s.Hold;
            return at;
        }

        /// <summary>
        /// Pose crosse : main inclinée comme la poignée, centre du poing au point de prise décalé du calage de l'arme
        /// (<see cref="WeaponView.HandFit"/>, en miroir pour la main gauche) : la paume contre le flanc de la poignée.
        /// </summary>
        public static Pose CrossePose(WeaponView view, HandSide side)
        {
            var rot = view.GripPoint.rotation * Quaternion.Euler(HandPoses.CrosseTiltDeg, 0f, 0f);
            return new Pose(view.GripPoint.position + rot * CrosseFit.OffsetFor(view.HandFit, side), rot);
        }

        /// <summary>Pose de soutien : au point de l'axe du garde-main le plus proche de <paramref name="near"/> (la manette).</summary>
        public Pose SupportPose(CapsuleCollider zone, Vector3 near)
        {
            HandPoseSnap.CapsuleAxis(zone.center, zone.direction, zone.height, zone.radius, out var a, out var b);
            var zt = zone.transform;
            var s = zt.lossyScale;
            float radius = zone.radius * Mathf.Max(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)), Mathf.Abs(s.z));
            return HandPoseSnap.Clamp(zt.TransformPoint(a), zt.TransformPoint(b), near, zt.rotation,
                Mathf.Max(0f, radius * SupportRadiusFactor - HandPoses.FistRadius), Side == HandSide.Right ? 1f : -1f);
        }

        /// <summary>Oriente les os d'après des angles de pose (<see cref="HandJoint"/>).</summary>
        public void ApplyAngles(float[] angles)
        {
            _defs ??= HandSkeleton.Get(Side); // captures de l'éditeur : pas d'Awake
            for (int i = 1; i < HandSkeleton.BoneCount; i++)
                if (Bones[i]) Bones[i].localRotation = HandSkeleton.LocalRotation(_defs, i, angles, Side);
        }

        /// <summary>Accès au joueur (prise, arme affichée, flexion synchronisée), résolu une fois.</summary>
        sealed class PlayerLoadoutView
        {
            readonly PlayerLoadout _loadout;
            readonly WeaponRig _rig;
            readonly HandPoseSync _sync;

            public PlayerLoadoutView(Component c)
            {
                _loadout = c.GetComponentInParent<PlayerLoadout>();
                _rig = c.GetComponentInParent<WeaponRig>();
                _sync = c.GetComponentInParent<HandPoseSync>();
            }

            /// <summary>Arme que cette main touche et sa prise (une arme par main).</summary>
            public WeaponView ViewHeldBy(HandSide side, out VRFPS.Net.GripNet grip)
            {
                grip = VRFPS.Net.GripNet.None;
                return _rig ? _rig.ViewHeldBy(side, out grip) : null;
            }
            public HandFlex Flex(HandSide side) => _sync ? _sync.Get(side) : HandFlex.Open;
        }
    }
}
