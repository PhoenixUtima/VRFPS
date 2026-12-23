using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Un pied : cheville posée au sol (ou pas en cours, de <see cref="From"/> vers <see cref="To"/>) et cap de la botte.</summary>
    public struct FootState
    {
        /// <summary>Cheville posée (pied au sol) ; pendant un pas, son point de départ.</summary>
        public Vector3 Planted;
        /// <summary>Cap de la botte (degrés), celui du corps quand le pied s'est posé.</summary>
        public float Yaw;
        public bool Stepping;
        /// <summary>Pas de rattrapage (départ brusque) : il vise un pas plus loin, deux fois l'avance de marche.</summary>
        public bool CatchUp;
        /// <summary>Pas en cours : départ, arrivée visée (suit la place idéale), cap de départ, avancement 0–1.</summary>
        public Vector3 From, To;
        public float FromYaw, T;
    }

    /// <summary>État explicite des deux pieds, rendu par <see cref="FootPlanter.Update"/> et repassé à l'image suivante.</summary>
    public struct FeetState
    {
        public bool Ready;
        public FootState Left, Right;
        /// <summary>Milieu des places idéales à l'image précédente, et sa vitesse lissée (m/s).</summary>
        public Vector3 LastMid, Velocity;

        public FootState Foot(HandSide side) => side == HandSide.Left ? Left : Right;
    }

    /// <summary>
    /// Pieds plantés de l'avatar (fonction pure, état explicite ; plan 2026-12-10-avatar.md, tâche C).
    /// <list type="bullet">
    /// <item>Un pied reste au sol tant que sa place idéale (sous la hanche, un peu devant) s'en éloigne de moins de
    /// <see cref="MaxDrift"/> et que le corps a tourné de moins de <see cref="MaxTurn"/> depuis qu'il s'est posé.</item>
    /// <item>Au-delà, un pas procédural : arc de <see cref="StepTime"/>, levée de <see cref="StepLift"/>, un seul pied en
    /// l'air à la fois (le plus loin de sa place part le premier).</item>
    /// <item>Départ brusque : si le pied resté au sol s'éloigne de sa place au-delà de <see cref="CatchUpDrift"/> pendant
    /// le pas de l'autre (en marche, pas d'un saut d'un coup), il part aussi (deux pieds brièvement en l'air) et vise un
    /// pas plus loin, pour que les pas s'alternent ensuite : aucun pied posé ne reste hors de portée de la jambe.</item>
    /// <item>En marche (locomotion au stick), le pied vise un peu devant sa place (une demi-durée de pas d'avance) et les
    /// pas raccourcissent avec la vitesse : les pas s'enchaînent, chaque pied posé reste à portée de jambe.</item>
    /// </list>
    /// Longueurs données pour le corps de référence, multipliées par l'échelle du corps.
    /// </summary>
    public static class FootPlanter
    {
        public const float MaxDrift = 0.25f, MaxTurn = 40f, StepTime = 0.25f, StepLift = 0.06f;
        /// <summary>Plus court pas en marche rapide (s), et fenêtre de pas sous la hanche (m, ± la moitié).</summary>
        public const float MinStepTime = 0.12f, StrideWindow = 0.6f;
        /// <summary>Saut au-delà duquel les pieds sont reposés d'un coup (téléportation, apparition), m.</summary>
        public const float SnapDistance = 1.0f;
        /// <summary>Vitesse retenue au plus (m/s) et rapidité du lissage (1/s).</summary>
        public const float MaxSpeed = 4.5f, SpeedSmoothing = 10f;

        /// <summary>Avance du point d'arrivée d'un pas sur la place idéale en marche, au plus (m).</summary>
        public const float MaxLead = 0.15f;
        /// <summary>Écart à sa place (m) au-delà duquel un pied posé part même si l'autre est en l'air (portée de jambe : 0,33).</summary>
        public const float CatchUpDrift = 0.30f;

        /// <summary>
        /// Une image : pas en cours avancés, nouveau pas lancé si un pied est trop loin de sa place (ou trop tourné) et
        /// qu'aucun n'est en l'air. <paramref name="bodyYaw"/> : cap du corps (degrés) ; <paramref name="scale"/> : échelle du corps.
        /// </summary>
        public static FeetState Update(FeetState s, Vector3 idealLeft, Vector3 idealRight, float bodyYaw, float dt, float scale)
        {
            var mid = (idealLeft + idealRight) * 0.5f;
            float snap = SnapDistance * scale;
            if (!s.Ready || Vector3.Distance(mid, s.LastMid) > snap
                || Vector3.Distance(s.Left.Planted, idealLeft) > snap || Vector3.Distance(s.Right.Planted, idealRight) > snap)
            {
                s.Left = Plant(idealLeft, bodyYaw);
                s.Right = Plant(idealRight, bodyYaw);
                s.Ready = true;
                s.LastMid = mid;
                s.Velocity = Vector3.zero;
                return s;
            }
            if (dt > 1e-6f)
            {
                var raw = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(mid - s.LastMid, Vector3.up) / dt, MaxSpeed * scale);
                s.Velocity = Vector3.Lerp(s.Velocity, raw, 1f - Mathf.Exp(-SpeedSmoothing * dt));
            }
            var moved = mid - s.LastMid;
            s.LastMid = mid;

            // En marche : pas plus courts, arrivée une demi-durée de pas devant la place idéale.
            float speed = s.Velocity.magnitude;
            float duration = Mathf.Clamp(StrideWindow * scale / (2f * Mathf.Max(speed, 1e-3f)), MinStepTime, StepTime);
            var lead = Vector3.ClampMagnitude(s.Velocity * (duration * 0.5f), MaxLead * scale);
            float rate = dt / duration;
            s.Left = Advance(s.Left, idealLeft + Lead(s.Left, lead), bodyYaw, rate);
            s.Right = Advance(s.Right, idealRight + Lead(s.Right, lead), bodyYaw, rate);

            float dl = Vector3.Distance(s.Left.Planted, idealLeft), dr = Vector3.Distance(s.Right.Planted, idealRight);
            if (s.Left.Stepping || s.Right.Stepping)
            {
                // Un seul pied en l'air, sauf au départ brusque : le pied resté au sol ne traîne pas hors de portée.
                float catchUp = CatchUpDrift * scale;
                bool Crosses(in FootState f, Vector3 ideal, float d) =>
                    !f.Stepping && d > catchUp && Vector3.Distance(f.Planted, ideal - moved) <= catchUp;
                if (Crosses(s.Left, idealLeft, dl)) s.Left = Lift(s.Left, idealLeft + 2f * lead, bodyYaw, true);
                else if (Crosses(s.Right, idealRight, dr)) s.Right = Lift(s.Right, idealRight + 2f * lead, bodyYaw, true);
                return s;
            }
            float tl = Mathf.Abs(Mathf.DeltaAngle(s.Left.Yaw, bodyYaw)), tr = Mathf.Abs(Mathf.DeltaAngle(s.Right.Yaw, bodyYaw));
            float drift = MaxDrift * scale;
            bool needL = dl > drift || tl > MaxTurn, needR = dr > drift || tr > MaxTurn;
            if (!needL && !needR) return s;
            // Le plus loin de sa place part le premier (à distance égale, le plus tourné ; puis le gauche).
            bool left = needL && (!needR || dl > dr + 1e-4f || (Mathf.Abs(dl - dr) <= 1e-4f && tl >= tr));
            if (left) s.Left = Lift(s.Left, idealLeft + lead, bodyYaw);
            else s.Right = Lift(s.Right, idealRight + lead, bodyYaw);
            return s;
        }

        static FootState Plant(Vector3 at, float yaw) => new FootState { Planted = at, From = at, To = at, Yaw = yaw, FromYaw = yaw };

        /// <summary>Avance de l'arrivée : celle de la marche, doublée pour un pas de rattrapage.</summary>
        static Vector3 Lead(in FootState f, Vector3 lead) => f.CatchUp ? 2f * lead : lead;

        static FootState Lift(FootState f, Vector3 to, float yaw, bool catchUp = false)
        {
            f.Stepping = true;
            f.CatchUp = catchUp;
            f.T = 0f;
            f.From = f.Planted;
            f.FromYaw = f.Yaw;
            f.To = to;
            f.Yaw = yaw;
            return f;
        }

        /// <summary>Pas en cours : l'arrivée suit la place visée, l'avancement grandit ; posé au bout.</summary>
        static FootState Advance(FootState f, Vector3 to, float yaw, float rate)
        {
            if (!f.Stepping) return f;
            f.To = to;
            f.Yaw = yaw;
            f.T += rate;
            if (f.T < 1f) return f;
            return Plant(to, yaw);
        }

        /// <summary>Cheville du pied (au sol, ou sur l'arc du pas).</summary>
        public static Vector3 Ankle(in FootState f, float scale)
        {
            if (!f.Stepping) return f.Planted;
            float t = Mathf.Clamp01(f.T);
            return Vector3.Lerp(f.From, f.To, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (StepLift * scale * Mathf.Sin(Mathf.PI * t));
        }

        /// <summary>Cap de la botte (degrés) : celui du pied posé, ou tournant pendant le pas.</summary>
        public static float FootYaw(in FootState f) =>
            f.Stepping ? Mathf.LerpAngle(f.FromYaw, f.Yaw, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f.T))) : f.Yaw;
    }
}
