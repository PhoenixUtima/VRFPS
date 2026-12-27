using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Combat
{
    /// <summary>Hôte : ce qui trahit quelqu'un aux yeux des bots — sa posture, s'il bouge, l'herbe autour, son dernier tir. Le même pour tous les bots.</summary>
    public static class Exposure
    {
        const float Every = 0.25f, Moves = 0.25f;

        sealed class Trace { public Vector3 At; public float Since = -1f, Speed, ShotAt = -99f, Loud; }

        static readonly Dictionary<ICombatant, Trace> s_all = new Dictionary<ICombatant, Trace>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => s_all.Clear();
        public static void Forget(ICombatant c) => s_all.Remove(c);

        static Trace Of(ICombatant c)
        {
            if (!s_all.TryGetValue(c, out var t)) s_all[c] = t = new Trace();
            float now = Time.time, dt = now - t.Since;
            if (t.Since < 0f || dt > 2f) (t.At, t.Since, t.Speed) = (c.Eyes.position, now, 0f);
            else if (dt >= Every)
            {
                t.Speed = Vector3.ProjectOnPlane(c.Eyes.position - t.At, Vector3.up).magnitude / dt;
                (t.At, t.Since) = (c.Eyes.position, now);
            }
            return t;
        }

        public static void Fired(ICombatant c, float loud) { var t = Of(c); (t.ShotAt, t.Loud) = (Time.time, Mathf.Max(0.01f, loud)); }

        public static Posture PostureOf(ICombatant c) => c.Lying != Vector3.zero ? Posture.Lying : c.Eyes.position.y - c.FeetY < 1.25f ? Posture.Crouched : Posture.Standing;

        /// <summary>Part de sa vue où ce bot le remarque, et d'où il l'entend (m).</summary>
        public static float Share(BotSkill skill, ICombatant c, bool followed, out float heard)
        {
            var t = Of(c);
            var posture = PostureOf(c);
            bool crawls = posture == Posture.Lying && t.Speed > Moves;
            heard = crawls ? BotSkill.HearCrawl : 0f;
            var ground = new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z);
            bool grass = posture == Posture.Lying && !crawls && City.Current && City.Current.InGrass(ground);
            return skill.Share(posture, grass, crawls, Time.time - t.ShotAt < BotSkill.ShotShows ? t.Loud : 0f, followed);
        }
    }
}
