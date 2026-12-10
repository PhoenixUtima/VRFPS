using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Cercle au sol : (x, z) du monde.</summary>
    public readonly struct Circle
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public Circle(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        public bool Contains(Vector2 point) => (point - Center).sqrMagnitude <= Radius * Radius;
        public bool Contains(Vector3 point) => Contains(new Vector2(point.x, point.z));
    }

    /// <summary>
    /// Cercle d'une manche : quatre paliers, chacun attend puis rétrécit vers un cercle tiré au hasard dans le précédent. Tout
    /// vient de la graine : les joueurs ne partagent qu'elle et l'heure de départ.
    /// </summary>
    public sealed class CircleSchedule
    {
        readonly struct Stage
        {
            public readonly float Wait, Shrink, Radius, Damage;
            public Stage(float wait, float shrink, float radius, float damage) { Wait = wait; Shrink = shrink; Radius = radius; Damage = damage; }
        }

        /// <summary>Rayon de départ (m) : une carte de 150 m de côté y tient, coins compris.</summary>
        public const float StartRadius = 110f;

        static readonly Stage[] Stages =
        {
            new Stage(45f, 45f, 60f, 1f), new Stage(40f, 35f, 30f, 2f), new Stage(30f, 30f, 12f, 5f), new Stage(20f, 55f, 0f, 10f),
        };

        public static float TotalSeconds
        {
            get
            {
                float t = 0f;
                foreach (var s in Stages) t += s.Wait + s.Shrink;
                return t;
            }
        }

        readonly Circle[] _circles = new Circle[Stages.Length + 1];

        public CircleSchedule(int seed, Vector2 mapCenter)
        {
            var rng = new System.Random(seed);
            _circles[0] = new Circle(mapCenter, StartRadius);
            for (int i = 0; i < Stages.Length; i++)
            {
                var from = _circles[i];
                float turn = 2f * Mathf.PI * (float)rng.NextDouble(), far = (from.Radius - Stages[i].Radius) * Mathf.Sqrt((float)rng.NextDouble());
                _circles[i + 1] = new Circle(from.Center + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * far, Stages[i].Radius);
            }
        }

        /// <summary>Palier en cours et temps écoulé dedans ; après le dernier : son numéro est le nombre de paliers.</summary>
        static int StageAt(float t, out float into)
        {
            into = Mathf.Max(0f, t);
            for (int i = 0; i < Stages.Length; i++)
            {
                float length = Stages[i].Wait + Stages[i].Shrink;
                if (into < length) return i;
                into -= length;
            }
            return Stages.Length;
        }

        public Circle At(float t)
        {
            int i = StageAt(t, out float into);
            if (i >= Stages.Length) return _circles[Stages.Length];
            float k = Mathf.Clamp01((into - Stages[i].Wait) / Stages[i].Shrink);
            return new Circle(Vector2.Lerp(_circles[i].Center, _circles[i + 1].Center, k), Mathf.Lerp(_circles[i].Radius, _circles[i + 1].Radius, k));
        }

        /// <summary>Cercle vers lequel celui-ci va.</summary>
        public Circle Next(float t) => _circles[Mathf.Min(StageAt(t, out _) + 1, Stages.Length)];

        /// <summary>Secondes avant qu'il bouge ; 0 s'il rétrécit déjà.</summary>
        public float SecondsToMove(float t)
        {
            int i = StageAt(t, out float into);
            return i >= Stages.Length ? 0f : Mathf.Max(0f, Stages[i].Wait - into);
        }

        /// <summary>Points de santé perdus par seconde hors du cercle.</summary>
        public float DamagePerSecond(float t) => Stages[Mathf.Min(StageAt(t, out _), Stages.Length - 1)].Damage;
    }

    public enum BattlePhase : byte { Off, Prepare, Play, Over }

    /// <summary>Manches à la chaîne, tenues par l'hôte : préparation, jeu jusqu'au dernier debout, annonce, suivante.</summary>
    public sealed class BattleRound
    {
        public const float PrepareSeconds = 10f, OverSeconds = 8f;
        public const int Fighters = 5;

        public BattlePhase Phase { get; private set; }
        public float PhaseStart { get; private set; }
        public int Number { get; private set; }
        /// <summary>Dernier debout de la manche finie ; -1 : personne.</summary>
        public int Winner { get; private set; } = -1;

        public void Start(float now)
        {
            Number++;
            Winner = -1;
            Enter(BattlePhase.Prepare, now);
        }

        public void Stop() => Phase = BattlePhase.Off;

        void Enter(BattlePhase phase, float now)
        {
            Phase = phase;
            PhaseStart = now;
        }

        /// <summary>À chaque image, avec le nombre de combattants debout et l'un d'eux. Vrai : la phase vient de changer.</summary>
        public bool Tick(float now, int alive, int lastAlive)
        {
            switch (Phase)
            {
                case BattlePhase.Prepare when now - PhaseStart >= PrepareSeconds && alive >= 2:
                    Enter(BattlePhase.Play, now);
                    return true;
                case BattlePhase.Play when alive <= 1:
                    Winner = alive == 1 ? lastAlive : -1;
                    Enter(BattlePhase.Over, now);
                    return true;
                case BattlePhase.Over when now - PhaseStart >= OverSeconds:
                    Start(now);
                    return true;
                default: return false;
            }
        }

        /// <summary>Bots d'une manche : ceux du menu ; à « Non », de quoi être cinq.</summary>
        public static int BotCount(int setting, int players) => setting > 0 ? setting : Mathf.Max(0, Fighters - players);
    }
}
