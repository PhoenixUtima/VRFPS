using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player.Hands;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>Combattant posé par calcul, arme à deux mains : corps des bots, du décor du menu et des cinématiques.</summary>
    public sealed class FighterPuppet
    {
        public readonly Transform Visual;
        public readonly PlayerBody Body;
        public WeaponView Gun { get; private set; }
        readonly HandVisual _left, _right;
        readonly float[] _angles = new float[HandJoint.Count];
        Transform _support;
        FeetState _feet;

        /// <param name="visual">Porte le <see cref="PlayerBody"/> et les deux gants.</param>
        public FighterPuppet(Transform visual)
        {
            Visual = visual;
            Body = visual.GetComponent<PlayerBody>();
            foreach (var h in visual.GetComponentsInChildren<HandVisual>(true))
            {
                h.enabled = false; // posés ici, pas d'après l'inventaire d'un joueur
                if (h.Side == HandSide.Left) _left = h; else _right = h;
            }
        }

        public void Arm(WeaponView prefab)
        {
            if (Gun) { if (Application.isPlaying) Object.Destroy(Gun.gameObject); else Object.DestroyImmediate(Gun.gameObject); }
            Gun = WeaponDisplay.BuildCopy(prefab, null, default, Visual, true);
            foreach (var c in Gun.GetComponentsInChildren<Collider>(true)) c.enabled = false; // gardés pour la main de soutien
            _support = new GameObject("Support").transform;
            _support.SetParent(Gun.transform, false);
            if (Gun.BarrelZone is CapsuleCollider zone) _support.position = zone.transform.TransformPoint(zone.center);
        }

        /// <summary>Déplacé d'un coup : ses pieds se reposent sous lui.</summary>
        public void Plant() => _feet = default;

        /// <param name="feet">Où il se tient.</param>
        /// <param name="look">Lacet et tangage du regard (degrés).</param>
        /// <param name="armed">0 : arme au repos, 1 : levée vers ce qu'il regarde.</param>
        public void Pose(Vector3 feet, Vector2 look, float armed, float dt)
        {
            var eyes = new Pose(feet + Vector3.up * BodyDims.ReferenceEye, Quaternion.Euler(look.y, look.x, 0f));
            Pose(eyes, Quaternion.Euler(0f, look.x, 0f), armed, dt);
        }

        public void Pose(Pose eyes, Quaternion yaw, float armed, float dt)
        {
            eyes.position += yaw * (Vector3)_feet.Bob; // le corps monte et descend au rythme de ses pas
            PoseGun(eyes, yaw, armed);
            var dims = BodyDims.Reference;
            PoseGlove(_right, HandVisual.CrossePose(Gun, HandSide.Right), HandPoseMode.Crosse);
            PoseGlove(_left, SupportHand(), HandPoseMode.Support);
            var (idealL, idealR) = BodySolver.IdealAnkles(eyes, yaw, BodyDims.ReferenceEye, dims, Vector3.zero);
            _feet = FootPlanter.Update(_feet, idealL, idealR, yaw.eulerAngles.y, dt, dims.Factor);
            Body.Apply(BodySolver.Solve(eyes, yaw, BodyDims.ReferenceEye, dims, PlayerBody.GloveWrist(_left), PlayerBody.GloveWrist(_right),
                Vector3.zero, FeetInput.From(_feet, dims.Factor), _feet.Bob.x * 300f), dims, false, false);
        }

        /// <summary>Arme au repos (canon vers le sol, en travers), ou levée vers ce qu'il regarde.</summary>
        void PoseGun(Pose eyes, Quaternion yaw, float armed)
        {
            var grip = Gun.GripPoint.localPosition;
            var muzzle = Gun.transform.InverseTransformPoint(Gun.Muzzle.position);
            Pose Hold(Vector3 at, Vector3 barrel)
            {
                var rot = yaw * Quaternion.LookRotation(barrel);
                return new Pose(eyes.position + yaw * at - rot * grip, rot);
            }
            var rest = Hold(new Vector3(0.12f, -0.42f, 0.26f), new Vector3(-0.5f, -0.6f, 1f));
            var ready = DesktopAim.Hip(eyes, grip, muzzle, true, eyes.position + eyes.rotation * Vector3.forward * 30f);
            float up = Mathf.SmoothStep(0f, 1f, armed);
            Gun.transform.SetPositionAndRotation(Vector3.Lerp(rest.position, ready.position, up), Quaternion.Slerp(rest.rotation, ready.rotation, up));
        }

        Pose SupportHand()
        {
            if (Gun.SupportHold) return new Pose(Gun.SupportHold.position, HandPoseSnap.UnderGrip(Gun.transform.rotation, -1f));
            if (Gun.BarrelZone is CapsuleCollider zone) return _left.SupportPose(zone, _support.position);
            return new Pose(_support.position, Gun.transform.rotation);
        }

        void PoseGlove(HandVisual glove, Pose pose, HandPoseMode mode)
        {
            glove.transform.SetPositionAndRotation(pose.position, pose.rotation);
            HandPoses.Solve(mode, new HandFlex(1f, 1f, 1f), _angles, mode == HandPoseMode.Crosse ? Gun.HandFit : null);
            glove.ApplyAngles(_angles);
        }
    }
}
