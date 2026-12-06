using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Range
{
    /// <summary>Va-et-vient latéral ±4 m à 3 m/s, piloté par l'hôte (position diffusée par NetworkTransform).</summary>
    public class MovingTarget : NetworkBehaviour
    {
        Vector3 _center;
        float _t0;

        public override void OnNetworkSpawn()
        {
            _center = transform.position;
            _t0 = Time.time;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            transform.position = _center + Vector3.right * RangeRules.MovingOffset(Time.time - _t0);
        }
    }
}
