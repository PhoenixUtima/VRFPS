using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Fx
{
    /// <summary>
    /// Secousses des explosions sur cette machine. Clavier et téléphone : la vue tremble (<see cref="Angles"/>, lu par la tête). Casque : la vue ne
    /// bouge jamais, sinon la nausée ; seules les manettes vibrent.
    /// </summary>
    public sealed class Shake : MonoBehaviour
    {
        struct Wave { public float At, Strength, Seconds; }

        const float PulseEvery = 0.05f;
        static readonly List<Wave> s_waves = new List<Wave>();
        static Shake s_one;
        float _nextPulse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { s_waves.Clear(); s_one = null; }

        /// <summary>Une explosion ici. Entière à moins de <paramref name="near"/> mètres, nulle à <paramref name="far"/>.</summary>
        public static void From(Vector3 at, float near, float far, float seconds)
        {
            var eye = Camera.main;
            if (!eye) return;
            float distance = Vector3.Distance(eye.transform.position, at), strength = ShakeRules.Strength(distance, near, far);
            if (strength <= 0.002f) return;
            Add(Time.time + Acoustics.PropagationDelay(distance), strength, seconds);
        }

        /// <summary>Petit sursaut tout de suite ; sous une rafale, ils ne s'ajoutent pas.</summary>
        public static void Tap(float strength, float seconds)
        {
            if (Now < strength) Add(Time.time, strength - Now, seconds);
        }

        static void Add(float at, float strength, float seconds)
        {
            s_waves.Add(new Wave { At = at, Strength = strength, Seconds = seconds });
            if (!s_one) s_one = new GameObject("Secousses").AddComponent<Shake>();
        }

        /// <summary>Force de ce qui secoue en ce moment, 0 à 1.</summary>
        public static float Now
        {
            get
            {
                float all = 0f;
                foreach (var w in s_waves) all += w.Strength * ShakeRules.Fade(Time.time - w.At, w.Seconds);
                return Mathf.Min(1f, all);
            }
        }

        /// <summary>Tremblement de la vue (degrés), écran et téléphone seulement.</summary>
        public static Vector3 Angles => s_waves.Count == 0 ? Vector3.zero : ShakeRules.Angles(Now, Time.time);

        void Update()
        {
            s_waves.RemoveAll(w => Time.time > w.At + w.Seconds);
            if (s_waves.Count == 0) { Destroy(gameObject); s_one = null; return; }
            if (Time.time < _nextPulse) return;
            _nextPulse = Time.time + PulseEvery;
            float now = Now;
            if (now < 0.02f) return;
            foreach (var hand in new[] { HandSide.Left, HandSide.Right }) Haptics.Pulse(hand, Mathf.Clamp01(0.15f + now * 0.85f), PulseEvery * 1.4f);
        }
    }
}
