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
        /// <summary>Bottes penchées (degrés, + talon levé), et bassin descendu pour allonger la foulée (m).</summary>
        public float LeftPitch { get; }
        public float RightPitch { get; }
        public float Drop { get; }
        /// <summary>Ce que l'allure donne au tronc.</summary>
        public GaitPose Gait { get; }

        public FeetInput(Vector3 leftAnkle, Vector3 rightAnkle, float leftYaw, float rightYaw, float leftPitch = 0f, float rightPitch = 0f, float drop = 0f, GaitPose gait = default)
        {
            Gait = gait;
            LeftPitch = leftPitch;
            RightPitch = rightPitch;
            Drop = drop;
            LeftAnkle = leftAnkle;
            RightAnkle = rightAnkle;
            LeftYaw = leftYaw;
            RightYaw = rightYaw;
        }

        public static FeetInput From(in FeetState s, float scale) => new FeetInput(
            FootPlanter.Ankle(s.Left, scale), FootPlanter.Ankle(s.Right, scale), FootPlanter.FootYaw(s.Left), FootPlanter.FootYaw(s.Right),
            s.Left.Pitch + s.Left.Hang, s.Right.Pitch + s.Right.Hang, FootPlanter.HipDrop(s, scale) * scale, s.Gait);
    }

    /// <summary>Crosse d'une arme longue tenue : plaque de couche (monde), direction du canon et main forte.</summary>
    public readonly struct StockInput
    {
        /// <summary>Centre de la plaque de couche (face arrière de la crosse).</summary>
        public Vector3 Butt { get; }
        /// <summary>Direction du canon.</summary>
        public Vector3 Forward { get; }
        /// <summary>Demi-hauteur de la plaque de couche (m).</summary>
        public float HalfHeight { get; }
        public HandSide Side { get; }

        public StockInput(Vector3 butt, Vector3 forward, float halfHeight, HandSide side)
        {
            Butt = butt;
            Forward = forward;
            HalfHeight = halfHeight;
            Side = side;
        }
    }

    /// <summary>Corps couché sur le ventre, derrière la tête.</summary>
    public readonly struct Lying
    {
        /// <summary>0 : debout ou accroupi, 1 : tout à fait allongé.</summary>
        public float Amount { get; }
        /// <summary>Pente du sol sous le corps (degrés) : + les pieds plus bas que la tête.</summary>
        public float Slope { get; }
        /// <summary>Avancée en rampant (m) : les jambes poussent l'une après l'autre.</summary>
        public float Crawled { get; }

        public Lying(float amount, float slope = 0f, float crawled = 0f)
        {
            Amount = amount;
            Slope = Mathf.Clamp(slope, -MaxSlope, MaxSlope);
            Crawled = crawled;
        }

        public const float MaxSlope = 35f;
    }

    /// <summary>Corps calé contre la crosse, sans vraies mains (écran, bots), voir <see cref="BodySolver.SeatStock"/>. Vide : aucun effet.</summary>
    public readonly struct StockSeat
    {
        /// <summary>Déplacement de la base du cou (repère du corps, m).</summary>
        public Vector3 Shift { get; }
        /// <summary>Avancée du geste, 0 à 1, et côté de la main qui tire (−1 à gauche, 1 à droite).</summary>
        public float Amount { get; }
        public float Side { get; }

        public StockSeat(Vector3 shift, float amount, float side)
        {
            Shift = shift;
            Amount = amount;
            Side = side;
        }

        /// <summary>Buste tourné : l'épaule qui tire en arrière (degrés).</summary>
        public float Turn(float before) => Mathf.Lerp(before, Side * BodySolver.SeatTurn, Amount);
    }

    /// <summary>Repères de l'équipement attaché au corps (monde), voir <see cref="BodySolver.Anchors"/>.</summary>
    public readonly struct BodyAnchors
    {
        /// <summary>Plastron.</summary>
        public Pose Chest { get; }
        /// <summary>Étui de cuisse et cartouchière.</summary>
        public Pose Hips { get; }
        /// <summary>Armes portées dans le dos : fixées au torse.</summary>
        public Pose Torso { get; }

        public BodyAnchors(Pose chest, Pose hips, Pose torso)
        {
            Chest = chest;
            Hips = hips;
            Torso = torso;
        }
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
    /// <item>Torse : presque droit, sous la base du crâne (et non sous les yeux : hocher la tête ne déplace pas le corps),
    /// un peu plus penché quand la tête se baisse fort.</item>
    /// <item>Équipement : plastron, étui de cuisse et cartouchière sont attachés à ce corps (<see cref="Anchors"/>).</item>
    /// <item>Crosse épaulée : le buste tourne autour de son axe et recule un peu (<see cref="ShoulderTurn"/>) : l'épaule
    /// forte s'efface, la crosse se pose devant elle au lieu d'y entrer.</item>
    /// <item>Bras : épaules aux coins du torse, avancées de quelques centimètres si le poignet visé est trop loin, puis
    /// IK à deux os, coude vers le bas, l'extérieur et un peu l'arrière.</item>
    /// </list>
    /// </summary>
    public static class BodySolver
    {
        /// <summary>Inclinaison du torse vers l'avant au repos et en plus quand la tête se baisse (degrés).</summary>
        public const float BaseLean = 4f, ExtraLean = 8f;
        /// <summary>Tête baissée (degrés sous l'horizontale) où le torse commence à s'incliner, et où il l'est tout à fait.</summary>
        public const float LeanPitchStart = 30f, LeanPitchFull = 75f;
        /// <summary>Part de l'inclinaison du torse reprise par le bassin.</summary>
        public const float PelvisLeanShare = 0.4f;
        /// <summary>Jeu entre le devant du torse et le dos du plastron (m).</summary>
        public const float PlateGap = 0.01f;
        /// <summary>Base du cou sous le bas du crâne, au moins (m, × échelle) : en s'accroupissant très bas, le bassin s'arrête là.</summary>
        public const float CrouchNeckRoom = 0.04f;
        /// <summary>Yeux au-dessus de la base du cou, au moins, et devant le torse quand ils passent dessous (m, × échelle).</summary>
        const float EyesOverNeck = 0.10f, EyesBeforeTorso = 0.04f;
        /// <summary>Base du cou derrière le bas du crâne (m, × échelle).</summary>
        public const float NeckBack = 0.05f;
        /// <summary>Inclinaison du torse en plus, tout à fait accroupi (degrés), et rapport des yeux où il l'est tout à fait.</summary>
        public const float CrouchLean = 34f, CrouchWalkLean = 20f, CrouchFullRatio = 0.65f;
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

        /// <summary>Rotation du buste qui efface l'épaule forte devant la crosse, au plus (degrés).</summary>
        public const float MaxShoulderTurn = 35f;
        /// <summary>Recul du buste, tout à fait tourné (m, × échelle) : la tête s'avance sur la crosse.</summary>
        public const float MaxShoulderBack = 0.052f;

        /// <summary>Demi-largeur du devant du torse que le plastron couvre (m) : ce bord, buste tourné, reste derrière lui.</summary>
        const float FrontHalfWidth = 0.16f;

        /// <summary>
        /// Rotation du buste (degrés, + vers la droite : épaule droite en arrière) qui place le devant du torse et de
        /// l'épaule forte derrière la plaque de couche : la plus petite qui suffit, au plus <see cref="MaxShoulderTurn"/>.
        /// Nulle, sans à-coup, quand la crosse n'est pas à l'épaule : au-dessus, à côté, à la hanche, ou canon ailleurs que
        /// vers l'avant.
        /// </summary>
        public static float ShoulderTurn(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims, Vector3 chestOffset, StockInput stock, float aside = 0f)
        {
            float s = dims.Factor, side = stock.Side == HandSide.Left ? -1f : 1f;
            var butt = Quaternion.Inverse(bodyYaw) * (stock.Butt - head.position);
            // Plaque de couche dans le repère du torse, buste tourné de t degrés vers l'épaule forte.
            Vector3 InTorso(float t)
            {
                var trunk = SolveTrunk(head, bodyYaw, eyeHeight, dims, side * t, 0f, aside);
                return Quaternion.Inverse(trunk.TorsoRot) * (butt - trunk.Neck);
            }
            bool Clear(float t) => InTorso(t).z >= dims.TorsoDepth * 0.5f;

            if (Clear(0f)) return 0f;
            var q = InTorso(0f) / s;
            float bottom = q.y - stock.HalfHeight / s, across = q.x * side;
            float weight = Ramp(0.035f, -0.035f, bottom)                           // sous le dessus de l'épaule
                * Ramp(-0.32f, -0.20f, q.y)                                      // pas à la hanche
                * Ramp(-0.08f, 0f, across) * Ramp(0.30f, 0.22f, across)          // devant l'épaule forte
                * Ramp(0.3f, 0.6f, Vector3.Dot(stock.Forward, bodyYaw * Vector3.forward)); // canon vers l'avant
            if (weight <= 0f) return 0f;

            float enough = MaxShoulderTurn;
            if (Clear(enough))
            {
                float tooLittle = 0f;
                for (int i = 0; i < 8; i++)
                {
                    float t = (tooLittle + enough) * 0.5f;
                    if (Clear(t)) enough = t; else tooLittle = t;
                }
            }
            return side * enough * weight;
        }

        /// <summary>Crosse calée : buste tourné (degrés), épaule haussée, et tête des autres : joue sur la crosse, œil fort derrière le viseur.</summary>
        public const float SeatTurn = 20f, SeatShrug = 0.04f, SeatHeadRoll = 9f, SeatHeadAside = 0.03f;
        /// <summary>Creux de l'épaule sur le devant du torse (m, × échelle ; x vers l'épaule qui tire).</summary>
        static readonly Vector3 Pocket = new Vector3(0.125f, 0.015f, 0.005f);

        /// <summary>
        /// Place le corps derrière la crosse déjà pointée : le creux de l'épaule contre la plaque de couche, dans ce qu'un cou permet. Chaque arme
        /// garde ainsi sa longueur de crosse et sa hauteur de viseur.
        /// </summary>
        public static StockSeat SeatStock(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims, Vector3 chestOffset, StockInput stock, float amount, float aside = 0f, Lying lying = default)
        {
            if (amount <= 0f) return default;
            float s = dims.Factor, side = stock.Side == HandSide.Left ? -1f : 1f;
            var trunk = SolveTrunk(head, bodyYaw, eyeHeight, dims, side * SeatTurn, PlatePush(chestOffset), aside, lying);
            var pocket = new Vector3(side * Pocket.x * s, Pocket.y * s, dims.TorsoDepth * 0.5f + Pocket.z * s);
            var shift = Quaternion.Inverse(bodyYaw) * (stock.Butt - head.position) - trunk.TorsoRot * pocket - trunk.Neck;
            shift.x = Mathf.Clamp(shift.x, -0.12f * s, 0.12f * s);
            shift.y = Mathf.Clamp(shift.y, -0.03f * s, Mathf.Max(0f, -0.125f * s - trunk.Neck.y));
            shift.z = Mathf.Clamp(shift.z, -0.09f * s, 0.07f * s);
            return new StockSeat(shift * (amount * (1f - 0.7f * lying.Amount)), amount, side);
        }

        /// <summary>De combien relever les coudes, en joue à ce point, avec ce regard : rien vers le bas.</summary>
        public static float ElbowsUp(Quaternion head, float aim) =>
            Mathf.Max(0f, Mathf.Asin(Mathf.Clamp((head * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg) * aim;

        /// <summary>Le cou se déplace, le bassin suit peu : le buste s'incline entre les deux.</summary>
        static void Sit(ref Trunk t, in StockSeat seat)
        {
            if (seat.Amount <= 0f) return;
            var spine = t.Neck - t.Pelvis;
            t.Neck += seat.Shift;
            var tilt = Quaternion.FromToRotation(spine, t.Neck - (t.Pelvis + new Vector3(seat.Shift.x * 0.3f, seat.Shift.y, seat.Shift.z * 0.3f)));
            t.TorsoRot = tilt * t.TorsoRot;
            t.Pelvis = t.Neck - tilt * spine;
        }

        /// <summary>0 en <paramref name="from"/> et avant, 1 en <paramref name="to"/> et après, lissé entre les deux.</summary>
        static float Ramp(float from, float to, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, v));

        /// <param name="shoulderTurn">Rotation du buste autour de son axe (degrés), voir <see cref="ShoulderTurn"/>.</param>
        /// <param name="elbowsUp">En visant vers le haut (degrés) : les coudes restent sous le regard, sinon la manche passe devant l'œil.</param>
        /// <param name="aside">Tête penchée de côté (m, + à droite) : le buste s'incline, le bassin suit peu, les pieds restent.</param>
        public static BodyPose Solve(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims,
            Vector3 leftWrist, Vector3 rightWrist, Vector3 chestOffset = default, FeetInput? feet = null, float shoulderTurn = 0f, float aside = 0f, Lying lying = default, StockSeat seat = default, float elbowsUp = 0f)
        {
            var eyes = head.position;
            Vector3 W(Vector3 local) => eyes + bodyYaw * local;
            var trunk = SolveTrunk(head, bodyYaw, eyeHeight, dims, seat.Turn(shoulderTurn), PlatePush(chestOffset), aside, lying, Settled(feet?.Gait ?? default, seat));
            Sit(ref trunk, seat);
            head = new Pose(eyes - head.rotation * new Vector3(seat.Side * SeatHeadAside * dims.Factor * seat.Amount, 0f, 0f), head.rotation * Quaternion.Euler(0f, 0f, -seat.Side * SeatHeadRoll * seat.Amount));
            if (feet.HasValue)
            {
                trunk.Neck.y -= feet.Value.Drop * (1f - lying.Amount);
                trunk.Pelvis.y -= feet.Value.Drop * (1f - lying.Amount);
            }

            var pose = new BodyPose { Head = head, Lean = trunk.Lean, FloorY = eyes.y - eyeHeight * dims.Factor };
            var torsoRot = bodyYaw * trunk.TorsoRot;
            var pelvisRot = bodyYaw * trunk.PelvisRot;
            pose.Torso = new Pose(W(trunk.Neck), torsoRot);
            pose.Pelvis = new Pose(W(trunk.Pelvis), pelvisRot);
            pose.Backpack = new Pose(pose.Torso.position + torsoRot * dims.BackpackOnTorso, torsoRot);

            var neckTop = head.position + head.rotation * dims.NeckTopFromEyes;
            var neckAxis = pose.Torso.position - neckTop;
            pose.NeckLength = neckAxis.magnitude;
            pose.Neck = new Pose(neckTop, Segment(neckTop, pose.Torso.position, bodyYaw * Vector3.forward, Vector3.down));

            var forward = bodyYaw * Vector3.forward;
            pose.Left = Arm(-1f, pose.Torso, leftWrist, bodyYaw, dims, forward, lying.Amount, seat.Side < 0f ? seat.Amount : 0f, elbowsUp);
            pose.Right = Arm(1f, pose.Torso, rightWrist, bodyYaw, dims, forward, lying.Amount, seat.Side > 0f ? seat.Amount : 0f, elbowsUp);
            float yawDeg = bodyYaw.eulerAngles.y;
            var ideal = feet.HasValue ? default : IdealAnkles(head, bodyYaw, eyeHeight, dims, chestOffset, aside);
            var input = feet ?? new FeetInput(ideal.left, ideal.right, yawDeg, yawDeg);
            pose.LeftLeg = Leg(-1f, pose.Pelvis, input.LeftAnkle, yawDeg, input.LeftYaw, input.LeftPitch, dims);
            pose.RightLeg = Leg(1f, pose.Pelvis, input.RightAnkle, yawDeg, input.RightYaw, input.RightPitch, dims);
            if (lying.Amount > 0f)
            {
                pose.LeftLeg = LyingLeg(-1f, pose.Pelvis, pose.LeftLeg, bodyYaw, dims, lying);
                pose.RightLeg = LyingLeg(1f, pose.Pelvis, pose.RightLeg, bodyYaw, dims, lying);
            }
            return pose;
        }

        /// <summary>En joue, le buste se tient : il ne garde qu'un peu de l'allure, le bassin et les jambes font le reste.</summary>
        static GaitPose Settled(in GaitPose g, in StockSeat seat)
        {
            float k = 1f - 0.75f * seat.Amount;
            return new GaitPose(g.Lean * k, g.Roll * k, g.Shoulders * k * k, g.Hips, g.Sag, g.Pace * k);
        }

        /// <summary>Tronc dans le repère du corps (origine aux yeux) : base du cou, haut du bassin et leurs rotations.</summary>
        struct Trunk
        {
            public Vector3 Neck, Pelvis;
            public Quaternion TorsoRot, PelvisRot;
            public float Lean, Ratio;
        }

        /// <summary>Part de l'écart de la tête, penchée de côté, que prend l'inclinaison du buste ; le reste vient des hanches.</summary>
        const float AsideByTorso = 0.75f;

        static Trunk SolveTrunk(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims, float turn, float push = 0f, float aside = 0f, Lying lying = default, GaitPose gait = default)
        {
            float s = dims.Factor;
            // Inclinaison du torse d'après la tête baissée (dans le repère du corps) et l'accroupissement.
            float pitchDown = (head.rotation * Vector3.up).y < 0f ? 90f // au-delà de 90° : plié à fond
                : -Mathf.Asin(Mathf.Clamp((head.rotation * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
            // Bas du crâne : les yeux tournent autour de lui, il dit où est le corps et s'il est vraiment descendu.
            var skull = Quaternion.Inverse(bodyYaw) * (head.rotation * dims.NeckTopFromEyes);
            float ratio = StandRatio(eyeHeight + (skull.y - dims.NeckTopFromEyes.y) / s);
            float lean = BaseLean + ExtraLean * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeanPitchStart, LeanPitchFull, pitchDown))
                + (CrouchLean + CrouchWalkLean * gait.Pace) * Crouch(ratio);
            gait = gait.Times((1f - 0.6f * Crouch(ratio)) * (1f - lying.Amount));
            lean += gait.Lean;
            var rt = Quaternion.Euler(0f, 0f, -gait.Roll) * Quaternion.Euler(lean, 0f, 0f) * Quaternion.Euler(0f, turn + gait.Shoulders, 0f); // buste tourné autour de son axe
            var rp = Quaternion.Euler(0f, 0f, -gait.Roll * 0.4f) * Quaternion.Euler(lean * PelvisLeanShare, 0f, 0f) * Quaternion.Euler(0f, gait.Hips, gait.Sag);

            if (aside != 0f)
            {
                float roll = Mathf.Asin(Mathf.Clamp(aside * AsideByTorso / dims.TorsoLength, -0.6f, 0.6f)) * Mathf.Rad2Deg;
                rt = Quaternion.Euler(0f, 0f, -roll) * rt;
                rp = Quaternion.Euler(0f, 0f, -roll * 0.3f) * rp;
            }

            var spine = rt * new Vector3(0f, dims.TorsoLength, 0f);
            float pelvisY = Mathf.Min(dims.PelvisTopStanding * ratio - StandKneeBend * s * ratio - eyeHeight * s,
                Mathf.Min(skull.y - CrouchNeckRoom * s, -EyesOverNeck * s) - spine.y);
            float back = NeckBack * s + MaxShoulderBack * s * Mathf.Clamp01(Mathf.Abs(turn) / MaxShoulderTurn) + push;
            var neck = new Vector3(skull.x, pelvisY + spine.y, skull.z - back);
            // Tête très baissée ou à l'envers, les yeux passent sous la base du cou : le corps recule pour qu'ils restent devant lui.
            var eyes = Quaternion.Inverse(rt) * -neck;
            float below = Ramp(EyesOverNeck * s, EyesOverNeck * 0.5f * s, eyes.y);
            neck.z -= below * Mathf.Max(0f, dims.TorsoDepth * 0.5f + EyesBeforeTorso * s - eyes.z) / Mathf.Cos(lean * Mathf.Deg2Rad);
            if (lying.Amount > 0f)
            {
                // Couché : la poitrine à peine levée sur les coudes, le ventre au sol, le corps derrière la tête et le long de la pente.
                float k = lying.Amount, flat = LyingLean - lying.Slope;
                lean = Mathf.Lerp(lean, flat, k);
                rt = Quaternion.Slerp(rt, Quaternion.Euler(flat, 0f, 0f) * Quaternion.Euler(0f, turn * 0.4f, 0f), k);
                rp = Quaternion.Slerp(rp, Quaternion.Euler(LyingPelvis - lying.Slope, 0f, 0f), k);
                float back0 = skull.z - LyingNeckBack * s; // le sol y est déjà un peu plus haut, ou plus bas
                neck = Vector3.Lerp(neck, new Vector3(skull.x, (LyingNeck - eyeHeight) * s + back0 * Mathf.Tan(lying.Slope * Mathf.Deg2Rad), back0), k);
                if (lying.Crawled != 0f)
                {
                    // Il rampe : le bassin roule du côté de la jambe qui pousse, les épaules à l'opposé.
                    float sway = Mathf.Sin(lying.Crawled * 2f * Mathf.PI / CrawlCycle) * k;
                    rt = Quaternion.Euler(0f, sway * CrawlTurn * 0.5f, -sway * CrawlRoll * 0.6f) * rt;
                    rp = Quaternion.Euler(0f, -sway * CrawlTurn, sway * CrawlRoll) * rp;
                }
                spine = rt * new Vector3(0f, dims.TorsoLength, 0f);
            }
            return new Trunk { Neck = neck, Pelvis = neck - spine, TorsoRot = rt, PelvisRot = rp, Lean = lean, Ratio = ratio };
        }

        /// <summary>Couché : inclinaison du torse et du bassin (degrés), base du cou au-dessus du sol et derrière le crâne (m, × échelle).</summary>
        const float LyingLean = 72f, LyingPelvis = 86f, LyingNeck = 0.24f, LyingNeckBack = 0.08f;
        /// <summary>L'arme du dos descend d'autant (m, × échelle).</summary>
        const float LyingSling = 0.34f;
        /// <summary>Pieds derrière les hanches (part de la jambe), écartés d'autant, et avancée de la jambe qui pousse (m, × échelle).</summary>
        const float LyingLeg_ = 0.985f, LyingSpread = 0.11f, CrawlStep = 0.34f;
        /// <summary>En rampant : bassin tourné et roulé au plus (degrés).</summary>
        const float CrawlTurn = 7f, CrawlRoll = 9f;
        /// <summary>Longueur rampée pour un mouvement des deux jambes (m).</summary>
        const float CrawlCycle = 0.9f;

        /// <summary>Jambe couchée : tendue derrière la hanche, genou vers le sol et le côté, pointe du pied en arrière.</summary>
        static LegPose LyingLeg(float side, Pose pelvis, LegPose standing, Quaternion bodyYaw, BodyDims dims, Lying lying)
        {
            float s = dims.Factor, k = lying.Amount;
            float push = Mathf.Max(0f, side * Mathf.Sin(lying.Crawled * 2f * Mathf.PI / CrawlCycle)) * CrawlStep * s;
            var ground = bodyYaw * Quaternion.Euler(-lying.Slope, 0f, 0f);
            float length = dims.Thigh + dims.Shin;
            var hip = standing.Hip;
            var ankle = hip + ground * new Vector3(side * LyingSpread * s, -0.03f * s, -length * LyingLeg_ + push);
            ankle = Vector3.Lerp(standing.Ankle, ankle, k);
            var outward = ground * new Vector3(side, 0f, 0f);
            var forward = bodyYaw * Vector3.forward;
            var ik = TwoBoneIK.Solve(hip, ankle, dims.Thigh, dims.Shin, Vector3.Slerp(forward, outward, k));
            var front = Vector3.Slerp(forward, ground * new Vector3(side * 0.25f, -1f, 0f), k);
            return new LegPose
            {
                Hip = hip, Knee = ik.Joint, Ankle = ik.End,
                Upper = Segment(hip, ik.Joint, front, forward),
                Lower = Segment(ik.Joint, ik.End, front, forward),
                Foot = Quaternion.Slerp(standing.Foot, ground * Quaternion.Euler(78f, side * 12f, 0f), k),
            };
        }

        /// <summary>Accroupissement : 0 debout, 1 tout à fait accroupi (<see cref="CrouchFullRatio"/>).</summary>
        static float Crouch(float ratio) => Mathf.InverseLerp(1f, CrouchFullRatio, ratio);

        /// <summary>Plastron réglé plus près que le devant du corps : le corps recule d'autant, il ne le traverse pas.</summary>
        static float PlatePush(Vector3 chestOffset) => Mathf.Max(0f, -chestOffset.z - PlateGap);

        /// <summary>Rapport de la hauteur des yeux (ramenée au joueur de référence) à la hauteur debout : 1 debout.</summary>
        public static float StandRatio(float eyeHeight) => Mathf.Clamp01(eyeHeight / BodyDims.ReferenceEye);

        /// <summary>
        /// Places idéales des chevilles (monde) : au sol, sous les hanches du corps debout au repos, <see cref="FootForward"/>
        /// devant. Elles ne bougent ni quand la tête se baisse ni en s'accroupissant (le bassin recule, les pieds restent) ;
        /// <see cref="FootPlanter"/> y ramène les pieds plantés.
        /// </summary>
        public static (Vector3 left, Vector3 right) IdealAnkles(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims, Vector3 chestOffset, float aside = 0f)
        {
            float s = dims.Factor;
            var rest = Rest(dims, PlatePush(chestOffset));
            // Le corps au repos, sous le bas du crâne d'aujourd'hui.
            var moved = Quaternion.Inverse(bodyYaw) * (head.rotation * dims.NeckTopFromEyes) - dims.NeckTopFromEyes;
            float y = -eyeHeight * s + dims.AnkleHeight;
            Vector3 Ankle(float side)
            {
                var hip = rest.Pelvis + rest.PelvisRot * Vector3.Scale(dims.HipFromPelvisTop, new Vector3(side, 1f, 1f));
                return head.position + bodyYaw * new Vector3(hip.x + moved.x - aside, y, hip.z + moved.z + FootForward * s);
            }
            return (Ankle(-1f), Ankle(1f));
        }

        /// <summary>Tronc debout au repos, regard à l'horizontale (repère du corps, origine aux yeux).</summary>
        static Trunk Rest(BodyDims dims, float push = 0f) =>
            SolveTrunk(new Pose(Vector3.zero, Quaternion.identity), Quaternion.identity, BodyDims.ReferenceEye, dims, 0f, push);

        /// <summary>Centre du plastron le long du corps, tout à fait accroupi : au-dessus du haut du bassin (m, × échelle), hors des cuisses.</summary>
        const float CrouchPlateHeight = 0.08f;

        /// <summary>
        /// Repères de l'équipement attaché au corps. Chacun est « les yeux du corps au repos » : debout, regard à
        /// l'horizontale, il est aux yeux et tourné du cap ; ensuite il suit le corps, pas la tête. Les cotes de
        /// <see cref="ChestLayout"/>, <see cref="HolsterLayout"/> et <see cref="BandolierLayout"/> s'y appliquent telles quelles.
        /// <para>Étui et cartouchière : fixés au bassin. Plastron : plaqué sur le devant du ventre ; en s'accroupissant il
        /// remonte du bassin vers le bas du torse, pour ne pas rentrer dans les cuisses, et il tourne à moitié avec le buste.</para>
        /// </summary>
        public static BodyAnchors Anchors(Pose head, Quaternion bodyYaw, float eyeHeight, BodyDims dims, Vector3 chestOffset = default, float shoulderTurn = 0f, float aside = 0f, Lying lying = default, StockSeat seat = default, GaitPose gait = default)
        {
            float s = dims.Factor, push = PlatePush(chestOffset);
            shoulderTurn = seat.Turn(shoulderTurn);
            var t = SolveTrunk(head, bodyYaw, eyeHeight, dims, shoulderTurn, push, aside, lying, Settled(gait, seat));
            Sit(ref t, seat);
            var rest = Rest(dims, push);
            Pose World(Vector3 p, Quaternion r) => new Pose(head.position + bodyYaw * p, bodyYaw * r);

            var hipsRot = t.PelvisRot * Quaternion.Inverse(rest.PelvisRot);
            var hips = World(t.Pelvis - hipsRot * rest.Pelvis, hipsRot);

            var torsoRot = t.TorsoRot * Quaternion.Inverse(rest.TorsoRot);
            // Corps plus épais (grand joueur) : l'arme du dos recule d'autant (dos + musette à 34 cm des yeux pour la référence).
            var torso = World(t.Neck - torsoRot * (rest.Neck + new Vector3(0f, 0f, 0.34f * (s - 1f))), torsoRot);

            // Couché, l'arme du dos descend le long du dos : elle passerait devant la tête, qui se relève.
            if (lying.Amount > 0f) torso.position -= torso.rotation * new Vector3(0f, LyingSling * s * lying.Amount, 0f);

            float crouch = Crouch(t.Ratio);
            var along = Quaternion.Slerp(t.PelvisRot, Quaternion.Euler(t.Lean, 0f, 0f), crouch) * Quaternion.Inverse(rest.PelvisRot);
            var plateRot = along * Quaternion.Euler(0f, shoulderTurn * 0.5f, 0f);
            float height = Mathf.Lerp(ChestLayout.PlateCenter.y - rest.Pelvis.y, CrouchPlateHeight * s, crouch);
            var center = t.Pelvis + along * new Vector3(0f, height, 0f);
            center += plateRot * new Vector3(0f, 0f, TrunkFront(t, center, plateRot, dims) + PlateGap + ChestLayout.PlateThickness * 0.5f + push);
            return new BodyAnchors(World(center - plateRot * ChestLayout.PlateCenter, plateRot), hips, torso);
        }

        /// <summary>Devant du tronc (torse et bassin) vu de la plaque : plus grand z, dans son repère, dans sa bande de hauteur.</summary>
        static float TrunkFront(in Trunk t, Vector3 center, Quaternion plateRot, BodyDims dims)
        {
            var inv = Quaternion.Inverse(plateRot);
            float half = ChestLayout.PlateHeight * 0.5f, edge = FrontHalfWidth, front = float.MinValue;
            for (int side = -1; side <= 1; side += 2)
            {
                var x = side * edge;
                float hd = dims.TorsoDepth * 0.5f, pd = dims.PelvisDepth * 0.5f;
                Vector3 P(Vector3 origin, Quaternion rot, float y, float z) => inv * (origin + rot * new Vector3(x, y, z) - center);
                // Deux Max à deux valeurs : à trois, Mathf.Max alloue un tableau (appelé plusieurs fois par image).
                front = Mathf.Max(front, MaxZInBand(P(t.Neck, t.TorsoRot, 0f, hd), P(t.Neck, t.TorsoRot, -dims.TorsoLength, hd), -half, half) ?? float.MinValue);
                front = Mathf.Max(front, MaxZInBand(P(t.Pelvis, t.PelvisRot, 0f, pd), P(t.Pelvis, t.PelvisRot, -dims.PelvisHeight, pd), -half, half) ?? float.MinValue);
            }
            return front > float.MinValue ? front : dims.TorsoDepth * 0.5f;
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

        static ArmPose Arm(float side, Pose torso, Vector3 target, Quaternion bodyYaw, BodyDims dims, Vector3 forward, float lying = 0f, float shrug = 0f, float elbowsUp = 0f)
        {
            var mirror = new Vector3(side, 1f, 1f);
            var shoulder = torso.position + torso.rotation * Vector3.Scale(dims.ShoulderFromNeck, mirror);
            shoulder += torso.rotation * new Vector3(0f, SeatShrug * dims.Factor * shrug, 0f);
            var to = target - shoulder;
            float dist = to.magnitude, start = dims.ArmReach * ShoulderReachStart;
            if (dist > start) shoulder += to / dist * Mathf.Min(dist - start, MaxShoulderReach * dims.Factor);
            // Couché, les coudes s'écartent : dessous, il y a le sol.
            var pole = bodyYaw * Quaternion.Euler(-elbowsUp, 0f, 0f) * Vector3.Scale(Vector3.Lerp(RightElbowPole, new Vector3(1f, -0.45f, -0.1f), lying), mirror);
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

        static LegPose Leg(float side, Pose pelvis, Vector3 ankle, float bodyYaw, float footYaw, float footPitch, BodyDims dims)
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
                Foot = Quaternion.Euler(footPitch, footYaw, 0f),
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
