using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Urban;

namespace VRFPS.Combat
{
    /// <summary>Ce qu'un joueur donne et reçoit en plus des balles : coup de crosse, ennemi abattu confirmé, lieu signalé à son camp.</summary>
    public partial class PlayerHealth
    {
        // ---------- Ennemi abattu ----------

        /// <summary>La ligne reste à l'écran (s) ; d'autres abattus entre-temps s'y ajoutent.</summary>
        public const float DownedSeconds = 1.2f;
        float _downedAt = float.NegativeInfinity;
        int _downed;
        string _downedLine;
        /// <summary>« Ennemi abattu », chez celui qui vient de le faire ; null : rien à dire.</summary>
        public string DownedLine => Time.time < _downedAt + DownedSeconds ? _downedLine : null;

        /// <summary>Depuis quand elle est affichée (s).</summary>
        public float DownedSince => Time.time - _downedAt;

        /// <summary>Hôte : celui-ci vient de tomber sous les coups de <paramref name="by"/>, qui l'apprend.</summary>
        public static void ServerConfirm(ICombatant by, ICombatant fallen)
        {
            if (by is PlayerHealth p && p && p.IsSpawned && !ReferenceEquals(by, fallen) && Ballistics.Enemies(by, fallen)) p.DownedRpc();
            if (by == null || fallen == null || ReferenceEquals(by, fallen) || !Ballistics.Enemies(by, fallen) || !KillRadio.ServerPick(by, out byte phrase, out byte camp)) return;
            if (by is PlayerHealth q && q && q.IsSpawned) q.RadioRpc(phrase, camp);
            else if (by is Bot b && b && b.IsSpawned) b.RadioRpc(phrase, camp);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void RadioRpc(byte phrase, byte camp) => KillRadio.Say(this, this, IsOwner, phrase, camp);

        [Rpc(SendTo.Owner)]
        void DownedRpc()
        {
            _downed = DownedLine == null ? 1 : _downed + 1;
            _downedAt = Time.time;
            _downedLine = _downed == 1 ? "Ennemi abattu" : _downed + " ennemis abattus";
            Sfx.Play2D(SoundId.Confirm);
        }

        // ---------- Coup de crosse ----------

        float _struckAt = float.NegativeInfinity;

        /// <summary>Ce joueur frappe devant lui : l'hôte dit ce qu'il touche.</summary>
        [Rpc(SendTo.Server)]
        public void StrikeRpc(Vector3 way)
        {
            if (_vitality.Out || way.sqrMagnitude < 0.01f || Time.time < _struckAt + MeleeRules.Every * 0.7f) return;
            _struckAt = Time.time;
            way.Normalize();
            var from = Eyes.position;
            Bot.Noise(this, from, MeleeRules.Heard);
            ICombatant hit = null;
            float best = float.PositiveInfinity;
            if (Alive)
                foreach (var c in Ballistics.Combatants)
                {
                    if (ReferenceEquals(c, this) || !c.Alive || !Ballistics.Enemies(this, c)) continue;
                    var eyes = c.Eyes.position;
                    if (!(MeleeRules.Distance(from, way, eyes, c.FeetY) is float d) || d >= best) continue;
                    if (!Ballistics.Clear(from, eyes) && !Ballistics.Clear(from, Vector3.Lerp(new Vector3(eyes.x, c.FeetY, eyes.z), eyes, 0.7f))) continue;
                    hit = c;
                    best = d;
                }
            if (hit != null)
            {
                var eyes = hit.Eyes.position;
                var at = Vector3.Lerp(eyes + Vector3.down * 0.35f, from, 0.15f);
                hit.ServerHit(MeleeRules.Damage, from, this, true);
                StruckRpc(at, true);
                return;
            }
            CityOpenings.ServerShootGlass(from, way, MeleeRules.Reach);
            if (!Ballistics.Scenery(from, way, MeleeRules.Reach, out var wall)) return;
            int door = CityOpenings.WoodAt(wall.collider);
            if (Barricades.Of(wall.collider, out int board)) Barricades.ServerPierce(board, MeleeRules.WoodDamage / BoardRules.BulletShare);
            else if (door >= 0) CityOpenings.ServerPierce(door, MeleeRules.WoodDamage, wall.point);
            StruckRpc(wall.point, false);
        }

        /// <summary>Le coup a porté : il s'entend et se voit chez tous.</summary>
        [Rpc(SendTo.ClientsAndHost)]
        void StruckRpc(Vector3 at, bool body)
        {
            Sfx.PlayPropagated(body ? SoundId.TargetFall : SoundId.ImpactDirt, at, body ? 0.8f : 0.6f);
            if (body) FxManager.Ensure().BodyHit(at, (at - Eyes.position).normalized * 0.4f);
        }

        // ---------- Lieu signalé ----------

        float _markedPlaceAt = float.NegativeInfinity;

        /// <summary>Ce joueur montre un lieu : l'hôte le dit à son camp, et à personne d'autre.</summary>
        [Rpc(SendTo.Server)]
        public void MarkRpc(Vector3 place)
        {
            if (_vitality.Out || Time.time < _markedPlaceAt + PlaceMarks.Every * 0.7f || (place - Eyes.position).sqrMagnitude > PlaceMarks.Farthest * PlaceMarks.Farthest * 1.1f) return;
            _markedPlaceAt = Time.time;
            foreach (var c in Ballistics.Combatants)
                if (c is PlayerHealth p && MatchDirector.SameSide(this, p)) p.MarkedRpc(NetworkObjectId, place);
        }

        [Rpc(SendTo.Owner)]
        void MarkedRpc(ulong by, Vector3 place) => GetComponent<PlaceMarks>().Show(by, place);
    }
}
