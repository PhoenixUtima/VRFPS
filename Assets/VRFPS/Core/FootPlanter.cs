using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Un pied : cheville posée au sol (ou pas en cours, de <see cref="From"/> vers <see cref="To"/>) et cap de la botte.</summary>
    public struct FootState
    {
        /// <summary>Cheville posée à plat (pied au sol) ; pendant un pas, son point de départ.</summary>
        public Vector3 Planted;
        /// <summary>Cap de la botte (degrés), celui du corps quand le pied s'est posé.</summary>
        public float Yaw;
        public bool Stepping;
        /// <summary>Pas en cours : départ, arrivée visée (suit la place idéale), cap de départ, avancement 0–1, levée (m).</summary>
        public Vector3 From, To;
        public float FromYaw, T, Height;
        /// <summary>Botte penchée (degrés) : + talon levé, il pousse sur la pointe ; − pointe levée, il se pose sur le talon.</summary>
        public float Pitch;
        public float FromPitch;
    }

    /// <summary>État explicite des deux pieds, rendu par <see cref="FootPlanter.Update"/> et repassé à l'image suivante.</summary>
    public struct FeetState
    {
        public bool Ready;
        public FootState Left, Right;
        /// <summary>Milieu des places idéales à l'image précédente, et sa vitesse lissée (m/s).</summary>
        public Vector3 LastMid, Velocity;
        /// <summary>Balancement du corps au rythme des pas (m) : x vers la droite, y vers le haut, haut à mi-pas, bas quand un pied se pose.</summary>
        public Vector2 Bob;
        /// <summary>Le dernier pied parti est le gauche : au droit, maintenant.</summary>
        public bool LastLeft;

        public FootState Foot(HandSide side) => side == HandSide.Left ? Left : Right;
    }

    /// <summary>
    /// Pieds plantés de l'avatar (fonction pure, état explicite).
    /// <list type="bullet">
    /// <item>À l'arrêt, un pied reste au sol tant que sa place idéale (sous la hanche, un peu devant) s'en éloigne de moins de
    /// <see cref="MaxDrift"/> et que le corps a tourné de moins de <see cref="MaxTurn"/> depuis qu'il s'est posé ; au-delà, un pas.</item>
    /// <item>En marche, de vraies foulées : le pied se pose loin devant sur le talon, reste planté, pousse loin derrière sur la
    /// pointe, puis passe devant. Plus on va vite, plus la foulée est longue (<see cref="Reach"/>) ; les deux pieds alternent, un seul
    /// en l'air en marchant, les deux par instants en courant.</item>
    /// <item>Départ brusque : le pied resté au sol part aussi s'il s'éloigne trop de sa place : jamais hors de portée de la jambe.</item>
    /// </list>
    /// Longueurs données pour le corps de référence, multipliées par l'échelle du corps.
    /// </summary>
    public static class FootPlanter
    {
        public const float MaxDrift = 0.25f, MaxTurn = 40f, StepTime = 0.34f, StepLift = 0.06f;
        /// <summary>Plus court pas, en courant (s).</summary>
        public const float MinStepTime = 0.26f;
        /// <summary>En marchant, un pied se pose un peu avant que l'autre parte.</summary>
        const float SwingShare = 0.86f;
        /// <summary>Saut au-delà duquel les pieds sont reposés d'un coup (téléportation, apparition), m.</summary>
        public const float SnapDistance = 1.2f;
        /// <summary>Vitesse retenue au plus (m/s) et rapidité du lissage (1/s).</summary>
        public const float MaxSpeed = 4.5f, SpeedSmoothing = 10f;
        /// <summary>Plus vite que cela (m/s), ce n'est pas un déplacement.</summary>
        const float JumpSpeed = 9f;
        /// <summary>Un pied posé ne reste jamais plus loin de sa place (m), même l'autre en l'air.</summary>
        public const float CatchUpMargin = 0.09f;
        /// <summary>Botte tout à fait penchée (degrés) : talon levé en poussant, pointe levée en se posant.</summary>
        public const float PushPitch = 42f, LandPitch = 16f;
        /// <summary>Pointe et talon de la botte, vus de la cheville (m, × échelle) : elle bascule autour d'eux.</summary>
        static readonly Vector3 Toe = new Vector3(0f, -BodyDims.RefAnkleHeight, 0.13f), Heel = new Vector3(0f, -BodyDims.RefAnkleHeight, -0.05f);
        /// <summary>Balancement du corps en marchant et en courant (m) : haut-bas, côté.</summary>
        const float BobWalk = 0.018f, BobRun = 0.034f, SwayWalk = 0.013f, SwayRun = 0.016f, BobSmoothing = 16f;

        /// <summary>
        /// Foulée à cette vitesse (m/s, corps de référence) : le pied se pose <c>ahead</c> devant sa place idéale et la quitte
        /// <c>behind</c> derrière elle (m).
        /// </summary>
        public static (float ahead, float behind) Reach(float speed) =>
            (Mathf.Min(0.30f, 0.15f * speed), Mathf.Lerp(MaxDrift, 0.40f, Mathf.InverseLerp(0.5f, 2f, speed)));

        /// <summary>
        /// Une image : pas en cours avancés, nouveau pas lancé si un pied est trop loin de sa place (ou trop tourné).
        /// <paramref name="bodyYaw"/> : cap du corps (degrés) ; <paramref name="scale"/> : échelle du corps.
        /// </summary>
        public static FeetState Update(FeetState s, Vector3 idealLeft, Vector3 idealRight, float bodyYaw, float dt, float scale)
        {
            var mid = (idealLeft + idealRight) * 0.5f;
            float snap = SnapDistance * scale;
            if (!s.Ready || Vector3.Distance(mid, s.LastMid) > snap
                || Vector3.Distance(s.Left.Planted, idealLeft) > snap && !s.Left.Stepping
                || Vector3.Distance(s.Right.Planted, idealRight) > snap && !s.Right.Stepping)
            {
                s.Left = Plant(idealLeft, bodyYaw);
                s.Right = Plant(idealRight, bodyYaw);
                s.Ready = true;
                s.LastMid = mid;
                s.Velocity = Vector3.zero;
                s.Bob = Vector2.zero;
                return s;
            }
            if (dt > 1e-6f)
            {
                var raw = Vector3.ProjectOnPlane(mid - s.LastMid, Vector3.up) / dt;
                if (raw.magnitude > JumpSpeed * scale) raw = Vector3.zero; // un saut de la tête, pas une course
                raw = Vector3.ClampMagnitude(raw, MaxSpeed * scale);
                s.Velocity = Vector3.Lerp(s.Velocity, raw, 1f - Mathf.Exp(-SpeedSmoothing * dt));
            }
            var moved = mid - s.LastMid;
            s.LastMid = mid;

            var forward = Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward;
            float speed = s.Velocity.magnitude / scale;
            var (ahead, behind) = Reach(speed);
            // De côté, les jambes se croiseraient : foulée plus courte.
            float along = speed > 0.05f ? Mathf.Abs(Vector3.Dot(s.Velocity, forward)) / (speed * scale) : 1f;
            ahead *= Mathf.Lerp(0.5f, 1f, along);
            behind = Mathf.Min(behind, Mathf.Lerp(MaxDrift, behind, along));
            float stance = (ahead + behind) / Mathf.Max(speed, 0.01f);
            float duration = Mathf.Clamp(stance * SwingShare, MinStepTime, StepTime);
            var lead = speed > 0.01f ? s.Velocity.normalized * (ahead * scale) : Vector3.zero;
            float height = StepLift * Mathf.Lerp(1f, 2.4f, Mathf.InverseLerp(0.8f, 4f, speed));
            float gait = Mathf.InverseLerp(0.4f, 1.2f, speed) * Mathf.Sign(Vector3.Dot(s.Velocity, forward) + 0.01f) * along;
            s.Left = Advance(s.Left, idealLeft, lead, bodyYaw, dt / duration, forward, gait, scale);
            s.Right = Advance(s.Right, idealRight, lead, bodyYaw, dt / duration, forward, gait, scale);

            float dl = Vector3.Distance(s.Left.Planted, idealLeft) / scale, dr = Vector3.Distance(s.Right.Planted, idealRight) / scale;
            float tl = Mathf.Abs(Mathf.DeltaAngle(s.Left.Yaw, bodyYaw)), tr = Mathf.Abs(Mathf.DeltaAngle(s.Right.Yaw, bodyYaw));
            // Un pied ne part qu'une demi-foulée après l'autre : ils alternent.
            float half = Mathf.Min(1f, (stance + duration) * 0.5f / duration) - 0.03f;
            var way = speed > 0.05f ? s.Velocity.normalized : forward;
            float soon = behind - speed * (stance + duration) * 0.5f; // là où est l'autre pied quand c'est au tour de celui-ci
            // Il vient de dépasser la portée en marchant (d'un saut d'un coup, chacun son tour suffit).
            bool Late(in FootState f, Vector3 ideal, float d) =>
                !f.Stepping && d > behind + CatchUpMargin && Vector3.Distance(f.Planted, ideal - moved) / scale <= behind + CatchUpMargin;
            bool Leaves(in FootState f, Vector3 ideal, float d, float turned, bool turn, in FootState other, Vector3 otherIdeal)
            {
                if (f.Stepping) return false;
                if (Late(f, ideal, d)) return true;
                if (other.Stepping) return speed > 2.5f && other.T >= half && d > behind * 0.5f;
                if (d > behind || turned > MaxTurn) return turn || speed < 1f || turned > MaxTurn;
                // Foulées trop rapprochées (départ, virage) : il part plus tôt, pour retomber en cadence.
                return turn && speed > 1f && Vector3.Dot(ideal - f.Planted, way) > 0.04f * scale
                    && Vector3.Dot(otherIdeal - other.Planted, way) >= soon * scale;
            }
            bool left = Leaves(s.Left, idealLeft, dl, tl, !s.LastLeft, s.Right, idealRight),
                right = Leaves(s.Right, idealRight, dr, tr, s.LastLeft, s.Left, idealLeft);
            // Le plus loin de sa place part le premier (à distance égale, le plus tourné ; puis le gauche).
            if (left && right)
            {
                left = dl > dr + 1e-4f || (Mathf.Abs(dl - dr) <= 1e-4f && tl >= tr);
                right = !left;
            }
            if (left) { s.Left = Lift(s.Left, idealLeft + lead, bodyYaw, height); s.LastLeft = true; }
            if (right) { s.Right = Lift(s.Right, idealRight + lead, bodyYaw, height); s.LastLeft = false; }

            // Le corps monte quand il passe au-dessus du pied posé, et penche un peu de son côté.
            float walk = Mathf.InverseLerp(0.3f, 1.5f, speed), run = Mathf.InverseLerp(2f, 4f, speed);
            float swingL = s.Left.Stepping ? Mathf.Sin(Mathf.PI * s.Left.T) : 0f, swingR = s.Right.Stepping ? Mathf.Sin(Mathf.PI * s.Right.T) : 0f;
            var bob = new Vector2((swingL - swingR) * Mathf.Lerp(SwayWalk, SwayRun, run),
                (2f * Mathf.Max(swingL, swingR) - 1f) * Mathf.Lerp(BobWalk, BobRun, run)) * (walk * scale);
            s.Bob = Vector2.Lerp(s.Bob, bob, 1f - Mathf.Exp(-BobSmoothing * dt));
            return s;
        }

        static FootState Plant(Vector3 at, float yaw, float pitch = 0f) =>
            new FootState { Planted = at, From = at, To = at, Yaw = yaw, FromYaw = yaw, Pitch = pitch };

        static FootState Lift(FootState f, Vector3 to, float yaw, float height)
        {
            f.Stepping = true;
            f.T = 0f;
            f.From = f.Planted;
            f.FromYaw = f.Yaw;
            f.FromPitch = f.Pitch;
            f.To = to;
            f.Yaw = yaw;
            f.Height = height;
            return f;
        }

        /// <summary>Pas en cours : l'arrivée suit la place visée ; posé au bout. Pied au sol : le talon se lève à mesure que le corps le dépasse.</summary>
        static FootState Advance(FootState f, Vector3 ideal, Vector3 lead, float yaw, float rate, Vector3 forward, float gait, float scale)
        {
            float land = -LandPitch * Mathf.Max(0f, gait);
            if (f.Stepping)
            {
                f.To = ideal + lead;
                f.Yaw = yaw;
                f.T += rate;
                f.Pitch = Mathf.Lerp(f.FromPitch, land, Mathf.SmoothStep(0f, 1f, f.T));
                return f.T < 1f ? f : Plant(f.To, yaw, land);
            }
            float past = Vector3.Dot(ideal - f.Planted, forward) / scale; // devant sa place : négatif
            float pitch = past >= 0f ? PushPitch * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.46f, past))
                : -LandPitch * Mathf.InverseLerp(0.16f, 0.30f, -past);
            f.Pitch = Mathf.MoveTowards(f.Pitch, pitch * Mathf.Max(0f, gait), 900f * rate * StepTime);
            return f;
        }

        /// <summary>Cheville du pied : au sol (levée quand la botte bascule sur sa pointe), ou sur l'arc du pas.</summary>
        public static Vector3 Ankle(in FootState f, float scale)
        {
            float t = Mathf.Clamp01(f.T);
            var at = f.Stepping
                ? Vector3.Lerp(f.From, f.To, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (f.Height * scale * Mathf.Sin(Mathf.PI * t))
                : f.Planted;
            if (f.Pitch == 0f) return at;
            var pivot = (f.Pitch > 0f ? Toe : Heel) * scale;
            var turn = Quaternion.Euler(0f, FootYaw(f), 0f);
            return at + turn * (pivot - Quaternion.Euler(f.Pitch, 0f, 0f) * pivot);
        }

        /// <summary>Cap de la botte (degrés) : celui du pied posé, ou tournant pendant le pas.</summary>
        public static float FootYaw(in FootState f) =>
            f.Stepping ? Mathf.LerpAngle(f.FromYaw, f.Yaw, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f.T))) : f.Yaw;

        /// <summary>Descente du bassin qui laisse aux jambes la longueur de la foulée (m, × échelle).</summary>
        public static float HipDrop(in FeetState s, float scale) =>
            0.03f * Mathf.InverseLerp(0.4f, 2f, s.Velocity.magnitude / scale);
    }
}
