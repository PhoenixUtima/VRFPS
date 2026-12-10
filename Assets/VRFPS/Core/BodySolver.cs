using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Un bras posé : épaule, coude, poignet atteint ; rotations des segments (origine en haut, −y vers le bas, +z côté intérieur du pli).</summary>
    public struct ArmPose
    {
        public Vector3 Shoulder, Elbow, Wrist;
        public Quaternion Upper, Lower;
        /// <summary>Étirement du bras (1 sans étirement, au plus <see cref="TwoBoneIK.MaxStretch"/>).</summary>
        public float Stretch;
        /// <summary>Étirement de l'avant-bras (au moins <see cref="Stretch"/>, au plus <see cref="BodySolver.MaxForearmStretch"/>).</summary>
        public float ForearmStretch;
    }

    /// <summary>Une jambe posée : hanche, genou, cheville ; rotations de la cuisse, du tibia et de la botte.</summary>
    public struct LegPose
    {
        public Vector3 Hip, Knee, Ankle;
        public Quaternion Upper, Lower, Foot;
    }

    /// <summary>Pieds plantés donnés au solveur (<see cref="FootPlanter"/>) : chevilles (monde) et cap des bottes (degrés).</summary>
    public readonly struct FeetInput
    {
        public Vector3 LeftAnkle { get; }
        public Vector3 RightAnkle { get; }
        public float LeftYaw { get; }
        public float RightYaw { get; }

        public FeetInput(Vector3 leftAnkle, Vector3 rightAnkle, float leftYaw, float rightYaw)
        {
            LeftAnkle = leftAnkle;
            RightAnkle = rightAnkle;
            LeftYaw = leftYaw;
            RightYaw = rightYaw;
        }

        public static FeetInput From(in FeetState s, float scale) => new FeetInput(
            FootPlanter.Ankle(s.Left, scale), FootPlanter.Ankle(s.Right, scale), FootPlanter.FootYaw(s.Left), FootPlanter.FootYaw(s.Right));
    }

    /// <summary>Pose complète du corps (monde). Chaque pose a son origine à l'articulation du haut de la pièce.</summary>
    public struct BodyPose
    {
        /// <summary>Tête (origine aux yeux) : pose du casque.</summary>
        public Pose Head;
        /// <summary>Cou : du bas de la tête (origine) vers la base du cou, le long de −y local.</summary>
        public Pose Neck;
        public float NeckLength;
        /// <summary>Torse : origine à la base du cou.</summary>
        public Pose Torso;
        /// <summary>Bassin : origine au haut du bassin (bas du torse).</summary>
        public Pose Pelvis;
        /// <summary>Musette : point d'accroche sur le dos du torse.</summary>
        public Pose Backpack;
        public ArmPose Left, Right;
        public LegPose LeftLeg, RightLeg;
        /// <summary>Hauteur du sol (monde).</summary>
        public float FloorY;
        /// <summary>Inclinaison du torse vers l'avant (degrés).</summary>
        public float Lean;

        public ArmPose Arm(HandSide side) => side == HandSide.Left ? Left : Right;
        public LegPose Leg(HandSide side) => side == HandSide.Left ? LeftLeg : RightLeg;
    }

    /// <summary>
    /// Corps de l'avatar déduit de la tête (fonction pure, sans état ; plan 2026-12-10-avatar.md, tâche B).
    /// <list type="bullet">
    /// <item>Repère du corps : origine aux yeux, tourné du lacet des étuis (<c>HolsterRig.BodyYaw</c>).</item>
    /// <item>Bassin : debout, jambes presque tendues au-dessus du sol (yeux − hauteur des yeux × échelle). En
    /// s'accroupissant, sa hauteur au-dessus du sol suit le même rapport que les yeux (<c>HolsterRig.StandRatio</c>), comme
    /// l'étui de cuisse (<see cref="HolsterLayout.ThighDropAt"/>) ; le torse se penche alors davantage pour tenir sous la
    /// tête (<see cref="CrouchLean"/>).</item>
    /// <item>Jambes : IK à deux os de la hanche aux chevilles, plantées au sol par <see cref="FootPlanter"/> (sinon à leur
    /// place idéale, <see cref="IdealAnkles"/>), genoux vers l'avant (entre le cap du corps et celui de la botte), jamais
    /// retournés.</item>
    /// <item>Torse : du haut du bassin vers la base du cou, penché vers l'avant (posture de tir), un peu plus quand la
    /// tête se baisse fort. Il est reculé pour que son devant soit juste derrière le plastron (<see cref="ChestLayout"/>,
    /// réglage du joueur compris), à <see cref="PlateGap"/> près : le plastron, ancré aux yeux comme les étuis, ne le
    /// traverse jamais.</item>
    /// <item>Bras : épaules aux coins du torse, avancées de quelques centimètres si le poignet visé est trop loin, puis
    /// IK à deux os, coude vers le bas, l'extérieur et un peu l'arrière.</item>
    /// </list>
    /// </summary>
    public static class BodySolver
    {
        /// <summary>Inclinaison du torse vers l'avant au repos et en plus quand la tête se baisse (degrés).</summary>
        public const float BaseLean = 26f, ExtraLean = 12f;
        /// <summary>Tête baissée (degrés sous l'horizontale) où le torse commence à s'incliner, et où il l'est tout à fait.</summary>
        public const float LeanPitchStart = 30f, LeanPitchFull = 75f;
        /// <summary>Part de l'inclinaison du torse reprise par le bassin.</summary>
        public const float PelvisLeanShare = 0.4f;
        /// <summary>Jeu entre le devant du torse et le dos du plastron (m).</summary>
        public const float PlateGap = 0.01f;
        /// <summary>Base du cou au plus près des yeux (m, × échelle) : en s'accroupissant très bas, le bassin s'arrête là.</summary>
        public const float CrouchNeckRoom = 0.14f;
        /// <summary>Inclinaison du torse en plus, tout à fait accroupi (degrés), et rapport des yeux où il l'est tout à fait.</summary>
        public const float CrouchLean = 34f, CrouchFullRatio = 0.65f;
        /// <summary>
        /// Avancée de l'épaule vers un poignet lointain (m, × échelle) : elle commence quand le poignet dépasse
        /// <see cref="ShoulderReachStart"/> de la portée du bras, pour garder le coude un peu plié.
        /// </summary>
        public const float MaxShoulderReach = 0.15f, ShoulderReachStart = 0.92f;
        /// <summary>Étirement de l'avant-bras au plus, bras tendu (le bras, lui, s'arrête à <see cref="TwoBoneIK.MaxStretch"/>).</summary>
        public const float MaxForearmStretch = 1.08f;
        /// <summary>Debout : pieds un peu devant les hanches et genoux à peine fléchis (m, × échelle).</summary>
        public const float FootForward = 0.08f, StandKneeBend = 0.02f;
        /// <summary>Pôle du coude droit dans le repère du corps (le gauche en miroir).</summary>
        public static readonly Vector3 RightElbowPole = new Vector3(0.35f, -1f, -0.45f);
        /// <summary>Pôle du genou droit : vers l'avant, à peine dehors.</summary>
        public static readonly Vector3 RightKneePole = new Vector3(0.1f, 0f, 1f);

        public static BodyPose Solve(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims,
            Vector3 leftWrist, Vector3 rightWrist, Vector3 chestOffset = default, FeetInput? feet = null)
        {
            float s = dims.Factor;
            var eyes = head.position;
            Vector3 W(Vector3 local) => eyes + bodyYaw * local;

            // Inclinaison du torse d'après la tête baissée (dans le repère du corps) et l'accroupissement.
            var f = Quaternion.Inverse(bodyYaw) * (head.rotation * Vector3.forward);
            float pitchDown = Mathf.Asin(Mathf.Clamp(-f.y, -1f, 1f)) * Mathf.Rad2Deg;
            float ratio = StandRatio(eyeHeight);
            float lean = BaseLean + ExtraLean * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeanPitchStart, LeanPitchFull, pitchDown))
                + CrouchLean * Mathf.InverseLerp(1f, CrouchFullRatio, ratio);
            var rt = Quaternion.Euler(lean, 0f, 0f);
            var rp = Quaternion.Euler(lean * PelvisLeanShare, 0f, 0f);

            // Bassin et torse (repère du corps), d'abord à l'aplomb des yeux, puis reculés derrière le plastron.
            float floorLocal = -eyeHeight * s;
            var pelvis = new Vector3(0f, PelvisDrop(ratio, lean, dims), 0f);
            var neck = pelvis + rt * new Vector3(0f, dims.TorsoLength, 0f);
            pelvis.z += TrunkShift(neck, pelvis, rt, rp, dims, chestOffset);
            neck.z = pelvis.z + (rt * new Vector3(0f, dims.TorsoLength, 0f)).z;

            var pose = new BodyPose { Head = head, Lean = lean, FloorY = eyes.y + floorLocal };
            var torsoRot = bodyYaw * rt;
            var pelvisRot = bodyYaw * rp;
            pose.Torso = new Pose(W(neck), torsoRot);
            pose.Pelvis = new Pose(W(pelvis), pelvisRot);
            pose.Backpack = new Pose(pose.Torso.position + torsoRot * dims.BackpackOnTorso, torsoRot);

            var neckTop = eyes + head.rotation * dims.NeckTopFromEyes;
            var neckAxis = pose.Torso.position - neckTop;
            pose.NeckLength = neckAxis.magnitude;
            pose.Neck = new Pose(neckTop, Segment(neckTop, pose.Torso.position, bodyYaw * Vector3.forward, Vector3.down));

            var forward = bodyYaw * Vector3.forward;
            pose.Left = Arm(-1f, pose.Torso, leftWrist, bodyYaw, dims, forward);
            pose.Right = Arm(1f, pose.Torso, rightWrist, bodyYaw, dims, forward);
            float yawDeg = bodyYaw.eulerAngles.y;
            var ideal = feet.HasValue ? default : IdealAnkles(head, bodyYaw, eyeHeight, dims, chestOffset);
            var input = feet ?? new FeetInput(ideal.left, ideal.right, yawDeg, yawDeg);
            pose.LeftLeg = Leg(-1f, pose.Pelvis, input.LeftAnkle, yawDeg, input.LeftYaw, dims);
            pose.RightLeg = Leg(1f, pose.Pelvis, input.RightAnkle, yawDeg, input.RightYaw, dims);
            return pose;
        }

        /// <summary>Rapport de la hauteur des yeux (ramenée au joueur de référence) à la hauteur debout : 1 debout.</summary>
        public static float StandRatio(float eyeHeight) => Mathf.Clamp01(eyeHeight / BodyDims.ReferenceEye);

        /// <summary>
        /// Haut du bassin sous les yeux (y, repère du corps) : sa hauteur au-dessus du sol suit le rapport des yeux, jusqu'à
        /// ce que le torse (penché de <paramref name="lean"/>) ne tienne plus sous la tête.
        /// </summary>
        static float PelvisDrop(float ratio, float lean, BodyDims dims)
        {
            float s = dims.Factor;
            float standDrop = BodyDims.ReferenceEye * s - (dims.PelvisTopStanding - StandKneeBend * s);
            float room = -CrouchNeckRoom * s - dims.TorsoLength * Mathf.Cos(lean * Mathf.Deg2Rad);
            return Mathf.Min(-standDrop * ratio, room);
        }

        /// <summary>
        /// Places idéales des chevilles (monde) : au sol, sous les hanches du corps debout (torse au repos, calé derrière le
        /// plastron), <see cref="FootForward"/> devant. Elles ne bougent ni quand la tête se baisse ni en s'accroupissant
        /// (le bassin recule, les pieds restent) ; <see cref="FootPlanter"/> y ramène les pieds plantés.
        /// </summary>
        public static (Vector3 left, Vector3 right) IdealAnkles(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims, Vector3 chestOffset)
        {
            float s = dims.Factor;
            var rt = Quaternion.Euler(BaseLean, 0f, 0f);
            var rp = Quaternion.Euler(BaseLean * PelvisLeanShare, 0f, 0f);
            var pelvis = new Vector3(0f, PelvisDrop(1f, BaseLean, dims), 0f);
            var neck = pelvis + rt * new Vector3(0f, dims.TorsoLength, 0f);
            pelvis.z += TrunkShift(neck, pelvis, rt, rp, dims, chestOffset);
            float y = -eyeHeight * s + dims.AnkleHeight;
            Vector3 Ankle(float side)
            {
                var hip = pelvis + rp * Vector3.Scale(dims.HipFromPelvisTop, new Vector3(side, 1f, 1f));
                return head.position + bodyYaw * new Vector3(hip.x, y, hip.z + FootForward * s);
            }
            return (Ankle(-1f), Ankle(1f));
        }

        /// <summary>
        /// Recul du tronc (z, repère du corps) : derrière le plastron (<see cref="PlateShift"/>), et jamais la base du cou
        /// devant sa place sous la tête (<see cref="BodyDims.NeckFromEyes"/>) : accroupi, le plastron (ancré aux yeux)
        /// descend sous le bassin, et le torse très penché passerait sinon devant le visage.
        /// </summary>
        static float TrunkShift(Vector3 neck, Vector3 pelvis, Quaternion rt, Quaternion rp, BodyDims dims, Vector3 chestOffset) =>
            Mathf.Min(PlateShift(neck, pelvis, rt, rp, dims, chestOffset), dims.NeckFromEyes.z - neck.z);

        /// <summary>
        /// Recul (z, repère du corps) qui met le devant du tronc (torse puis bassin), dans la bande de hauteur de la plaque,
        /// juste derrière elle. Si le tronc n'est pas à sa hauteur, c'est le bas du devant du torse qui s'aligne.
        /// </summary>
        static float PlateShift(Vector3 neck, Vector3 pelvis, Quaternion rt, Quaternion rp, BodyDims dims, Vector3 chestOffset)
        {
            var plate = chestOffset + ChestLayout.PlateCenter;
            float back = plate.z - ChestLayout.PlateThickness * 0.5f;
            float top = plate.y + ChestLayout.PlateHeight * 0.5f, bottom = plate.y - ChestLayout.PlateHeight * 0.5f;
            float hd = dims.TorsoDepth * 0.5f, pd = dims.PelvisDepth * 0.5f;
            var a = neck + rt * new Vector3(0f, 0f, hd);
            var b = neck + rt * new Vector3(0f, -dims.TorsoLength, hd);
            var c = pelvis + rp * new Vector3(0f, 0f, pd);
            var e = pelvis + rp * new Vector3(0f, -dims.PelvisHeight, pd);
            float? torso = MaxZInBand(a, b, bottom, top), hips = MaxZInBand(c, e, bottom, top);
            float front = torso.HasValue || hips.HasValue
                ? Mathf.Max(torso ?? float.MinValue, hips ?? float.MinValue)
                : b.z;
            return back - PlateGap - front;
        }

        /// <summary>Plus grand z du segment [a, b] entre les hauteurs <paramref name="bottom"/> et <paramref name="top"/>, ou null.</summary>
        static float? MaxZInBand(Vector3 a, Vector3 b, float bottom, float top)
        {
            float dy = b.y - a.y;
            float t0, t1;
            if (Mathf.Abs(dy) < 1e-6f)
            {
                if (a.y < bottom || a.y > top) return null;
                t0 = 0f; t1 = 1f;
            }
            else
            {
                float ta = (top - a.y) / dy, tb = (bottom - a.y) / dy;
                t0 = Mathf.Max(0f, Mathf.Min(ta, tb));
                t1 = Mathf.Min(1f, Mathf.Max(ta, tb));
                if (t0 > t1) return null;
            }
            return Mathf.Max(Mathf.Lerp(a.z, b.z, t0), Mathf.Lerp(a.z, b.z, t1));
        }

        static ArmPose Arm(float side, Pose torso, Vector3 target, Quaternion bodyYaw, BodyDims dims, Vector3 forward)
        {
            var mirror = new Vector3(side, 1f, 1f);
            var shoulder = torso.position + torso.rotation * Vector3.Scale(dims.ShoulderFromNeck, mirror);
            var to = target - shoulder;
            float dist = to.magnitude, start = dims.ArmReach * ShoulderReachStart;
            if (dist > start) shoulder += to / dist * Mathf.Min(dist - start, MaxShoulderReach * dims.Factor);
            var pole = bodyYaw * Vector3.Scale(RightElbowPole, mirror);
            var ik = TwoBoneIK.Solve(shoulder, target, dims.UpperArm, dims.Forearm, pole);
            float stretch = ik.Stretch, forearm = stretch, upper = dims.UpperArm * stretch;
            float rest = Vector3.Distance(shoulder, target) - upper;
            if (rest > dims.Forearm * stretch + 1e-5f)
            {
                // Bras tendu, gant encore loin : l'avant-bras seul s'étire un peu plus.
                forearm = Mathf.Min(rest / dims.Forearm, MaxForearmStretch);
                ik = TwoBoneIK.Solve(shoulder, target, upper, dims.Forearm * forearm, pole, 1f);
            }
            return new ArmPose
            {
                Shoulder = shoulder, Elbow = ik.Joint, Wrist = ik.End, Stretch = stretch, ForearmStretch = forearm,
                // +z = intérieur du pli (à l'opposé du coude).
                Upper = Segment(shoulder, ik.Joint, -pole, forward),
                Lower = Segment(ik.Joint, ik.End, -pole, forward),
            };
        }

        static LegPose Leg(float side, Pose pelvis, Vector3 ankle, float bodyYaw, float footYaw, BodyDims dims)
        {
            var mirror = new Vector3(side, 1f, 1f);
            var hip = pelvis.position + pelvis.rotation * Vector3.Scale(dims.HipFromPelvisTop, mirror);
            // Genou vers l'avant, entre le cap du corps et celui de la botte (au plus 40° d'écart : au-delà, le pied fait un pas).
            var kneeYaw = Quaternion.Euler(0f, Mathf.LerpAngle(bodyYaw, footYaw, 0.5f), 0f);
            var pole = kneeYaw * Vector3.Scale(RightKneePole, mirror);
            var ik = TwoBoneIK.Solve(hip, ankle, dims.Thigh, dims.Shin, pole);
            var forward = kneeYaw * Vector3.forward;
            return new LegPose
            {
                Hip = hip, Knee = ik.Joint, Ankle = ik.End,
                Upper = Segment(hip, ik.Joint, pole, forward),
                Lower = Segment(ik.Joint, ik.End, pole, forward),
                Foot = Quaternion.Euler(0f, footYaw, 0f),
            };
        }

        /// <summary>Rotation d'un segment : −y local de <paramref name="top"/> vers <paramref name="bottom"/>, +z vers <paramref name="front"/>.</summary>
        static Quaternion Segment(Vector3 top, Vector3 bottom, Vector3 front, Vector3 fallback)
        {
            var axis = bottom - top;
            axis = axis.sqrMagnitude > 1e-10f ? axis.normalized : Vector3.down;
            var fwd = Vector3.ProjectOnPlane(front, axis);
            if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.ProjectOnPlane(fallback, axis);
            if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.ProjectOnPlane(Vector3.forward, axis);
            if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.ProjectOnPlane(Vector3.right, axis);
            return Quaternion.LookRotation(fwd.normalized, -axis);
        }
    }
}
