using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;

namespace VRFPS.Combat
{
    /// <summary>Balle des autres qui frôle le joueur d'ici : claquement du bon côté, et la vue tremble un peu (jamais au casque, voir <see cref="Shake"/>).</summary>
    public static class NearMiss
    {
        /// <param name="points">Impacts du coup ; vide : parti dans le ciel.</param>
        public static void Shot(WeaponId weapon, Vector3 origin, Vector3 direction, Vector3[] points)
        {
            var eye = Camera.main;
            var me = PlayerAvatar.Local ? PlayerAvatar.Local.GetComponent<PlayerHealth>() : null;
            if (!eye || !me || me.Out) return;
            var head = eye.transform.position;
            float best = 0f;
            var from = head;
            void Try(Vector3 end)
            {
                float k = NearMissRules.Pass(origin, end, head, out var at);
                if (k > best) { best = k; from = at; }
            }
            if (points.Length == 0) Try(origin + direction.normalized * Ballistics.MaxRange);
            foreach (var p in points) Try(p);
            if (best <= 0f) return;
            float loud = NearMissRules.Loud(WeaponCatalog.Get(weapon).Ammo) * best;
            Sfx.Play(SoundId.BulletCrack, from, loud);
            Shake.Tap(NearMissRules.ShakeMost * loud, NearMissRules.ShakeSeconds);
        }
    }
}
