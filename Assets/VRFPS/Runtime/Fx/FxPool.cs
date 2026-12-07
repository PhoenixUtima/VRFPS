using System;
using System.Collections.Generic;

namespace VRFPS.Fx
{
    /// <summary>
    /// Pool plafonné : réutilise un objet libre, sinon en crée un tant que la capacité le permet,
    /// sinon recycle le plus ancien objet actif. Les objets détruits ailleurs (ex. parent détruit)
    /// sont retirés au passage. Aucune allocation une fois la capacité atteinte.
    /// </summary>
    public sealed class FxPool<T> where T : class
    {
        struct Slot
        {
            public T Item;
            public bool Active;
            public uint Stamp; // ordre d'activation, pour recycler le plus ancien
        }

        readonly List<Slot> _slots;
        readonly Func<T> _create;
        readonly Func<T, bool> _alive, _busy;
        uint _stamp;

        /// <param name="busy">Objet actif à ne jamais recycler (douille tenue en main, par exemple).</param>
        public FxPool(int capacity, Func<T> create, Func<T, bool> alive = null, Func<T, bool> busy = null)
        {
            _busy = busy ?? (_ => false);
            Capacity = Math.Max(1, capacity);
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _alive = alive ?? (x => x != null);
            _slots = new List<Slot>(Capacity);
        }

        public int Capacity { get; }
        /// <summary>Objets possédés (actifs ou libres).</summary>
        public int Count => _slots.Count;
        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _slots.Count; i++) if (_slots[i].Active) n++;
                return n;
            }
        }
        /// <summary>Le dernier Get a recyclé un objet encore actif (le plus ancien).</summary>
        public bool LastWasRecycled { get; private set; }

        public bool IsActive(int i) => _slots[i].Active;
        public T ItemAt(int i) => _slots[i].Item;

        public T Get()
        {
            LastWasRecycled = false;
            int free = -1, oldest = -1;
            for (int i = _slots.Count - 1; i >= 0; i--)
                if (!_alive(_slots[i].Item)) _slots.RemoveAt(i);
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!s.Active) { if (free < 0) free = i; }
                else if (!_busy(s.Item) && (oldest < 0 || s.Stamp < _slots[oldest].Stamp)) oldest = i;
            }

            int index;
            if (free >= 0) index = free;
            else if (_slots.Count < Capacity)
            {
                _slots.Add(new Slot { Item = _create() });
                index = _slots.Count - 1;
            }
            else if (oldest >= 0)
            {
                index = oldest;
                LastWasRecycled = true;
            }
            else return null; // tout est occupé

            var slot = _slots[index];
            slot.Active = true;
            slot.Stamp = ++_stamp;
            _slots[index] = slot;
            return slot.Item;
        }

        public void Release(T item)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (!ReferenceEquals(_slots[i].Item, item)) continue;
                var s = _slots[i];
                s.Active = false;
                _slots[i] = s;
                return;
            }
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                s.Active = false;
                _slots[i] = s;
            }
        }
    }
}
