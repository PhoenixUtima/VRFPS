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
        public static ReadList<Target> All => s_All;

        /// <summary>Sur chaque machine : la cible tombe (true) ou se relève (false). Pour les sons et effets.</summary>
        public static event System.Action<Target, bool> AnyDownChanged;

        float _raiseAt;

        void Awake()
        {
            // Silhouette tiède pour la lunette thermique.
            if (!Pivot) return;
            var heat = Pivot.GetComponent<VRFPS.Sights.HeatSource>();
            if (!heat) heat = Pivot.gameObject.AddComponent<VRFPS.Sights.HeatSource>();
            heat.Heat = HeatModel.Target;
        }

        public override void OnNetworkSpawn()
        {
            s_All.Add(this);
            Down.OnValueChanged += OnDownChanged;
        }

        public override void OnNetworkDespawn()
        {
            s_All.Remove(this);
            Down.OnValueChanged -= OnDownChanged;
        }

        void OnDownChanged(bool was, bool now) => AnyDownChanged?.Invoke(this, now);

        public void ApplyHit(float damage, Vector3 point, ulong shooter)
        {
            if (!IsServer || Down.Value) return;
            Down.Value = true;
            _raiseAt = Time.time + RangeRules.RaiseSeconds;
            if (Scoreboard.Instance) Scoreboard.Instance.AddHit(shooter, RangeRules.PointsFor(Distance));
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
