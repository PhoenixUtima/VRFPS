using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Range
{
    /// <summary>
    /// Bouton physique sur l'établi : une main (de n'importe quel joueur) qui l'enfonce relève toutes les cibles
    /// et remet à zéro le compte de sa ligne. Détecté par l'hôte sur les mains synchronisées ; une fois par appui.
    /// </summary>
    public class ResetButton : NetworkBehaviour
    {
        public const float PressRadius = 0.07f;
        public const float ReleaseRadius = 0.12f;
        public Transform Cap;
        /// <summary>Ligne de tir qu'il remet à zéro.</summary>
        public int Lane;

        bool _pressed;

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            float nearest = NearestHand();
            if (!_pressed && nearest <= PressRadius)
            {
                _pressed = true;
                Press();
                PressedFxRpc();
            }
            else if (_pressed && nearest > ReleaseRadius) _pressed = false;
        }

        float NearestHand()
        {
            float best = float.PositiveInfinity;
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var client = clients[i];
                var avatar = client.PlayerObject ? client.PlayerObject.GetComponent<PlayerAvatar>() : null;
                if (!avatar) continue;
                foreach (HandSide side in BothHands.Sides)
                {
                    var hand = avatar.Hand(side);
                    if (hand) best = Mathf.Min(best, Vector3.Distance(hand.position, transform.position));
                }
            }
            return best;
        }

        public void Press()
        {
            if (!IsServer) return;
            if (Scoreboard.Instance) Scoreboard.Instance.ResetLane(Lane);
            foreach (var t in Target.All) t.Raise();
        }

        float _fxUntil;

        [Rpc(SendTo.ClientsAndHost)]
        void PressedFxRpc() => _fxUntil = Time.time + 0.25f;

        void LateUpdate()
        {
            if (Cap) Cap.localPosition = new Vector3(0f, Time.time < _fxUntil ? 0.01f : 0.025f, 0f);
        }
    }
}
