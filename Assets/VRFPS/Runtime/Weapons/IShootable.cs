using UnityEngine;

namespace VRFPS.Weapons
{
    /// <summary>Tout ce qui peut être touché par un tir (appelé par l'hôte uniquement).</summary>
    public interface IShootable
    {
        void ApplyHit(float damage, Vector3 point, ulong shooter);
    }
}
