using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Coup de crosse (ou de poing, main vide), et lieu montré à ses coéquipiers.</summary>
    public partial class DesktopPlayer
    {
        float _strikeAt = float.NegativeInfinity;
        bool _landed = true;

        /// <summary>Le geste est en cours : ni tir ni visée.</summary>
        public bool Striking => Time.time < _strikeAt + MeleeRules.Seconds;
        float Swing => MeleeRules.Swing(Time.time - _strikeAt);

        /// <summary>Frappe devant soi avec ce qu'on tient.</summary>
        public void Strike()
        {
            if (!Ready || Pointing || (Busy && !_auto) || Time.time < _strikeAt + MeleeRules.Every) return;
            _strikeAt = Time.time;
            _landed = false;
        }

        void StepStrike()
        {
            if (_landed || Time.time < _strikeAt + MeleeRules.Lands) return;
            _landed = true;
            if (_life && _life.IsSpawned) _life.StrikeRpc(Eye.rotation * Vector3.forward);
        }

        /// <summary>Arme longue : elle pivote et la crosse part devant. Pistolet : la main part, canon relevé.</summary>
        Pose Struck(Pose weapon)
        {
            float k = Swing;
            if (k <= 0f) return weapon;
            var eye = Eye;
            float side = GunHand == HandSide.Right ? 1f : -1f;
            bool longGun = WeaponCatalog.Get(_view.Id).LongGun;
            var local = Quaternion.Inverse(eye.rotation);
            var grip = _view.GripPoint.localPosition;
            var from = local * (weapon.position + weapon.rotation * grip - eye.position);
            var to = longGun ? new Vector3(0.06f * side, -0.13f, 0.46f) : new Vector3(0.04f * side, -0.10f, 0.62f);
            var turned = eye.rotation * (longGun ? Quaternion.Euler(-12f, -118f * side, 0f) : Quaternion.Euler(-48f, 0f, 0f));
            var rotation = Quaternion.Slerp(weapon.rotation, turned, k);
            return new Pose(eye.position + eye.rotation * Vector3.Lerp(from, to, k) - rotation * grip, rotation);
        }

        /// <summary>Main vide : elle part droit devant.</summary>
        Pose Punch(HandSide h, Pose rest)
        {
            float k = Swing;
            if (k <= 0f || h != GunHand || _view || !_loadout) return rest;
            var eye = Eye;
            float side = h == HandSide.Left ? -1f : 1f;
            return new Pose(Vector3.Lerp(rest.position, eye.position + eye.rotation * new Vector3(0.05f * side, -0.10f, 0.62f), k), Quaternion.Slerp(rest.rotation, Upright(h, eye.rotation), k));
        }

        float _markAt = float.NegativeInfinity;

        /// <summary>Montre à son camp l'endroit au milieu de l'image.</summary>
        public void MarkPlace()
        {
            if (!Ready || Pointing || !_life || _life.Out || Time.time < _markAt + PlaceMarks.Every) return;
            var eye = Eye;
            if (!(LookHit(eye, PlaceMarks.Farthest, QueryTriggerInteraction.Ignore, out var hit) is float)) return;
            _markAt = Time.time;
            _life.MarkRpc(hit.point);
        }

        /// <summary>Entraînement : montre un endroit à ce joueur seulement, sans bruit.</summary>
        public void PointOut(Vector3 at) { if (_places) _places.Show(ulong.MaxValue, at, true); }

        /// <summary>Ce que fait le joueur, pour l'entraînement.</summary>
        public LessonSight Sight() => new LessonSight
        {
            Running = Sprint && Move.sqrMagnitude > 0.25f, Crouched = Crouch, Prone = Prone, Lean = Mathf.Abs(_peek), Armed = Armed && _view, Aiming = _aim > 0.8f,
            Reloading = Reloading, Striking = Striking,
            Rounds = Armed && _view && _mags.Mirror.Chamber(_view.Item) is ChamberState c ? _mags.Mirror.LoadedRounds(_view.Item) + (c.Chambered ? 1 : 0) : 0,
        };

        /// <summary>« Ennemi abattu », juste après ; null : rien.</summary>
        public string DownedLine => _life ? _life.DownedLine : null;
        /// <summary>Grésillement qui le fait apparaître, puis disparaître, 0 à 1.</summary>
        public float DownedCrackle => _life && Preferences.Words ? GlitchRules.Crackle(_life.DownedSince, Combat.PlayerHealth.DownedSeconds) : 0f;
        /// <summary>Le message à montrer en ce moment, au milieu de l'image ; null : aucun.</summary>
        public string DownedShown => Preferences.Words && DownedLine is string s && GlitchRules.Between(_life.DownedSince, Combat.PlayerHealth.DownedSeconds) ? s : null;
        static readonly Vector3[] s_nowhere = new Vector3[0];
        PlaceMarks _places;
        /// <summary>Lieux signalés par son camp en ce moment.</summary>
        public System.Collections.Generic.IReadOnlyList<Vector3> MarkedPlaces => _places ? _places.Places : s_nowhere;
    }
}
