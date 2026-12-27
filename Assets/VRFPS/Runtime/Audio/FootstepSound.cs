using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Audio
{
    /// <summary>Pas d'un autre joueur ou d'un bot, entendus quand et où son pied se pose. Les siens : <see cref="SfxPlayer"/>.</summary>
    public class FootstepSound : MonoBehaviour
    {
        readonly LandingSteps _steps = new LandingSteps();
        Func<FeetState> _feet;
        Player.BodyHeight _height;

        /// <param name="feet">Ses pieds plantés, à chaque image.</param>
        public static void Attach(GameObject owner, Func<FeetState> feet)
        {
            var s = owner.AddComponent<FootstepSound>();
            s._feet = feet;
            s._height = owner.GetComponent<Player.BodyHeight>();
        }

        /// <summary>Accroupi, on marche sans bruit.</summary>
        public static bool Quiet(Player.BodyHeight height) => height && height.StandRatio < 0.8f;

        void Update()
        {
            if (_feet != null && _steps.Feed(_feet(), out var at) && !Quiet(_height)) SfxPlayer.Ensure()?.Footstep(at);
        }
    }

    /// <summary>Repère chaque pied qui se pose. Le premier relevé ne compte pas, ni un corps remis d'un coup à sa place.</summary>
    public sealed class LandingSteps
    {
        int? _last;

        public void Reset() => _last = null;

        public bool Feed(in FeetState feet, out Vector3 at)
        {
            at = feet.LandedAt;
            bool landed = _last is int last && feet.Landed > last;
            _last = feet.Landed;
            return landed;
        }
    }
}
