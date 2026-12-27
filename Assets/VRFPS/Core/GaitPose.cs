using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Ce que l'allure ajoute au tronc (degrés) : il s'engage dans la course, freine en arrière, penche dans les virages ; bassin et épaules tournent
    /// en sens contraire à chaque pas, et le bassin tombe un peu du côté de la jambe levée. Vide : aucun effet.
    /// </summary>
    public readonly struct GaitPose
    {
        /// <summary>Buste vers l'avant ; vers la droite.</summary>
        public float Lean { get; }
        public float Roll { get; }
        /// <summary>Épaules, puis bassin, autour de la verticale (+ vers la droite) ; bassin de travers (+ hanche gauche plus basse).</summary>
        public float Shoulders { get; }
        public float Hips { get; }
        public float Sag { get; }
        /// <summary>Il avance : 0 arrêté, 1 en marche. Accroupi, il se penche au lieu de marcher sur les talons.</summary>
        public float Pace { get; }

        public GaitPose(float lean, float roll, float shoulders, float hips, float sag, float pace = 0f) { Lean = lean; Roll = roll; Shoulders = shoulders; Hips = hips; Sag = sag; Pace = pace; }

        public const float WalkLean = 2f, RunLean = 11f, BackLean = -3f, StrafeRoll = 3.5f;
        const float PushLean = 1.1f, MostPush = 9f, TurnRoll = 0.9f, MostTurn = 8f;
        const float WalkTwist = 4f, RunTwist = 8f, WalkSag = 3.5f, RunSag = 2.5f;

        /// <summary>L'allure voulue à cet instant, avant lissage.</summary>
        /// <param name="ahead">Vitesse vers l'avant du corps, puis vers sa droite (m/s, corps de référence) ; de même pour l'accélération (m/s²).</param>
        /// <param name="gap">Avance du pied gauche sur le droit (m).</param>
        /// <param name="lifted">Pied gauche levé, moins pied droit levé (0 à 1).</param>
        public static GaitPose Of(float ahead, float right, float pushAhead, float pushRight, float gap, float lifted)
        {
            float speed = Mathf.Sqrt(ahead * ahead + right * right), run = Mathf.InverseLerp(2.2f, 3.8f, speed), walk = Mathf.InverseLerp(0.3f, 1.3f, speed);
            float steady = ahead >= 0f ? Mathf.Lerp(WalkLean, RunLean, run) * walk * Mathf.Clamp01(ahead / Mathf.Max(speed, 0.1f)) : BackLean * walk * Mathf.Clamp01(-ahead);
            float lean = steady + Mathf.Clamp(pushAhead * PushLean, -MostPush, MostPush);
            float roll = Mathf.Clamp(right / 1.8f, -1f, 1f) * StrafeRoll + Mathf.Clamp(pushRight * TurnRoll, -MostTurn, MostTurn);
            float twist = Mathf.Clamp(gap / 0.55f, -1f, 1f) * Mathf.Lerp(WalkTwist, RunTwist, run) * walk;
            return new GaitPose(lean, roll, -twist * 1.1f, twist, lifted * Mathf.Lerp(WalkSag, RunSag, run) * walk, walk);
        }

        /// <summary>Arme lourde portée devant soi (0 à 1) : le buste recule pour la porter, les épaules tournent moins et penchent de son côté.</summary>
        public GaitPose Loaded(float load) => load <= 0f ? this
            : new GaitPose(Lean - LoadLean * load, Roll + LoadRoll * load, Shoulders * (1f - 0.5f * load), Hips, Sag * (1f + 0.5f * load), Pace);
        const float LoadLean = 4.5f, LoadRoll = 2.5f;

        public GaitPose Times(float k) => new GaitPose(Lean * k, Roll * k, Shoulders * k, Hips * k, Sag * k, Pace * k);

        /// <summary>Se rapproche : le buste lentement, comme une masse ; les torsions suivent les pas.</summary>
        public static GaitPose Ease(in GaitPose a, in GaitPose b, float dt)
        {
            float slow = 1f - Mathf.Exp(-7f * dt), quick = 1f - Mathf.Exp(-18f * dt);
            return new GaitPose(Mathf.Lerp(a.Lean, b.Lean, slow), Mathf.Lerp(a.Roll, b.Roll, slow), Mathf.Lerp(a.Shoulders, b.Shoulders, quick), Mathf.Lerp(a.Hips, b.Hips, quick), Mathf.Lerp(a.Sag, b.Sag, quick), Mathf.Lerp(a.Pace, b.Pace, slow));
        }
    }
}
