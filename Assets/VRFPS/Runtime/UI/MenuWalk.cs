using UnityEngine;
using VRFPS.Audio;
using VRFPS.Desktop;

namespace VRFPS.UI
{
    /// <summary>
    /// Trajet à pied de la caméra du menu, à l'écran seulement : elle se tourne vers son chemin, marche en se balançant un peu, puis se met en place.
    /// Le balancement s'éteint avec « vue stable ». Au casque, la vue n'est jamais déplacée ainsi.
    /// </summary>
    public sealed class MenuWalk
    {
        /// <summary>Allure (m/s), longueur d'un pas (m), durée la plus courte et la plus longue (s).</summary>
        const float Pace = 2.6f, Stride = 0.72f, Shortest = 0.9f, Longest = 3.4f;
        const int Slices = 48;

        readonly Vector3[] _way = new Vector3[Slices + 1];
        readonly float[] _run = new float[Slices + 1];
        readonly Quaternion _from, _to;
        readonly float _seconds;
        float _time;
        int _steps;

        public float Part => Mathf.Clamp01(_time / _seconds);
        public bool Done => _time >= _seconds;

        /// <param name="points">Par où passer, départ et arrivée compris.</param>
        public MenuWalk(Vector3[] points, Quaternion from, Quaternion to)
        {
            (_from, _to) = (from, to);
            int n = points.Length;
            for (int i = 0; i <= Slices; i++)
            {
                float u = i * (n - 1f) / Slices;
                int k = Mathf.Min((int)u, n - 2);
                u -= k;
                Vector3 a = points[Mathf.Max(0, k - 1)], b = points[k], c = points[k + 1], d = points[Mathf.Min(n - 1, k + 2)];
                Vector3 m = (c - a) * 0.35f, q = (d - b) * 0.35f; // tangentes courtes : il coupe à peine les angles
                float u2 = u * u, u3 = u2 * u;
                _way[i] = b * (2f * u3 - 3f * u2 + 1f) + m * (u3 - 2f * u2 + u) + c * (-2f * u3 + 3f * u2) + q * (u3 - u2);
                if (i > 0) _run[i] = _run[i - 1] + Vector3.Distance(_way[i - 1], _way[i]);
            }
            _seconds = Mathf.Clamp(_run[Slices] / Pace, Shortest, Longest);
        }

        /// <summary>Un clic : tout de suite au bout.</summary>
        public void Finish() => _time = _seconds;

        Vector3 At(float length)
        {
            int i = 1;
            while (i < Slices && _run[i] < length) i++;
            float part = _run[i] - _run[i - 1];
            return Vector3.Lerp(_way[i - 1], _way[i], part < 1e-5f ? 1f : (length - _run[i - 1]) / part);
        }

        public Pose Step(float dt)
        {
            _time += dt;
            float k = Part, whole = _run[Slices];
            const float ramp = 0.2f; // départ et arrivée : on accélère, on ralentit
            float eased = k < ramp ? k * k / (2f * ramp) : k > 1f - ramp ? 1f - ramp - (1f - k) * (1f - k) / (2f * ramp) : k - ramp * 0.5f;
            float gone = whole * eased / (1f - ramp);
            var at = At(gone);
            var ahead = At(Mathf.Min(whole, gone + 0.7f)) - at;
            ahead.y = 0f;
            var look = ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead) : _to;
            float turn = Smooth(k / 0.24f), settle = Smooth((k - 0.62f) / 0.38f);
            var turned = Quaternion.Slerp(Quaternion.Slerp(_from, look, turn), _to, settle);
            int step = (int)(gone / Stride);
            if (step > _steps && k < 0.97f) { _steps = step; Sfx.Play2D(SoundId.FootstepGravel, 0.55f); }
            if (Preferences.Steady) return new Pose(at, turned);
            float sway = Mathf.Sin(Mathf.PI * k), beat = gone / Stride * Mathf.PI;
            at += Vector3.up * (0.022f * sway * -Mathf.Abs(Mathf.Sin(beat))) + turned * Vector3.right * (0.014f * sway * Mathf.Sin(beat));
            return new Pose(at, turned * Quaternion.Euler(0.35f * sway * Mathf.Abs(Mathf.Sin(beat)), 0f, 0.45f * sway * Mathf.Sin(beat)));
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
