namespace VRFPS.Core
{
    public enum HandSide : byte { Left, Right }
    public enum GripPart : byte { None, Grip, Barrel }
    /// <summary>None = mires de l'arme.</summary>
    public enum Optic : byte { None, RedDot, Holo, Scope4x, Scope8x }
    public enum FireMode : byte { Semi, Burst, Auto }
    public enum WeaponId : byte { Pistol, Rifle, Shotgun, Sniper }
}
