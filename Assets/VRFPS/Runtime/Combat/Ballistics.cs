using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Session;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>Joueur ou bot qui peut être vu, visé et touché (tenu par l'hôte).</summary>
    public interface ICombatant
    {
        Pose Eyes { get; }
        float FeetY { get; }
        /// <summary>Tête penchée de côté par rapport aux pieds (monde).</summary>
        Vector3 Aside => Vector3.zero;
        /// <summary>Couché : de la tête vers les pieds (monde, 1 m) ; nul debout ou accroupi.</summary>
        Vector3 Lying => Vector3.zero;
        /// <summary>En jeu : ni à terre, ni hors combat (un joueur au stand sans bots ne l'est pas).</summary>
        bool Alive { get; }
        bool IsBot { get; }
        /// <summary>Numéro réseau de son objet, le même chez tous.</summary>
        ulong Id { get; }
        /// <param name="from">D'où le tir est parti (monde).</param>
        /// <param name="shooter">Qui l'a tiré ; null : personne.</param>
        /// <param name="vest">Au buste : les plaques en arrêtent une part.</param>
        void ServerHit(float damage, Vector3 from, ICombatant shooter = null, bool vest = false);
        /// <summary>Mode de jeu : debout, en pleine santé, à cet endroit (qu'il soit à terre ou non).</summary>
        /// <param name="health">Santé rendue ; pleine : une vie neuve.</param>
        void ServerReturn(Pose at, float health = Vitality.Max);
    }

    /// <summary>Trajet d'une balle sur l'hôte : le décor, puis les corps qui sont devant.</summary>
    public static class Ballistics
    {
        public const float MaxRange = 300f;
        static readonly List<ICombatant> s_all = new List<ICombatant>();
        static readonly List<(int door, float at, Vector3 point, Vector3 normal, float through, ImpactSurface kind)> s_doors = new List<(int, float, Vector3, Vector3, float, ImpactSurface)>();
        static readonly List<(FurnitureKind, int, Vector3)> s_crossed = new List<(FurnitureKind, int, Vector3)>();
        static readonly RaycastHit[] s_hits = new RaycastHit[64];

        public static ReadList<ICombatant> Combatants => s_all;
        public static void Register(ICombatant c) { if (!s_all.Contains(c)) s_all.Add(c); }
        public static void Unregister(ICombatant c) { s_all.Remove(c); Exposure.Forget(c); }

        /// <summary>Les joueurs peuvent être blessés : partie de combat, ou bots au stand.</summary>
        public static bool CombatOn => !City.InLobby && (MatchDirector.Wanted ? MatchDirector.Fighting : MatchRules.Combat(SessionSettings.Match.Opposition, SessionSettings.CurrentValues.Get(SettingId.Bots)));

        /// <summary>Ces deux-là ne sont pas du même camp. <paramref name="shooter"/> null : tir sans auteur, il blesse tout le monde.</summary>
        public static bool Enemies(ICombatant shooter, ICombatant other) =>
            shooter == null || (MatchDirector.Wanted ? MatchDirector.Enemies(shooter, other) : MatchRules.CanHurt(SessionSettings.Match.Opposition, shooter.IsBot, other.IsBot));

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

        /// <summary>Sol sous un pied, pour <see cref="FootPlanter"/>.</summary>
        public static readonly FootPlanter.Ground Floor = at =>
            Scenery(at + Vector3.up * 0.42f, Vector3.down, 1.1f, out var hit) && hit.normal.y > 0.5f ? hit.point.y : (float?)null;

        /// <summary>Rien entre ces deux points.</summary>
        public static bool Clear(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return !Scenery(from, d.normalized, d.magnitude, out _);
        }

        /// <summary>Une balle (ou un plomb) : blesse ce qu'elle touche en premier et note l'impact.</summary>
        public static void Pellet(WeaponSpec spec, Vector3 origin, Vector3 direction, ICombatant shooter, ulong shooterId,
            List<Vector3> points, List<Vector3> normals, List<byte> kinds, float loud = 1f)
        {
            if (shooter != null) Exposure.Fired(shooter, loud);
            foreach (var c in s_all) if (c is Bot b && c != shooter && shooter != null && Enemies(shooter, c)) b.ServerHears(origin, loud);
            if (loud > 0.6f) StreetVoice.ServerHeard(origin);
            BirdLife.ServerHeard(origin, loud > 0.6f ? StreetBirds.Shot : StreetBirds.Quiet);
            // Porte en bois, meuble, cloison, tôle : elle traverse en perdant de la force. Le premier vrai obstacle est derrière.
            RaycastHit hit;
            bool wall;
            float reach = 0f, left = 1f;
            // Vrai : il lui reste de quoi continuer derrière.
            bool Goes(int what, RaycastHit at, float through, ImpactSurface of)
            {
                left *= through;
                bool goes = left >= PierceRules.Least;
                s_doors.Add((what, reach, at.point, at.normal, goes ? through : 0f, of));
                return goes;
            }
            s_doors.Clear();
            s_crossed.Clear();
            var rooms = City.Current && City.Current.Ready ? City.Current.Furnishing : null;
            while (true)
            {
                wall = Scenery(origin + direction * reach, direction, MaxRange - reach, out hit);
                int door = wall ? CityOpenings.WoodAt(hit.collider) : -1;
                reach = wall ? reach + hit.distance : MaxRange;
                if (wall && door < 0 && rooms && rooms.Find(hit.collider, out var kind, out int index) && FurnitureMoves.Through(kind) > 0f && s_doors.Count + s_crossed.Count < 12)
                {
                    // Un meuble est fait de plusieurs boîtes : il ne compte qu'une fois.
                    bool again = false;
                    foreach (var (k, i, at) in s_crossed) again |= k == kind && i == index && (index >= 0 || (at - hit.point).sqrMagnitude < 4f);
                    s_crossed.Add((kind, index, hit.point));
                    if (!again && !Goes(-1, hit, PierceRules.Left(FurnitureMoves.Through(kind), spec.Ammo), FurnitureMoves.Steel(kind) ? ImpactSurface.Steel : ImpactSurface.Wood)) { wall = false; break; }
                    reach += 0.01f;
                    continue;
                }
                if (wall && door < 0 && s_doors.Count < 8 && Barricades.Of(hit.collider, out int board))
                {
                    if (!Goes(-2 - board, hit, PierceRules.Left(BoardRules.Through, spec.Ammo), ImpactSurface.Wood)) { wall = false; break; }
                    reach += 0.035f;
                    continue;
                }
                if (wall && door < 0 && s_doors.Count < 10 && ThinWalls.Through(hit, direction, spec.Ammo, out var exit, out float rest, out var stuff) && left * rest >= PierceRules.Least)
                {
                    var of = stuff == ThinStuff.Sheet ? ImpactSurface.Steel : stuff == ThinStuff.Wood ? ImpactSurface.Wood : ImpactSurface.Ground;
                    Goes(-1, hit, rest, of);
                    reach = Vector3.Dot(exit.point - origin, direction);
                    Goes(-1, exit, 1f, of); // le trou de sortie
                    reach += 0.005f;
                    continue;
                }
                if (door < 0 || s_doors.Count >= 10) break;
                if (!Goes(door, hit, PierceRules.Left(CityPassages.ThroughWood, spec.Ammo), ImpactSurface.Wood)) { wall = false; break; }
                reach += 0.08f;
            }
            ICombatant body = null;
            var zone = HitZone.Torso;
            foreach (var c in s_all) // un allié n'arrête pas la balle
                if (c != shooter && c.Alive && Enemies(shooter, c) && BodyHit.Ray(origin, direction, c.Eyes, c.FeetY, reach, out float d, out var z, c.Aside, c.Lying))
                {
                    reach = d;
                    zone = z;
                    body = c;
                }
            float force = 1f;
            foreach (var (door, at, point, normal, through, kind) in s_doors)
            {
                if (at > reach) break; // le corps était devant
                points.Add(point);
                normals.Add(normal);
                kinds.Add((byte)kind);
                if (door >= 0) CityOpenings.ServerPierce(door, spec.DamagePerPellet * force, point);
                else if (door <= -2) Barricades.ServerPierce(-2 - door, spec.DamagePerPellet * force);
                force *= through;
            }
            CityOpenings.ServerShootGlass(origin, direction, reach);
            CityLights.ServerShoot(origin, direction, reach);
            StreetWatch.ServerShoot(origin, direction, reach);
            StreetVoice.ServerShoot(origin, direction, reach);
            if (body != null)
            {
                points.Add(origin + direction * reach);
                normals.Add(-direction);
                kinds.Add((byte)ImpactSurface.Body);
                body.ServerHit(Vitality.Damage(spec.DamagePerPellet, zone) * force, origin, shooter, zone == HitZone.Torso);
                return;
            }
            if (!wall) return;
            bool power = rooms && rooms.Find(hit.collider, out var on, out _) && on == FurnitureKind.Cabinet;
            if (power) CityLights.ServerShootPower(hit.point, spec.DamagePerPellet * force);
            var target = hit.collider.GetComponentInParent<IShootable>();
            points.Add(hit.point);
            normals.Add(hit.normal);
            kinds.Add((byte)(target != null || power ? ImpactSurface.Steel : ImpactSurface.Ground));
            target?.ApplyHit(spec.DamagePerPellet * force, hit.point, shooterId);
        }
    }
}
