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
        /// <summary>Botte qui pend, en l'air (degrés).</summary>
        public float Hang;
        /// <summary>Part de course du pas (0 : marche, 1 : course) : talon ramené vers la fesse, genou haut.</summary>
        public float Run;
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
        /// <summary>Accélération lissée (m/s²), et ce que l'allure donne au tronc.</summary>
        public Vector3 Push;
        public GaitPose Gait;
        /// <summary>Pieds posés en marchant depuis le début (un bruit de pas chacun), et où le dernier s'est posé.</summary>
        public int Landed;
        public Vector3 LandedAt;
        /// <summary>En l'air (chute, fenêtre franchie) : jambes repliées, de 0 à 1.</summary>
        public float Air;
        /// <summary>Depuis quand il ne monte ni ne descend, en l'air (s).</summary>
        public float Level;
        /// <summary>Depuis quand il monte ou descend (s).</summary>
        public float Moving;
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
        /// <summary>En courant, la jambe reste en l'air plus longtemps que l'autre au sol (s) : les deux quittent le sol à chaque foulée.</summary>
        const float RunStepTime = 0.38f;
        /// <summary>De côté, pas chassés : le pied de devant s'écarte, l'autre le rejoint sans le croiser (part de la foulée).</summary>
        const float SideLead = 1.25f, SideFollow = -0.32f;
        /// <summary>Blessé (moins d'un tiers de sa vie) : la jambe gauche fait un grand pas prudent, la droite un pas court ; le corps tombe sur la gauche.</summary>
        const float HurtLead = 1.1f, SoundLead = 0.6f, HurtDip = 0.035f, HurtLean = 5f, HurtRoll = 4f;
        /// <summary>Vitesse à partir de laquelle un pied qui se pose s'entend (m/s).</summary>
        const float HeardFrom = 0.5f;
        /// <summary>Marche au plus haute sous un pied, par rapport au sol du corps ; au-delà de <see cref="Fall"/> sous les deux, il est en l'air (m).</summary>
        public const float Tread = 0.32f, Fall = 0.5f;
        /// <summary>Jambes repliées en l'air : cheville de devant, puis de derrière (m : avant, haut).</summary>
        static readonly Vector2 TuckFront = new Vector2(0.24f, 0.44f), TuckBack = new Vector2(-0.20f, 0.32f);
        /// <summary>Hauteur du sol sous ce point ; null : rien juste dessous.</summary>
        public delegate float? Ground(Vector3 at);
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
        /// <paramref name="bodyYaw"/> : cap du corps (degrés) ; <paramref name="scale"/> : échelle du corps ; <paramref name="trunk"/> : part de
        /// l'allure donnée au tronc (0 au casque, pour soi : la vraie tête commande) ; <paramref name="load"/> : poids de l'arme portée, 0 à 1.
        /// </summary>
        public static FeetState Update(FeetState s, Vector3 idealLeft, Vector3 idealRight, float bodyYaw, float dt, float scale, float trunk = 1f, bool hurt = false, Ground ground = null, float load = 0f)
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
                s.Push = Vector3.zero;
                s.Gait = default;
                s.Air = 0f;
                if (ground != null) { s.Left = Plant(OnTread(idealLeft, idealLeft.y, ground, scale), bodyYaw); s.Right = Plant(OnTread(idealRight, idealRight.y, ground, scale), bodyYaw); }
                return s;
            }
            if (dt > 1e-6f)
            {
                var raw = Vector3.ProjectOnPlane(mid - s.LastMid, Vector3.up) / dt;
                if (raw.magnitude > JumpSpeed * scale) raw = Vector3.zero; // un saut de la tête, pas une course
                raw = Vector3.ClampMagnitude(raw, MaxSpeed * scale);
                var before = s.Velocity;
                s.Velocity = Vector3.Lerp(s.Velocity, raw, 1f - Mathf.Exp(-SpeedSmoothing * dt));
                s.Push = Vector3.Lerp(s.Push, Vector3.ClampMagnitude((s.Velocity - before) / dt, 14f * scale), 1f - Mathf.Exp(-9f * dt));
            }
            var moved = mid - s.LastMid;
            s.LastMid = mid;

            var forward = Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward;
            var toRight = new Vector3(forward.z, 0f, -forward.x);
            // Le bassin recule quand le buste s'engage : les pieds restent dessous.
            var under = -(forward * Mathf.Sin(s.Gait.Lean * Mathf.Deg2Rad) + toRight * Mathf.Sin(s.Gait.Roll * Mathf.Deg2Rad)) * (BodyDims.RefTorsoLength * scale);
            idealLeft += under;
            idealRight += under;
            float speed = s.Velocity.magnitude / scale;
            if (ground != null && Flying(ref s, idealLeft, idealRight, bodyYaw, dt, scale, moved, forward, ground)) return s;
            var (ahead, behind) = Reach(speed);
            float along = speed > 0.05f ? Mathf.Abs(Vector3.Dot(s.Velocity, forward)) / (speed * scale) : 1f;
            float across = speed > 0.05f ? Vector3.Dot(s.Velocity, toRight) / (speed * scale) : 0f; // + vers la droite
            float LeadOf(float side) => Mathf.Lerp(across * side > 0f ? SideLead : SideFollow, 1f, along * along);
            float leadL = LeadOf(-1f), leadR = LeadOf(1f);
            if (hurt) (leadL, leadR) = (leadL * HurtLead, leadR * SoundLead); // il boite : la jambe droite se dépêche de reprendre le poids
            behind = Mathf.Min(behind, Mathf.Lerp(MaxDrift, behind, along));
            float stance = (ahead + behind) / Mathf.Max(speed, 0.01f);
            float running = Mathf.InverseLerp(2.4f, 3.6f, speed) * along;
            float duration = Mathf.Lerp(Mathf.Clamp(stance * SwingShare, MinStepTime, StepTime), RunStepTime, running);
            var lead = speed > 0.01f ? s.Velocity.normalized * (ahead * scale) : Vector3.zero;
            float height = StepLift * Mathf.Lerp(Mathf.Lerp(1f, 1.7f, Mathf.InverseLerp(0.8f, 2.4f, speed)), 4.3f, running);
            float gait = Mathf.InverseLerp(0.4f, 1.2f, speed) * Mathf.Sign(Vector3.Dot(s.Velocity, forward) + 0.01f) * along;
            bool wasLeft = s.Left.Stepping, wasRight = s.Right.Stepping;
            s.Left = Advance(s.Left, idealLeft, lead * leadL, bodyYaw, dt / duration, forward, gait, scale, ground);
            s.Right = Advance(s.Right, idealRight, lead * leadR, bodyYaw, dt / duration, forward, gait, scale, ground);
            if (speed > HeardFrom && (wasLeft && !s.Left.Stepping || wasRight && !s.Right.Stepping))
            {
                s.Landed++;
                s.LandedAt = wasLeft && !s.Left.Stepping ? s.Left.Planted : s.Right.Planted;
            }

            float dl = Away(s.Left.Planted, idealLeft) / scale, dr = Away(s.Right.Planted, idealRight) / scale;
            float tl = Mathf.Abs(Mathf.DeltaAngle(s.Left.Yaw, bodyYaw)), tr = Mathf.Abs(Mathf.DeltaAngle(s.Right.Yaw, bodyYaw));
            // Un pied ne part qu'une demi-foulée après l'autre : ils alternent.
            float half = Mathf.Min(1f, (stance + duration) * 0.5f / duration) - 0.03f;
            var way = speed > 0.05f ? s.Velocity.normalized : forward;
            float soon = behind - speed * (stance + duration) * 0.5f; // là où est l'autre pied quand c'est au tour de celui-ci
            // Il vient de dépasser la portée en marchant (d'un saut d'un coup, chacun son tour suffit).
            bool Late(in FootState f, Vector3 ideal, float d) =>
                !f.Stepping && d > behind + CatchUpMargin && Away(f.Planted, ideal - moved) / scale <= behind + CatchUpMargin;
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
            if (left) { s.Left = Lift(s.Left, idealLeft + lead * leadL, bodyYaw, height, running); s.LastLeft = true; }
            if (right) { s.Right = Lift(s.Right, idealRight + lead * leadR, bodyYaw, height, running); s.LastLeft = false; }

            // En marchant, le corps monte quand il passe au-dessus du pied posé ; en courant c'est l'inverse : il s'y enfonce, et saute d'un pied à l'autre.
            float walk = Mathf.InverseLerp(0.3f, 1.5f, speed), run = Mathf.InverseLerp(2f, 4f, speed);
            float swingL = s.Left.Stepping ? Mathf.Sin(Mathf.PI * s.Left.T) : 0f, swingR = s.Right.Stepping ? Mathf.Sin(Mathf.PI * s.Right.T) : 0f;
            var bob = new Vector2((swingL - swingR) * Mathf.Lerp(SwayWalk, SwayRun, run),
                (2f * Mathf.Max(swingL, swingR) - 1f) * Mathf.Lerp(BobWalk, 0f, run) + (4f * Mathf.Min(swingL, swingR) - 1f) * Mathf.Lerp(0f, BobRun, run)) * (walk * scale);
            float onHurt = hurt ? swingR * walk : 0f;
            bob.y -= onHurt * HurtDip * scale;
            s.Bob = Vector2.Lerp(s.Bob, bob, 1f - Mathf.Exp(-BobSmoothing * dt));
            float gap = Vector3.Dot(Ankle(s.Left, scale) - Ankle(s.Right, scale), forward) / scale;
            var wanted = GaitPose.Of(Vector3.Dot(s.Velocity, forward) / scale, Vector3.Dot(s.Velocity, toRight) / scale, Vector3.Dot(s.Push, forward) / scale, Vector3.Dot(s.Push, toRight) / scale, gap, swingL - swingR);
            if (hurt) wanted = new GaitPose(wanted.Lean + HurtLean * walk, wanted.Roll - HurtRoll * onHurt, wanted.Shoulders, wanted.Hips, wanted.Sag, wanted.Pace);
            s.Gait = GaitPose.Ease(s.Gait, wanted.Loaded(load).Times(trunk), dt);
            return s;
        }

        /// <summary>Distance d'un pied à sa place : une marche d'escalier d'écart en hauteur ne compte pas.</summary>
        static float Away(Vector3 foot, Vector3 ideal)
        {
            var d = ideal - foot;
            d.y = Mathf.Max(0f, Mathf.Abs(d.y) - Tread);
            return d.magnitude;
        }

        /// <summary>Cheville posée sur le vrai sol à cet endroit, s'il est à portée de pied du sol du corps.</summary>
        static Vector3 OnTread(Vector3 ankle, float bodyAnkle, Ground ground, float scale)
        {
            float rest = BodyDims.RefAnkleHeight * scale;
            ankle.y = bodyAnkle;
            if (ground(ankle) is float floor) ankle.y = Mathf.Clamp(floor + rest, bodyAnkle - Tread * scale, bodyAnkle + Tread * scale);
            return ankle;
        }

        /// <summary>En l'air, les jambes se replient, l'une devant ; en touchant le sol, les deux pieds se reposent. Vrai tant qu'il n'a rien sous lui.</summary>
        static bool Flying(ref FeetState s, Vector3 idealLeft, Vector3 idealRight, float yaw, float dt, float scale, Vector3 moved, Vector3 forward, Ground ground)
        {
            // Au sol sans bouger de hauteur, pas besoin de regarder dessous.
            bool level = Mathf.Abs(moved.y) < 0.2f * dt;
            s.Level = level ? s.Level + dt : 0f;
            s.Moving = level ? 0f : s.Moving + dt;
            if (s.Air <= 0f && s.Moving < 0.05f) return false; // une image de travers (taille reçue, position corrigée) n'est pas une chute
            var mid = (idealLeft + idealRight) * 0.5f;
            bool under = ground(mid) is float floor && mid.y - floor < Fall * scale
                || s.Level > 0.15f; // il ne monte ni ne descend plus : posé sur quelque chose qu'on ne voit pas
            if (under)
            {
                if (s.Air > 0.35f)
                {
                    s.Left = Lift(s.Left, idealLeft, yaw, 0f, 0f);
                    s.Right = Lift(s.Right, idealRight, yaw, 0f, 0f);
                    s.Left.T = s.Right.T = 0.45f; // repris à mi-pas : les pieds se tendent vers le sol
                    s.Bob.y = -0.03f * scale;
                }
                s.Air = 0f;
                return false;
            }
            float k = 1f - Mathf.Exp(-13f * dt);
            s.Air = Mathf.Lerp(s.Air, 1f, k);
            FootState Tuck(FootState f, Vector3 ideal, Vector2 to, float pitch)
            {
                var from = Ankle(f, scale) + moved;
                var p = Plant(Vector3.Lerp(from, ideal + (forward * to.x + Vector3.up * to.y) * scale, k), yaw);
                p.Pitch = 0f;
                p.Hang = Mathf.Lerp(f.Hang, pitch, k);
                return p;
            }
            s.Left = Tuck(s.Left, idealLeft, TuckFront, 10f);
            s.Right = Tuck(s.Right, idealRight, TuckBack, 45f);
            s.Bob = Vector2.Lerp(s.Bob, Vector2.zero, k);
            s.Gait = GaitPose.Ease(s.Gait, new GaitPose(s.Gait.Lean, 0f, 0f, 0f, 0f), dt);
            return true;
        }

        static FootState Plant(Vector3 at, float yaw, float pitch = 0f) =>
            new FootState { Planted = at, From = at, To = at, Yaw = yaw, FromYaw = yaw, Pitch = pitch };

        static FootState Lift(FootState f, Vector3 to, float yaw, float height, float run)
        {
            f.Stepping = true;
            f.T = 0f;
            f.From = f.Planted;
            f.FromYaw = f.Yaw;
            f.FromPitch = f.Pitch;
            f.To = to;
            f.Yaw = yaw;
            f.Height = height;
            f.Run = run;
            return f;
        }

        /// <summary>Pas en cours : l'arrivée suit la place visée ; posé au bout. Pied au sol : le talon se lève à mesure que le corps le dépasse.</summary>
        static FootState Advance(FootState f, Vector3 ideal, Vector3 lead, float yaw, float rate, Vector3 forward, float gait, float scale, Ground ground)
        {
            float land = -LandPitch * Mathf.Max(0f, gait);
            if (f.Stepping)
            {
                f.To = ideal + lead;
                if (ground != null) f.To = OnTread(f.To, ideal.y, ground, scale);
                f.Yaw = yaw;
                f.T += rate;
                f.Pitch = Mathf.Lerp(f.FromPitch, land, Mathf.SmoothStep(0f, 1f, f.T));
                if (f.Run > 0f && f.T < 1f) f.Pitch += f.Run * 52f * Mathf.Sin(Mathf.PI * Mathf.Pow(f.T, 0.65f)) * (1f - f.T); // le pied traîne, semelle vers l'arrière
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
                ? Vector3.Lerp(f.From, f.To, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (f.Height * scale * Mathf.Sin(Mathf.PI * Mathf.Pow(t, Mathf.Lerp(1f, 0.72f, f.Run))))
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
