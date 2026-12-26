using UnityEngine;

namespace VRFPS.Desktop
{
    /// <summary>
    /// S'accroupir et s'allonger avec la même touche : un appui pour s'accroupir ou se relever, tenue pour s'allonger. Au casque, on le fait soi-même.
    /// </summary>
    public partial class DesktopPlayer
    {
        /// <summary>Hauteur des yeux, allongé sur les coudes (m), et allure en rampant (m/s).</summary>
        public const float ProneEyes = 0.42f, CrawlSpeed = 0.9f;
        /// <summary>Touche tenue tant de temps : il s'allonge (s).</summary>
        public const float ProneHold = 0.35f;
        const float ProneDrop = 1.5f, ProneBehind = 1.25f, ProneWidth = 0.2f;

        /// <summary>Allongé. <see cref="Crouch"/> reste vrai : se relever repasse par debout.</summary>
        public bool Prone { get; private set; }
        float _lowSince = -1f;
        bool _standOnRelease;

        /// <summary>État de la touche « S'accroupir » à cette image.</summary>
        public void CrouchKey(bool pressed, bool held)
        {
            if (pressed)
            {
                _standOnRelease = false;
                _lowSince = Time.time;
                if (Prone) { Crouch = false; _lowSince = -1f; }
                else if (!Crouch) Crouch = true; // tout de suite : on se met à couvert
                else _standOnRelease = true;
            }
            if (held)
            {
                if (_lowSince < 0f || Time.time - _lowSince < ProneHold) return;
                _lowSince = -1f;
                _standOnRelease = false;
                LieDown();
                return;
            }
            if (_standOnRelease) Crouch = false;
            _standOnRelease = false;
            _lowSince = -1f;
        }

        /// <summary>S'allonge, s'il y a la place derrière lui pour ses jambes.</summary>
        public void LieDown()
        {
            if (Prone || _frozen || !_avatar) return;
            if (!RoomToLie()) { Say("Pas la place de s'allonger"); return; }
            Crouch = Prone = true;
        }

        bool RoomToLie()
        {
            var from = _rigRoot.TransformPoint(new Vector3(0f, 0.45f, 0f));
            var back = _rigRoot.rotation * Quaternion.Euler(0f, _yaw, 0f) * Vector3.back;
            int n = Physics.SphereCastNonAlloc(from, ProneWidth, back, s_leanHits, ProneBehind, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var hit = s_leanHits[i];
                var c = hit.collider;
                if (c is CharacterController || c.transform.IsChildOf(_rigRoot) || c.transform.IsChildOf(_avatar.transform)) continue;
                if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic) continue;
                if (hit.distance > 0f && hit.normal.y > 0.7f) continue; // le sol qui monte
                return false;
            }
            return true;
        }

        void StepProne(float dt)
        {
            if (!Crouch || _frozen) Prone = false;
            bool down = Prone && !Raising;
            float goal = down ? ProneEyes : Crouch || Raising ? CrouchedEyes : StandingEyes;
            _eyes = Mathf.MoveTowards(_eyes, goal, (down || _eyes < CrouchedEyes ? ProneDrop : CrouchSpeed) * dt);
            if (_holsters) _holsters.Lie(down);
        }
    }
}
