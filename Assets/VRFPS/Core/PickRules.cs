using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Viser un objet long du regard (calculs purs).</summary>
    public static class PickRules
    {
        /// <summary>Plus petit écart (m) entre la ligne du regard et le segment a-b ; <paramref name="along"/> : à quelle distance des yeux.</summary>
        public static float Off(Vector3 eye, Vector3 dir, Vector3 a, Vector3 b, out float along)
        {
            Vector3 from = a - eye, d = b - a;
            var side = from - dir * Vector3.Dot(from, dir);
            var run = d - dir * Vector3.Dot(d, dir);
            float s = run.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(-Vector3.Dot(side, run) / run.sqrMagnitude);
            along = Vector3.Dot(from + d * s, dir);
            return (side + run * s).magnitude;
        }

        /// <summary>« Fusil à pompe » dans une phrase : « fusil à pompe ».</summary>
        public static string InSentence(string name) => string.IsNullOrEmpty(name) || (name.Length > 1 && char.IsUpper(name[1])) ? name : char.ToLower(name[0]) + name.Substring(1);
    }
}
