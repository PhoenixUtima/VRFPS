using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Grenade, fumigène et molotov à l'écran : sa touche la sort, viser ôte la goupille (ou allume le chiffon), tirer la lance où l'on regarde. Rien ne part sans ces gestes, et
    /// elle n'explose pas en main. Goupille en place, la même touche la range. Au doigt, un seul bouton : goupille, puis lancer.
    /// </summary>
    public partial class DesktopPlayer
    {
        PlayerGrenades _grenades;

        /// <summary>Sortie, dans la main ; null : aucune.</summary>
        public GrenadeKind? InThrow { get; private set; }
        /// <summary>Goupille ôtée : il ne reste qu'à lancer.</summary>
        public bool PinOut { get; private set; }
        /// <summary>Au doigt : le bouton de tir ôte la goupille, puis lance.</summary>
        public bool OneButton;
        bool _putBack, _fireSpent;
        GrenadeKind? _other;

        /// <summary>Encore sur soi (affichage) ; 0 sans joueur.</summary>
        public int GrenadesLeft(GrenadeKind kind) => Ready && _grenades ? _grenades.Left(kind) : 0;

        /// <summary>Ce qu'un appui de plus sortirait ; null : rien, ou celle en main se range.</summary>
        public GrenadeKind? NextGrenade(GrenadeKind key) => GrenadeRules.Next(key, InThrow, GrenadesLeft);

        /// <summary>Sort cette grenade, ou l'autre de la même touche (<see cref="GrenadeRules.Next"/>) ; la dernière en main avec sa goupille : la range.</summary>
        public void Grenade(GrenadeKind kind)
        {
            var next = NextGrenade(kind);
            if (InThrow.HasValue)
            {
                if (PinOut) return;
                (_putBack, _other) = (true, next);
                return;
            }
            if (!Ready || Pointing || (Busy && !_auto)) return;
            var out_ = next ?? kind;
            if (Later(() => Begin(Toss(out_)))) return;
            Begin(Toss(out_));
        }

        /// <summary>La gâchette ne tire pas l'arme tant qu'une grenade est en main, ni sur l'appui qui vient de la lancer.</summary>
        bool TriggerFree()
        {
            if (InThrow.HasValue) return false;
            if (!Fire) _fireSpent = false;
            return !_fireSpent;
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
            (InThrow, PinOut, _putBack, _other) = (kind, false, false, null);
            bool fired = true, aimed = true; // un bouton déjà tenu ne compte pas
            yield return MoveHand(h, () => OnBody(_grenades.Place(kind).position), 0.2f);
            _pad.SetGrip(h, true);
            yield return null;
            if (!_grenades.Holds(h)) { InThrow = null; _pad.SetGrip(h, false); if (MainItem.HasValue) yield return Support(); yield break; }
            float side = h == HandSide.Left ? -1f : 1f;
            Pose At(Vector3 local, float pitch) { var eye = Eye; return HandForFrame(h, new Pose(eye.position + eye.rotation * local, eye.rotation * Quaternion.Euler(pitch, 0f, -12f * side))); }
            // Montrée devant soi, elle attend.
            yield return MoveHand(h, () => At(new Vector3(0.12f * side, -0.12f, 0.42f), 0f), 0.22f);
            while (!_frozen && _grenades.Holds(h))
            {
                bool fire = Fire && !fired, aim = Aim && !aimed;
                (fired, aimed) = (Fire, Aim);
                if (!PinOut && (aim || (OneButton && fire)))
                {
                    // Goupille ôtée, le bras s'arme.
                    _pad.SetTrigger(h, true);
                    yield return new WaitForSeconds(0.12f);
                    _pad.SetTrigger(h, false);
                    PinOut = _grenades.Armed(h);
                    yield return MoveHand(h, () => At(new Vector3(0.23f * side, 0.0f, 0.36f), -28f), 0.2f);
                    continue;
                }
                if (PinOut && fire) break;
                if (fire) Say(kind == GrenadeKind.Molotov ? "Chiffon éteint" : "Goupille en place");
                if (_putBack && !PinOut) break;
                yield return null;
            }
            if (_frozen || !PinOut || !_grenades.Holds(h))
            {
                // Rangée, ou plus en état de lancer : elle retourne au plastron.
                if (!_frozen) yield return MoveHand(h, () => OnBody(_grenades.Place(kind).position), 0.2f);
                _grenades.PutBack(h);
                _pad.SetGrip(h, false);
                InThrow = null;
                PinOut = false;
                yield return null;
                if (_other is GrenadeKind next && !_frozen) { _other = null; yield return Toss(next); }
                else if (MainItem.HasValue) yield return Support();
                yield break;
            }
            // Le bras part : la main s'ouvre au milieu du geste.
            SetGoal(h, () => At(new Vector3(0.06f * side, 0.02f, 0.62f), 25f), 0.12f);
            yield return new WaitForSeconds(0.07f);
            var eyes = Eye;
            float up = Mathf.Max(0f, 1f - Mathf.Abs(_pitch) / 80f) * GrenadeRules.ScreenLift; // droit en haut ou à ses pieds : là où l'on regarde
            _grenades.Toss = Quaternion.AngleAxis(-up, eyes.rotation * Vector3.right) * (eyes.rotation * Vector3.forward) * GrenadeRules.ScreenThrow;
            _pad.SetGrip(h, false);
            _fireSpent = true;
            InThrow = null;
            PinOut = false;
            yield return new WaitForSeconds(0.16f);
            if (MainItem.HasValue) yield return Support();
        }
    }
}
