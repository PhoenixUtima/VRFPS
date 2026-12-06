using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Range
{
    /// <summary>Cible basculante : touchée, elle tombe, rapporte des points selon sa distance et se relève après 3 s.</summary>
    public class Target : NetworkBehaviour, IShootable
    {
        public float Distance = 10f;
        /// <summary>Pivot au pied de la plaque, basculé vers l'arrière quand la cible est à terre.</summary>
        public Transform Pivot;
        public const float DownAngle = -85f;

        public readonly NetworkVariable<bool> Down = new NetworkVariable<bool>();

        static readonly List<Target> s_All = new List<Target>();
        public static IReadOnlyList<Target> All => s_All;

        float _raiseAt;

        public override void OnNetworkSpawn() => s_All.Add(this);
        public override void OnNetworkDespawn() => s_All.Remove(this);

        public void ApplyHit(float damage, Vector3 point, ulong shooter)
        {
            if (!IsServer || Down.Value) return;
            Down.Value = true;
            _raiseAt = Time.time + RangeRules.RaiseSeconds;
            if (Scoreboard.Instance) Scoreboard.Instance.AddHit(RangeRules.PointsFor(Distance));
        }

        public void Raise()
        {
            if (IsServer) Down.Value = false;
        }

        void Update()
        {
            if (IsSpawned && IsServer && Down.Value && Time.time >= _raiseAt) Down.Value = false;
            if (!Pivot) return;
            var goal = Quaternion.Euler(Down.Value ? DownAngle : 0f, 0f, 0f);
            Pivot.localRotation = Quaternion.RotateTowards(Pivot.localRotation, goal, 600f * Time.deltaTime);
        }
    }
}
