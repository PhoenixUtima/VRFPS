using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Player
{
    /// <summary>
    /// Taille du joueur, mesurée une seule fois pour tout le corps (étuis, plastron, avatar) : hauteur des yeux au-dessus
    /// du sol de son rig XR (origine au sol), rapportée à sa hauteur debout (la plus haute observée, bornée 1,4–1,9 m).
    /// Mesurée chez le propriétaire et partagée : la hauteur actuelle ramenée au joueur de référence (<see cref="EyeHeight"/>,
    /// accroupi) et la hauteur debout (<see cref="StandingHeight"/>, échelle de l'avatar vu par les autres).
    /// <see cref="Recalibrate"/> remet la hauteur debout à la hauteur actuelle (bouton du menu, page Joueur).
    /// </summary>
    [DefaultExecutionOrder(105)] // avant HolsterRig (110) et PlayerBody (210)
    public class BodyHeight : NetworkBehaviour
    {
        public const float MinStanding = 1.4f, MaxStanding = 1.9f;
        /// <summary>Écarts au-delà desquels la hauteur actuelle (ramenée) et la hauteur debout sont repartagées (m).</summary>
        public const float EyeShareStep = 0.005f, StandingShareStep = 0.005f;

        /// <summary>Repère au sol du rig XR ; s'il est vide, celui de <see cref="RigLocomotion"/> (cherché chaque seconde).</summary>
        public Transform Origin;

        PlayerAvatar _avatar;
        float _nextOriginSearch;
        float _measured;
        float _exact; // propriétaire : hauteur actuelle sans pas, pour que l'équipement attaché au corps ne saute pas

        readonly NetworkVariable<float> _eyeHeight = new NetworkVariable<float>(HolsterLayout.StandingEyeHeight,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> _standing = new NetworkVariable<float>(0f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>
        /// Hauteur des yeux ramenée à un joueur de référence (debout = <see cref="HolsterLayout.StandingEyeHeight"/>) :
        /// le rapport à la hauteur debout du joueur dit s'il est accroupi.
        /// </summary>
        public float EyeHeight => IsSpawned && IsOwner && _exact > 0f ? _exact : _eyeHeight.Value;

        /// <summary>Accroupissement : 1 debout, plus petit en se baissant.</summary>
        public float StandRatio => EyeHeight / HolsterLayout.StandingEyeHeight;

        /// <summary>Hauteur des yeux debout (m, 1,4–1,9), vue par tous ; 0 tant qu'elle n'est pas mesurée.</summary>
        public float StandingHeight => IsSpawned && IsOwner && _measured > 0f ? _measured : _standing.Value;

        void Awake() => _avatar = GetComponent<PlayerAvatar>();

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !_avatar || !_avatar.Head) return;
            if (!TryEyeAboveFloor(out float h)) return;
            _measured = Mathf.Clamp(Mathf.Max(_measured, h), MinStanding, MaxStanding);
            Share(h);
        }

        /// <summary>
        /// Propriétaire : la hauteur debout devient la hauteur actuelle des yeux (se tenir droit puis appuyer). Faux sans
        /// rig XR (rien à mesurer) ou chez un autre joueur.
        /// </summary>
        public bool Recalibrate()
        {
            if (!IsSpawned || !IsOwner || !_avatar || !_avatar.Head || !TryEyeAboveFloor(out float h)) return false;
            _measured = Mathf.Clamp(h, MinStanding, MaxStanding);
            Share(h);
            return true;
        }

        void Share(float h)
        {
            if (Mathf.Abs(_measured - _standing.Value) > StandingShareStep) _standing.Value = _measured;
            float normalized = _exact = HolsterLayout.StandingEyeHeight * h / _measured;
            if (Mathf.Abs(normalized - _eyeHeight.Value) > EyeShareStep) _eyeHeight.Value = normalized;
        }

        bool TryEyeAboveFloor(out float h)
        {
            h = 0f;
            if (!Origin)
            {
                if (Time.unscaledTime < _nextOriginSearch) return false;
                _nextOriginSearch = Time.unscaledTime + 1f;
                var loco = FindAnyObjectByType<RigLocomotion>();
                if (!loco) return false;
                Origin = loco.transform;
            }
            h = Origin.InverseTransformPoint(_avatar.Head.position).y;
            return true;
        }
    }
}
