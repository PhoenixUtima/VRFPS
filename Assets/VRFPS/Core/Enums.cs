namespace VRFPS.Core
{
    public enum HandSide : byte { Left, Right }
    public enum GripPart : byte { None, Grip, Barrel, Free }
    /// <summary>None = mires de l'arme.</summary>
    public enum Optic : byte { None, RedDot, Holo, Scope4x, Scope8x }
    /// <summary>Safe = cran de sécurité du sélecteur A (ajouté en dernier : les octets déjà publiés ne bougent pas).</summary>
    public enum FireMode : byte { Semi, Burst, Auto, Safe }
    public enum WeaponId : byte { Pistol, Rifle, Shotgun, Sniper }
    /// <summary>Où se trouve une arme : en main, dans un étui (dos gauche / droit, cuisse), en réserve (menu X) ou au sol.</summary>
    public enum WeaponLocation : byte { Hand, BackLeft, BackRight, Thigh, Reserve, Dropped }
}
