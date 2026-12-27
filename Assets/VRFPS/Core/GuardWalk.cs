using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Un endroit où le garde s'arrête : sa place au sol, vers où il regarde, combien de temps, l'arme levée ou non.</summary>
    [Serializable]
    public struct GuardStop
    {
        public Vector2 At;
        public float Yaw, Seconds;
        [Range(0f, 1f)] public float Aim;
        public GuardStop(float x, float z, float yaw, float seconds, float aim = 0f) => (At, Yaw, Seconds, Aim) = (new Vector2(x, z), yaw, seconds, aim);
    }

    /// <summary>Ronde d'un garde de l'accueil : il va d'un arrêt à un autre, pris au hasard, se tourne, attend, lève parfois son arme.</summary>
    public sealed class GuardWalk
    {
        public const float Pace = 0.75f, TurnSpeed = 130f, Raise = 0.9f;
        readonly GuardStop[] _stops;
        readonly System.Random _dice;
        float _left;

        public int Stop { get; private set; }
        public Vector2 At { get; private set; }
        public float Yaw { get; private set; }
        public float Aim { get; private set; }
        public bool Walking { get; private set; }

        public GuardWalk(GuardStop[] stops, int seed)
        {
            _stops = stops;
            _dice = new System.Random(seed);
            (At, Yaw) = (stops[0].At, stops[0].Yaw);
            _left = Stay();
        }

        float Stay() => _stops[Stop].Seconds * (0.7f + 0.6f * (float)_dice.NextDouble());

        public void Step(float dt)
        {
            var stop = _stops[Stop];
            var way = stop.At - At;
            float far = way.magnitude;
            Walking = far > 1e-3f;
            float want = stop.Yaw;
            if (Walking)
            {
                // Trois pas ou plus : il se tourne d'abord vers où il va ; sinon il se décale en regardant déjà par là.
                if (far > 0.35f) want = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(Yaw, want)) < 50f && Aim < 0.3f) At = Vector2.MoveTowards(At, stop.At, Pace * dt);
            }
            else if (_stops.Length > 1 && (_left -= dt) <= 0f)
            {
                Stop = (Stop + 1 + _dice.Next(_stops.Length - 1)) % _stops.Length;
                _left = Stay();
            }
            float turn = Mathf.DeltaAngle(Yaw, want);
            Yaw += Mathf.Clamp(turn * 3.2f, -TurnSpeed, TurnSpeed) * Mathf.Min(dt, 0.1f);
            // L'arme ne monte qu'une fois en place et tourné, pas dès l'arrivée ; elle redescend avant de repartir.
            float up = !Walking && Mathf.Abs(turn) < 12f && _left > 1.5f ? stop.Aim : 0f;
            Aim = Mathf.MoveTowards(Aim, up, dt / Raise);
        }
    }
}
