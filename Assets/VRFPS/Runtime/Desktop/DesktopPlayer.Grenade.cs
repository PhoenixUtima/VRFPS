using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Grenade et fumigène à l'écran : touche tenue, la main libre la prend au plastron, la montre et ôte la goupille ; touche lâchée, elle lance
    /// où l'on regarde. Autant de temps qu'au casque.
    /// </summary>
    public partial class DesktopPlayer
    {
        PlayerGrenades _grenades;

        /// <summary>Touche tenue : celle-ci ; null : aucune.</summary>
        public GrenadeKind? Throw;
        bool _throwSeen;

        /// <summary>Encore sur soi (affichage) ; 0 sans joueur.</summary>
        public int GrenadesLeft(GrenadeKind kind) => Ready && _grenades ? _grenades.Left(kind) : 0;

        void StepThrow()
        {
            if (!Throw.HasValue) { _throwSeen = false; return; }
            if (_throwSeen || !Ready || Pointing || (Busy && !_auto)) return;
            _throwSeen = true;
            var kind = Throw.Value;
            if (Later(() => Begin(Toss(kind)))) return;
            Begin(Toss(kind));
        }

        IEnumerator Toss(GrenadeKind kind)
        {
            if (!_grenades || _grenades.Left(kind) <= 0) { Say("Plus de " + GrenadeRules.Name(kind).ToLowerInvariant()); yield break; }
            var h = FreeHand;
            DropSupport();
            yield return null;
            if (HoldsAnything(h))
            {
                if (HoldsAnything(Other(h))) { Say("Mains prises"); if (MainItem.HasValue) yield return Support(); yield break; }
                h = Other(h);
            }
            yield return MoveHand(h, () => OnBody(_grenades.Place(kind).position), 0.2f);
            _pad.SetGrip(h, true);
            yield return null;
            if (!_grenades.Holds(h)) { _pad.SetGrip(h, false); if (MainItem.HasValue) yield return Support(); yield break; }
            float side = h == HandSide.Left ? -1f : 1f;
            Pose At(Vector3 local, float pitch) { var eye = Eye; return HandForFrame(h, new Pose(eye.position + eye.rotation * local, eye.rotation * Quaternion.Euler(pitch, 0f, -12f * side))); }
            // Montrée devant soi, goupille ôtée ; puis le bras s'arme.
            yield return MoveHand(h, () => At(new Vector3(0.12f * side, -0.12f, 0.42f), 0f), 0.22f);
            _pad.SetTrigger(h, true);
            yield return new WaitForSeconds(0.12f);
            _pad.SetTrigger(h, false);
            yield return MoveHand(h, () => At(new Vector3(0.23f * side, 0.0f, 0.36f), -28f), 0.2f);
            while (Throw == kind && !_frozen && _grenades.Holds(h)) yield return null;
            // Le bras part : la main s'ouvre au milieu du geste.
            SetGoal(h, () => At(new Vector3(0.06f * side, 0.02f, 0.62f), 25f), 0.12f);
            yield return new WaitForSeconds(0.07f);
            var eyes = Eye;
            float up = Mathf.Max(0f, 1f - Mathf.Abs(_pitch) / 80f) * GrenadeRules.ScreenLift; // droit en haut ou à ses pieds : là où l'on regarde
            _grenades.Toss = Quaternion.AngleAxis(-up, eyes.rotation * Vector3.right) * (eyes.rotation * Vector3.forward) * GrenadeRules.ScreenThrow;
            _pad.SetGrip(h, false);
            yield return new WaitForSeconds(0.16f);
            if (MainItem.HasValue) yield return Support();
        }
    }
}
