using System.Collections.Generic;

namespace VRFPS.Core
{
    /// <summary>
    /// Hôte : armes portées par un joueur d'après son état partagé, avec un délai de grâce. Le lâcher (RPC) et l'état
    /// partagé sans l'arme arrivent dans n'importe quel ordre : une arme partie depuis moins de
    /// <see cref="GraceSeconds"/> compte encore comme portée.
    /// </summary>
    public sealed class CarryTracker
    {
        public const float GraceSeconds = 2f;

        HashSet<ItemId> _now = new HashSet<ItemId>();
        readonly Dictionary<ItemId, float> _leftAt = new Dictionary<ItemId, float>();

        /// <summary>Nouvel état partagé : les armes absentes partent à <paramref name="time"/>.</summary>
        public void Observe(IEnumerable<ItemId> carried, float time)
        {
            var next = new HashSet<ItemId>(carried);
            foreach (var i in _now) if (!next.Contains(i)) _leftAt[i] = time;
            foreach (var i in next) _leftAt.Remove(i);
            _now = next;
        }

        /// <summary>Portée maintenant, ou partie depuis moins de <see cref="GraceSeconds"/>.</summary>
        public bool Carried(ItemId item, float time) =>
            _now.Contains(item) || (_leftAt.TryGetValue(item, out var t) && time - t < GraceSeconds);

        public void Forget(ItemId item)
        {
            _now.Remove(item);
            _leftAt.Remove(item);
        }
    }
}
