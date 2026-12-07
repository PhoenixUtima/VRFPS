namespace VRFPS.Core
{
    public enum HandSide : byte { Left, Right }
    public enum GripPart : byte { None, Grip, Barrel, Free }
    /// <summary>None = mires de l'arme. Valeurs envoyées sur le réseau : n'ajouter qu'à la fin.</summary>
    public enum Optic : byte { None, RedDot, Holo, Scope4x, Scope8x, NightVision, Thermal }
    public enum FireMode : byte { Semi, Burst, Auto }
    public enum WeaponId : byte { Pistol, Rifle, Shotgun, Sniper }
    /// <summary>Où se trouve une arme : en main, dans un étui (dos gauche / droit, cuisse), en réserve (menu X) ou au sol.</summary>
    public enum WeaponLocation : byte { Hand, BackLeft, BackRight, Thigh, Reserve, Dropped }
    /// <summary>Qui a créé un objet (et choisi son numéro) : son propriétaire, ou l'hôte.</summary>
    public enum ItemCreator : byte { Owner, Host }
}
