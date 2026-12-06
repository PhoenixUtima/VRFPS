using System;

namespace VRFPS.Core
{
    /// <summary>Balles dans le chargeur + réserve.</summary>
    [Serializable]
    public struct AmmoState
    {
        public int Magazine;
        public int Reserve;

        public AmmoState(int magazine, int reserve) { Magazine = magazine; Reserve = reserve; }

        public static AmmoState Full(WeaponSpec spec) => new AmmoState(spec.MagazineSize, spec.ReserveAmmo);

        public bool TryConsume()
        {
            if (Magazine <= 0) return false;
            Magazine--;
            return true;
        }

        public bool CanReload(int magazineSize) => Magazine < magazineSize && Reserve > 0;

        public void Reload(int magazineSize)
        {
            int moved = Math.Min(magazineSize - Magazine, Reserve);
            if (moved <= 0) return;
            Magazine += moved;
            Reserve -= moved;
        }
    }
}
