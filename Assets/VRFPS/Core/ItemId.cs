using System;

namespace VRFPS.Core
{
    /// <summary>
    /// Numéro unique d'un objet (arme, et plus tard viseur, chargeur) sur 32 bits : bits 31-20 = joueur pour qui le
    /// numéro a été créé (clientId modulo 4096 ; il ne change jamais, même quand l'objet change de main : le porteur
    /// actuel est tenu à part, inventaire et arme au sol), bit 19 = créateur (1 = hôte), bits 18-0 = numéro (1 à 524 287). 0 = aucun objet.
    /// Le propriétaire et l'hôte numérotent chacun de leur côté, sans aller-retour réseau et sans doublon possible.
    /// </summary>
    public readonly struct ItemId : IEquatable<ItemId>, IComparable<ItemId>
    {
        public const uint MaxSerial = 524287; // 2^19 - 1
        const int OwnerShift = 20, CreatorShift = 19;

        public readonly uint Value;

        public ItemId(uint value) { Value = value; }

        public static readonly ItemId None = default;

        public static ItemId Make(ulong owner, ItemCreator creator, uint serial)
        {
            if (serial < 1 || serial > MaxSerial) throw new ArgumentOutOfRangeException(nameof(serial), serial, "numéro hors de 1..MaxSerial");
            return new ItemId(((uint)(owner & 0xFFF) << OwnerShift) | ((uint)creator << CreatorShift) | serial);
        }

        public ushort Owner => (ushort)(Value >> OwnerShift);
        public ItemCreator Creator => (ItemCreator)((Value >> CreatorShift) & 1);
        public uint Serial => Value & MaxSerial;
        public bool IsNone => Value == 0;
        /// <summary>Numéro créé pour ce joueur (ne prouve pas qu'il le porte encore).</summary>
        public bool CreatedFor(ulong clientId) => !IsNone && Owner == (clientId & 0xFFF);

        public bool Equals(ItemId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is ItemId o && Equals(o);
        public override int GetHashCode() => (int)Value;
        public int CompareTo(ItemId other) => Value.CompareTo(other.Value);
        public static bool operator ==(ItemId a, ItemId b) => a.Value == b.Value;
        public static bool operator !=(ItemId a, ItemId b) => a.Value != b.Value;

        public override string ToString() => IsNone ? "#none" : $"#{Owner}{(Creator == ItemCreator.Host ? 'h' : 'o')}{Serial}";
    }
}
