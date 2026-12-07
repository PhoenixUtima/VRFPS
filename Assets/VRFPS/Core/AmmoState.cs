using System;

namespace VRFPS.Core
{
    /// <summary>
    /// Vue en lecture seule des munitions d'une arme, pour l'affichage : balles dans le chargeur inséré (ou le tube),
    /// cartouche chambrée, balles en poche du même type. Les règles sont dans <see cref="MagazineLedger"/>.
    /// </summary>
    [Serializable]
    public readonly struct AmmoState : IEquatable<AmmoState>
    {
        public readonly int Magazine;
        public readonly bool Chambered;
        public readonly int Reserve;

        public AmmoState(int magazine, bool chambered, int reserve)
        {
            Magazine = magazine;
            Chambered = chambered;
            Reserve = reserve;
        }

        public bool Equals(AmmoState o) => Magazine == o.Magazine && Chambered == o.Chambered && Reserve == o.Reserve;
        public override bool Equals(object obj) => obj is AmmoState o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Magazine, Chambered, Reserve);
        public override string ToString() => $"{Magazine}{(Chambered ? "+1" : "")} / {Reserve}";
    }
}
