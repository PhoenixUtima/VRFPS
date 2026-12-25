using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Souffle d'un joueur, sans barre : plus il court, plus on l'entend, jusqu'à un plafond ; ensuite c'est le temps de récupération qui s'allonge.
    /// </summary>
    public sealed class Breath
    {
        /// <summary>Course jusqu'au plafond, puis jusqu'à la plus longue récupération (s).</summary>
        public const float FullAfter = 16f, SpentAfter = 40f;
        /// <summary>Récupération arrêté : depuis le plafond, et ce que la course d'après y ajoute au plus (s). En marchant, plus lente.</summary>
        public const float Rest = 9f, MoreRest = 14f, WalkingRest = 0.55f;
        /// <summary>On commence à l'entendre à cette force ; un bot l'entend de là, essoufflé à fond (m).</summary>
        public const float Heard = 0.22f, Farthest = 13f;
        /// <summary>Un pas de course, un pas de marche s'entendent jusque-là (m) ; accroupi, aucun bruit.</summary>
        public const float RunStep = 17f, WalkStep = 8f;
        /// <summary>Au-dessus de cette allure (m/s), on court.</summary>
        public const float RunsAt = 2.95f;

        /// <summary>Force du souffle, 0 à 1.</summary>
        public float Effort { get; private set; }
        /// <summary>Course faite au plafond, 0 à 1 : elle se paie en récupération.</summary>
        public float Debt { get; private set; }

        public void Tick(float speed, float dt)
        {
            if (speed > RunsAt)
            {
                if (Effort >= 1f) Debt = Mathf.Min(1f, Debt + dt / SpentAfter);
                Effort = Mathf.Min(1f, Effort + dt / FullAfter);
                return;
            }
            if (speed > 0.4f) dt *= WalkingRest;
            if (Debt > 0f) { Debt = Mathf.Max(0f, Debt - dt / MoreRest); return; }
            Effort = Mathf.Max(0f, Effort - dt / Rest);
        }

        /// <summary>Volume, 0 à 1.</summary>
        public float Loud => Mathf.InverseLerp(Heard, 1f, Effort);
        /// <summary>Durée d'une respiration (s).</summary>
        public float Cycle => Mathf.Lerp(3f, 1.15f, Effort);
        /// <summary>Un bot l'entend jusque-là (m).</summary>
        public float Reach => Loud <= 0f ? 0f : Mathf.Lerp(3f, Farthest, Loud);
    }
}
