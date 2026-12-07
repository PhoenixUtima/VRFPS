using System;

namespace VRFPS.Core
{
    /// <summary>Distribue les numéros d'un créateur (propriétaire ou hôte) pour un joueur, dans l'ordre à partir de 1.</summary>
    public sealed class ItemIdAllocator
    {
        readonly ulong _owner;
        readonly ItemCreator _creator;
        uint _next;

        public ItemIdAllocator(ulong owner, ItemCreator creator, uint nextSerial = 1)
        {
            _owner = owner; _creator = creator; _next = nextSerial;
        }

        public ItemId Next()
        {
            if (_next > ItemId.MaxSerial) throw new InvalidOperationException("plus de numéro disponible");
            return ItemId.Make(_owner, _creator, _next++);
        }
    }
}
