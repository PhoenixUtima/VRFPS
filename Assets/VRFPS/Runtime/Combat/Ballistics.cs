using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Session;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>Joueur ou bot qui peut être vu, visé et touché (tenu par l'hôte).</summary>
    public interface ICombatant
    {
        Pose Eyes { get; }
        float FeetY { get; }
        /// <summary>En jeu : ni à terre, ni hors combat (un joueur au stand sans bots ne l'est pas).</summary>
        bool Alive { get; }
        void ServerHit(float damage);
    }

    /// <summary>Trajet d'une balle sur l'hôte : le décor, puis les corps qui sont devant.</summary>
    public static class Ballistics
    {
        public const float MaxRange = 300f;
        static readonly List<ICombatant> s_all = new List<ICombatant>();
        static readonly RaycastHit[] s_hits = new RaycastHit[64];

        public static IReadOnlyList<ICombatant> Combatants => s_all;
        public static void Register(ICombatant c) { if (!s_all.Contains(c)) s_all.Add(c); }
        public static void Unregister(ICombatant c) => s_all.Remove(c);

        /// <summary>Il y a des bots : les joueurs peuvent être blessés.</summary>
        public static bool CombatOn => SessionSettings.CurrentValues.Get(SettingId.Bots) > 0;

        /// <summary>Premier obstacle, sans la capsule de marche du joueur (son corps est compté à part).</summary>
        public static bool Scenery(Vector3 origin, Vector3 direction, float max, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            int n = Physics.RaycastNonAlloc(origin, direction, s_hits, max, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (s_hits[i].distance < best && !(s_hits[i].collider is CharacterController)) { best = s_hits[i].distance; nearest = s_hits[i]; }
            return best < float.PositiveInfinity;
        }

        /// <summary>Rien entre ces deux points.</summary>
        public static bool Clear(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return !Scenery(from, d.normalized, d.magnitude, out _);
        }

        /// <summary>Une balle (ou un plomb) : blesse ce qu'elle touche en premier et note l'impact.</summary>
        public static void Pellet(WeaponSpec spec, Vector3 origin, Vector3 direction, ICombatant shooter, ulong shooterId,
            List<Vector3> points, List<Vector3> normals, List<byte> kinds)
        {
            bool wall = Scenery(origin, direction, MaxRange, out var hit);
            float reach = wall ? hit.distance : MaxRange;
            ICombatant body = null;
            var zone = HitZone.Torso;
            foreach (var c in s_all)
                if (c != shooter && c.Alive && BodyHit.Ray(origin, direction, c.Eyes, c.FeetY, reach, out float d, out var z))
                {
                    reach = d;
                    zone = z;
                    body = c;
                }
            if (body != null)
            {
                points.Add(origin + direction * reach);
                normals.Add(-direction);
                kinds.Add((byte)ImpactSurface.Body);
                body.ServerHit(Vitality.Damage(spec.DamagePerPellet, zone));
                return;
            }
            if (!wall) return;
            var target = hit.collider.GetComponentInParent<IShootable>();
            points.Add(hit.point);
            normals.Add(hit.normal);
            kinds.Add((byte)(target != null ? ImpactSurface.Steel : ImpactSurface.Ground));
            target?.ApplyHit(spec.DamagePerPellet, hit.point, shooterId);
        }
    }
}
