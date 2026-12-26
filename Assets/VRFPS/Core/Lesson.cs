namespace VRFPS.Core
{
    /// <summary>Étapes de l'entraînement, dans l'ordre.</summary>
    public enum LessonStep : byte { Look, Run, Crouch, Prone, Stand, Lean, Take, Shoot, Reload, Strike, Mark, End }

    /// <summary>Ce que le joueur fait pendant cette image.</summary>
    public struct LessonSight
    {
        /// <summary>Chemin fait (m) et regard tourné (degrés) depuis l'image d'avant.</summary>
        public float Walked, Turned, Lean;
        public bool Running, Crouched, Prone, Armed, Aiming, Reloading, Striking, Marked;
        /// <summary>Balles dans l'arme tenue.</summary>
        public int Rounds;
    }

    /// <summary>Entraînement (calculs purs) : une seule consigne à la fois, qui passe à la suivante quand le geste est fait. Tout se saute.</summary>
    public sealed class Lesson
    {
        /// <summary>Temps où l'étape réussie reste montrée, et où la dernière ligne reste (s).</summary>
        public const float Praise = 0.8f, Farewell = 7f;
        public const int Count = (int)LessonStep.End, Shots = 3;

        public LessonStep Step { get; private set; }
        /// <summary>Le geste vient d'être fait.</summary>
        public bool Done { get; private set; }
        public bool Over { get; private set; }

        /// <summary>Étape montrée : sans arme en main, les gestes d'arme redemandent d'abord d'en prendre une.</summary>
        public LessonStep Shown => !Done && !_armed && (Step == LessonStep.Shoot || Step == LessonStep.Reload) ? LessonStep.Take : Step;

        float _walked, _turned, _since, _clock;
        int _rounds = -1, _shots;
        bool _armed;

        public void Update(LessonSight s, float dt)
        {
            if (Over) return;
            _clock += dt;
            _armed = s.Armed;
            int before = _rounds;
            _rounds = s.Armed ? s.Rounds : -1;
            if (Step == LessonStep.End) { Over = _clock >= Farewell; return; }
            if (Done)
            {
                if (_clock - _since >= Praise) Go(Step + 1);
                return;
            }
            if (!Made(s, before)) return;
            Done = true;
            _since = _clock;
        }

        bool Made(LessonSight s, int before)
        {
            switch (Step)
            {
                case LessonStep.Look: 
                    _walked += s.Walked;
                    _turned += s.Turned;
                    return _walked > 2f && _turned > 60f;
                case LessonStep.Run: return s.Running && (_walked += s.Walked) > 4f;
                case LessonStep.Crouch: return s.Crouched;
                case LessonStep.Prone: return s.Prone;
                case LessonStep.Stand: return !s.Prone && !s.Crouched;
                case LessonStep.Lean: return s.Lean > 0.6f;
                case LessonStep.Take: return s.Armed;
                case LessonStep.Shoot:
                    if (s.Armed && s.Aiming && before > s.Rounds) _shots++;
                    return _shots >= Shots;
                case LessonStep.Reload:
                    _loaded |= s.Armed && before >= 0 && s.Rounds > before;
                    return _loaded && s.Armed && !s.Reloading;
                case LessonStep.Strike: return s.Striking;
                default: return s.Marked;
            }
        }

        bool _loaded;

        void Go(LessonStep step)
        {
            Step = step;
            Done = false;
            _clock = _walked = _turned = 0f;
            _shots = 0;
            _loaded = false;
        }

        /// <summary>Passe à l'étape suivante sans la faire ; après la dernière, c'est fini.</summary>
        public void Skip()
        {
            if (Step == LessonStep.End) Over = true;
            else Go(Step + 1);
        }

        public void Stop() => Over = true;
    }
}
