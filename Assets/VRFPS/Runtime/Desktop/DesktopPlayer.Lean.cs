using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>Se pencher à gauche ou à droite pour regarder derrière un coin, pieds sur place. Au casque, on le fait soi-même.</summary>
    public partial class DesktopPlayer
    {
        /// <summary>Tête de côté et plus bas (m), et image inclinée (degrés ; moins si l'on veut une image stable), tout à fait penché.</summary>
        public const float LeanOut = 0.28f, LeanDrop = 0.03f, LeanRoll = 13f, SteadyLeanRoll = 4f;
        const float LeanSeconds = 0.2f, HeadRadius = 0.16f;

        /// <summary>Commande : −1 à gauche, 1 à droite, 0 droit.</summary>
        public int Peek;
        float _peek;
        /// <summary>Penché, −1 (à gauche) à 1.</summary>
        public float Peeking => _peek;
        static readonly RaycastHit[] s_leanHits = new RaycastHit[16];

        void StepLean(float dt)
        {
            bool stands = _avatar && !_frozen && !Prone && !HandsOn && !Raising && !Nailing && !(Sprint && !Crouch && !Aim && Move.y > 0.1f);
            float goal = stands ? Mathf.Clamp(Peek, -1, 1) : 0f;
            _peek = Mathf.MoveTowards(_peek, goal, dt / LeanSeconds);
            // Un mur arrête la tête, aussi quand on marche vers lui déjà penché.
            if (_peek != 0f) _peek = Mathf.Sign(_peek) * Mathf.Min(Mathf.Abs(_peek), LeanRoom(Mathf.Sign(_peek)) / LeanOut);
            float cheek = CheekOffset(Cheek).x;
            if (_holsters) _holsters.LeanAside(_peek * LeanOut + cheek);
        }

        /// <summary>Tête posée sur la crosse (m, repère du corps). Déjà penché de ce côté-là, le bras du penché suffit : rien de plus vers le mur.</summary>
        Vector3 CheekOffset(float k)
        {
            if (!_view) return Vector3.zero;
            var at = CheekWeld.Eye(WeaponCatalog.Get(_view.Id).LongGun, GunHand == HandSide.Right, Prone ? 1f : 0f);
            at.x *= 1f - Mathf.Clamp01(_peek * Mathf.Sign(at.x));
            return at * k;
        }

        /// <summary>Place libre de ce côté de la tête (m), au plus <see cref="LeanOut"/>.</summary>
        float LeanRoom(float side)
        {
            var from = _rigRoot.TransformPoint(new Vector3(0f, _eyes, 0f));
            var way = _rigRoot.rotation * Quaternion.Euler(0f, _yaw, 0f) * new Vector3(side, 0f, 0f);
            float room = LeanOut;
            int n = Physics.SphereCastNonAlloc(from, HeadRadius, way, s_leanHits, LeanOut, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = s_leanHits[i].collider;
                if (c is CharacterController || c.transform.IsChildOf(_rigRoot) || (_avatar && c.transform.IsChildOf(_avatar.transform))) continue;
                if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic) continue;
                room = Mathf.Min(room, s_leanHits[i].distance);
            }
            return Mathf.Max(0f, room);
        }
    }
}
