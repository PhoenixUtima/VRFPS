using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Sorte d'objet rangé dans le sac.</summary>
    public enum BagKind : byte { Magazine, Shell, Optic, Weapon }

    /// <summary>Pages du sac en créatif.</summary>
    public enum BagPage : byte { Weapons, Magazines, Optics }

    /// <summary>
    /// Un objet du sac. Chargeur : son numéro (ses balles restent au registre des munitions de l'hôte). Arme (créatif) :
    /// modèle, viseur et position sur le rail ; elle ressort en exemplaire neuf. <see cref="Serial"/> : numéro local donné
    /// par le sac.
    /// </summary>
    public struct BagItem
    {
        public BagKind Kind;
        public AmmoType Ammo;
        public ItemId Mag;
        public Optic Optic;
        public WeaponId Model;
        public float RailPos;
        public bool Suppressed;
        /// <summary>Lampe ou laser de l'arme rangée ; elle ressort éteinte.</summary>
        public Optic Side;
        /// <summary>Arme d'origine (rappel) : retirée du sac si l'hôte refuse le rappel.</summary>
        public ItemId Source;
        public int Serial;

        public static BagItem OfMag(ItemId mag, AmmoType type) => new BagItem { Kind = BagKind.Magazine, Mag = mag, Ammo = type };
        public static BagItem OfShell() => new BagItem { Kind = BagKind.Shell, Ammo = AmmoType.Shell12 };
        public static BagItem OfOptic(Optic optic) => new BagItem { Kind = BagKind.Optic, Optic = optic };

        public static BagItem OfWeapon(WeaponId model, Optic optic, float railPos, ItemId source, bool suppressed = false, Optic side = Optic.None) =>
            new BagItem { Kind = BagKind.Weapon, Model = model, Optic = optic, RailPos = railPos, Source = source, Suppressed = suppressed, Side = side };
    }

    /// <summary>
    /// Contenu du sac d'inventaire (R4), chez son propriétaire. Réel : quadrillage de <see cref="Columns"/> ×
    /// <see cref="Rows"/> places, chaque objet en prend un rectangle (<see cref="Footprint"/>, jamais tourné), posé à la
    /// première place libre (de gauche à droite, de haut en bas) ; pas d'armes. Créatif : sans limite, armes comprises,
    /// rangé par pages. Les objets gardent leur ordre d'arrivée.
    /// </summary>
    public sealed class InventoryBag
    {
        public const int Columns = 8, Rows = 6;

        readonly List<BagItem> _items = new List<BagItem>();
        readonly Dictionary<int, RectInt> _cells = new Dictionary<int, RectInt>();
        int _nextSerial = 1;

        public InventoryBag(GameMode mode) => Mode = mode;

        public GameMode Mode { get; private set; }

        /// <summary>Objets dans l'ordre d'arrivée.</summary>
        public IReadOnlyList<BagItem> Items => _items;

        /// <summary>Places occupées (colonnes × rangées).</summary>
        public static Vector2Int Footprint(BagItem item)
        {
            switch (item.Kind)
            {
                case BagKind.Magazine:
                    return item.Ammo == AmmoType.Pistol9 ? new Vector2Int(1, 2)
                        : item.Ammo == AmmoType.Rifle556 ? new Vector2Int(2, 3)
                        : item.Ammo == AmmoType.Smg9 ? new Vector2Int(1, 3)
                        : item.Ammo == AmmoType.RifleDrum ? new Vector2Int(3, 3)
                        : new Vector2Int(2, 2);
                case BagKind.Shell: return new Vector2Int(1, 1);
                case BagKind.Optic:
                    switch (item.Optic)
                    {
                        case Optic.RedDot: return new Vector2Int(2, 2);
                        case Optic.Holo: return new Vector2Int(2, 3);
                        case Optic.Scope4x: return new Vector2Int(2, 4);
                        case Optic.Scope8x: return new Vector2Int(2, 5);
                        case Optic.Suppressor: return new Vector2Int(1, 4);
                        case Optic.Flashlight:
                        case Optic.Laser: return new Vector2Int(1, 2);
                        default: return new Vector2Int(3, 3);
                    }
                default: return new Vector2Int(Columns, Rows); // arme : jamais dans le quadrillage
            }
        }

        public static BagPage PageOf(BagItem item) =>
            item.Kind == BagKind.Weapon ? BagPage.Weapons : item.Kind == BagKind.Optic ? BagPage.Optics : BagPage.Magazines;

        /// <summary>Rectangle de l'objet dans le quadrillage (réel), sinon null.</summary>
        public RectInt? CellOf(int serial) =>
            Mode == GameMode.Real && _cells.TryGetValue(serial, out var r) ? r : (RectInt?)null;

        /// <summary>Objet qui occupe cette place (réel), ou null.</summary>
        public int? SerialAt(int column, int row)
        {
            if (Mode != GameMode.Real) return null;
            var p = new Vector2Int(column, row);
            foreach (var kv in _cells) if (kv.Value.Contains(p)) return kv.Key;
            return null;
        }

        /// <summary>L'objet entrerait-il (sans rien changer) ?</summary>
        public bool CanAdd(BagItem item) =>
            Mode == GameMode.Creative || (item.Kind != BagKind.Weapon && FindFree(Footprint(item)).HasValue);

        /// <summary>Places vides du quadrillage : autant de cartouches de chasse.</summary>
        public int FreeCells => Mode == GameMode.Creative ? Columns * Rows : Columns * Rows - _cells.Values.Sum(r => r.width * r.height);

        /// <summary>Ajoute l'objet (numéro local donné ici) ; refusé en réel pour une arme ou sans place.</summary>
        public bool TryAdd(ref BagItem item)
        {
            if (!CanAdd(item)) return false;
            item.Serial = _nextSerial++;
            Place(item);
            return true;
        }

        /// <summary>Retire l'objet de ce numéro ; null s'il n'y est pas.</summary>
        public BagItem? Remove(int serial)
        {
            int i = _items.FindIndex(it => it.Serial == serial);
            if (i < 0) return null;
            var item = _items[i];
            _items.RemoveAt(i);
            _cells.Remove(serial);
            return item;
        }

        /// <summary>Objets de cette page, dans l'ordre d'arrivée.</summary>
        public IReadOnlyList<BagItem> Page(BagPage page) => _items.Where(i => PageOf(i) == page).ToList();

        /// <summary>
        /// Change de mode et renvoie ce qui a disparu. Vers le réel : les armes sortent, puis le reste est replacé dans
        /// l'ordre d'arrivée ; ce qui n'entre plus disparaît. Vers le créatif : tout reste.
        /// </summary>
        public List<BagItem> SetMode(GameMode mode)
        {
            var gone = new List<BagItem>();
            if (mode == Mode) return gone;
            Mode = mode;
            _cells.Clear();
            if (mode != GameMode.Real) return gone;
            var all = _items.ToList();
            _items.Clear();
            foreach (var it in all)
            {
                if (it.Kind == BagKind.Weapon || !FindFree(Footprint(it)).HasValue) gone.Add(it);
                else Place(it);
            }
            return gone;
        }

        /// <summary>
        /// Réaligne chargeurs et cartouches sur le registre des munitions : chargeurs absents retirés, nouveaux ajoutés à
        /// la première place libre (ignorés s'ils n'entrent pas), cartouches ajustées (les plus récentes partent).
        /// </summary>
        public void SyncAmmo(IEnumerable<(ItemId id, AmmoType type)> bagMags, int bagShells)
        {
            var wanted = bagMags.ToList();
            _items.Where(i => i.Kind == BagKind.Magazine && !wanted.Any(w => w.id == i.Mag)).Select(i => i.Serial).ToList()
                .ForEach(s => Remove(s));
            foreach (var (id, type) in wanted)
            {
                if (_items.Any(i => i.Kind == BagKind.Magazine && i.Mag == id)) continue;
                var item = BagItem.OfMag(id, type);
                TryAdd(ref item);
            }
            var shells = _items.Where(i => i.Kind == BagKind.Shell).Select(i => i.Serial).ToList();
            for (int k = shells.Count - 1; k >= bagShells && k >= 0; k--) Remove(shells[k]);
            for (int k = shells.Count; k < bagShells; k++)
            {
                var item = BagItem.OfShell();
                if (!TryAdd(ref item)) break;
            }
        }

        void Place(BagItem item)
        {
            _items.Add(item);
            if (Mode == GameMode.Real) _cells[item.Serial] = FindFree(Footprint(item)).Value;
        }

        RectInt? FindFree(Vector2Int size)
        {
            for (int row = 0; row + size.y <= Rows; row++)
                for (int col = 0; col + size.x <= Columns; col++)
                {
                    var r = new RectInt(col, row, size.x, size.y);
                    bool free = true;
                    foreach (var c in _cells.Values) if (c.Overlaps(r)) { free = false; break; }
                    if (free) return r;
                }
            return null;
        }
    }
}
