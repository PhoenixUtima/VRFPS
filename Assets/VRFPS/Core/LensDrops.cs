using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Gouttes d'eau sur l'objectif de la caméra portée. Elles tombent, restent collées tant qu'elles sont petites, se rejoignent, coulent quand
    /// elles sont lourdes en laissant une traînée, et l'inertie les chasse quand la caméra tourne vite. Mesures en hauteurs d'écran, y vers le haut.
    /// </summary>
    public sealed class LensDrops
    {
        public struct Drop
        {
            public Vector2 At, Speed;
            public float Radius, Seed;
            /// <summary>Rayon à partir duquel celle-ci coule : le verre n'est pas propre partout pareil.</summary>
            public float Holds;
            public float Trail;
        }

        public const float Smallest = 0.0026f, Biggest = 0.034f;
        /// <summary>Vitesse de rotation (hauteurs d'écran par seconde) sous laquelle rien ne bouge : viser ne chasse pas l'eau.</summary>
        public const float Calm = 1.1f;

        readonly Drop[] _drops;
        uint _random;
        float _due;

        public LensDrops(int most, uint seed = 1) { _drops = new Drop[most]; _random = seed | 1u; }

        public int Count { get; private set; }
        public Drop this[int i] => _drops[i];

        float Next()
        {
            _random ^= _random << 13; _random ^= _random >> 17; _random ^= _random << 5;
            return (_random & 0xFFFFFF) / 16777216f;
        }

        public void Clear() { Count = 0; _due = 0f; }

        public void Add(Vector2 at, float radius)
        {
            if (Count < _drops.Length) _drops[Count++] = new Drop { At = at, Radius = Mathf.Min(radius, Biggest), Seed = Next(), Holds = Mathf.Lerp(0.0115f, 0.019f, Next()) };
        }

        void Remove(int i) => _drops[i] = _drops[--Count];

        /// <param name="rain">Pluie qui atteint l'objectif, 0 à 1.</param>
        /// <param name="aspect">Largeur de l'image sur sa hauteur.</param>
        /// <param name="down">Bas du monde vu dans l'image : (0, −1) caméra droite, court si elle regarde le ciel ou le sol.</param>
        /// <param name="turn">Rotation de la caméra, en hauteurs d'écran par seconde : x vers la droite, y vers le haut.</param>
        public void Step(float dt, float rain, float aspect, Vector2 down, Vector2 turn)
        {
            dt = Mathf.Min(dt, 0.05f);
            _due += dt * rain * 30f;
            for (; _due >= 1f; _due -= 1f)
            {
                float big = Next();
                Add(new Vector2(Next() * aspect, Next()), Mathf.Lerp(0.0032f, 0.0185f, big * big * big));
            }
            float swing = turn.magnitude;
            var push = swing > Calm ? -turn * ((swing - Calm) / swing) : Vector2.zero;
            for (int i = Count - 1; i >= 0; i--)
            {
                var d = _drops[i];
                float weight = d.Radius / 0.02f;
                bool runs = d.Radius > d.Holds;
                var pull = Vector2.zero;
                if (runs) pull += down * (0.55f * weight);
                // Plus la goutte est grosse, moins elle tient ; les plus fines restent.
                if (push != Vector2.zero && d.Radius > 0.0045f) pull += push * (2.2f * weight);
                if (pull == Vector2.zero) d.Speed = Vector2.MoveTowards(d.Speed, Vector2.zero, dt * 3f);
                else
                {
                    // Elle avance par à-coups, et dévie un peu : le verre accroche.
                    float catches = 0.55f + 0.45f * Mathf.Sin((d.At.x * 31f + d.At.y * 47f + d.Seed * 40f));
                    d.Speed += (pull - d.Speed * 3.2f) * (dt * (0.4f + catches));
                    d.Speed = Vector2.ClampMagnitude(d.Speed, 2.5f);
                    float pace = d.Speed.magnitude;
                    d.At += new Vector2(-d.Speed.y, d.Speed.x) * (dt * 0.25f * Mathf.Sin(d.At.y * 60f + d.Seed * 90f));
                    d.Trail += pace * dt;
                    if (d.Trail > 0.028f + 0.03f * d.Seed)
                    {
                        d.Trail = 0f;
                        float left = d.Radius * Mathf.Lerp(0.2f, 0.34f, Next());
                        if (left > Smallest)
                        {
                            Add(d.At - d.Speed.normalized * (d.Radius * 1.5f), left);
                            d.Radius = Mathf.Pow(Mathf.Max(0f, d.Radius * d.Radius * d.Radius - left * left * left * 1.6f), 1f / 3f);
                        }
                    }
                }
                d.At += d.Speed * dt;
                d.Radius -= dt * (rain > 0.02f ? 0.00012f : 0.0005f); // sèche, plus vite à l'abri
                _drops[i] = d;
                if (d.Radius < Smallest || d.At.x < -0.05f || d.At.x > aspect + 0.05f || d.At.y < -0.05f || d.At.y > 1.05f) Remove(i);
            }
            Join();
        }

        void Join()
        {
            for (int i = 0; i < Count; i++)
                for (int j = Count - 1; j > i; j--)
                {
                    var a = _drops[i];
                    var b = _drops[j];
                    float reach = (a.Radius + b.Radius) * 0.78f;
                    if ((a.At - b.At).sqrMagnitude > reach * reach) continue;
                    float va = a.Radius * a.Radius * a.Radius, vb = b.Radius * b.Radius * b.Radius, all = va + vb;
                    var kept = va >= vb ? a : b;
                    kept.At = va >= vb ? Vector2.Lerp(a.At, b.At, vb / all * 0.5f) : Vector2.Lerp(b.At, a.At, va / all * 0.5f);
                    kept.Speed = (a.Speed * va + b.Speed * vb) / all;
                    kept.Radius = Mathf.Min(Biggest, Mathf.Pow(all, 1f / 3f));
                    _drops[i] = kept;
                    Remove(j);
                }
        }
    }
}
