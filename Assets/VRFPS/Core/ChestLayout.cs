using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une poche du plastron : son type de munition et le centre de son ouverture (repère du corps).</summary>
    public readonly struct ChestPouch : IEquatable<ChestPouch>
    {
        public AmmoType Type { get; }
        public Vector3 Local { get; }

        public ChestPouch(AmmoType type, Vector3 local)
        {
            Type = type;
            Local = local;
        }

        public bool Equals(ChestPouch other) => Type == other.Type && Local == other.Local;
        public override bool Equals(object obj) => obj is ChestPouch p && Equals(p);
        public override int GetHashCode() => ((int)Type * 397) ^ Local.GetHashCode();
    }

    /// <summary>
    /// Plaque porte-chargeurs sur la poitrine : une poche par type de munition à chargeur amovible, en une rangée
    /// groupée par type. Elle est attachée au buste de l'avatar : les cotes valent dans le repère
    /// <see cref="BodyAnchors.Chest"/> (aux yeux, debout et regard à l'horizontale ; il suit ensuite le corps, pas la tête),
    /// donné ici par son origine et sa rotation. x à droite, y en haut, z devant.
    /// </summary>
    public static class ChestLayout
    {
        /// <summary>Hauteur des poches sous les yeux (m), sans mise à l'échelle : le buste ne change pas accroupi.</summary>
        public const float PlateDrop = 0.66f;
        /// <summary>Avancée des poches devant les yeux (m), debout et regard à l'horizontale : contre le devant du ventre.</summary>
        public const float PlateForward = 0f;
        /// <summary>Écart entre deux poches voisines (m).</summary>
        public const float PouchPitch = 0.075f;
        /// <summary>Largeur de la rangée au plus (m) : au-delà de cinq poches, elles se serrent.</summary>
        public const float MaxRow = 0.34f;
        /// <summary>Chargeurs au plus dans une poche.</summary>
        public const int PouchCapacity = AmmoSettings.MaxMagsPerType;
        /// <summary>Distance de prise d'une poche par défaut (m) : main dedans ; réglable (BodyFit.PouchReach).</summary>
        public const float PouchReach = 0.05f;

        /// <summary>Hauteur et épaisseur de la plaque (m) ; sa largeur suit le nombre de poches.</summary>
        public const float PlateHeight = 0.22f, PlateThickness = 0.02f;
        /// <summary>Centre de la plaque dans le repère du corps (origine aux yeux, avant le réglage du plastron).</summary>
        public static readonly Vector3 PlateCenter = new Vector3(0f, -PlateDrop - 0.05f, PlateForward - 0.02f);

        // Zone de la plaque (repère du corps) : là où relâcher un chargeur le range, et où l'arme tenue désigne sa poche.
        public const float ZoneMarginX = 0.06f;
        public const float ZoneBelow = 0.12f;
        public const float ZoneAbove = 0.10f;
        /// <summary>Profondeur de la zone derrière et devant les poches (m).</summary>
        public const float ZoneBehind = 0.06f;
        public const float ZoneFront = 0.20f;

        /// <summary>Arme portée sur soi (en main ou dans un étui), par opposition à la réserve ou au sol.</summary>
        public static bool IsCarried(WeaponLocation l) =>
            WeaponInventory.IsHand(l) || l == WeaponLocation.BackLeft || l == WeaponLocation.BackRight || l == WeaponLocation.Thigh;

        static bool HasDetachableMag(AmmoType t) =>
            t != AmmoType.Shell12;

        /// <summary>
        /// Types qui ont une poche : ceux des armes portées et ceux des chargeurs possédés (en poche ou en main),
        /// sans doublon, sans cartouches en vrac, dans l'ordre de <see cref="AmmoType"/>.
        /// </summary>
        public static IReadOnlyList<AmmoType> TypesShown(IEnumerable<WeaponId> carriedModels, IEnumerable<AmmoType> ownedTypes)
        {
            var types = new SortedSet<AmmoType>();
            foreach (var m in carriedModels)
            {
                var spec = WeaponCatalog.Get(m);
                if (spec.Feed == FeedKind.DetachableMag) types.Add(spec.Ammo);
            }
            foreach (var t in ownedTypes)
                if (HasDetachableMag(t)) types.Add(t);
            return types.ToList();
        }

        /// <summary>Une rangée centrée, une poche par type, dans l'ordre donné.</summary>
        public static IReadOnlyList<ChestPouch> Pouches(IReadOnlyList<AmmoType> types)
        {
            var pouches = new ChestPouch[types.Count];
            float pitch = Mathf.Min(PouchPitch, MaxRow / Mathf.Max(1, types.Count - 1)), first = -(types.Count - 1) * 0.5f * pitch;
            for (int i = 0; i < types.Count; i++)
                pouches[i] = new ChestPouch(types[i], new Vector3(first + i * pitch, -PlateDrop, PlateForward));
            return pouches;
        }

        public static Pose PouchPose(ChestPouch p, Vector3 head, Quaternion bodyYaw) =>
            new Pose(head + bodyYaw * p.Local, bodyYaw);

        /// <summary>Paume devant la plaque (boîte autour de la rangée, repère du corps). Faux sans poche.</summary>
        public static bool InZone(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches)
        {
            if (pouches.Count == 0) return false;
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            for (int i = 0; i < pouches.Count; i++)
            {
                minX = Mathf.Min(minX, pouches[i].Local.x);
                maxX = Mathf.Max(maxX, pouches[i].Local.x);
            }
            var local = Quaternion.Inverse(bodyYaw) * (palm - head);
            return local.x >= minX - ZoneMarginX && local.x <= maxX + ZoneMarginX
                && local.y >= -PlateDrop - ZoneBelow && local.y <= -PlateDrop + ZoneAbove
                && local.z >= PlateForward - ZoneBehind && local.z <= PlateForward + ZoneFront;
        }

        static int IndexOf(IReadOnlyList<ChestPouch> pouches, AmmoType type)
        {
            for (int i = 0; i < pouches.Count; i++) if (pouches[i].Type == type) return i;
            return -1;
        }

        /// <summary>La main est plus près d'un autre chargeur qui va aussi dans cette arme (tambour, petit chargeur) : c'est celui-là qu'elle veut.</summary>
        static bool Chosen(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches, Func<AmmoType, bool> hasMag, AmmoType preferred, float reach)
        {
            int near = TakeTarget(palm, head, bodyYaw, pouches, hasMag, null, reach);
            return near >= 0 && WeaponCatalog.SameWell(pouches[near].Type, preferred);
        }

        /// <summary>
        /// Poche où la main prend un chargeur, ou −1 : seulement une poche non vide à portée (main dedans). Si plusieurs
        /// le sont, celle de l'arme tenue (<paramref name="preferred"/>, P6), sinon la plus proche.
        /// </summary>
        public static int TakeTarget(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches,
            Func<AmmoType, bool> hasMag, AmmoType? preferred, float reach = PouchReach)
        {
            if (preferred.HasValue && !Chosen(palm, head, bodyYaw, pouches, hasMag, preferred.Value, reach))
            {
                int i = IndexOf(pouches, preferred.Value);
                if (i >= 0 && hasMag(preferred.Value) && Vector3.Distance(palm, head + bodyYaw * pouches[i].Local) <= reach) return i;
            }
            int best = -1;
            float bestDistance = reach;
            for (int i = 0; i < pouches.Count; i++)
            {
                if (!hasMag(pouches[i].Type)) continue;
                float d = Vector3.Distance(palm, head + bodyYaw * pouches[i].Local);
                if (d <= bestDistance) { best = i; bestDistance = d; }
            }
            return best;
        }

        /// <summary>Poche où ranger un chargeur de ce type : la sienne, si la paume est dans la zone et la poche pas pleine ; sinon −1.</summary>
        public static int StoreTarget(Vector3 palm, Vector3 head, Quaternion bodyYaw, IReadOnlyList<ChestPouch> pouches,
            AmmoType type, Func<AmmoType, bool> full)
        {
            if (!InZone(palm, head, bodyYaw, pouches)) return -1;
            int i = IndexOf(pouches, type);
            return i >= 0 && !full(type) ? i : -1;
        }
    }
}
