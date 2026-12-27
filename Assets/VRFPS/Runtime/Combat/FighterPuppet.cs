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
        readonly WeaponWeight _weight = new WeaponWeight();
        UnityEngine.Pose _eyes = UnityEngine.Pose.identity;
        Quaternion _yaw = Quaternion.identity;
        float _armed;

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

        /// <summary>Pieds plantés, pour le bruit des pas.</summary>
        public FeetState Feet => _feet;
        /// <summary>Mal en point : il boite.</summary>
        public bool Hurt { get; set; }
        /// <summary>Accroupi ou couché : yeux plus bas de tant (m), et corps allongé.</summary>
        public float Low { get; set; }
        public Lying Lying { get; set; }

        /// <summary>Déplacé d'un coup : ses pieds se reposent sous lui.</summary>
        public void Plant()
        {
            _feet = default;
            _weight.Rest();
        }

        /// <summary>Il tire par là : le canon y pointe à l'instant du coup, puis revient dans l'axe de son regard.</summary>
        public void PointAt(Vector3 direction)
        {
            _weight.PointAt(_eyes, direction);
            PoseGun(_eyes, _yaw, _armed);
        }

        /// <param name="feet">Où il se tient.</param>
        /// <param name="look">Lacet et tangage du regard (degrés).</param>
        /// <param name="armed">0 : arme au repos, 1 : levée vers ce qu'il regarde.</param>
        public void Pose(Vector3 feet, Vector2 look, float armed, float dt)
        {
            var eyes = new Pose(feet + Vector3.up * (BodyDims.ReferenceEye - Low), Quaternion.Euler(look.y, look.x, 0f));
            Pose(eyes, Quaternion.Euler(0f, look.x, 0f), armed, dt);
        }

        public void Pose(Pose eyes, Quaternion yaw, float armed, float dt)
        {
            eyes.position += yaw * (Vector3)_feet.Bob; // le corps monte et descend au rythme de ses pas
            var look = eyes.rotation.eulerAngles;
            _weight.Step(new Vector2(look.y, -Mathf.DeltaAngle(0f, look.x)), _feet.Velocity, _feet.Bob, Gun.Id, false, dt);
            if (armed >= 1f && _armed < 1f) _weight.Seat(Gun.Id);
            (_eyes, _yaw, _armed) = (eyes, yaw, armed);
            PoseGun(eyes, yaw, armed);
            var dims = BodyDims.Reference;
            // L'arme est à l'épaule : la tête descend dessus, le corps se cale derrière la crosse.
            bool longGun = WeaponCatalog.Get(Gun.Id).LongGun;
            float cheek = CheekWeld.Head(armed), tall = BodyDims.ReferenceEye - Low;
            var lean = CheekWeld.Eye(longGun, true) * cheek;
            eyes = new Pose(eyes.position + yaw * lean, eyes.rotation * Quaternion.Euler(0f, 0f, longGun ? -CheekWeld.Roll * cheek : 0f));
            tall += lean.y;
            var seat = PlayerBody.Stock(Gun, HandSide.Right) is StockInput stock
                ? BodySolver.SeatStock(eyes, yaw, tall, dims, Vector3.zero, stock, CheekWeld.Gun(armed), lean.x) : default;
            PoseGlove(_right, HandVisual.CrossePose(Gun, HandSide.Right), HandPoseMode.Crosse);
            PoseGlove(_left, SupportHand(), HandPoseMode.Support);
            var (idealL, idealR) = BodySolver.IdealAnkles(eyes, yaw, tall, dims, Vector3.zero, lean.x);
            _feet = FootPlanter.Update(_feet, idealL, idealR, yaw.eulerAngles.y, dt, dims.Factor, 1f, Hurt, Ballistics.Floor, WeaponWeight.Load(Gun.Id));
            Body.Apply(BodySolver.Solve(eyes, yaw, tall, dims, PlayerBody.GloveWrist(_left), PlayerBody.GloveWrist(_right),
                Vector3.zero, FeetInput.From(_feet, dims.Factor), 0f, lean.x, Lying, seat, BodySolver.ElbowsUp(eyes.rotation, CheekWeld.Gun(armed))), dims, false, false);
        }

        /// <summary>Arme au repos (canon vers le sol, en travers), ou épaulée, l'œil derrière la mire.</summary>
        void PoseGun(Pose eyes, Quaternion yaw, float armed)
        {
            var grip = Gun.GripPoint.localPosition;
            Pose Hold(Vector3 at, Vector3 barrel)
            {
                var rot = yaw * Quaternion.LookRotation(barrel);
                return new Pose(eyes.position + yaw * at - rot * grip, rot);
            }
            float load = WeaponWeight.Load(Gun.Id); // lourde : tenue plus bas et plus près du ventre
            var rest = Hold(new Vector3(0.12f, -0.42f - 0.06f * load, 0.26f - 0.03f * load), new Vector3(-0.5f, -0.6f - 0.12f * load, 1f));
            var sight = (Gun.RailStart ? Gun.transform.InverseTransformPoint(Gun.RailStart.position) : Vector3.zero) + Vector3.up * WeaponRig.IronSightHeight;
            bool longGun = WeaponCatalog.Get(Gun.Id).LongGun;
            eyes.position += yaw * CheekWeld.Eye(longGun, true);
            var ready = _weight.Apply(eyes, DesktopAim.Sights(eyes, sight, Vector3.forward,
                DesktopAim.SightDistance(Optic.None, longGun, sight, grip)), true);
            float up = CheekWeld.Gun(armed);
            var at = WeaponWeight.Shouldering(eyes, new Pose(Vector3.Lerp(rest.position, ready.position, up), Quaternion.Slerp(rest.rotation, ready.rotation, up)), grip, true, up);
            Gun.transform.SetPositionAndRotation(at.position, at.rotation);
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
