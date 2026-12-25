using System.Collections;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Soins, plaques et allié à terre, à l'écran : touche tenue, la main libre fait le même geste qu'au casque, dans le même temps ;
    /// touche lâchée, elle s'arrête.
    /// </summary>
    public partial class DesktopPlayer
    {
        PlayerCare _care;
        PlayerHealth _life;
        Rescuer _rescuer;

        /// <summary>Touche de soin tenue : celui-ci ; null : aucune.</summary>
        public CareKind? Care;
        bool _careSeen;
        /// <summary>Touche tenue à côté d'un allié à terre.</summary>
        public bool Raising;
        bool _raising;

        public int CareLeft(CareKind kind) => Ready && _care ? _care.Left(kind) : 0;
        public bool CanCare(CareKind kind) => Ready && _care && (_care.Left(kind) > 0 && _care.Useful(kind) || Care == kind);
        public float CareShare => !Ready || !_care ? 0f : _care.Share;
        public float HealthShare => _life ? Mathf.Clamp01(_life.Health / Vitality.Max) : 1f;
        public float ArmorShare => _life ? _life.Armor / Vitality.MaxArmor : 0f;

        /// <summary>Un allié à terre est à portée.</summary>
        public bool CanRaise => Ready && _rescuer && !_frozen && _rescuer.Near != 0 && (!Busy || _raising);

        void StepCare()
        {
            if (!Care.HasValue) { _careSeen = false; return; }
            if (_careSeen || !Ready || Pointing || (Busy && !_auto)) return;
            _careSeen = true;
            Treat(Care.Value);
        }

        /// <summary>À part : la commande gardée pour plus tard ne se fabrique qu'ici, pas à chaque image.</summary>
        void Treat(CareKind kind)
        {
            if (!Later(() => Begin(Apply(kind)))) Begin(Apply(kind));
        }

        IEnumerator Apply(CareKind kind)
        {
            if (!_care || _care.Left(kind) <= 0) { Say(kind == CareKind.Bandage ? "Plus de bandage" : "Aucune plaque"); yield break; }
            if (!_care.Useful(kind)) { Say(kind == CareKind.Bandage ? "Pas blessé" : "Plaques intactes"); yield break; }
            var h = FreeHand;
            DropSupport();
            yield return null;
            if (HoldsAnything(h))
            {
                if (HoldsAnything(Other(h))) { Say("Mains prises"); if (MainItem.HasValue) yield return Support(); yield break; }
                h = Other(h);
            }
            yield return MoveHand(h, () => OnBody(_care.Place(kind).position), 0.2f);
            _pad.SetGrip(h, true);
            yield return null;
            if (!_care.Holds(h)) { _pad.SetGrip(h, false); if (MainItem.HasValue) yield return Support(); yield break; }
            float side = h == HandSide.Left ? -1f : 1f;
            // Montré devant soi, puis posé là où il sert.
            yield return MoveHand(h, () => { var eye = Eye; return HandForFrame(h, new Pose(eye.position + eye.rotation * new Vector3(0.1f * side, -0.13f, 0.4f), eye.rotation * Quaternion.Euler(0f, -12f * side, 0f))); }, 0.2f);
            // Sans arme, l'autre avant-bras vient devant les yeux : on voit ce que l'on fait.
            var arm = Other(h);
            bool offered = kind == CareKind.Bandage && !MainItem.HasValue;
            if (offered) SetGoal(arm, () => { var eye = Eye; return HandForFrame(arm, new Pose(eye.position + eye.rotation * new Vector3(0.02f * side, -0.17f, 0.46f), eye.rotation * Quaternion.Euler(-12f, 38f * side, 0f))); }, 0.25f);
            yield return MoveHand(h, () => OnBody(_care.Target(kind, h)), 0.25f);
            while (Care == kind && !_frozen && _care.Holds(h)) yield return null;
            _pad.SetGrip(h, false);
            if (offered) Rest(arm, 0.25f);
            yield return null;
            if (MainItem.HasValue) yield return Support();
        }

        void StepRaise()
        {
            if (!_rescuer) return;
            if (!Busy) _raising = false; // geste interrompu
            Raising &= CanRaise;
            if (!Raising) _rescuer.Press = false;
            else if (!_raising && (!Busy || _auto)) Begin(Raise());
        }

        /// <summary>À genoux, une main sur sa poitrine, tant que la touche est tenue.</summary>
        IEnumerator Raise()
        {
            _raising = true;
            try
            {
                var h = MainItem.HasValue ? FreeHand : GunHand;
                DropSupport();
                // Bras tendu vers lui, pas plus loin que le bras.
                Pose At()
                {
                    var eye = Eye;
                    return new Pose(eye.position + Vector3.ClampMagnitude(_rescuer.NearAt - eye.position, 0.75f), Upright(h, eye.rotation));
                }
                yield return MoveHand(h, At, 0.2f);
                while (Raising && !_frozen) { _rescuer.Press = true; yield return null; }
                _rescuer.Press = false;
                if (MainItem.HasValue) yield return Support();
            }
            finally { _raising = false; if (_rescuer) _rescuer.Press = false; }
        }
    }
}
