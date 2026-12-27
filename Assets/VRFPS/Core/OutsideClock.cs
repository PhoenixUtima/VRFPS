namespace VRFPS.Core
{
    /// <summary>Le dehors de l'accueil change de temps en temps : une vue différente à chaque lancement, puis un long fondu vers une autre.</summary>
    public sealed class OutsideClock
    {
        public const float Stay = 80f, Fade = 9f;
        readonly System.Random _dice;
        readonly int _views;
        float _time;

        public int From { get; private set; }
        public int To { get; private set; }
        /// <summary>0 : la vue de départ ; 1 : la suivante.</summary>
        public float Mix { get; private set; }

        public OutsideClock(int views, int last, int seed)
        {
            _views = views;
            _dice = new System.Random(seed);
            From = Other(last);
            To = Other(From);
        }

        int Other(int not) => _views < 2 ? 0 : not < 0 || not >= _views ? _dice.Next(_views) : (not + 1 + _dice.Next(_views - 1)) % _views;

        public void Step(float dt)
        {
            if (_views < 2) return;
            _time += dt;
            if (_time >= Stay + Fade)
            {
                _time = 0f;
                From = To;
                To = Other(From);
            }
            float t = _time <= Stay ? 0f : (_time - Stay) / Fade;
            Mix = t * t * (3f - 2f * t);
        }
    }
}
